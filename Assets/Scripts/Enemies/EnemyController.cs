using UnityEngine;

public class EnemyController
{
    public enum Mode { Patrol, Pursue, Attack, AfterAttack, Search, Flee, Stopped }

    private const float RamSpeedMultiplier = 1.1f;
    private const float MaxAcceleration = 60f;
    private const float PatrolSpeedMultiplier = 0.5f;
    private const float StuckSpeedFactor = 0.2f;
    // Después de recibir un golpe, medio segundo sin poder recibir otro: un mismo
    // choque puede tocar varias veces y no tiene que contar como varios golpes.
    private const float HitCooldown = 0.5f;

    private readonly Transform transform;
    private readonly Rigidbody body;
    private readonly Rigidbody playerBody;
    private readonly Transform[] patrolPoints;
    private readonly EnemySettings settings;
    private readonly DecisionNode tree;
    private readonly EnemyContext context;
    private readonly PoliceLights policeLights;
    private readonly VehicleAudio audio;
    private readonly EnemyNavigation navigation;
    private float blockedTime;
    private float speed;
    // Vida del patrullero: cuántos choques con poder le quedan por aguantar.
    private int health;
    private float hitCooldownLeft;

    private Mode mode;
    private int waypointIndex;
    private int fleeIndex;
    private int patrolStep;
    private float decisionTimer;
    private float timeSinceLastAttack;
    private Vector3 lastSeenPosition;

    public Collider Collider { get; }

    public EnemyController(GameObject instance, Rigidbody playerBody, Transform[] patrolPoints,
        EnemySettings settings, DecisionNode tree, IPlayerPower power, EnemyNavigation navigation = null)
    {
        transform = instance.transform;
        body = instance.GetComponent<Rigidbody>();
        Collider = instance.GetComponent<Collider>();
        this.playerBody = playerBody;
        this.patrolPoints = patrolPoints;
        this.settings = settings;
        this.tree = tree;
        this.navigation = navigation;
        policeLights = new PoliceLights(instance.transform, settings.PoliceLightTiming);
        if (ServiceLocator.TryGet<IGameAudio>(out var gameAudio))
            audio = gameAudio.CreateVehicleAudio(body, true, settings.Speed * RamSpeedMultiplier);

        context = new EnemyContext
        {
            self = transform, player = playerBody.transform, los = settings.LineOfSight, power = power
        };

        speed = settings.Speed;
        health = 1;
        mode = Mode.Patrol;
        patrolStep = Random.value < 0.5f ? 1 : -1;
        ChooseNearestWaypoint();
        timeSinceLastAttack = settings.AttackCooldown;
        decisionTimer = settings.DecisionInterval + Random.Range(0f, settings.DecisionInterval);
    }

    // Lo llama el pool cada vez que reutiliza este patrullero en una oleada.
    // Como el objeto viene de una oleada anterior, hay que dejarlo "como nuevo".
    public void Respawn(Vector3 position, Quaternion rotation, float speedMultiplier, int startHealth)
    {
        // Cada oleada puede tener patrulleros más rápidos y con más vida.
        speed = settings.Speed * speedMultiplier;
        health = Mathf.Max(1, startHealth);
        hitCooldownLeft = 0f;

        // Se ubica en el punto de aparición ANTES de activarse.
        transform.SetPositionAndRotation(position, rotation);
        SetDeployed(true);
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;

        // Se borra todo lo que le quedó de la vez anterior.
        blockedTime = 0f;
        timeSinceLastAttack = settings.AttackCooldown;
        decisionTimer = settings.DecisionInterval + Random.Range(0f, settings.DecisionInterval);
        patrolStep = Random.value < 0.5f ? 1 : -1;
        navigation?.Invalidate();
        ChooseNearestWaypoint();

        // "Aviso por radio": en vez de salir a patrullar, sale hacia donde está el
        // jugador ahora (modo Search). Si en el camino lo ve, el árbol de decisiones
        // lo pasa a perseguir; si no, cuando se le acaba la memoria vuelve a patrullar.
        lastSeenPosition = context.player.position;
        context.searchTimeLeft = settings.LineOfSight.MemoryDuration;
        mode = Mode.Search;
    }

    // Dónde está el patrullero (lo usa el EnemySystem para saber si quedó muy lejos).
    public Vector3 Position => transform.position;

    // Condición de muerte: se quedó sin vida.
    public bool IsDead => health <= 0;

    // El jugador (con poder) lo chocó: pierde 1 de vida.
    // Devuelve false si el golpe no cuenta porque todavía está en el HitCooldown
    // del golpe anterior.
    public bool TakeHit()
    {
        if (hitCooldownLeft > 0f || health <= 0) return false;
        health--;
        hitCooldownLeft = HitCooldown;
        return true;
    }

    public void SetDeployed(bool deployed)
    {
        audio?.SetRunning(deployed);
        transform.gameObject.SetActive(deployed);
    }

    public void SetMode(Mode newMode)
    {
        if (newMode != mode)
        {
            blockedTime = 0f;
            navigation?.Invalidate();
        }
        if (newMode == Mode.Pursue || newMode == Mode.Attack)
        {
            lastSeenPosition = context.player.position;
            context.searchTimeLeft = settings.LineOfSight.MemoryDuration;
        }
        if (newMode == Mode.Patrol && mode != Mode.Patrol) ChooseNearestWaypoint();
        if (newMode == Mode.Flee && mode != Mode.Flee) ChooseFleeWaypoint();
        mode = newMode;
    }

    public void TickPhysics(float deltaTime)
    {
        if (mode == Mode.Stopped) return;
        policeLights.Tick(deltaTime);
        if (hitCooldownLeft > 0f) hitCooldownLeft -= deltaTime;

        if (timeSinceLastAttack < settings.AttackCooldown)
        {
            timeSinceLastAttack += deltaTime;
            Move(Vector3.zero, 0f, deltaTime);
            return;
        }

        Vector3 horizontalVelocity = body.velocity;
        horizontalVelocity.y = 0f;
        float minSpeed = speed * PatrolSpeedMultiplier * StuckSpeedFactor;
        blockedTime = horizontalVelocity.sqrMagnitude < minSpeed * minSpeed ? blockedTime + deltaTime : 0f;
        decisionTimer -= deltaTime;
        if (decisionTimer <= 0f)
        {
            Mode previousMode = mode;
            tree.Evaluate(this, context);
            if (mode == Mode.Patrol && previousMode == Mode.Patrol && IsStuck()) ReversePatrol();
            if (mode == Mode.Search && previousMode == Mode.Search && IsStuck()) context.searchTimeLeft = 0f;
            if (mode == Mode.Flee && previousMode == Mode.Flee && IsStuck()) NextFleeWaypoint();
            decisionTimer = settings.DecisionInterval;
        }

        switch (mode)
        {
            case Mode.Patrol:
                Patrol(deltaTime);
                break;
            case Mode.Pursue:
                Vector3 pursueTarget = SteeringBehaviour.CalculateFuture(transform, context.player, playerBody,
                    settings.MaxPredictionTime, settings.SlowRadius);
                NavigateTo(pursueTarget, speed, deltaTime);
                lastSeenPosition = context.player.position;
                break;
            case Mode.Attack:
                NavigateTo(context.player.position, speed * RamSpeedMultiplier, deltaTime);
                lastSeenPosition = context.player.position;
                break;
            case Mode.Search:
                Search(deltaTime);
                break;
            case Mode.Flee:
                Flee(deltaTime);
                break;
            default:
                Move(Vector3.zero, 0f, deltaTime);
                break;
        }
    }

    public bool TryAttack()
    {
        if (mode == Mode.Stopped || timeSinceLastAttack < settings.AttackCooldown) return false;

        timeSinceLastAttack = 0f;
        mode = Mode.AfterAttack;
        decisionTimer = 0f;
        return true;
    }

    public void Stop()
    {
        mode = Mode.Stopped;
        policeLights.Stop();
        audio?.SetRunning(false);
        if (body != null) body.velocity = Vector3.zero;
    }

    private void Patrol(float deltaTime)
    {
        Vector3 target = patrolPoints[waypointIndex].position;
        Vector3 toTarget = target - transform.position;
        toTarget.y = 0f;
        float reachDistance = settings.WaypointReachDistance;
        if (toTarget.sqrMagnitude <= reachDistance * reachDistance)
        {
            NextWaypoint();
            target = patrolPoints[waypointIndex].position;
        }

        NavigateTo(target, speed * PatrolSpeedMultiplier, deltaTime);
    }

    private void Search(float deltaTime)
    {
        context.searchTimeLeft -= deltaTime;
        Vector3 toTarget = lastSeenPosition - transform.position;
        toTarget.y = 0f;
        float reachDistance = settings.WaypointReachDistance;
        if (toTarget.sqrMagnitude <= reachDistance * reachDistance)
        {
            context.searchTimeLeft = 0f;
            Move(Vector3.zero, 0f, deltaTime);
            return;
        }

        NavigateTo(lastSeenPosition, speed, deltaTime);
    }

    // Escapar (modo poder del jugador): en vez de ir en línea recta para el lado
    // contrario (y chocarse una pared), va por las calles hacia un punto de patrulla
    // que esté lejos del jugador, usando el NavMesh igual que en los otros modos.
    private void Flee(float deltaTime)
    {
        Vector3 target = patrolPoints[fleeIndex].position;
        Vector3 toTarget = target - transform.position;
        toTarget.y = 0f;
        float reachDistance = settings.WaypointReachDistance;
        if (toTarget.sqrMagnitude <= reachDistance * reachDistance)
        {
            // Llegó: elige otro punto para seguir escapando.
            ChooseFleeWaypoint();
            navigation?.Invalidate();
            target = patrolPoints[fleeIndex].position;
        }

        NavigateTo(target, speed, deltaTime);
    }

    // Elige el punto de patrulla al que el patrullero llega ANTES que el jugador:
    // el que tiene la mayor diferencia entre "qué tan lejos está del jugador" y
    // "qué tan lejos está del patrullero". Así no escapa pasando al lado del jugador.
    private void ChooseFleeWaypoint()
    {
        Vector3 self = transform.position;
        Vector3 player = context.player.position;
        float bestScore = float.MinValue;
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            Vector3 point = patrolPoints[i].position;
            float score = Vector3.Distance(point, player) - Vector3.Distance(point, self);
            if (score > bestScore)
            {
                bestScore = score;
                fleeIndex = i;
            }
        }
    }

    // Si se trabó contra algo mientras escapaba, prueba con el punto siguiente.
    private void NextFleeWaypoint()
    {
        fleeIndex = (fleeIndex + 1) % patrolPoints.Length;
        blockedTime = 0f;
        navigation?.Invalidate();
    }

    private void NextWaypoint()
    {
        if (patrolPoints.Length < 2) return;

        int next = waypointIndex + patrolStep;
        if (next < 0 || next >= patrolPoints.Length)
        {
            patrolStep = -patrolStep;
            next = waypointIndex + patrolStep;
        }
        waypointIndex = next;
        navigation?.Invalidate();
    }

    private void ReversePatrol()
    {
        patrolStep = -patrolStep;
        blockedTime = 0f;
        NextWaypoint();
    }

    private void ChooseNearestWaypoint()
    {
        Vector3 position = Collider.bounds.center;
        int nearestVisible = -1;
        int nearest = 0;
        float nearestVisibleSqr = float.MaxValue;
        float nearestSqr = float.MaxValue;

        for (int i = 0; i < patrolPoints.Length; i++)
        {
            Vector3 point = patrolPoints[i].position;
            float sqr = (point - position).sqrMagnitude;
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearest = i;
            }
            if (sqr < nearestVisibleSqr && settings.LineOfSight.IsClearPath(position, point))
            {
                nearestVisibleSqr = sqr;
                nearestVisible = i;
            }
        }

        waypointIndex = nearestVisible >= 0 ? nearestVisible : nearest;
    }

    private bool IsStuck()
    {
        return blockedTime >= 1.2f;
    }

    private void NavigateTo(Vector3 target, float speed, float deltaTime)
    {
        Vector3 direction = navigation != null
            ? navigation.Direction(Collider.bounds.center, target, speed, deltaTime)
            : SteeringBehaviour.Seek(transform, target);
        Move(direction, speed, deltaTime);
    }

    private void Move(Vector3 direction, float speed, float deltaTime)
    {
        Vector3 velocity = body.velocity;
        Vector3 target = direction * speed;
        target.y = velocity.y;
        body.velocity = Vector3.MoveTowards(velocity, target, MaxAcceleration * deltaTime);

        if (direction == Vector3.zero) return;
        float angle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        Quaternion targetRotation = Quaternion.Euler(0f, angle, 0f);
        body.MoveRotation(Quaternion.Lerp(body.rotation, targetRotation, settings.RotationSpeed * deltaTime));
    }
}

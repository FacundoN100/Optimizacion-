using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[Serializable]
public class EnemySystem : IEnemySpawner, IDisposable
{
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private NavMeshData navigationData;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private EnemySettings settings;

    // Los patrulleros aparecen a una distancia del jugador entre estos dos valores.
    private const float MinSpawnDistance = 45f;
    private const float MaxSpawnDistance = 110f;
    // Cada cuántas unidades se marca un "lugar de aparición" sobre la ruta de patrulla.
    private const float SpotSpacing = 10f;
    // Si un patrullero queda más lejos que esto, se recicla y vuelve a salir cerca del jugador.
    // (Tiene que ser mayor que MaxSpawnDistance, si no se reciclaría apenas aparece.)
    private const float RecycleDistance = 140f;
    // El reciclado se revisa cada medio segundo, no en cada tick (actualización no frecuente).
    private const float RecycleInterval = 0.5f;
    // Tamaño aproximado de un patrullero, para el test de cámara.
    private static readonly Vector3 SpawnCheckSize = new Vector3(6f, 4f, 6f);

    private EnemyPool pool;
    private List<EnemyController> activeEnemies;
    private Dictionary<Collider, EnemyController> enemiesByCollider;
    private IPlayerHealth playerHealth;
    private IPlayerPower playerPower;
    private Rigidbody playerBody;
    private Camera viewCamera;
    private readonly Plane[] frustumPlanes = new Plane[6];
    // Lugares sobre las calles donde puede aparecer un patrullero (se arman una sola vez).
    private Vector3[] streetSpots;
    // Lista de trabajo para elegir un lugar sin crear arrays nuevos en cada aparición.
    private int[] candidateSpots;
    private Transform[] route;
    private Transform[] spawns;
    private DecisionNode tree;
    private NavMeshDataInstance navigationInstance;
    private float currentSpeedMultiplier = 1f;
    private int currentHealth = 1;
    private float recycleTimer;
    private int createdCount;
    private int nextSpawn;

    public bool IsConfigured => enemyPrefab != null && spawnPoints != null && spawnPoints.Length > 0
                                && patrolPoints != null && patrolPoints.Length > 0;

    // Cuántos patrulleros hay en la calle ahora (lo consulta el WaveSystem).
    public int ActiveCount => activeEnemies != null ? activeEnemies.Count : 0;

    public void Initialize(Rigidbody player, Camera camera, IPlayerHealth health, IPlayerPower power, int poolSize)
    {
        if (navigationInstance.valid) navigationInstance.Remove();
        if (navigationData != null) navigationInstance = NavMesh.AddNavMeshData(navigationData);
        playerBody = player;
        viewCamera = camera;
        playerHealth = health;
        playerPower = power;
        settings.LineOfSight.Initialize();
        tree = EnemyDecisionTree.Create();
        route = Clean(patrolPoints);
        spawns = Clean(spawnPoints);
        if (route.Length == 0 || spawns.Length == 0) return;

        BuildStreetSpots();

        activeEnemies = new List<EnemyController>(poolSize);
        enemiesByCollider = new Dictionary<Collider, EnemyController>(poolSize);

        // Acá se crean de una sola vez todos los patrulleros (pre-instanciado del pool).
        pool = new EnemyPool(CreateEnemy, poolSize);
    }

    // Fabrica UN patrullero. Lo usa el pool: al principio para llenarse y,
    // solo si se queda corto, como salvavidas.
    private EnemyController CreateEnemy()
    {
        Transform point = spawns[createdCount % spawns.Length];
        GameObject instance = GameObject.Instantiate(enemyPrefab, point.position, point.rotation);
        var collider = instance.GetComponent<Collider>();
        Vector3 extents = collider.bounds.extents;
        float radius = Mathf.Sqrt(extents.x * extents.x + extents.z * extents.z);
        EnemyNavigation navigation = navigationData != null
            ? new EnemyNavigation(NavMesh.GetSettingsByIndex(0).agentTypeID, radius, createdCount) : null;
        EnemyController enemy = new EnemyController(instance, playerBody, route, settings, tree, playerPower, navigation);
        if (enemy.Collider != null) enemiesByCollider.Add(enemy.Collider, enemy);
        createdCount++;
        return enemy;
    }

    // Saca un patrullero del pool y lo pone en la calle.
    public void Spawn(float speedMultiplier, int health)
    {
        if (pool == null) return;
        // Se guardan para los que se reciclen durante esta oleada.
        currentSpeedMultiplier = speedMultiplier;
        currentHealth = health;
        ChooseSpawnPose(out Vector3 position, out Quaternion rotation);
        activeEnemies.Add(pool.Get(position, rotation, speedMultiplier, health));
    }

    // Devuelve al pool todos los patrulleros que están en la calle.
    public void DespawnAll()
    {
        if (pool == null) return;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            pool.Return(activeEnemies[i]);
        }
        activeEnemies.Clear();
    }

    public void TickPhysics(float deltaTime)
    {
        if (activeEnemies == null) return;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            activeEnemies[i].TickPhysics(deltaTime);
        }

        recycleTimer -= deltaTime;
        if (recycleTimer <= 0f)
        {
            recycleTimer = RecycleInterval;
            RecycleFarEnemies();
        }
    }

    // Los patrulleros que quedaron muy lejos del jugador (por ejemplo, porque los dejó
    // atrás) vuelven al pool y salen de nuevo cerca de él. Así siempre hay patrulleros
    // cerca de la acción, sin tener que crear más.
    private void RecycleFarEnemies()
    {
        Vector3 playerPosition = playerBody.position;
        float recycleDistanceSqr = RecycleDistance * RecycleDistance;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            if ((activeEnemies[i].Position - playerPosition).sqrMagnitude < recycleDistanceSqr) continue;

            // Solo se recicla si hay un buen lugar cerca del jugador; si no, se prueba en la próxima revisión.
            if (!TryFindSpawnNearPlayer(out Vector3 position, out Quaternion rotation)) continue;
            pool.Return(activeEnemies[i]);
            activeEnemies[i] = pool.Get(position, rotation, currentSpeedMultiplier, currentHealth);
        }
    }

    private void ChooseSpawnPose(out Vector3 position, out Quaternion rotation)
    {
        if (TryFindSpawnNearPlayer(out position, out rotation)) return;

        // Plan B: un punto de la ruta de patrulla (siempre está en una calle de la ciudad).
        Transform point = NextRoutePoint();
        position = point.position;
        rotation = point.rotation;
    }

    // Arma, una sola vez, la lista de lugares donde puede aparecer un patrullero:
    // un punto cada SpotSpacing unidades sobre cada tramo de la ruta de patrulla.
    // La ruta va siempre por calles (es por donde patrullan), así que todos estos
    // lugares están en la calle. Antes se buscaba con el NavMesh, pero el NavMesh
    // también cubre el interior de las manzanas y ahí los patrulleros quedaban encerrados.
    private void BuildStreetSpots()
    {
        List<Vector3> spots = new List<Vector3>();
        for (int i = 0; i < route.Length - 1; i++)
        {
            Vector3 from = route[i].position;
            Vector3 to = route[i + 1].position;
            int steps = Mathf.Max(1, Mathf.FloorToInt(Vector3.Distance(from, to) / SpotSpacing));
            for (int step = 0; step < steps; step++)
            {
                spots.Add(Vector3.Lerp(from, to, step / (float)steps));
            }
        }
        spots.Add(route[route.Length - 1].position);
        streetSpots = spots.ToArray();
        candidateSpots = new int[streetSpots.Length];
    }

    // Busca un lugar de la calle cerca del jugador pero FUERA de cámara, para que
    // el patrullero aparezca cerca de la acción sin "aparecer de la nada" en pantalla.
    private bool TryFindSpawnNearPlayer(out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = default;

        Vector3 playerPosition = playerBody.position;
        Vector3 forward = playerBody.velocity;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1f)
        {
            forward = playerBody.transform.forward;
            forward.y = 0f;
        }

        // Test manual de Frustum Culling (Unidad 06): los 6 planos de la cámara se
        // calculan una vez por búsqueda, en un array creado una sola vez (Non Alloc).
        if (viewCamera != null) GeometryUtility.CalculateFrustumPlanes(viewCamera, frustumPlanes);

        // Primero se prueba solo adelante y a los costados del jugador (si aparecen
        // atrás, en la primera oleada no lo alcanzan). Si no hay ninguno, se acepta atrás.
        int count = CollectSpots(playerPosition, forward, false);
        if (count == 0) count = CollectSpots(playerPosition, forward, true);
        if (count == 0) return false;

        Vector3 point = streetSpots[candidateSpots[UnityEngine.Random.Range(0, count)]];

        // Sale mirando hacia el jugador.
        Vector3 toPlayer = playerPosition - point;
        toPlayer.y = 0f;
        position = point;
        rotation = Quaternion.LookRotation(toPlayer);
        return true;
    }

    // Anota en candidateSpots los lugares que sirven y devuelve cuántos son:
    // a buena distancia del jugador y que la cámara no los vea.
    private int CollectSpots(Vector3 playerPosition, Vector3 forward, bool allowBehind)
    {
        float minDistanceSqr = MinSpawnDistance * MinSpawnDistance;
        float maxDistanceSqr = MaxSpawnDistance * MaxSpawnDistance;
        int count = 0;
        for (int i = 0; i < streetSpots.Length; i++)
        {
            Vector3 toSpot = streetSpots[i] - playerPosition;
            toSpot.y = 0f;
            float distanceSqr = toSpot.sqrMagnitude;
            if (distanceSqr < minDistanceSqr || distanceSqr > maxDistanceSqr) continue;
            // Dot < 0 = el lugar queda detrás del jugador.
            if (!allowBehind && Vector3.Dot(toSpot, forward) < 0f) continue;
            if (viewCamera != null && GeometryUtility.TestPlanesAABB(frustumPlanes, new Bounds(streetSpots[i], SpawnCheckSize))) continue;
            candidateSpots[count++] = i;
        }
        return count;
    }

    // Plan B: recorre los puntos de la ruta de patrulla en ronda y saltea los que
    // están muy cerca del jugador, para que no le aparezca un patrullero encima.
    // (Antes usaba los puntos de EnemySpawns, pero alguno está afuera de la ciudad.)
    private Transform NextRoutePoint()
    {
        Vector3 playerPosition = playerBody.position;
        float minDistanceSqr = MinSpawnDistance * MinSpawnDistance;
        for (int i = 0; i < route.Length; i++)
        {
            Transform point = route[nextSpawn];
            nextSpawn = (nextSpawn + 1) % route.Length;
            if ((point.position - playerPosition).sqrMagnitude >= minDistanceSqr) return point;
        }
        // Si todos estaban cerca, se usa el siguiente igual.
        return route[nextSpawn];
    }

    // Saca los puntos vacíos (None) que hayan quedado en el Inspector.
    private static Transform[] Clean(Transform[] points)
    {
        List<Transform> clean = new List<Transform>(points.Length);
        foreach (Transform point in points)
        {
            if (point != null) clean.Add(point);
        }
        return clean.ToArray();
    }

    public void HandlePlayerCollision(Collider other)
    {
        if (enemiesByCollider == null) return;
        if (enemiesByCollider.TryGetValue(other, out EnemyController enemy) && enemy.TryAttack())
            playerHealth.ReceiveDamage(settings.Damage);
    }

    // Modo poder: el jugador chocó un patrullero y le saca 1 de vida.
    // Devuelve true si el golpe contó, y "position" dice dónde fue (para la explosión).
    // "killed" es true si además se quedó sin vida: en ese caso sale de la calle y
    // vuelve al pool (no se destruye).
    public bool TryHit(Collider other, out Vector3 position, out bool killed)
    {
        position = default;
        killed = false;
        if (enemiesByCollider == null || !enemiesByCollider.TryGetValue(other, out EnemyController enemy)) return false;
        if (!activeEnemies.Contains(enemy) || !enemy.TakeHit()) return false;

        position = enemy.Position;
        if (!enemy.IsDead) return true;

        killed = true;
        activeEnemies.Remove(enemy);
        pool.Return(enemy);
        return true;
    }

    public void Dispose()
    {
        StopAll();
        if (navigationInstance.valid) navigationInstance.Remove();
        navigationInstance = default;
    }

    public void StopAll()
    {
        if (activeEnemies == null) return;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            activeEnemies[i].Stop();
        }
    }
}

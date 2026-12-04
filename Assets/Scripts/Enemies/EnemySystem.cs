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

    private const float MinSpawnDistance = 45f;
    private const float MaxSpawnDistance = 110f;
    private const float SpotSpacing = 10f;
    private const float RecycleDistance = 140f;
    private const float RecycleInterval = 0.5f;
    private static readonly Vector3 SpawnCheckSize = new Vector3(6f, 4f, 6f);

    private EnemyPool pool;
    private List<EnemyController> activeEnemies;
    private Dictionary<Collider, EnemyController> enemiesByCollider;
    private IPlayerHealth playerHealth;
    private IPlayerPower playerPower;
    private Rigidbody playerBody;
    private Camera viewCamera;
    private readonly Plane[] frustumPlanes = new Plane[6];
    private Vector3[] streetSpots;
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
        // Los patrulleros comparten el árbol y cada uno conserva su propio contexto.
        tree = EnemyDecisionTree.Create();
        route = Clean(patrolPoints);
        spawns = Clean(spawnPoints);
        if (route.Length == 0 || spawns.Length == 0) return;

        BuildStreetSpots();

        activeEnemies = new List<EnemyController>(poolSize);
        enemiesByCollider = new Dictionary<Collider, EnemyController>(poolSize);

        pool = new EnemyPool(CreateEnemy, poolSize);
    }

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

    public void Spawn(float speedMultiplier, int health)
    {
        if (pool == null) return;
        currentSpeedMultiplier = speedMultiplier;
        currentHealth = health;
        ChooseSpawnPose(out Vector3 position, out Quaternion rotation);
        activeEnemies.Add(pool.Get(position, rotation, speedMultiplier, health));
    }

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

    private void RecycleFarEnemies()
    {
        Vector3 playerPosition = playerBody.position;
        float recycleDistanceSqr = RecycleDistance * RecycleDistance;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            if ((activeEnemies[i].Position - playerPosition).sqrMagnitude < recycleDistanceSqr) continue;

            if (!TryFindSpawnNearPlayer(out Vector3 position, out Quaternion rotation)) continue;
            pool.Return(activeEnemies[i]);
            activeEnemies[i] = pool.Get(position, rotation, currentSpeedMultiplier, currentHealth);
        }
    }

    private void ChooseSpawnPose(out Vector3 position, out Quaternion rotation)
    {
        if (TryFindSpawnNearPlayer(out position, out rotation)) return;

        Transform point = NextRoutePoint();
        position = point.position;
        rotation = point.rotation;
    }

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

        // Todos los puntos de aparición se prueban contra los mismos seis planos de la cámara.
        if (viewCamera != null) GeometryUtility.CalculateFrustumPlanes(viewCamera, frustumPlanes);

        int count = CollectSpots(playerPosition, forward, false);
        if (count == 0) count = CollectSpots(playerPosition, forward, true);
        if (count == 0) return false;

        Vector3 point = streetSpots[candidateSpots[UnityEngine.Random.Range(0, count)]];

        Vector3 toPlayer = playerPosition - point;
        toPlayer.y = 0f;
        position = point;
        rotation = Quaternion.LookRotation(toPlayer);
        return true;
    }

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
            if (!allowBehind && Vector3.Dot(toSpot, forward) < 0f) continue;
            if (viewCamera != null && GeometryUtility.TestPlanesAABB(frustumPlanes, new Bounds(streetSpots[i], SpawnCheckSize))) continue;
            candidateSpots[count++] = i;
        }
        return count;
    }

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
        return route[nextSpawn];
    }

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
        // El patrullero destruido queda disponible para la próxima aparición.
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

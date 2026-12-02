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

    // Un patrullero nunca aparece a menos de esta distancia del jugador.
    private const float MinSpawnDistance = 25f;

    private EnemyPool pool;
    private List<EnemyController> activeEnemies;
    private Dictionary<Collider, EnemyController> enemiesByCollider;
    private IPlayerHealth playerHealth;
    private Rigidbody playerBody;
    private Transform[] route;
    private Transform[] spawns;
    private DecisionNode tree;
    private NavMeshDataInstance navigationInstance;
    private int createdCount;
    private int nextSpawn;

    public bool IsConfigured => enemyPrefab != null && spawnPoints != null && spawnPoints.Length > 0
                                && patrolPoints != null && patrolPoints.Length > 0;

    // Cuántos patrulleros hay en la calle ahora (lo consulta el WaveSystem).
    public int ActiveCount => activeEnemies != null ? activeEnemies.Count : 0;

    public void Initialize(Rigidbody player, IPlayerHealth health, int poolSize)
    {
        if (navigationInstance.valid) navigationInstance.Remove();
        if (navigationData != null) navigationInstance = NavMesh.AddNavMeshData(navigationData);
        playerBody = player;
        playerHealth = health;
        settings.LineOfSight.Initialize();
        tree = EnemyDecisionTree.Create();
        route = Clean(patrolPoints);
        spawns = Clean(spawnPoints);
        if (route.Length == 0 || spawns.Length == 0) return;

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
        EnemyController enemy = new EnemyController(instance, playerBody, route, settings, tree, navigation);
        if (enemy.Collider != null) enemiesByCollider.Add(enemy.Collider, enemy);
        createdCount++;
        return enemy;
    }

    // Saca un patrullero del pool y lo pone en la calle.
    public void Spawn(float speedMultiplier)
    {
        if (pool == null) return;
        Transform point = NextSpawnPoint();
        EnemyController enemy = pool.Get(point.position, point.rotation, speedMultiplier);
        activeEnemies.Add(enemy);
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

    // Recorre los puntos de aparición en ronda y saltea los que están
    // muy cerca del jugador, para que no le aparezca un patrullero encima.
    private Transform NextSpawnPoint()
    {
        Vector3 playerPosition = playerBody.position;
        float minDistanceSqr = MinSpawnDistance * MinSpawnDistance;
        for (int i = 0; i < spawns.Length; i++)
        {
            Transform point = spawns[nextSpawn];
            nextSpawn = (nextSpawn + 1) % spawns.Length;
            if ((point.position - playerPosition).sqrMagnitude >= minDistanceSqr) return point;
        }
        // Si todos estaban cerca, se usa el siguiente igual.
        return spawns[nextSpawn];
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

    public void TickPhysics(float deltaTime)
    {
        if (activeEnemies == null) return;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            activeEnemies[i].TickPhysics(deltaTime);
        }
    }

    public void HandlePlayerCollision(Collider other)
    {
        if (enemiesByCollider == null) return;
        if (enemiesByCollider.TryGetValue(other, out EnemyController enemy) && enemy.TryAttack())
            playerHealth.ReceiveDamage(settings.Damage);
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

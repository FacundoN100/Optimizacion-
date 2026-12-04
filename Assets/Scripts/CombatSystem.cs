using System;
using UnityEngine;

[Serializable]
public class CombatSystem : IFixedUpdatable, IDisposable
{
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private EnemySystem enemies;
    [SerializeField] private WaveSystem waves = new WaveSystem();
    [SerializeField] private PowerUpSystem powerUps = new PowerUpSystem();
    [SerializeField] private ExplosionEffects explosions = new ExplosionEffects();

    private IPointsCounter pointsCounter;
    private ICombatEvents events;
    private bool stopped;

    public bool IsConfigured => playerHealth != null && playerHealth.IsConfigured
                                && enemies != null && enemies.IsConfigured
                                && waves != null && waves.IsConfigured;

    public void Initialize(Rigidbody playerBody, Camera camera, IPointsCounter points, ICombatEvents listener)
    {
        pointsCounter = points;
        events = listener;
        stopped = true;
        playerHealth.Initialize(OnPlayerDied);
        powerUps.Initialize(playerBody.transform, OnPlayerSpeedChanged);
        explosions.Initialize();
        // El pool se arma del tamaño de la oleada más grande.
        // La cámara la usa el EnemySystem para que los patrulleros aparezcan fuera de pantalla.
        // powerUps entra como IPlayerPower: los patrulleros solo preguntan si el poder está activo.
        enemies.Initialize(playerBody, camera, playerHealth, powerUps, waves.MaxEnemies);
        // Las oleadas piden patrulleros a través de la interfaz IEnemySpawner.
        waves.Initialize(enemies, OnWaveStarted, OnWavesCompleted);
    }

    public void BeginRace()
    {
        if (!IsConfigured) return;
        stopped = false;
        waves.Begin();
    }

    public void TickPhysics(float deltaTime)
    {
        if (stopped) return;
        waves.Tick(deltaTime);
        if (stopped) return;
        powerUps.Tick(deltaTime);
        explosions.Tick(deltaTime);
        enemies.TickPhysics(deltaTime);
    }

    // El jugador chocó algo.
    public void HandlePlayerCollision(Collider other)
    {
        if (stopped) return;

        // Con poder: el jugador es invulnerable y cada choque le saca 1 de vida al patrullero.
        // Cada golpe muestra una explosión; los puntos se suman solo cuando muere.
        if (powerUps.IsPowered)
        {
            if (enemies.TryHit(other, out Vector3 position, out bool killed))
            {
                explosions.Play(position);
                if (killed) pointsCounter?.IncreasePoints();
            }
            return;
        }

        // Sin poder: lo de siempre, el patrullero le hace daño.
        enemies.HandlePlayerCollision(other);
    }

    // El jugador entró en un trigger (puede ser una pastilla de poder).
    public void HandleTrigger(Collider other)
    {
        if (!stopped) powerUps.HandleTrigger(other);
    }

    public void Stop()
    {
        stopped = true;
        enemies.StopAll();
        powerUps.Stop();
    }

    public void Dispose()
    {
        stopped = true;
        enemies?.Dispose();
    }

    private void OnPlayerDied()
    {
        Stop();
        events?.OnPlayerDied();
    }

    // Cada oleada nueva renueva el cupo de pastillas y se le avisa al juego (para el reloj).
    private void OnWaveStarted(float duration)
    {
        powerUps.StartWave();
        events?.OnWaveStarted(duration);
    }

    private void OnWavesCompleted()
    {
        Stop();
        events?.OnAllWavesCompleted();
    }

    private void OnPlayerSpeedChanged(float multiplier) => events?.OnPlayerSpeedChanged(multiplier);
}

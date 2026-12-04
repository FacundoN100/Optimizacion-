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
        // La oleada más grande define cuántos patrulleros se preparan en el pool.
        enemies.Initialize(playerBody, camera, playerHealth, powerUps, waves.MaxEnemies);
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
        // La última oleada puede detener el combate durante este mismo paso de física.
        if (stopped) return;
        powerUps.Tick(deltaTime);
        explosions.Tick(deltaTime);
        enemies.TickPhysics(deltaTime);
    }

    public void HandlePlayerCollision(Collider other)
    {
        if (stopped) return;

        if (powerUps.IsPowered)
        {
            if (enemies.TryHit(other, out Vector3 position, out bool killed))
            {
                explosions.Play(position);
                if (killed) pointsCounter?.IncreasePoints();
            }
            return;
        }

        enemies.HandlePlayerCollision(other);
    }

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

using System;
using UnityEngine;

[Serializable]
public class CombatSystem : IDisposable
{
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private EnemySystem enemies;
    [SerializeField] private WaveSystem waves = new WaveSystem();

    private Action onPlayerDied;
    private Action onWavesCompleted;
    private bool stopped;

    public bool IsConfigured => playerHealth != null && playerHealth.IsConfigured
                                && enemies != null && enemies.IsConfigured
                                && waves != null && waves.IsConfigured;

    public void Initialize(Rigidbody playerBody, Action playerDied, Action<float> waveStarted, Action wavesCompleted)
    {
        onPlayerDied = playerDied;
        onWavesCompleted = wavesCompleted;
        stopped = true;
        playerHealth.Initialize(OnPlayerDied);
        // El pool se arma del tamaño de la oleada más grande.
        enemies.Initialize(playerBody, playerHealth, waves.MaxEnemies);
        // Las oleadas piden patrulleros a través de la interfaz IEnemySpawner.
        waves.Initialize(enemies, waveStarted, OnWavesCompleted);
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
        if (!stopped) enemies.TickPhysics(deltaTime);
    }

    public void HandlePlayerCollision(Collider other)
    {
        if (!stopped) enemies.HandlePlayerCollision(other);
    }

    public void Stop()
    {
        stopped = true;
        enemies.StopAll();
    }

    public void Dispose()
    {
        stopped = true;
        enemies?.Dispose();
    }

    private void OnPlayerDied()
    {
        Stop();
        onPlayerDied?.Invoke();
    }

    private void OnWavesCompleted()
    {
        Stop();
        onWavesCompleted?.Invoke();
    }
}

using System;
using TMPro;
using UnityEngine;

[Serializable]
public sealed class WaveSystem
{
    [SerializeField] private WaveSettings[] waves =
    {
        new WaveSettings(2, 20f, 0.8f, 1),
        new WaveSettings(4, 25f, 0.9f, 1),
        new WaveSettings(6, 30f, 1f, 2)
    };
    [SerializeField, Min(0.1f)] private float spawnInterval = 1.5f;
    [SerializeField, Min(0f)] private float breakDuration = 3f;
    [SerializeField] private TextMeshProUGUI waveText;

    private IEnemySpawner spawner;
    private Action<float> onWaveStarted;
    private Action onAllWavesCompleted;
    private int currentWave;
    private float waveTimeLeft;
    private float spawnTimer;
    private float breakTimeLeft;
    private bool inBreak;
    private bool finished;

    public bool IsConfigured => waves != null && waves.Length > 0;

    public int MaxEnemies
    {
        get
        {
            int max = 0;
            foreach (WaveSettings wave in waves)
            {
                if (wave.EnemyCount > max) max = wave.EnemyCount;
            }
            return max;
        }
    }

    public void Initialize(IEnemySpawner enemySpawner, Action<float> waveStarted, Action allWavesCompleted)
    {
        spawner = enemySpawner;
        onWaveStarted = waveStarted;
        onAllWavesCompleted = allWavesCompleted;
        currentWave = -1;
        inBreak = false;
        finished = false;
        if (waveText != null) waveText.SetText(string.Empty);
    }

    public void Begin() => StartWave(0);

    public void Tick(float deltaTime)
    {
        if (finished || currentWave < 0) return;

        if (inBreak)
        {
            breakTimeLeft -= deltaTime;
            if (breakTimeLeft <= 0f) StartWave(currentWave + 1);
            return;
        }

        WaveSettings wave = waves[currentWave];
        waveTimeLeft -= deltaTime;

        spawnTimer -= deltaTime;
        if (spawnTimer <= 0f)
        {
            spawnTimer = spawnInterval;
            if (spawner.ActiveCount < wave.EnemyCount) spawner.Spawn(wave.SpeedMultiplier, wave.EnemyHealth);
        }

        if (waveTimeLeft <= 0f) EndWave();
    }

    private void StartWave(int index)
    {
        currentWave = index;
        spawnTimer = 0f;
        waveTimeLeft = waves[index].Duration;
        inBreak = false;
        // El HUD de oleadas se actualiza al cambiar de etapa.
        if (waveText != null) waveText.SetText("Oleada {0}/{1}", index + 1, waves.Length);
        onWaveStarted?.Invoke(waveTimeLeft);
    }

    private void EndWave()
    {
        if (currentWave >= waves.Length - 1)
        {
            spawner.DespawnAll();
            finished = true;
            if (waveText != null) waveText.SetText("Oleadas completas");
            onAllWavesCompleted?.Invoke();
            return;
        }

        inBreak = true;
        breakTimeLeft = breakDuration;
        if (waveText != null) waveText.SetText("Oleada {0} superada", currentWave + 1);
    }
}

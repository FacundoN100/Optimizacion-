using System;
using TMPro;
using UnityEngine;

// Sistema de oleadas que pide la consigna:
// - varias oleadas seguidas, cada una con más patrulleros y más rápidos;
// - detecta cuándo termina cada oleada;
// - arranca la siguiente sola, después de una pausa corta con un cartel;
// - avisa cuando se completaron todas (eso es la victoria).
// Es una clase pura (no MonoBehaviour): la actualiza CombatSystem desde el
// Custom Update Manager, así que no usa Update() y se frena con la pausa.
[Serializable]
public sealed class WaveSystem
{
    // Valores por defecto: 2, 4 y 6 patrulleros a la vez, cada oleada más larga y más
    // rápida, y en la última aguantan 2 choques. (Los de la escena se cambian desde el Inspector.)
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

    // La mayor cantidad de patrulleros que hace falta a la vez.
    // Con esto se decide el tamaño del pool.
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

    // Se llama cuando termina el tutorial y arranca la partida.
    public void Begin() => StartWave(0);

    public void Tick(float deltaTime)
    {
        if (finished || currentWave < 0) return;

        // Pausa entre oleadas: los patrulleros que están en la calle siguen
        // persiguiendo, solo no salen nuevos. Cuando termina, arranca la siguiente.
        if (inBreak)
        {
            breakTimeLeft -= deltaTime;
            if (breakTimeLeft <= 0f) StartWave(currentWave + 1);
            return;
        }

        WaveSettings wave = waves[currentWave];
        waveTimeLeft -= deltaTime;

        // "Enemy Count" es cuántos patrulleros tiene que haber en la calle A LA VEZ.
        // Cada spawnInterval se revisa: si faltan, sale uno más (de a uno, para que
        // no aparezcan todos juntos). Si en el futuro el jugador destruye uno, se repone.
        spawnTimer -= deltaTime;
        if (spawnTimer <= 0f)
        {
            spawnTimer = spawnInterval;
            if (spawner.ActiveCount < wave.EnemyCount) spawner.Spawn(wave.SpeedMultiplier, wave.EnemyHealth);
        }

        // Detección del fin de la oleada: se terminó su tiempo.
        if (waveTimeLeft <= 0f) EndWave();
    }

    private void StartWave(int index)
    {
        currentWave = index;
        spawnTimer = 0f; // el primer patrullero sale enseguida
        waveTimeLeft = waves[index].Duration;
        inBreak = false;
        // El texto se escribe solo cuando cambia la oleada, no en cada frame,
        // para no reconstruir el Canvas todo el tiempo (Unidad 08).
        if (waveText != null) waveText.SetText("Oleada {0}/{1}", index + 1, waves.Length);
        onWaveStarted?.Invoke(waveTimeLeft);
    }

    private void EndWave()
    {
        if (currentWave >= waves.Length - 1)
        {
            // Última oleada: los patrulleros abandonan la persecución y vuelven al pool.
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

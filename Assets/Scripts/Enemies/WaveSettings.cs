using System;
using UnityEngine;

// Datos de UNA oleada. Es una clase de configuración serializable: la consigna
// pide usar este tipo de clases cuando un sistema necesita mucha configuración,
// en vez de llenar un script de campos en el Inspector.
[Serializable]
public sealed class WaveSettings
{
    // Cuántos patrulleros tiene que haber en la calle A LA VEZ durante la oleada.
    [SerializeField, Min(1)] private int enemyCount = 2;
    [SerializeField, Min(1f)] private float duration = 20f;

    // Multiplica la "Speed" de EnemySettings. 1 = la velocidad que está en el Inspector.
    [SerializeField, Min(0.1f)] private float speedMultiplier = 1f;

    // Vida de cada patrullero de esta oleada: cuántos choques con poder aguanta.
    // Subirla en las últimas oleadas es otra forma de aumentar la dificultad
    // ("enemigos con más resistencia", punto 3 de la consigna).
    [SerializeField, Min(1)] private int enemyHealth = 1;

    public WaveSettings() { }

    public WaveSettings(int enemyCount, float duration, float speedMultiplier, int enemyHealth)
    {
        this.enemyCount = enemyCount;
        this.duration = duration;
        this.speedMultiplier = speedMultiplier;
        this.enemyHealth = enemyHealth;
    }

    public int EnemyCount => enemyCount;
    public float Duration => duration;
    public float SpeedMultiplier => speedMultiplier;
    public int EnemyHealth => enemyHealth;
}

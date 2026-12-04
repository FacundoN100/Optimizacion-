using System;
using UnityEngine;

[Serializable]
public sealed class WaveSettings
{
    [SerializeField, Min(1)] private int enemyCount = 2;
    [SerializeField, Min(1f)] private float duration = 20f;
    [SerializeField, Min(0.1f)] private float speedMultiplier = 1f;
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

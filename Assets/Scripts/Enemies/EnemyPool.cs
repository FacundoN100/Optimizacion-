using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class EnemyPool
{
    private readonly Queue<EnemyController> available;
    private readonly Func<EnemyController> createEnemy;

    public EnemyPool(Func<EnemyController> createEnemy, int size)
    {
        this.createEnemy = createEnemy;
        available = new Queue<EnemyController>(size);

        for (int i = 0; i < size; i++)
        {
            EnemyController enemy = createEnemy();
            enemy.SetDeployed(false);
            available.Enqueue(enemy);
        }
    }

    public EnemyController Get(Vector3 position, Quaternion rotation, float speedMultiplier, int health)
    {
        EnemyController enemy;
        if (available.Count > 0)
        {
            enemy = available.Dequeue();
        }
        else
        {
            enemy = createEnemy();
        }

        enemy.Respawn(position, rotation, speedMultiplier, health);
        return enemy;
    }

    public void Return(EnemyController enemy)
    {
        enemy.SetDeployed(false);
        available.Enqueue(enemy);
    }
}

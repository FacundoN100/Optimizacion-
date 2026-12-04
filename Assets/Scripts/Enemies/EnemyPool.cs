using System;
using System.Collections.Generic;
using UnityEngine;

// Object Pool de patrulleros (Unidad 02). Es el mismo esquema que el
// ProjectilePool del ejemplo del profe:
//   1) al arrancar se crean TODOS los patrulleros que van a hacer falta y se apagan;
//   2) Get() saca uno de la cola y lo activa;
//   3) Return() lo apaga y lo vuelve a meter en la cola.
// Así, durante las oleadas no hay Instantiate() ni Destroy(): se reutilizan
// siempre los mismos objetos y no se genera basura para el Garbage Collector.
public sealed class EnemyPool
{
    // Cola con los patrulleros apagados, listos para usar.
    private readonly Queue<EnemyController> available;

    // El método que sabe fabricar un patrullero nuevo (lo pasa el EnemySystem).
    // El pool no necesita saber cómo se arma un patrullero: solo lo llama.
    private readonly Func<EnemyController> createEnemy;

    public EnemyPool(Func<EnemyController> createEnemy, int size)
    {
        this.createEnemy = createEnemy;
        available = new Queue<EnemyController>(size);

        // Pre-instanciado: se hace una sola vez, durante el Awake del GameManager.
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
            // Salvavidas (igual que en el ejemplo del profe): si el pool se quedó
            // sin patrulleros, se crea uno más. Si esto pasa, es señal de que el
            // tamaño del pool quedó corto para la oleada más grande.
            enemy = createEnemy();
        }

        // Lo ubica en el punto de aparición, le resetea el estado (vida incluida) y lo activa.
        enemy.Respawn(position, rotation, speedMultiplier, health);
        return enemy;
    }

    public void Return(EnemyController enemy)
    {
        enemy.SetDeployed(false);
        available.Enqueue(enemy);
    }
}

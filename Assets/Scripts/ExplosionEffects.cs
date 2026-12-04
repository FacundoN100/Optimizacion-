using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class ExplosionEffects
{
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField, Min(1)] private int poolSize = 4;
    [SerializeField, Min(0.1f)] private float lifetime = 2f;

    private GameObjectPool pool;
    // Como los efectos duran lo mismo, vuelven al pool en orden de aparición.
    private readonly Queue<GameObject> playing = new Queue<GameObject>();
    private readonly Queue<float> endTimes = new Queue<float>();
    private float elapsed;

    public void Initialize()
    {
        elapsed = 0f;
        if (explosionPrefab != null) pool = new GameObjectPool(explosionPrefab, poolSize);
    }

    public void Play(Vector3 position)
    {
        if (pool == null) return;
        playing.Enqueue(pool.Get(position, Quaternion.identity));
        endTimes.Enqueue(elapsed + lifetime);
    }

    public void Tick(float deltaTime)
    {
        elapsed += deltaTime;
        while (playing.Count > 0 && endTimes.Peek() <= elapsed)
        {
            endTimes.Dequeue();
            if (pool != null) pool.Return(playing.Dequeue());
        }
    }
}

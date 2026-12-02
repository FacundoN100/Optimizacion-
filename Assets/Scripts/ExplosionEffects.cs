using System;
using System.Collections.Generic;
using UnityEngine;

// Efecto visual cuando el jugador destruye un patrullero. Las explosiones salen
// de un pool (la consigna pide pool también para efectos visuales frecuentes):
// se prenden en el lugar del choque y, cuando pasa "lifetime", se apagan y vuelven al pool.
// El prefab tiene que ser un Particle System con Play On Awake activado, así
// arranca solo cada vez que se prende.
[Serializable]
public sealed class ExplosionEffects
{
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField, Min(1)] private int poolSize = 4;
    [SerializeField, Min(0.1f)] private float lifetime = 2f;

    private GameObjectPool pool;
    // Explosiones que se están viendo y cuándo termina cada una.
    // Como todas duran lo mismo, la primera que salió es la primera que termina (cola).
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
        // Se cuenta con el deltaTime del juego, así la pausa también frena las explosiones.
        elapsed += deltaTime;
        while (playing.Count > 0 && endTimes.Peek() <= elapsed)
        {
            endTimes.Dequeue();
            if (pool != null) pool.Return(playing.Dequeue());
        }
    }
}

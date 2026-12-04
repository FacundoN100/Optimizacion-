using System.Collections.Generic;
using UnityEngine;

public sealed class GameObjectPool
{
    private readonly GameObject prefab;
    private readonly Queue<GameObject> available;

    // Las pastillas y las explosiones reservan sus instancias al iniciar la escena.
    public GameObjectPool(GameObject prefab, int size)
    {
        this.prefab = prefab;
        available = new Queue<GameObject>(size);
        for (int i = 0; i < size; i++)
        {
            GameObject item = Object.Instantiate(prefab);
            item.SetActive(false);
            available.Enqueue(item);
        }
    }

    public GameObject Get(Vector3 position, Quaternion rotation)
    {
        if (available.Count > 0)
        {
            GameObject item = available.Dequeue();
            item.transform.SetPositionAndRotation(position, rotation);
            item.SetActive(true);
            return item;
        }

        return Object.Instantiate(prefab, position, rotation);
    }

    public void Return(GameObject item)
    {
        item.SetActive(false);
        available.Enqueue(item);
    }
}

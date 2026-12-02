using System.Collections.Generic;
using UnityEngine;

// Object Pool genérico de GameObjects (Unidad 02). Es el ProjectilePool del ejemplo
// del profe, pero sin atarlo a un tipo de objeto: lo usan las pastillas de poder y
// las explosiones. Se crean todos al principio, se apagan, y después solo se
// prenden y apagan: nada de Instantiate() ni Destroy() durante la partida.
public sealed class GameObjectPool
{
    private readonly GameObject prefab;
    private readonly Queue<GameObject> available;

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
            // Se ubica ANTES de prenderlo, para que no aparezca un instante en el lugar viejo.
            item.transform.SetPositionAndRotation(position, rotation);
            item.SetActive(true);
            return item;
        }

        // Salvavidas (igual que en el ejemplo del profe): si el pool se quedó corto,
        // se crea uno más. Si pasa seguido, hay que agrandar el tamaño del pool.
        return Object.Instantiate(prefab, position, rotation);
    }

    public void Return(GameObject item)
    {
        item.SetActive(false);
        available.Enqueue(item);
    }
}

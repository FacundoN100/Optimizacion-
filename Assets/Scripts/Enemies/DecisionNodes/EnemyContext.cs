using UnityEngine;

public class EnemyContext
{
    public Transform self;
    public Transform player;
    public LineOfSight los;
    public float searchTimeLeft;
    // Para saber si el jugador agarró una pastilla de poder.
    public IPlayerPower power;
}

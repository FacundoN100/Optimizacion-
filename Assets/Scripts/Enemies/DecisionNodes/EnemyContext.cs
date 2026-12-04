using UnityEngine;

public class EnemyContext
{
    public Transform self;
    public Transform player;
    public LineOfSight los;
    public float searchTimeLeft;
    public IPlayerPower power;
}

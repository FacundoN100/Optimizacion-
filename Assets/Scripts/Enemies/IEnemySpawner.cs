// WaveSystem pide refuerzos por esta interfaz sin manejar el pool.
public interface IEnemySpawner
{
    int ActiveCount { get; }
    void Spawn(float speedMultiplier, int health);
    void DespawnAll();
}

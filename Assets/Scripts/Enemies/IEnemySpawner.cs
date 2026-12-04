// Puerto (interfaz) entre las oleadas y los patrulleros.
// El WaveSystem solo sabe pedir tres cosas: "sacá un patrullero", "guardá todos"
// y "¿cuántos quedan en la calle?". No conoce al EnemySystem ni al pool.
// Es el mismo criterio que IPointsCounter o IPlayerHealth: inversión de dependencias.
public interface IEnemySpawner
{
    int ActiveCount { get; }
    // speedMultiplier y health los define cada oleada (WaveSettings).
    void Spawn(float speedMultiplier, int health);
    void DespawnAll();
}

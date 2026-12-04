// GameManager recibe por esta interfaz los eventos del combate.
public interface ICombatEvents
{
    void OnPlayerDied();
    void OnWaveStarted(float duration);
    void OnAllWavesCompleted();
    void OnPlayerSpeedChanged(float multiplier);
}

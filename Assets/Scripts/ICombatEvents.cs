// Puerto (interfaz): lo que el CombatSystem le avisa al juego.
// El GameManager la implementa, pero el CombatSystem no lo conoce: solo sabe que
// "alguien" escucha estos avisos. Reemplaza la lista larga de Actions que se le
// pasaba antes al Initialize (mismo criterio que IGameplayControl o IPointsCounter).
public interface ICombatEvents
{
    void OnPlayerDied();
    void OnWaveStarted(float duration);
    void OnAllWavesCompleted();
    // 1 = velocidad normal; más de 1 = el jugador tiene poder y va más rápido.
    void OnPlayerSpeedChanged(float multiplier);
}

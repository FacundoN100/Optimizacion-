// El tutorial consulta la pausa e inicia la carrera a través de esta interfaz.
public interface IGameplayControl
{
    bool CanPause { get; }
    void BeginRace();
}

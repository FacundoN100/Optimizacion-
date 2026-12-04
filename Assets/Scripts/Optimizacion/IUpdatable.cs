// Interfaces que implementa cualquier sistema que quiera ser actualizado
// por el CustomUpdateManager. Una clase puede implementar más de una.

// Se llama una vez por frame (reemplaza a Update).
public interface IUpdatable
{
    void Tick(float deltaTime);
}

// Se llama en cada paso de física (reemplaza a FixedUpdate).
public interface IFixedUpdatable
{
    void TickPhysics(float deltaTime);
}

// Se llama al final del frame, antes de renderizar (reemplaza a LateUpdate).
public interface ILateUpdatable
{
    void TickRender();
}

// Grupos para pausar varios sistemas de una sola vez.
public enum UpdateGroup
{
    Gameplay,   // auto, enemigos, reloj... se frenan con el menú de pausa
    Interface   // audio, FPS, menú... siguen corriendo aunque el juego esté en pausa
}

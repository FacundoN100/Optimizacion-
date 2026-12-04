public interface IUpdatable
{
    void Tick(float deltaTime);
}

public interface IFixedUpdatable
{
    void TickPhysics(float deltaTime);
}

public interface ILateUpdatable
{
    void TickRender();
}

public enum UpdateGroup
{
    Gameplay,
    Interface
}

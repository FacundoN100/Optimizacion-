// Puerto (interfaz): lo único que los patrulleros necesitan saber del poder del
// jugador es si está activo o no. No conocen al PowerUpSystem ni a las pastillas.
public interface IPlayerPower
{
    bool IsPowered { get; }
}

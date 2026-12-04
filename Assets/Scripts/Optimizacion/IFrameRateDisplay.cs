// Puerto (interfaz) del contador de FPS: lo único que el menú necesita es saber si
// se ve y poder prenderlo o apagarlo. Lo registra el Bootstrap en el ServiceLocator,
// así nadie tiene que pasar por Bootstrap.Instance para llegar a él (la consigna no
// permite usar el Singleton del Bootstrap como acceso global a otros sistemas).
public interface IFrameRateDisplay
{
    bool Visible { get; }
    void SetVisible(bool visible);
}

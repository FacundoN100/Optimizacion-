using UnityEngine;

public class Bootstrap : MonoBehaviour
{
    public static Bootstrap Instance { get; private set; }
    public FrameRateCounter FrameRate { get; private set; }
    private AudioManager gameAudio;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureExists()
    {
        if (Instance == null) new GameObject("Bootstrap").AddComponent<Bootstrap>();
    }

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = Application.isMobilePlatform ? 60 : -1;
        gameAudio = new AudioManager(gameObject, Resources.Load<AudioConfig>("Audio/AudioConfig"));
        ServiceLocator.Register<IAudioSettings>(gameAudio);
        ServiceLocator.Register<IGameAudio>(gameAudio);
        var overlay = Instantiate(Resources.Load<GameObject>("FrameRateOverlay"), transform);
        FrameRate = new FrameRateCounter(overlay);

        // Grupo Interface: siguen andando aunque el juego esté en pausa.
        // El audio corre cada frame (fundidos de música); el contador de FPS cada 0.5 s.
        CustomUpdateManager.RegisterUpdate(gameAudio, priority: 0,
            group: UpdateGroup.Interface, unscaledTime: true);
        CustomUpdateManager.RegisterUpdate(FrameRate, priority: 10, interval: 0.5f,
            group: UpdateGroup.Interface, unscaledTime: true);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && Instance == this) PlayerPrefs.Save();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        CustomUpdateManager.Unregister(gameAudio);
        CustomUpdateManager.Unregister(FrameRate);
        ServiceLocator.Unregister<IGameAudio>(gameAudio);
        ServiceLocator.Unregister<IAudioSettings>(gameAudio);
        gameAudio?.Dispose();
        Instance = null;
    }
}

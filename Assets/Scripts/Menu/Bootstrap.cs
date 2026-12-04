using UnityEngine;
using UnityEngine.SceneManagement;

public class Bootstrap : MonoBehaviour
{
    public static Bootstrap Instance { get; private set; }
    private FrameRateCounter frameRate;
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
        frameRate = new FrameRateCounter(overlay);
        frameRate.SetGameplayLayout(SceneManager.GetActiveScene().name == "SampleScene");
        SceneManager.activeSceneChanged += OnSceneChanged;
        // Se registra como servicio: el menú lo pide al ServiceLocator, no a Bootstrap.Instance.
        ServiceLocator.Register<IFrameRateDisplay>(frameRate);

        // Grupo Interface: siguen andando aunque el juego esté en pausa.
        // El audio corre cada frame (fundidos de música); el contador de FPS cada 0.5 s.
        CustomUpdateManager.RegisterUpdate(gameAudio, priority: 0,
            group: UpdateGroup.Interface, unscaledTime: true);
        CustomUpdateManager.RegisterUpdate(frameRate, priority: 10, interval: 0.5f,
            group: UpdateGroup.Interface, unscaledTime: true);
    }

    private void OnSceneChanged(Scene previous, Scene current)
    {
        frameRate.SetGameplayLayout(current.name == "SampleScene");
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && Instance == this) PlayerPrefs.Save();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.activeSceneChanged -= OnSceneChanged;
        CustomUpdateManager.Unregister(gameAudio);
        CustomUpdateManager.Unregister(frameRate);
        ServiceLocator.Unregister<IFrameRateDisplay>(frameRate);
        ServiceLocator.Unregister<IGameAudio>(gameAudio);
        ServiceLocator.Unregister<IAudioSettings>(gameAudio);
        gameAudio?.Dispose();
        Instance = null;
    }
}

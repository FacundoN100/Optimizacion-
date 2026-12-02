using UnityEngine;

public class Bootstrap : MonoBehaviour
{
    public static Bootstrap Instance { get; private set; }
    public FrameRateCounter FrameRate { get; private set; }
    private AudioManager gameAudio;
    private CustomUpdateManager updates;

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
        updates = new CustomUpdateManager(TickFrame, null);
    }

    private void TickFrame(float deltaTime, float unscaledDeltaTime)
    {
        gameAudio.Tick(unscaledDeltaTime);
        FrameRate.Tick(unscaledDeltaTime);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && Instance == this) PlayerPrefs.Save();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        updates?.Dispose();
        ServiceLocator.Unregister<IGameAudio>(gameAudio);
        ServiceLocator.Unregister<IAudioSettings>(gameAudio);
        gameAudio?.Dispose();
        Instance = null;
    }
}

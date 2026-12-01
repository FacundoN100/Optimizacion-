using UnityEngine;

public class Bootstrap : MonoBehaviour
{
    public static Bootstrap Instance { get; private set; }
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
        updates = new CustomUpdateManager((delta, unscaled) => gameAudio.Tick(unscaled), null);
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

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour, IGameplayControl, ICombatEvents
{
    [SerializeField] private CarController carController;
    [SerializeField] private DrivingControlsFeedback controlsFeedback;
    [SerializeField] private Clock clock;
    [SerializeField] private ScriptMenu menu;
    [SerializeField] private SkinSelectorUI skinSelector;
    [SerializeField] private GarageController garage = new GarageController();
    [SerializeField] private MenuAtmosphere menuAtmosphere = new MenuAtmosphere();
    [SerializeField] private GameObject[] modelObjects;
    [SerializeField] private FinishLine finishLine;
    [SerializeField] private CombatSystem combat;

    private CustomUpdateManager updateManager;
    private CarCameraFollow cameraFollow;
    private PlayerAudioListener audioListener;
    private VehicleAudio carAudio;
    private ApplyModel model;
    private readonly ScenesController scenes = new ScenesController();
    public bool CanPause { get; private set; }

    private void Awake()
    {
        Camera sceneCamera = Camera.main;
        if (carController != null && carController.IsConfigured)
        {
            carController.Initialize();
            controlsFeedback?.Initialize(carController.Input);
            cameraFollow = new CarCameraFollow(carController.Body, sceneCamera);
            audioListener = new PlayerAudioListener(carController.Body, sceneCamera);
            if (ServiceLocator.TryGet<IGameAudio>(out var audio))
            {
                carAudio = audio.CreateVehicleAudio(carController.Body, false, carController.SpeedLimit);
                carAudio?.SetRunning(false);
            }
        }
        if (clock != null && clock.IsConfigured) clock.Initialize();
        if (menu != null && menu.IsConfigured) menu.Initialize(ServiceLocator.Get<IAudioSettings>(), Bootstrap.Instance.FrameRate);
        if (skinSelector != null && skinSelector.IsConfigured) skinSelector.Initialize();
        if (garage != null && garage.IsConfigured) garage.Initialize();
        if (menuAtmosphere != null && menuAtmosphere.IsConfigured) menuAtmosphere.Initialize();
        finishLine?.Initialize(OnRaceFinished);
        ConfigureModels();
        if (combat != null && combat.IsConfigured && carController != null && carController.IsConfigured)
            combat.Initialize(carController.Body, sceneCamera, finishLine, this);
        bool hasVehicle = carController != null && carController.IsConfigured;
        if (hasVehicle
            || (clock != null && clock.IsConfigured)
            || (menuAtmosphere != null && menuAtmosphere.IsConfigured))
            updateManager = new CustomUpdateManager(TickFrame,
                hasVehicle ? TickPhysics : null, hasVehicle ? TickRender : null);

        
        ServiceLocator.Register<IGameplayControl>(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null || !CompareTag("Player")) return;
        finishLine?.HandleTrigger(other);
        // Pastillas de poder.
        combat?.HandleTrigger(other);
    }

    private void ConfigureModels()
    {
        if (modelObjects == null || modelObjects.Length == 0) return;
        var renderers = new List<Renderer>(modelObjects.Length);
        foreach (GameObject target in modelObjects)
        {
            if (target != null && target.TryGetComponent(out Renderer renderer))
                renderers.Add(renderer);
        }
        model = new ApplyModel(renderers.ToArray());
        model.LoadMaterial();
    }

    private void TickFrame(float deltaTime, float unscaledDeltaTime)
    {
        if (this == null || !isActiveAndEnabled) return;
        if (deltaTime <= 0f) return;
        clock?.Tick(deltaTime);
        controlsFeedback?.Tick(unscaledDeltaTime);
        menuAtmosphere?.Tick(unscaledDeltaTime);
    }

    private void TickPhysics(float deltaTime)
    {
        if (this == null || !isActiveAndEnabled) return;
        carController?.TickPhysics(deltaTime);
        cameraFollow?.CapturePhysicsRotation();
        combat?.TickPhysics(deltaTime);
    }

    private void TickRender()
    {
        if (this == null || !isActiveAndEnabled) return;
        cameraFollow?.TickRender();
        audioListener?.TickRender();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision == null) return;
        combat?.HandlePlayerCollision(collision.collider);
    }

    // ---- Avisos del CombatSystem (interfaz ICombatEvents) ----

    // Cada oleada nueva reinicia el reloj con su duración (el reloj solo muestra el tiempo).
    public void OnWaveStarted(float duration) => clock?.StartCounting(duration);

    // Completar todas las oleadas es la victoria: se muestra la pantalla de la FinishLine.
    public void OnAllWavesCompleted() => finishLine?.Complete(Time.timeSinceLevelLoad);

    // Con poder el auto va más rápido que los patrulleros; sin poder, vuelve a lo normal.
    public void OnPlayerSpeedChanged(float multiplier) => carController?.SetSpeedMultiplier(multiplier);

    private void OnRaceFinished()
    {
        SetCarMovement(false);
        carController?.SetDriftSmokeEnabled(false);
        StopClock();
        combat?.Stop();
    }

    public void OnPlayerDied()
    {
        SetCarMovement(false);
        StopClock();
    }

    private void OnDisable()
    {
        carController?.StopDriftSmoke();
        carAudio?.SetRunning(false);
    }

    private void OnDestroy()
    {
        ServiceLocator.Unregister<IGameplayControl>(this);
        updateManager?.Dispose();
        audioListener?.Dispose();
        cameraFollow?.Dispose();
        carAudio?.Dispose();
        combat?.Dispose();
        StopAllCoroutines();
        model?.Dispose();
        menu?.Dispose();
        menuAtmosphere?.Dispose();
    }

    public void BeginRace()
    {
        combat?.BeginRace();
        SetCarMovement(true);
    }

    private void SetCarMovement(bool enabled)
    {
        CanPause = enabled;
        carController?.SetMovementEnabled(enabled);
        carAudio?.SetRunning(enabled);
    }
    public void StopClock() => clock?.Stop();
    public void Break(InputAction.CallbackContext context) => carController?.Break(context);

    public void UpdateCatalog()
    {
        if (model != null) StartCoroutine(model.UpdateCatalog());
    }

    public void Play() => menu?.Play();
    public void GarageNext() => garage?.Next();
    public void GaragePrevious() => garage?.Previous();
    public void GarageBack() => garage?.Back();
    public void GarageStart() => garage?.StartGame();
    public void BackSkins() => menu?.BackSkins();
    public void StartGame() => menu?.StartGame();
    public void Options() => menu?.Options();
    public void AudioAndVideo() => menu?.AudioAndVideo();
    public void SetMasterVolume(float volume) => menu?.SetMasterVolume(volume);
    public void SetFullscreen(bool fullscreen) => menu?.SetFullscreen(fullscreen);
    public void AudioAndVideoBackOption() => menu?.AudioAndVideoBackOption();
    public void controls() => menu?.controls();
    public void ControlsBackOption() => menu?.ControlsBackOption();
    public void backOptions() => menu?.backOptions();
    public void credits() => menu?.credits();
    public void backCredts() => menu?.backCredts();
    public void Exit() => menu?.Exit();
    public void ExitYes() => menu?.ExitYes();
    public void ExitNot() => menu?.ExitNot();
    public void NextSkin() => skinSelector?.NextSkin();
    public void PreviousSkin() => skinSelector?.PreviousSkin();
    public void BackToMenu() => scenes.BackToMenu();
    public void Retry() => scenes.Retry();
}

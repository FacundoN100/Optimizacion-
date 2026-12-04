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
        // El contador de FPS se pide al ServiceLocator por su interfaz (no a Bootstrap.Instance).
        if (menu != null && menu.IsConfigured)
            menu.Initialize(ServiceLocator.Get<IAudioSettings>(), ServiceLocator.Get<IFrameRateDisplay>());
        if (skinSelector != null && skinSelector.IsConfigured) skinSelector.Initialize();
        if (garage != null && garage.IsConfigured) garage.Initialize();
        if (menuAtmosphere != null && menuAtmosphere.IsConfigured) menuAtmosphere.Initialize();
        finishLine?.Initialize(OnRaceFinished);
        ConfigureModels();
        if (combat != null && combat.IsConfigured && carController != null && carController.IsConfigured)
            combat.Initialize(carController.Body, sceneCamera, finishLine, this);
        ServiceLocator.Register<IGameplayControl>(this);
    }

    // Se registra en OnEnable y se saca en OnDisable: si el GameManager se apaga
    // o se destruye, sus sistemas dejan de actualizarse solos.
    private void OnEnable()
    {
        bool hasVehicle = carController != null && carController.IsConfigured;

        // --- Cada frame ---
        if (controlsFeedback != null)
            CustomUpdateManager.RegisterUpdate(controlsFeedback, priority: 0, unscaledTime: true);
        if (menuAtmosphere != null && menuAtmosphere.IsConfigured)
            CustomUpdateManager.RegisterUpdate(menuAtmosphere, priority: 10,
                group: UpdateGroup.Interface, unscaledTime: true);

        // --- No frecuente: el reloj es solo una barra de UI, con 10 veces por segundo alcanza ---
        if (clock != null && clock.IsConfigured)
            CustomUpdateManager.RegisterUpdate(clock, priority: 20, interval: 0.1f);

        if (!hasVehicle) return;

        // --- Física: primero se mueve el auto, después la cámara guarda su rotación
        //     y al final el combate (enemigos, oleadas, poderes) ---
        CustomUpdateManager.RegisterPhysics(carController, priority: 0);
        CustomUpdateManager.RegisterPhysics(cameraFollow, priority: 10);
        if (combat != null && combat.IsConfigured)
            CustomUpdateManager.RegisterPhysics(combat, priority: 20);

        // --- Render: primero la cámara se acomoda, después el listener copia su rotación ---
        CustomUpdateManager.RegisterRender(cameraFollow, priority: 0);
        CustomUpdateManager.RegisterRender(audioListener, priority: 10);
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
        CustomUpdateManager.Unregister(controlsFeedback);
        CustomUpdateManager.Unregister(menuAtmosphere);
        CustomUpdateManager.Unregister(clock);
        CustomUpdateManager.Unregister(carController);
        CustomUpdateManager.Unregister(cameraFollow);
        CustomUpdateManager.Unregister(combat);
        CustomUpdateManager.Unregister(audioListener);

        carController?.StopDriftSmoke();
        carAudio?.SetRunning(false);
    }

    private void OnDestroy()
    {
        ServiceLocator.Unregister<IGameplayControl>(this);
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

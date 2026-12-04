using System;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public sealed class PauseMenu : IDisposable
{
    [SerializeField] private Canvas pauseCanvas;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button menuButton;
    [SerializeField] private GameObject actionsPanel;
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button backButton;
    [SerializeField] private SliderController volumeSlider;

    private readonly ScenesController scenes = new ScenesController();
    private bool isPaused;
    private float previousTimeScale;
    private IGameAudio audio;

    public bool IsConfigured => pauseCanvas != null && resumeButton != null
        && retryButton != null && menuButton != null && actionsPanel != null
        && optionsPanel != null && optionsButton != null && backButton != null;

    public void Initialize(IGameAudio gameAudio)
    {
        audio = gameAudio;
        pauseCanvas.gameObject.SetActive(false);
        volumeSlider?.Initialize(audio);
        resumeButton.onClick.AddListener(Resume);
        retryButton.onClick.AddListener(Retry);
        menuButton.onClick.AddListener(BackToMenu);
        optionsButton.onClick.AddListener(ShowOptions);
        backButton.onClick.AddListener(ShowActions);
    }

    public void TogglePause()
    {
        if (isPaused)
        {
            if (optionsPanel.activeSelf) ShowActions();
            else Resume();
            return;
        }

        previousTimeScale = Time.timeScale;
        isPaused = true;
        // El manager frena todos los sistemas de gameplay. El timeScale en 0 igual hace falta
        // para que Unity congele los Rigidbody y las partículas, que no pasan por el manager.
        CustomUpdateManager.PauseGroup(UpdateGroup.Gameplay);
        Time.timeScale = 0f;
        audio?.SetPaused(true);
        pauseCanvas.gameObject.SetActive(true);
        ShowActions();
    }

    private void ShowActions()
    {
        optionsPanel.SetActive(false);
        actionsPanel.SetActive(true);
        resumeButton.Select();
    }

    private void ShowOptions()
    {
        actionsPanel.SetActive(false);
        optionsPanel.SetActive(true);
        backButton.Select();
    }

    private void RestoreSimulation()
    {
        if (!isPaused) return;
        Time.timeScale = previousTimeScale;
        CustomUpdateManager.ResumeGroup(UpdateGroup.Gameplay);
        audio?.SetPaused(false);
        isPaused = false;
    }

    private void Resume()
    {
        RestoreSimulation();
        pauseCanvas.gameObject.SetActive(false);
    }

    private void Retry()
    {
        Resume();
        scenes.Retry();
    }

    private void BackToMenu()
    {
        Resume();
        scenes.BackToMenu();
    }

    public void Dispose()
    {
        RestoreSimulation();
        volumeSlider?.Dispose();
        if (resumeButton != null) resumeButton.onClick.RemoveListener(Resume);
        if (retryButton != null) retryButton.onClick.RemoveListener(Retry);
        if (menuButton != null) menuButton.onClick.RemoveListener(BackToMenu);
        if (optionsButton != null) optionsButton.onClick.RemoveListener(ShowOptions);
        if (backButton != null) backButton.onClick.RemoveListener(ShowActions);
    }
}

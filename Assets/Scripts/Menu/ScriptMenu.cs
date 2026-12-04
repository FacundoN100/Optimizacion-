using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public sealed class ScriptMenu
{
    [SerializeField] private GameObject MenuPanel;
    [SerializeField] private GameObject OptionsPanel;
    [SerializeField] private GameObject AudioAndVideoPanel;
    [SerializeField] private GameObject ControllsPanel;
    [SerializeField] private GameObject CreditsPanel;
    [SerializeField] private GameObject ExitPanel;
    [SerializeField] private GameObject SkinPanel;
    [SerializeField] private SliderController volumeSlider;
    [SerializeField] private Toggle fpsToggle;
    [SerializeField] private TMP_Text fpsToggleLabel;
    private IFrameRateDisplay frameRate;
    public bool IsConfigured => MenuPanel != null;

    public void Initialize(IAudioSettings audioSettings, IFrameRateDisplay frameRate)
    {
        this.frameRate = frameRate;
        if (volumeSlider != null && volumeSlider.IsConfigured) volumeSlider.Initialize(audioSettings);
        if (fpsToggle != null)
        {
            fpsToggle.SetIsOnWithoutNotify(frameRate.Visible);
            UpdateFpsLabel(fpsToggle.isOn);
            fpsToggle.onValueChanged.AddListener(SetFpsVisible);
        }
    }

    private void SetFpsVisible(bool visible)
    {
        frameRate.SetVisible(visible);
        UpdateFpsLabel(visible);
    }

    private void UpdateFpsLabel(bool visible)
    {
        if (fpsToggleLabel != null) fpsToggleLabel.text = visible ? "Mostrar FPS: Sí" : "Mostrar FPS: No";
    }
    public void Play()
    {
        SceneManager.LoadScene("Garage");
    }

    public void BackSkins()
    {
        SkinPanel.SetActive(false);
        MenuPanel.SetActive(true);
    }

    public void StartGame()
    {
        SceneManager.LoadScene("SampleScene");
    }
    public void Options()
    {
        OptionsPanel.SetActive(true);
        MenuPanel.SetActive(false);
    }

    public void AudioAndVideo()
    {
        AudioAndVideoPanel.SetActive(true);
        OptionsPanel.SetActive(false);
    }

    public void SetMasterVolume(float volume)
    {
        if (ServiceLocator.TryGet<IAudioSettings>(out var audio)) audio.SetMasterVolume(volume);
    }

    public void SetFullscreen(bool fullscreen)
    {
        Screen.fullScreen = fullscreen;
    }
    public void AudioAndVideoBackOption()
    {
        AudioAndVideoPanel.SetActive(false);
        OptionsPanel.SetActive(true);
    }

    public void controls()
    {
        ControllsPanel.SetActive(true);
        OptionsPanel.SetActive(false);
    }

    public void ControlsBackOption()
    {
        ControllsPanel.SetActive(false);
        OptionsPanel.SetActive(true);
    }


    public void backOptions()
    {

        MenuPanel.SetActive(true);
        OptionsPanel.SetActive(false);
    }
    public void credits()
    {
        MenuPanel.SetActive(false);
        CreditsPanel.SetActive(true);
    }

    public void backCredts()
    {

        MenuPanel.SetActive(true);
        CreditsPanel.SetActive(false);
    }
    public void Exit()
    {
        MenuPanel.SetActive(false);
        ExitPanel.SetActive(true);
    }

    public void ExitYes()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void Dispose()
    {
        volumeSlider?.Dispose();
        if (fpsToggle != null) fpsToggle.onValueChanged.RemoveListener(SetFpsVisible);
    }

    public void ExitNot()
    {
        MenuPanel.SetActive(true);
        ExitPanel.SetActive(false);
    }
}

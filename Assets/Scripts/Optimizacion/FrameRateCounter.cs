using TMPro;
using UnityEngine;

public sealed class FrameRateCounter : IUpdatable, IFrameRateDisplay
{
    private const string Preference = "Display.ShowFrameRate";
    private readonly GameObject overlay;
    private readonly TMP_Text label;
    private int lastFrame;

    public bool Visible => overlay.activeSelf;

    public FrameRateCounter(GameObject overlay)
    {
        this.overlay = overlay;
        label = overlay.GetComponentInChildren<TMP_Text>(true);
        overlay.SetActive(PlayerPrefs.GetInt(Preference, 1) != 0);
    }

    public void SetVisible(bool visible)
    {
        if (visible == Visible) return;
        overlay.SetActive(visible);
        PlayerPrefs.SetInt(Preference, visible ? 1 : 0);
        PlayerPrefs.Save();
    }

    // Se registra como sistema no frecuente (cada 0.5 s): unscaledDeltaTime es
    // el tiempo que pasó desde la última vez, y los frames se sacan de Time.frameCount.
    public void Tick(float unscaledDeltaTime)
    {
        int frameCount = Time.frameCount;
        int frames = frameCount - lastFrame;
        lastFrame = frameCount;
        if (!Visible || unscaledDeltaTime <= 0f) return;
#if UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR
        label.SetText("{0:0} FPS  {1:0} Hz", frames / unscaledDeltaTime,
            (float)Screen.currentResolution.refreshRateRatio.value);
#else
        label.SetText("{0:0} FPS", frames / unscaledDeltaTime);
#endif
    }
}

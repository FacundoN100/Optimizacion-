using TMPro;
using UnityEngine;

public sealed class FrameRateCounter
{
    private const string Preference = "Display.ShowFrameRate";
    private readonly GameObject overlay;
    private readonly TMP_Text label;
    private float elapsed;
    private int frames;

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
        frames = 0;
        elapsed = 0f;
        overlay.SetActive(visible);
        PlayerPrefs.SetInt(Preference, visible ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void Tick(float unscaledDeltaTime)
    {
        if (!Visible) return;
        frames++;
        elapsed += unscaledDeltaTime;
        if (elapsed < 0.5f) return;
#if UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR
        label.SetText("{0:0} FPS  {1:0} Hz", frames / elapsed,
            (float)Screen.currentResolution.refreshRateRatio.value);
#else
        label.SetText("{0:0} FPS", frames / elapsed);
#endif
        frames = 0;
        elapsed = 0f;
    }
}

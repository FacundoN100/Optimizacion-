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

    public void SetGameplayLayout(bool inRace)
    {
        RectTransform rect = label.rectTransform;
        var anchor = new Vector2(inRace ? 0.5f : 1f, 1f);
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = inRace ? new Vector2(0f, -10f) : new Vector2(-56f, -16f);
        label.horizontalAlignment = inRace ? HorizontalAlignmentOptions.Center : HorizontalAlignmentOptions.Right;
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

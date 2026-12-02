using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// El reloj ya no decide la partida: solo muestra cuánto le queda a la oleada
// actual (la imagen de tiempo) y los FPS. El fin de cada oleada lo decide el WaveSystem.
[Serializable]
public sealed class Clock
{
    [SerializeField] private Image timeFillImage;
    [SerializeField] private TextMeshProUGUI fpsText;
    [SerializeField] private GameObject owner;

    private float duration;
    private float currentTime;
    private float timer;
    private int frameCount;
    private bool counting;
    private bool stopped;

    public bool IsConfigured => owner != null;

    public void Initialize()
    {
        duration = 0f;
        currentTime = 0f;
        timer = 0f;
        frameCount = 0;
        counting = false;
        stopped = false;
        RefreshTime();
    }

    public void Tick(float deltaTime, float unscaledDeltaTime)
    {
        if (stopped || owner == null || !owner.activeInHierarchy) return;
        if (counting)
        {
            currentTime = Mathf.Max(0f, currentTime - deltaTime);
            RefreshTime();
            if (currentTime <= 0f) counting = false;
        }
        frameCount++;
        timer += unscaledDeltaTime;
        if (timer >= 0.5f)
        {
            if (fpsText != null)
            {
#if UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR
                fpsText.SetText("{0:0} FPS  {1:0} Hz", frameCount / timer,
                    (float)Screen.currentResolution.refreshRateRatio.value);
#else
                fpsText.SetText("{0:0} FPS", frameCount / timer);
#endif
            }
            frameCount = 0;
            timer = 0f;
        }
    }

    private void RefreshTime()
    {
        // Antes de la primera oleada (duration = 0) la imagen se muestra llena.
        if (timeFillImage != null)
            timeFillImage.fillAmount = duration > 0f ? currentTime / duration : 1f;
    }

    // Arranca la cuenta regresiva de la oleada que empieza (la llama el GameManager).
    public void StartCounting(float seconds)
    {
        duration = seconds;
        currentTime = seconds;
        counting = true;
        RefreshTime();
    }

    public void Stop()
    {
        stopped = true;
        if (owner != null) owner.SetActive(false);
    }
}

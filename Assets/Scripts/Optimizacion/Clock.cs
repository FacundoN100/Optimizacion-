using System;
using UnityEngine;
using UnityEngine.UI;

// El reloj ya no decide la partida: solo muestra cuánto le queda a la oleada
// actual (la imagen de tiempo). El fin de cada oleada lo decide el WaveSystem.
[Serializable]
public sealed class Clock : IUpdatable
{
    [SerializeField] private Image timeFillImage;
    [SerializeField] private GameObject owner;

    private float duration;
    private float currentTime;
    private bool counting;
    private bool stopped;

    public bool IsConfigured => owner != null;

    public void Initialize()
    {
        duration = 0f;
        currentTime = 0f;
        counting = false;
        stopped = false;
        RefreshTime();
    }

    public void Tick(float deltaTime)
    {
        if (stopped || owner == null || !owner.activeInHierarchy) return;
        if (counting)
        {
            currentTime = Mathf.Max(0f, currentTime - deltaTime);
            RefreshTime();
            if (currentTime <= 0f) counting = false;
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

using System;
using UnityEngine;
using UnityEngine.UI;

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
        if (timeFillImage != null)
            timeFillImage.fillAmount = duration > 0f ? currentTime / duration : 1f;
    }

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

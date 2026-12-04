using System;
using TMPro;
using UnityEngine;

[Serializable]
public sealed class PowerUpSystem : IPlayerPower
{
    [SerializeField] private GameObject pickupPrefab;
    [SerializeField] private Transform[] pickupPoints;
    [SerializeField, Min(0)] private int pickupsPerWave = 2;
    [SerializeField, Min(1f)] private float powerDuration = 6f;
    [SerializeField, Min(0f)] private float respawnDelay = 8f;
    [SerializeField, Min(1f)] private float powerSpeedMultiplier = 1.4f;
    [SerializeField] private Renderer[] playerRenderers;
    [SerializeField] private Material powerMaterial;
    [SerializeField] private TextMeshProUGUI powerText;

    private const float MinPickupDistance = 40f;
    private const float RecycleDistance = 160f;
    private const float RecycleInterval = 1f;
    private const float BlinkTime = 2f;
    private const float BlinkSpeed = 5f;

    private GameObjectPool pool;
    private Material[] originalMaterials;
    private Action<float> onSpeedChanged;
    private Transform player;
    private GameObject activePickup;
    private Transform activePoint;
    private float powerTimeLeft;
    private float respawnTimer;
    private float recycleTimer;
    private int spawnedThisWave;
    private int shownSeconds;
    private bool tinted;

    public bool IsConfigured => pickupPrefab != null && pickupPoints != null && pickupPoints.Length > 0;
    public bool IsPowered => powerTimeLeft > 0f;

    public void Initialize(Transform playerTransform, Action<float> speedChanged)
    {
        player = playerTransform;
        onSpeedChanged = speedChanged;
        powerTimeLeft = 0f;
        shownSeconds = -1;
        ShowPower(0);
        tinted = false;
        if (playerRenderers != null) originalMaterials = new Material[playerRenderers.Length];
        if (!IsConfigured) return;
        // Una sola pastilla del pool alcanza para todas las oleadas.
        pool = new GameObjectPool(pickupPrefab, 1);
    }

    public void StartWave()
    {
        spawnedThisWave = 0;
        respawnTimer = respawnDelay;
        recycleTimer = RecycleInterval;
    }

    public void Tick(float deltaTime)
    {
        if (powerTimeLeft > 0f)
        {
            powerTimeLeft = Mathf.Max(0f, powerTimeLeft - deltaTime);
            ShowPower(Mathf.CeilToInt(powerTimeLeft));
            if (powerTimeLeft <= 0f) EndPower();
            else UpdateBlink();
        }
        if (pool == null) return;

        if (activePickup == null && !IsPowered && spawnedThisWave < pickupsPerWave)
        {
            respawnTimer -= deltaTime;
            if (respawnTimer <= 0f)
            {
                respawnTimer = respawnDelay;
                if (SpawnPickup()) spawnedThisWave++;
            }
        }

        recycleTimer -= deltaTime;
        if (recycleTimer <= 0f)
        {
            recycleTimer = RecycleInterval;
            RecycleIfFar();
        }
    }

    public bool HandleTrigger(Collider other)
    {
        if (activePickup == null || other.transform.root.gameObject != activePickup) return false;

        ReturnPickup();
        bool wasPowered = IsPowered;
        powerTimeLeft = powerDuration;
        ShowPower(Mathf.CeilToInt(powerTimeLeft));
        SetTint(true);
        if (!wasPowered) onSpeedChanged?.Invoke(powerSpeedMultiplier);
        respawnTimer = respawnDelay;
        return true;
    }

    public void Stop()
    {
        if (IsPowered)
        {
            powerTimeLeft = 0f;
            EndPower();
        }
        ShowPower(0);
    }

    private void EndPower()
    {
        SetTint(false);
        onSpeedChanged?.Invoke(1f);
    }

    private void UpdateBlink()
    {
        bool showColor = powerTimeLeft > BlinkTime || Mathf.FloorToInt(powerTimeLeft * BlinkSpeed) % 2 == 0;
        SetTint(showColor);
    }

    // El efecto usa materiales compartidos para evitar copias por auto.
    private void SetTint(bool on)
    {
        if (on == tinted || playerRenderers == null || powerMaterial == null) return;
        tinted = on;
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            Renderer target = playerRenderers[i];
            if (target == null) continue;
            if (on)
            {
                originalMaterials[i] = target.sharedMaterial;
                target.sharedMaterial = powerMaterial;
            }
            else
            {
                target.sharedMaterial = originalMaterials[i];
            }
        }
    }

    private bool SpawnPickup()
    {
        Transform point = ChoosePoint(null);
        if (point == null) return false;
        activePickup = pool.Get(point.position, point.rotation);
        activePoint = point;
        return true;
    }

    private void ReturnPickup()
    {
        pool.Return(activePickup);
        activePickup = null;
        activePoint = null;
    }

    private void RecycleIfFar()
    {
        if (activePickup == null) return;
        if ((activePoint.position - player.position).sqrMagnitude < RecycleDistance * RecycleDistance) return;

        Transform point = ChoosePoint(activePoint);
        if (point == null) return;
        ReturnPickup();
        activePickup = pool.Get(point.position, point.rotation);
        activePoint = point;
    }

    private Transform ChoosePoint(Transform exclude)
    {
        Vector3 playerPosition = player.position;
        float minDistanceSqr = MinPickupDistance * MinPickupDistance;
        Transform best = null;
        float bestDistanceSqr = float.MaxValue;
        foreach (Transform point in pickupPoints)
        {
            if (point == null || point == exclude) continue;
            float distanceSqr = (point.position - playerPosition).sqrMagnitude;
            if (distanceSqr < minDistanceSqr || distanceSqr >= bestDistanceSqr) continue;
            best = point;
            bestDistanceSqr = distanceSqr;
        }
        return best;
    }

    // El contador del HUD se actualiza cuando cambia el segundo visible.
    private void ShowPower(int seconds)
    {
        if (powerText == null || seconds == shownSeconds) return;
        shownSeconds = seconds;
        if (seconds > 0) powerText.SetText("PODER {0}", seconds);
        else powerText.SetText(string.Empty);
    }
}

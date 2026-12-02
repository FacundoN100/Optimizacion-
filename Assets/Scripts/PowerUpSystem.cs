using System;
using TMPro;
using UnityEngine;

// Pastillas de poder (tipo Pac-Man). Cuando el jugador agarra una:
// - durante powerDuration segundos no recibe daño y va más rápido;
// - el auto cambia de material (y titila cuando el poder se está por terminar);
// - los patrulleros pasan a escapar (lo leen a través de IPlayerPower);
// - si choca un patrullero, lo destruye (eso lo resuelve CombatSystem).
// Para que no haya pastillas de más: hay UNA sola a la vez, como máximo
// pickupsPerWave por oleada, y la siguiente no empieza a contar mientras dura el poder.
// Es una clase pura: la actualiza CombatSystem desde el Custom Update Manager.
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

    // Una pastilla no aparece a menos de esta distancia del jugador.
    private const float MinPickupDistance = 40f;
    // Si el jugador deja la pastilla muy atrás, se mueve a un punto más cercano.
    private const float RecycleDistance = 160f;
    private const float RecycleInterval = 1f;
    // Los últimos segundos del poder el auto titila, como los fantasmas de Pac-Man.
    private const float BlinkTime = 2f;
    private const float BlinkSpeed = 5f;

    private GameObjectPool pool;
    // El material que tenía cada renderer del auto antes del poder (para devolvérselo).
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

    // speedChanged: a quién avisarle el multiplicador de velocidad del jugador
    // (1.4 cuando arranca el poder, 1 cuando termina).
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
        // Pre-instanciado: una sola pastilla, que se reutiliza siempre.
        pool = new GameObjectPool(pickupPrefab, 1);
    }

    // Lo llama CombatSystem cada vez que empieza una oleada: se renueva el cupo.
    // La primera pastilla de la oleada aparece después de respawnDelay segundos.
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

        // Sale una pastilla nueva solo si: no hay otra en la calle, el jugador no
        // tiene poder ahora, y todavía no se usó el cupo de esta oleada.
        if (activePickup == null && !IsPowered && spawnedThisWave < pickupsPerWave)
        {
            respawnTimer -= deltaTime;
            if (respawnTimer <= 0f)
            {
                respawnTimer = respawnDelay;
                if (SpawnPickup()) spawnedThisWave++;
            }
        }

        // Una vez por segundo (actualización no frecuente) se revisa si quedó muy lejos.
        recycleTimer -= deltaTime;
        if (recycleTimer <= 0f)
        {
            recycleTimer = RecycleInterval;
            RecycleIfFar();
        }
    }

    // Lo llama CombatSystem cuando el jugador entra en un trigger.
    // Devuelve true si era la pastilla.
    public bool HandleTrigger(Collider other)
    {
        // root: por si el collider está en un hijo del prefab.
        if (activePickup == null || other.transform.root.gameObject != activePickup) return false;

        ReturnPickup();
        bool wasPowered = IsPowered;
        powerTimeLeft = powerDuration;
        ShowPower(Mathf.CeilToInt(powerTimeLeft));
        SetTint(true);
        if (!wasPowered) onSpeedChanged?.Invoke(powerSpeedMultiplier);
        // La próxima pastilla cuenta su espera desde que se termina el poder.
        respawnTimer = respawnDelay;
        return true;
    }

    // Al terminar la partida se apaga el poder y se borra el cartel.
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

    // Los últimos BlinkTime segundos alterna color normal / color de poder.
    private void UpdateBlink()
    {
        bool showColor = powerTimeLeft > BlinkTime || Mathf.FloorToInt(powerTimeLeft * BlinkSpeed) % 2 == 0;
        SetTint(showColor);
    }

    // Cambia el material del auto por el de poder, y después le devuelve el suyo.
    // Se usa sharedMaterial y no material: "material" crea una copia nueva del
    // material cada vez, que ocupa memoria y rompe el batching (más draw calls).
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
                // Se guarda el material de la skin elegida antes de taparlo.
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

    // Si el jugador dejó la pastilla muy atrás, se mueve al punto libre más cercano a él
    // (no cuenta como una pastilla nueva).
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

    // Elige el punto más cercano al jugador (pero no encima de él), así la pastilla
    // siempre queda a una distancia a la que se la puede ir a buscar.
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

    // El texto se escribe solo cuando cambia el número, no en cada tick,
    // para no reconstruir el Canvas todo el tiempo (Unidad 08).
    private void ShowPower(int seconds)
    {
        if (powerText == null || seconds == shownSeconds) return;
        shownSeconds = seconds;
        if (seconds > 0) powerText.SetText("PODER {0}", seconds);
        else powerText.SetText(string.Empty);
    }
}

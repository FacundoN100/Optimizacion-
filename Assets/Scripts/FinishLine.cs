using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[Serializable]
public sealed class FinishLine : IPointsCounter
{
    [SerializeField] private Canvas VictoryImage;
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI pointsText;
    [SerializeField] private TextMeshProUGUI finalPointsText;

    [SerializeField] private GameObject[] pointsArcs;
    [SerializeField] private int arcsToActivate;
    [SerializeField] private PointsArc[] collectibleArcs;

    private Dictionary<Collider, PointsArc> arcsByTrigger;
    private Action stopClock;
    private int points;

    public void Initialize(Action onFinished)
    {
        stopClock = onFinished;
        points = 0;
        if (pointsText != null) pointsText.SetText("Points: {0}", points);
        if (collectibleArcs != null && collectibleArcs.Length > 0)
        {
            arcsByTrigger = new Dictionary<Collider, PointsArc>(collectibleArcs.Length);
            foreach (PointsArc arc in collectibleArcs)
            {
                if (arc == null || arc.Trigger == null) continue;
                arc.Initialize(this);
                arcsByTrigger.Add(arc.Trigger, arc);
            }
        }
        if (pointsArcs == null) return;
        // Cada arco puede salir una sola vez en el sorteo de la carrera.
        int count = Mathf.Min(arcsToActivate, pointsArcs.Length);
        for (int i = 0; i < count; i++)
        {
            int index = UnityEngine.Random.Range(i, pointsArcs.Length);
            (pointsArcs[i], pointsArcs[index]) = (pointsArcs[index], pointsArcs[i]);
            if (pointsArcs[i] != null) pointsArcs[i].SetActive(false);
        }
    }

    // Solo junta arcos de puntos. La meta ya no da la victoria:
    // ahora se gana al completar todas las oleadas (WaveSystem).
    public void HandleTrigger(Collider other)
    {
        if (arcsByTrigger != null && arcsByTrigger.TryGetValue(other, out PointsArc arc)) arc.Collect();
    }

    public void Complete(float timeSpent)
    {
        if (timeText != null) timeText.SetText($"{timeSpent:F2}s");
        if (finalPointsText != null) finalPointsText.SetText("{0}", points);
        int score = (Mathf.Max(0, (int)(100 - timeSpent)) + 1) * (points * 10 + 1);
        if (scoreText != null) scoreText.SetText("{0}", score);
        stopClock?.Invoke();
        if (VictoryImage != null)
        {
            VictoryImage.gameObject.SetActive(true);
            VictoryImage.enabled = true;
        }
    }

    public void IncreasePoints()
    {
        points += 100;
        if (pointsText != null) pointsText.SetText("Points: {0}", points);
    }
}

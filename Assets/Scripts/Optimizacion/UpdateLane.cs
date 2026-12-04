using System;
using System.Collections.Generic;

public sealed class UpdateLane
{
    private sealed class Entry
    {
        public object System;
        public Action<float> Tick;
        public int Priority;
        public UpdateGroup Group;
        public bool Unscaled;
        public float Interval;
        public float Timer;
        public float Elapsed;
        public bool Paused;
        public bool Removed;
    }

    private readonly List<Entry> frequent = new List<Entry>();
    private readonly List<Entry> infrequent = new List<Entry>();
    private readonly List<Entry> pending = new List<Entry>();

    private int spreadCounter;

    public void Add(object system, Action<float> tick, int priority, float interval, UpdateGroup group, bool unscaled)
    {
        if (system == null || Contains(system)) return;

        var entry = new Entry
        {
            System = system,
            Tick = tick,
            Priority = priority,
            Group = group,
            Unscaled = unscaled,
            Interval = interval > 0f ? interval : 0f
        };

        // El desfase inicial reparte los sistemas periódicos entre distintos frames.
        if (entry.Interval > 0f)
            entry.Timer = entry.Interval * (1f + (spreadCounter++ % 4) * 0.25f);

        // Un Tick puede registrar otro sistema sin modificar la lista que se está recorriendo.
        pending.Add(entry);
    }

    public void Remove(object system)
    {
        Mark(frequent, system, e => e.Removed = true);
        Mark(infrequent, system, e => e.Removed = true);
        pending.RemoveAll(e => e.System == system);
    }

    public void SetPaused(object system, bool paused)
    {
        Mark(frequent, system, e => e.Paused = paused);
        Mark(infrequent, system, e => e.Paused = paused);
        Mark(pending, system, e => e.Paused = paused);
    }

    public void Clear()
    {
        frequent.Clear();
        infrequent.Clear();
        pending.Clear();
    }

    public void Run(float deltaTime, float unscaledDeltaTime, bool[] pausedGroups)
    {
        ApplyPendingChanges();

        for (int i = 0; i < frequent.Count; i++)
        {
            Entry e = frequent[i];
            if (!CanRun(e, pausedGroups)) continue;
            e.Tick(e.Unscaled ? unscaledDeltaTime : deltaTime);
        }

        for (int i = 0; i < infrequent.Count; i++)
        {
            Entry e = infrequent[i];
            if (!CanRun(e, pausedGroups)) continue;

            float dt = e.Unscaled ? unscaledDeltaTime : deltaTime;
            e.Elapsed += dt;
            e.Timer -= dt;
            if (e.Timer > 0f) continue;

            // Los sistemas con intervalo reciben el tiempo acumulado desde su último Tick.
            e.Tick(e.Elapsed);
            e.Elapsed = 0f;

            e.Timer += e.Interval;
            if (e.Timer <= 0f) e.Timer = e.Interval;
        }
    }

    private static bool CanRun(Entry e, bool[] pausedGroups)
    {
        return !e.Removed && !e.Paused && !pausedGroups[(int)e.Group];
    }

    private void ApplyPendingChanges()
    {
        frequent.RemoveAll(e => e.Removed);
        infrequent.RemoveAll(e => e.Removed);

        for (int i = 0; i < pending.Count; i++)
            InsertByPriority(pending[i].Interval > 0f ? infrequent : frequent, pending[i]);
        pending.Clear();
    }

    private static void InsertByPriority(List<Entry> list, Entry entry)
    {
        int index = list.Count;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Priority > entry.Priority)
            {
                index = i;
                break;
            }
        }
        list.Insert(index, entry);
    }

    private bool Contains(object system)
    {
        return Find(frequent, system) || Find(infrequent, system) || Find(pending, system);
    }

    private static bool Find(List<Entry> list, object system)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i].System == system && !list[i].Removed) return true;
        return false;
    }

    private static void Mark(List<Entry> list, object system, Action<Entry> change)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i].System == system) change(list[i]);
    }
}

using System;
using System.Collections.Generic;

// Un "carril" guarda los sistemas de una misma fase (frame, física o render).
// Adentro tiene dos listas: los que corren siempre y los que corren cada X segundos.
public sealed class UpdateLane
{
    private sealed class Entry
    {
        public object System;
        public Action<float> Tick;
        public int Priority;
        public UpdateGroup Group;
        public bool Unscaled;
        public float Interval;   // 0 = todos los frames
        public float Timer;      // cuánto falta para el próximo Tick
        public float Elapsed;    // tiempo real acumulado desde el último Tick
        public bool Paused;
        public bool Removed;
    }

    private readonly List<Entry> frequent = new List<Entry>();
    private readonly List<Entry> infrequent = new List<Entry>();
    private readonly List<Entry> pending = new List<Entry>();

    // Sirve para que los sistemas lentos no caigan todos en el mismo frame (ver Add).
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

        // Si hay varios sistemas lentos con el mismo intervalo, el primero arranca en 0,
        // el segundo a 1/4 del intervalo, el tercero a 2/4... Así se reparten en distintos frames
        // en vez de ejecutarse todos juntos y generar un pico.
        if (entry.Interval > 0f)
            entry.Timer = entry.Interval * (1f + (spreadCounter++ % 4) * 0.25f);

        // No se agrega directo a las listas porque podríamos estar en medio de un Run()
        // recorriéndolas. Se suma al principio del próximo Run().
        pending.Add(entry);
    }

    public void Remove(object system)
    {
        // Lo mismo que en Add: solo se marca, y se saca de la lista en el próximo Run().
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

        // Primero los frecuentes (cada frame), en orden de prioridad.
        for (int i = 0; i < frequent.Count; i++)
        {
            Entry e = frequent[i];
            if (!CanRun(e, pausedGroups)) continue;
            e.Tick(e.Unscaled ? unscaledDeltaTime : deltaTime);
        }

        // Después los no frecuentes: van juntando tiempo y solo se ejecutan cuando se cumple su intervalo.
        for (int i = 0; i < infrequent.Count; i++)
        {
            Entry e = infrequent[i];
            if (!CanRun(e, pausedGroups)) continue;

            float dt = e.Unscaled ? unscaledDeltaTime : deltaTime;
            e.Elapsed += dt;
            e.Timer -= dt;
            if (e.Timer > 0f) continue;

            // Se le pasa todo el tiempo acumulado, así por ejemplo un reloj descuenta lo correcto
            // aunque se actualice cada 0.1 s.
            e.Tick(e.Elapsed);
            e.Elapsed = 0f;

            // Se suma el intervalo en vez de resetear a Interval para no ir perdiendo
            // el sobrante de cada vuelta. Si hubo un tirón muy grande, se reinicia.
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

    // Inserta en la posición correcta para que la lista quede ordenada por prioridad
    // (número más bajo = se ejecuta antes). Con igual prioridad respeta el orden de registro.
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

using System;
using UnityEngine;
using UnityEngine.LowLevel;

// Game Loop propio del juego. Ningún script usa Update/FixedUpdate/LateUpdate:
// los sistemas se registran acá y este manager los llama desde el PlayerLoop de Unity.
//
// Uso:
//   CustomUpdateManager.RegisterUpdate(reloj, priority: 0, interval: 0.1f);
//   CustomUpdateManager.RegisterPhysics(auto);
//   CustomUpdateManager.PauseGroup(UpdateGroup.Gameplay);
//   CustomUpdateManager.Unregister(reloj);
public static class CustomUpdateManager
{
    // Tipos vacíos que solo sirven como "nombre" de nuestros pasos dentro del PlayerLoop.
    private sealed class FramePhase { }
    private sealed class PhysicsPhase { }
    private sealed class RenderPhase { }

    private static readonly UpdateLane frameLane = new UpdateLane();
    private static readonly UpdateLane physicsLane = new UpdateLane();
    private static readonly UpdateLane renderLane = new UpdateLane();

    // Un bool por cada valor de UpdateGroup: true = ese grupo está en pausa.
    private static readonly bool[] pausedGroups = new bool[Enum.GetValues(typeof(UpdateGroup)).Length];

    // ---------- Registro ----------

    // priority: más bajo = se ejecuta antes.
    // interval: 0 = cada frame. Mayor a 0 = cada esa cantidad de segundos (sistema no frecuente).
    // unscaledTime: true = no le afecta Time.timeScale.
    public static void RegisterUpdate(IUpdatable system, int priority = 0, float interval = 0f,
        UpdateGroup group = UpdateGroup.Gameplay, bool unscaledTime = false)
    {
        if (system == null) return;
        frameLane.Add(system, system.Tick, priority, interval, group, unscaledTime);
    }

    public static void RegisterPhysics(IFixedUpdatable system, int priority = 0, float interval = 0f,
        UpdateGroup group = UpdateGroup.Gameplay)
    {
        if (system == null) return;
        physicsLane.Add(system, system.TickPhysics, priority, interval, group, false);
    }

    public static void RegisterRender(ILateUpdatable system, int priority = 0,
        UpdateGroup group = UpdateGroup.Gameplay)
    {
        if (system == null) return;
        renderLane.Add(system, _ => system.TickRender(), priority, 0f, group, false);
    }

    // Lo saca de las tres fases (si estaba en alguna).
    public static void Unregister(object system)
    {
        if (system == null) return;
        frameLane.Remove(system);
        physicsLane.Remove(system);
        renderLane.Remove(system);
    }

    // ---------- Pausa ----------

    public static void PauseGroup(UpdateGroup group) => pausedGroups[(int)group] = true;
    public static void ResumeGroup(UpdateGroup group) => pausedGroups[(int)group] = false;
    public static bool IsGroupPaused(UpdateGroup group) => pausedGroups[(int)group];

    public static void Pause(object system) => SetPaused(system, true);
    public static void Resume(object system) => SetPaused(system, false);

    private static void SetPaused(object system, bool paused)
    {
        if (system == null) return;
        frameLane.SetPaused(system, paused);
        physicsLane.SetPaused(system, paused);
        renderLane.SetPaused(system, paused);
    }

    // ---------- Ejecución de cada fase ----------

    private static void RunFrame() => frameLane.Run(Time.deltaTime, Time.unscaledDeltaTime, pausedGroups);
    private static void RunPhysics() => physicsLane.Run(Time.fixedDeltaTime, Time.fixedUnscaledDeltaTime, pausedGroups);
    private static void RunRender() => renderLane.Run(Time.deltaTime, Time.unscaledDeltaTime, pausedGroups);

    // ---------- Enganche con el PlayerLoop de Unity ----------

    // Corre antes de cargar cualquier escena. Limpia todo por si el Editor
    // no recarga el dominio entre Play y Play (las variables static sobreviven).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Install()
    {
        frameLane.Clear();
        physicsLane.Clear();
        renderLane.Clear();
        Array.Clear(pausedGroups, 0, pausedGroups.Length);

        PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
        RemoveOurPhases(ref loop);

        // Cada fase nuestra se mete justo antes de donde Unity llamaría a los
        // Update / FixedUpdate / LateUpdate de los MonoBehaviour.
        InsertBefore(ref loop, typeof(UnityEngine.PlayerLoop.Update.ScriptRunBehaviourUpdate),
            new PlayerLoopSystem { type = typeof(FramePhase), updateDelegate = RunFrame });
        InsertBefore(ref loop, typeof(UnityEngine.PlayerLoop.FixedUpdate.ScriptRunBehaviourFixedUpdate),
            new PlayerLoopSystem { type = typeof(PhysicsPhase), updateDelegate = RunPhysics });
        InsertBefore(ref loop, typeof(UnityEngine.PlayerLoop.PreLateUpdate.ScriptRunBehaviourLateUpdate),
            new PlayerLoopSystem { type = typeof(RenderPhase), updateDelegate = RunRender });

        PlayerLoop.SetPlayerLoop(loop);
        Application.quitting += Uninstall;
    }

    // Al salir de Play saca nuestras fases, si no el Editor las seguiría llamando.
    private static void Uninstall()
    {
        Application.quitting -= Uninstall;
        PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
        RemoveOurPhases(ref loop);
        PlayerLoop.SetPlayerLoop(loop);
        frameLane.Clear();
        physicsLane.Clear();
        renderLane.Clear();
    }

    // El PlayerLoop es un árbol (Update tiene hijos, FixedUpdate tiene hijos, etc).
    // Se recorre recursivamente hasta encontrar el paso "target" y se mete el nuestro antes.
    private static bool InsertBefore(ref PlayerLoopSystem parent, Type target, PlayerLoopSystem item)
    {
        PlayerLoopSystem[] children = parent.subSystemList;
        if (children == null) return false;

        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].type == target)
            {
                // Es un array, no una lista: hay que armar uno nuevo con un lugar más.
                var expanded = new PlayerLoopSystem[children.Length + 1];
                Array.Copy(children, 0, expanded, 0, i);
                expanded[i] = item;
                Array.Copy(children, i, expanded, i + 1, children.Length - i);
                parent.subSystemList = expanded;
                return true;
            }
            if (InsertBefore(ref children[i], target, item)) return true;
        }
        return false;
    }

    // Recorre el árbol y saca cualquier paso que sea nuestro.
    private static void RemoveOurPhases(ref PlayerLoopSystem parent)
    {
        PlayerLoopSystem[] children = parent.subSystemList;
        if (children == null) return;

        int kept = 0;
        for (int i = 0; i < children.Length; i++)
        {
            Type type = children[i].type;
            if (type == typeof(FramePhase) || type == typeof(PhysicsPhase) || type == typeof(RenderPhase))
                continue;

            PlayerLoopSystem child = children[i];
            RemoveOurPhases(ref child);
            children[kept++] = child;
        }
        if (kept != children.Length) Array.Resize(ref children, kept);
        parent.subSystemList = children;
    }
}

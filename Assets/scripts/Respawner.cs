using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs respawn timers on its own always-active object. (A coroutine started on the
/// dying player is killed the moment the player is deactivated, which is why the old
/// respawn never fired.)
/// One timer per target: a newer death replaces the older timer, and a target that was already
/// brought back some other way (a new round) is left alone.
/// </summary>
public class Respawner : MonoBehaviour
{
    private static Respawner instance;
    private readonly Dictionary<Health, Coroutine> timers = new Dictionary<Health, Coroutine>();

    public static void Schedule(Health target, float delay)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("[Respawner]");
            instance = go.AddComponent<Respawner>();
        }
        Coroutine old;
        if (target != null && instance.timers.TryGetValue(target, out old) && old != null) instance.StopCoroutine(old);
        Coroutine c = instance.StartCoroutine(instance.Run(target, delay));
        if (target != null) instance.timers[target] = c;
    }

    /// <summary>Forget a pending respawn (the target was revived some other way).</summary>
    public static void Cancel(Health target)
    {
        if (instance == null || target == null) return;
        Coroutine old;
        if (instance.timers.TryGetValue(target, out old) && old != null) instance.StopCoroutine(old);
        instance.timers.Remove(target);
    }

    private IEnumerator Run(Health target, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (target != null)
        {
            timers.Remove(target);
            if (target.IsDead) target.Respawn();
        }
    }
}

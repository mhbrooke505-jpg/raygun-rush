// Receives the Animation Events baked into the Raygun Rush clips.
// Add it to the same GameObject as the Animator. Without a receiver,
// Unity logs "AnimationEvent 'OnFire' has no receiver" every time a clip fires one.
using UnityEngine;
using UnityEngine.Events;

public class RaygunAnimEvents : MonoBehaviour
{
    [Tooltip("Muzzle frame of every *_Fire clip")] public UnityEvent onFire;
    [Tooltip("Contact frame of melee clips (Melee, SpearMelee, PalmStrike, CigaretteMelee)")] public UnityEvent onHit;
    [Tooltip("Release frame of throws (KunaiThrow, BombThrow, CigaretteThrow)")] public UnityEvent onRelease;

    public void OnFire() => onFire?.Invoke();
    public void OnHit() => onHit?.Invoke();
    public void OnRelease() => onRelease?.Invoke();
}

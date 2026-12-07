using UnityEngine;

/// <summary>
/// Placed in the game scene. Adds the in-game overlay and a fallback camera for the moments
/// with no player (joining, between class changes). If the scene was opened directly (Play in the
/// editor) with no game running, it hosts one on the spot so the scene stays quick to test.
/// </summary>
public class GameBootstrap : MonoBehaviour
{
    Camera spectator;
    AudioListener spectatorListener;

    void Start()
    {
        GameSession session = GameSession.Ensure();
        UiFactory.EnsureEventSystem();
        if (!session.IsRunning)
        {
            Debug.Log("[Session] Game scene opened directly: hosting a local game.");
            if (!session.StartHost(true))
                Debug.LogWarning("[Session] Could not host: " + GameSession.LastEndReason);
        }

        CreateSpectatorCamera();
        if (GameUI.Instance == null) new GameObject("[Game UI]").AddComponent<GameUI>();
    }

    void CreateSpectatorCamera()
    {
        GameObject go = new GameObject("Spectator Camera");
        spectator = go.AddComponent<Camera>();
        spectatorListener = go.AddComponent<AudioListener>();

        Vector3 focus = Vector3.zero;
        Vector3 fwd = Vector3.forward;
        if (SpawnPoint.All.Count > 0 && SpawnPoint.All[0] != null)
        {
            focus = SpawnPoint.All[0].transform.position;
            fwd = SpawnPoint.All[0].transform.forward;
        }
        go.transform.position = focus - fwd * 10f + Vector3.up * 7f;
        go.transform.rotation = Quaternion.LookRotation(focus + fwd * 6f - go.transform.position);
        Refresh();
    }

    void LateUpdate()
    {
        Refresh();
    }

    void Refresh()
    {
        if (spectator == null) return;
        NetPlayer me = NetPlayer.Local;
        Camera own = me != null ? me.GetComponentInChildren<Camera>() : null;
        bool needed = own == null || !own.isActiveAndEnabled;
        if (spectator.enabled != needed) spectator.enabled = needed;
        if (spectatorListener.enabled != needed) spectatorListener.enabled = needed;
    }
}

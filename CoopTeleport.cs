using System;
using ObenseuerCore;
using UnityEngine;

// Guest quality of life: F5 puts the local player next to the host. It goes through the
// same PlayerLocator.Teleport path the mod already uses when a guest joins or follows a
// travel, so the character controller, the camera and the co-op puppet all follow the move.
internal static class CoopTeleport
{
    private static ModKeybind key;
    private static float nextAllowed;

    internal static void Install()
    {
        key = Keybinds.Register(Plugin.PluginGuid, "teleport", "Teleport to the host (guest only)", KeyCode.F5);
    }

    internal static void Tick()
    {
        if (key == null || !key.Down()) return;
        if (Time.realtimeSinceStartup < nextAllowed) return;
        nextAllowed = Time.realtimeSinceStartup + 1.5f;
        try
        {
            Go();
        }
        catch (Exception e)
        {
            CoopLog.Once("CoopTeleport.Go", e);
        }
    }

    private static void Go()
    {
        if (!Session.IsInLobby)
        {
            CoopLog.Log.Info("teleport: not in a lobby");
            return;
        }
        if (!Session.IsGuest)
        {
            CoopLog.Log.Info("teleport: only a guest can teleport to the host");
            return;
        }
        if (!GuestSession.Loaded)
        {
            CoopLog.Log.Info("teleport: the host's world is not loaded yet");
            return;
        }

        Transform body = GameRefs.LocalPlayer;
        PlayerLocator locator = PlayerLocator.instance;
        if (body == null || locator == null)
        {
            CoopLog.Log.Info("teleport: the local player is not ready");
            return;
        }

        Transform host = Puppet.ShellOf(Session.HostId);
        if (host == null)
        {
            CoopLog.Log.Info("teleport: the host is not in this scene");
            return;
        }

        float yaw = host.eulerAngles.y;
        Vector3 target = host.position + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * 0.9f;
        RaycastHit hit;
        if (Physics.Raycast(target + Vector3.up * 2f, Vector3.down, out hit, 8f)) target = hit.point + Vector3.up * 0.1f;

        GameObject marker = new GameObject("CoopTeleportTarget");
        try
        {
            marker.transform.position = target;
            marker.transform.eulerAngles = new Vector3(0f, yaw, 0f);
            marker.transform.localScale = body.localScale;
            locator.Teleport(marker.transform);
            CoopLog.Log.Info("teleport: moved next to the host at " + target.ToString());
        }
        finally
        {
            UnityEngine.Object.Destroy(marker);
        }
    }
}

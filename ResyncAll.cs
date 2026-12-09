using System;
using ObenseuerCore;
using UnityEngine;

// Until every system heals itself live, a guest had one workaround for a diverged world:
// leave the area and come back, because entering rebuilds everything from the host. This
// gives that same rebuild a key. F4 asks the host for the build snapshot and the plant list,
// which are the two systems that already know how to resync from scratch.
internal static class ResyncAll
{
    private static ModKeybind key;
    private static float nextAllowed;

    internal static void Install()
    {
        key = Keybinds.Register(Plugin.PluginGuid, "resync", "Ask the host for a full world resync", KeyCode.F4);
    }

    internal static void Tick()
    {
        if (key == null || !key.Down()) return;
        if (Time.realtimeSinceStartup < nextAllowed) return;
        nextAllowed = Time.realtimeSinceStartup + 3f;
        try
        {
            if (!Session.IsInLobby)
            {
                CoopLog.Log.Info("resync: not in a lobby");
                return;
            }
            if (!Session.IsGuest || !GuestSession.InHostWorld)
            {
                CoopLog.Log.Info("resync: only a guest in the host's world can ask for a resync");
                return;
            }
            BuildGuest.Resync();
            FarmSync.OnSceneLoaded();
            TrashSync.RequestState();
            ItemGuest.Resync();
            CoopLog.Log.Info("resync: asked the host for the build snapshot, the plant list, the trash list and the item list");
        }
        catch (Exception e)
        {
            CoopLog.Once("ResyncAll.Tick", e);
        }
    }
}

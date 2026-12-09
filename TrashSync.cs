using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Trash piles are FurnitureTrash components with their own GUID, and nothing in the mod
// touches them: a guest cleaned a pile, kept the junk, and the host still saw the pile.
// The guest takes locally (the items land in their own inventory, which is theirs anyway)
// and tells the host the GUID. The host drops its copy and tells the other guests.
internal static class TrashSync
{
    public const string Channel = "obenseuer.coop.trash";
    private const string TakeTag = "TAKE|";
    private const string GoneTag = "GONE|";
    private const string StateTag = "TSTATE|";
    private const string ListTag = "TLIST|";

    private static readonly HashSet<string> removed = new HashSet<string>(StringComparer.Ordinal);

    public static bool Install()
    {
        try
        {
            MethodBase take = AccessTools.Method(typeof(FurnitureTrash), "Take", Type.EmptyTypes);
            if (take == null)
            {
                CoopLog.Log.Info("trash: FurnitureTrash.Take was not found, trash sync is off");
                return false;
            }
            Harmony harmony = new Harmony(Plugin.PluginGuid + ".trash");
            harmony.Patch(take, postfix: new HarmonyMethod(typeof(TrashSync), "TakePostfix"));
            CoopLog.Log.Info("trash: trash sync installed");
            return true;
        }
        catch (Exception e)
        {
            CoopLog.Once("TrashSync.Install", e);
            return false;
        }
    }

    // Runs on the machine that took the pile, before anything else happens with it.
    public static void TakePostfix(FurnitureTrash __instance)
    {
        try
        {
            if (!Session.IsInLobby || !Session.IsGuest || !GuestSession.InHostWorld) return;
            if (__instance == null) return;
            string guid = __instance.GUID;
            if (string.IsNullOrEmpty(guid)) return;
            if (!removed.Add(guid)) return;
            Session.Send(Session.HostId, Channel, TakeTag + guid, true);
            // Take only hands the junk over, it leaves the pile standing. The host drops its
            // copy, so the guest has to drop its own or the two worlds disagree.
            if (__instance.gameObject != null) UnityEngine.Object.Destroy(__instance.gameObject);
            CoopLog.Log.Info("trash: took " + guid + ", the host was told");
        }
        catch (Exception e)
        {
            CoopLog.Once("TrashSync.Take", e);
        }
    }

    // Used by the manual resync: the host lists the piles it still has, the guest drops every
    // pile it has that the host does not.
    public static void RequestState()
    {
        try
        {
            if (!Session.IsInLobby || !Session.IsGuest || !GuestSession.InHostWorld) return;
            Session.Send(Session.HostId, Channel, StateTag, true);
        }
        catch (Exception e)
        {
            CoopLog.Once("TrashSync.RequestState", e);
        }
    }

    private static void SendList(ulong to)
    {
        FurnitureTrash[] all = Resources.FindObjectsOfTypeAll<FurnitureTrash>();
        System.Text.StringBuilder text = new System.Text.StringBuilder(ListTag);
        int count = 0;
        for (int i = 0; i < all.Length; i++)
        {
            FurnitureTrash pile = all[i];
            if (pile == null || pile.gameObject == null || !pile.gameObject.scene.IsValid()) continue;
            string guid = pile.GUID;
            if (string.IsNullOrEmpty(guid)) continue;
            text.Append(guid).Append(';');
            count++;
        }
        Session.Send(to, Channel, text.ToString(), true);
        CoopLog.Log.Info("trash: sent a list of " + count + " piles to " + to);
    }

    private static void ApplyList(string text)
    {
        HashSet<string> host = new HashSet<string>(StringComparer.Ordinal);
        string[] entries = text.Substring(ListTag.Length).Split(';');
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].Length > 0) host.Add(entries[i]);
        }
        FurnitureTrash[] all = Resources.FindObjectsOfTypeAll<FurnitureTrash>();
        int dropped = 0;
        for (int i = 0; i < all.Length; i++)
        {
            FurnitureTrash pile = all[i];
            if (pile == null || pile.gameObject == null || !pile.gameObject.scene.IsValid()) continue;
            string guid = pile.GUID;
            if (string.IsNullOrEmpty(guid) || host.Contains(guid)) continue;
            UnityEngine.Object.Destroy(pile.gameObject);
            dropped++;
        }
        CoopLog.Log.Info("trash: resync dropped " + dropped + " pile(s), the host has " + host.Count);
    }

    public static void Handle(ulong from, string text)
    {
        try
        {
            if (text == null) return;
            if (text.StartsWith(StateTag, StringComparison.Ordinal))
            {
                if (!Session.IsHost || !Session.Peers.Contains(from)) return;
                SendList(from);
                return;
            }
            if (text.StartsWith(ListTag, StringComparison.Ordinal))
            {
                if (Session.IsHost) return;
                ApplyList(text);
                return;
            }
            if (text.StartsWith(TakeTag, StringComparison.Ordinal))
            {
                if (!Session.IsHost) return;
                if (!Session.Peers.Contains(from)) return;
                string guid = text.Substring(TakeTag.Length).Trim();
                if (guid.Length == 0) return;
                bool gone = Drop(guid);
                CoopLog.Log.Info("trash: " + from + " took " + guid + ", dropped here: " + gone);
                Session.SendAll(Channel, GoneTag + guid, false);
                return;
            }
            if (text.StartsWith(GoneTag, StringComparison.Ordinal))
            {
                string guid = text.Substring(GoneTag.Length).Trim();
                if (guid.Length == 0) return;
                Drop(guid);
            }
        }
        catch (Exception e)
        {
            CoopLog.Once("TrashSync.Handle", e);
        }
    }

    // Finds the pile by GUID and removes it. FindObjectsOfType is deliberately avoided here:
    // it is obsolete in this Unity version and the project builds with warnings as errors.
    private static bool Drop(string guid)
    {
        if (!removed.Add(guid)) return false;
        int seen = 0;
        try
        {
            FurnitureTrash[] all = Resources.FindObjectsOfTypeAll<FurnitureTrash>();
            for (int i = 0; i < all.Length; i++)
            {
                FurnitureTrash pile = all[i];
                if (pile == null) continue;
                if (pile.gameObject == null || !pile.gameObject.scene.IsValid()) continue;
                seen++;
                if (!string.Equals(pile.GUID, guid, StringComparison.Ordinal)) continue;
                UnityEngine.Object.Destroy(pile.gameObject);
                return true;
            }
        }
        catch (Exception e)
        {
            CoopLog.Once("TrashSync.Drop", e);
        }
        CoopLog.Log.Info("trash: no pile with GUID " + guid + " here, " + seen + " piles in the scene");
        return false;
    }
}

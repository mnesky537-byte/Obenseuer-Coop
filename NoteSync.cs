using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Notes are per player data: CollectibleNote.Interact adds the note to this machine's
// NoteController and destroys the object only here. The host kept seeing a note that the
// guest had already read, and the mod's item refusal made it worse by blocking the pickup.
// The guest reads it (the note belongs in their own notes list) and tells the host to drop
// the same object.
internal static class NoteSync
{
    public const string Channel = "obenseuer.coop.notes";
    private const string Tag = "NOTE|";

    private static readonly FieldInfo NoteInfoField = AccessTools.Field(typeof(CollectibleNote), "noteInfo");
    private static readonly FieldInfo AllCollectiblesField = AccessTools.Field(typeof(Collectible), "allCollectibles");

    public static bool Install()
    {
        try
        {
            MethodBase interact = AccessTools.Method(typeof(CollectibleNote), "Interact", Type.EmptyTypes);
            if (interact == null)
            {
                CoopLog.Log.Info("notes: CollectibleNote.Interact was not found, notes are not synced");
                return false;
            }
            Harmony harmony = new Harmony(Plugin.PluginGuid + ".notes");
            harmony.Patch(interact, postfix: new HarmonyMethod(typeof(NoteSync), "InteractPostfix"));
            CoopLog.Log.Info("notes: note sync installed on CollectibleNote.Interact");
            return true;
        }
        catch (Exception e)
        {
            CoopLog.Once("NoteSync.Install", e);
            return false;
        }
    }

    public static void InteractPostfix(CollectibleNote __instance)
    {
        try
        {
            if (!Session.IsInLobby || !Session.IsGuest || !GuestSession.InHostWorld) return;
            if (__instance == null) return;
            // Only when the note really landed in this player's notes: the mod refuses some
            // pickups, and a refused one must not remove the object on the host.
            object info = NoteInfoField == null ? null : NoteInfoField.GetValue(__instance);
            if (info == null || NoteController.instance == null) return;
            MethodInfo find = AccessTools.Method(typeof(NoteController), "FindNote", new[] { typeof(NoteInfo) });
            object collected = find == null ? null : find.Invoke(NoteController.instance, new object[] { info });
            if (collected == null) return;
            string guid = __instance.GUID;
            if (string.IsNullOrEmpty(guid)) return;
            Session.Send(Session.HostId, Channel, Tag + guid, true);
            CoopLog.Log.Info("notes: read note " + guid + ", the host was told");
        }
        catch (Exception e)
        {
            CoopLog.Once("NoteSync.InteractPostfix", e);
        }
    }

    public static void Handle(ulong from, string text)
    {
        try
        {
            if (!Session.IsHost || !Session.Peers.Contains(from)) return;
            if (text == null || !text.StartsWith(Tag, StringComparison.Ordinal)) return;
            string guid = text.Substring(Tag.Length).Trim();
            if (guid.Length == 0) return;
            bool gone = Drop(guid);
            CoopLog.Log.Info("notes: " + from + " read note " + guid + ", dropped here: " + gone);
        }
        catch (Exception e)
        {
            CoopLog.Once("NoteSync.Handle", e);
        }
    }

    private static bool Drop(string guid)
    {
        Collectible found = Find(guid);
        if (found == null) return false;
        if (found.gameObject != null) UnityEngine.Object.Destroy(found.gameObject);
        return true;
    }

    // The game keeps a static set of every collectible, which is much cheaper than a scene
    // scan. Falls back to a scan if that field ever moves.
    private static Collectible Find(string guid)
    {
        if (AllCollectiblesField != null)
        {
            object raw = AllCollectiblesField.GetValue(null);
            IEnumerable set = raw as IEnumerable;
            if (set != null)
            {
                foreach (object entry in set)
                {
                    Collectible c = entry as Collectible;
                    if (c != null && string.Equals(c.GUID, guid, StringComparison.Ordinal)) return c;
                }
            }
        }
        Collectible[] all = Resources.FindObjectsOfTypeAll<Collectible>();
        for (int i = 0; i < all.Length; i++)
        {
            Collectible c = all[i];
            if (c == null) continue;
            if (!string.Equals(c.GUID, guid, StringComparison.Ordinal)) continue;
            if (c.gameObject == null || !c.gameObject.scene.IsValid()) continue;
            return c;
        }
        return null;
    }
}

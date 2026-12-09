using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

// Planting and harvesting are synced live through GrowingSpot.AddPlant and HarvestPlant.
// Live messages drift: a message lost during a scene change, a plant the host removed while
// the guest was away, and the two copies stop matching. So on every scene load the host
// sends the full list of planted spots and the guest makes its own copy match it.
internal static class FarmSync
{
    public const string Channel = "obenseuer.coop.farm";
    private const string PlantTag = "PLANT|";
    private const string HarvestTag = "HARVEST|";
    private const string SyncTag = "SYNC|";
    private const string StateTag = "STATE|";

    private static readonly FieldInfo SavedPlantField = AccessTools.Field(typeof(GrowingSpot), "savedPlant");
    private static bool applying;

    public static bool Install()
    {
        try
        {
            MethodBase add = AccessTools.Method(typeof(GrowingSpot), "AddPlant", new[] { typeof(Item), typeof(bool), typeof(int) });
            if (add == null)
            {
                CoopLog.Log.Info("farm: GrowingSpot.AddPlant was not found, planting is not synced");
                return false;
            }
            Harmony harmony = new Harmony(Plugin.PluginGuid + ".farm");
            harmony.Patch(add, postfix: new HarmonyMethod(typeof(FarmSync), "AddPlantPostfix"));
            CoopLog.Log.Info("farm: planting sync installed on GrowingSpot.AddPlant");
            MethodBase harvest = AccessTools.Method(typeof(GrowingSpot), "HarvestPlant", new[] { typeof(bool) });
            if (harvest != null)
            {
                harmony.Patch(harvest, postfix: new HarmonyMethod(typeof(FarmSync), "HarvestPostfix"));
                CoopLog.Log.Info("farm: harvest sync installed on GrowingSpot.HarvestPlant");
            }
            return true;
        }
        catch (Exception e)
        {
            CoopLog.Once("FarmSync.Install", e);
            return false;
        }
    }

    // ---------- live sync ----------

    public static void AddPlantPostfix(GrowingSpot __instance, Item __0, bool __1, int __2)
    {
        try
        {
            if (applying) return;
            if (!Session.IsInLobby || !Session.IsGuest || !GuestSession.InHostWorld) return;
            if (__instance == null || __0 == null) return;
            string guid = __instance.GUID;
            if (string.IsNullOrEmpty(guid)) return;
            Session.Send(Session.HostId, Channel, PlantTag + guid + "|" + __0.ID + "|" + (__1 ? 1 : 0) + "|" + __2, true);
            CoopLog.Log.Info("farm: planted " + __0.ID + " into " + guid + ", the host was told");
        }
        catch (Exception e)
        {
            CoopLog.Once("FarmSync.AddPlantPostfix", e);
        }
    }

    public static void HarvestPostfix(GrowingSpot __instance, bool __0)
    {
        try
        {
            if (applying) return;
            if (!Session.IsInLobby || !Session.IsGuest || !GuestSession.InHostWorld) return;
            if (__instance == null) return;
            string guid = __instance.GUID;
            if (string.IsNullOrEmpty(guid)) return;
            Session.Send(Session.HostId, Channel, HarvestTag + guid + "|" + (__0 ? 1 : 0), true);
            CoopLog.Log.Info("farm: harvested " + guid + ", the host was told");
        }
        catch (Exception e)
        {
            CoopLog.Once("FarmSync.HarvestPostfix", e);
        }
    }

    // ---------- resync on a scene change ----------

    // Called on every scene load. The guest asks, the host answers with its full plant list.
    public static void OnSceneLoaded()
    {
        try
        {
            if (!Session.IsInLobby || !Session.IsGuest || !GuestSession.InHostWorld) return;
            Session.Send(Session.HostId, Channel, SyncTag, true);
            CoopLog.Log.Info("farm: asked the host for the plant list after the scene change");
        }
        catch (Exception e)
        {
            CoopLog.Once("FarmSync.OnSceneLoaded", e);
        }
    }

    private static void SendState(ulong to)
    {
        GrowingSpot[] all = Resources.FindObjectsOfTypeAll<GrowingSpot>();
        StringBuilder text = new StringBuilder(StateTag);
        int count = 0;
        for (int i = 0; i < all.Length; i++)
        {
            GrowingSpot spot = all[i];
            if (spot == null || spot.gameObject == null || !spot.gameObject.scene.IsValid()) continue;
            string guid = spot.GUID;
            if (string.IsNullOrEmpty(guid) || !spot.HasPlant()) continue;
            int id = IdOf(spot);
            if (id <= 0) continue;
            text.Append(guid).Append('=').Append(id).Append(';');
            count++;
        }
        Session.Send(to, Channel, text.ToString(), true);
        CoopLog.Log.Info("farm: sent a plant list of " + count + " spots to " + to);
    }

    private static int IdOf(GrowingSpot spot)
    {
        if (SavedPlantField == null) return 0;
        ItemReference reference = SavedPlantField.GetValue(spot) as ItemReference;
        return reference == null ? 0 : reference.ID;
    }

    private static void ApplyState(string text)
    {
        Dictionary<string, int> host = new Dictionary<string, int>(StringComparer.Ordinal);
        string body = text.Substring(StateTag.Length);
        string[] entries = body.Split(';');
        for (int i = 0; i < entries.Length; i++)
        {
            string entry = entries[i];
            if (entry.Length == 0) continue;
            int eq = entry.IndexOf('=');
            if (eq <= 0) continue;
            int id;
            if (!int.TryParse(entry.Substring(eq + 1), out id)) continue;
            host[entry.Substring(0, eq)] = id;
        }

        GrowingSpot[] all = Resources.FindObjectsOfTypeAll<GrowingSpot>();
        int added = 0;
        int removed = 0;
        applying = true;
        try
        {
            for (int i = 0; i < all.Length; i++)
            {
                GrowingSpot spot = all[i];
                if (spot == null || spot.gameObject == null || !spot.gameObject.scene.IsValid()) continue;
                string guid = spot.GUID;
                if (string.IsNullOrEmpty(guid)) continue;
                int id;
                bool hostHas = host.TryGetValue(guid, out id);
                bool mineHas = spot.HasPlant();
                if (hostHas && !mineHas)
                {
                    Item item = Resolve(id);
                    if (item == null) continue;
                    spot.AddPlant(item, true, 0);
                    added++;
                }
                else if (!hostHas && mineHas)
                {
                    spot.HarvestPlant(false);
                    removed++;
                }
            }
        }
        finally
        {
            applying = false;
        }
        CoopLog.Log.Info("farm: resync done, " + added + " plant(s) added and " + removed + " removed, the host has " + host.Count);
    }

    // ---------- messages ----------

    public static void Handle(ulong from, string text)
    {
        try
        {
            if (!Session.IsHost || !Session.Peers.Contains(from)) return;
            if (text == null) return;
            if (text.StartsWith(SyncTag, StringComparison.Ordinal))
            {
                SendState(from);
                return;
            }
            if (text.StartsWith(HarvestTag, StringComparison.Ordinal))
            {
                string[] h = text.Substring(HarvestTag.Length).Split('|');
                if (h.Length < 2) return;
                GrowingSpot hs = FindSpot(h[0]);
                if (hs == null) return;
                hs.HarvestPlant(h[1] == "1");
                CoopLog.Log.Info("farm: harvested " + h[0] + " for " + from);
                return;
            }
            if (!text.StartsWith(PlantTag, StringComparison.Ordinal)) return;
            string[] parts = text.Substring(PlantTag.Length).Split('|');
            if (parts.Length < 4) return;
            string guid = parts[0];
            int id;
            int percent;
            if (!int.TryParse(parts[1], out id)) return;
            if (!int.TryParse(parts[3], out percent)) return;
            bool instant = parts[2] == "1";
            GrowingSpot spot = FindSpot(guid);
            if (spot == null)
            {
                CoopLog.Log.Info("farm: the guest planted into " + guid + " but this scene has no such spot");
                return;
            }
            Item item = Resolve(id);
            if (item == null)
            {
                CoopLog.Log.Info("farm: the guest planted item " + id + " and this machine has no such item");
                return;
            }
            spot.AddPlant(item, instant, percent);
            CoopLog.Log.Info("farm: planted item " + id + " into " + guid + " for " + from);
        }
        catch (Exception e)
        {
            CoopLog.Once("FarmSync.Handle", e);
        }
    }

    private static GrowingSpot FindSpot(string guid)
    {
        GrowingSpot[] all = Resources.FindObjectsOfTypeAll<GrowingSpot>();
        for (int i = 0; i < all.Length; i++)
        {
            GrowingSpot spot = all[i];
            if (spot == null) continue;
            if (!string.Equals(spot.GUID, guid, StringComparison.Ordinal)) continue;
            GameObject go = spot.gameObject;
            if (go == null || !go.scene.IsValid()) continue;
            return spot;
        }
        return null;
    }

    private static Item Resolve(int id)
    {
        if (ItemDatabase.instance == null) return null;
        return ItemDatabase.instance.FetchItemByID(id);
    }
}

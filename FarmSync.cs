using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Planting was not synced at all: a guest put a seed into a growing spot, the plant appeared
// on the guest's copy of the world, and the host never saw it. A growing spot carries a GUID,
// so the guest reports what it planted and the host plants the same item into the same spot.
internal static class FarmSync
{
    public const string Channel = "obenseuer.coop.farm";
    private const string PlantTag = "PLANT|";
    private const string HarvestTag = "HARVEST|";

    private static readonly Dictionary<int, Item> items = new Dictionary<int, Item>();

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

    // Runs on the machine that planted. A guest tells the host, the host plants the same item
    // into the same spot, so both worlds carry the plant.
    public static void AddPlantPostfix(GrowingSpot __instance, Item __0, bool __1, int __2)
    {
        try
        {
            if (!Session.IsInLobby || !Session.IsGuest || !GuestSession.InHostWorld) return;
            if (__instance == null || __0 == null) return;
            string guid = __instance.GUID;
            if (string.IsNullOrEmpty(guid)) return;
            string text = PlantTag + guid + "|" + __0.ID + "|" + (__1 ? 1 : 0) + "|" + __2;
            Session.Send(Session.HostId, Channel, text, true);
            CoopLog.Log.Info("farm: planted " + __0.ID + " into " + guid + ", the host was told");
        }
        catch (Exception e)
        {
            CoopLog.Once("FarmSync.Postfix", e);
        }
    }


    // Harvesting only clears the spot (the game destroys the plant object and nulls the two
    // fields), the yield goes to whoever picked it. So the guest harvests locally, keeps the
    // crop, and the host clears the same spot without handing anything out twice.
    public static void HarvestPostfix(GrowingSpot __instance, bool __0)
    {
        try
        {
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
    public static void Handle(ulong from, string text)
    {
        try
        {
            if (!Session.IsHost || !Session.Peers.Contains(from)) return;
            if (text == null) return;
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

    // Growing spots are scene objects with a GUID, so a scan is the only way to find the one
    // the guest means. This runs once per planting, not per frame.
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

    // The game keeps its own item table, the same one the container sync uses.
    private static Item Resolve(int id)
    {
        if (ItemDatabase.instance == null) return null;
        return ItemDatabase.instance.FetchItemByID(id);
    }
}

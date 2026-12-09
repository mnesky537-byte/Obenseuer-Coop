using System;
using HarmonyLib;
using ObenseuerCore;
using UnityEngine;

// The tenement and apartment upgrades live in the world save, so a host upgrade never
// reached the guest. The host broadcasts the completed upgrade and the guest runs the same
// FinishUpgrade(silent) on its own progress object, which applies the game's Update().
internal static class TenementSync
{
    public const string Channel = "tup";
    private const string DoneTag = "DONE|";

    private static bool installed;
    private static bool applying;

    public static bool Install()
    {
        if (installed) return true;
        Harmony harmony = new Harmony(Plugin.PluginGuid + ".tenement");
        try
        {
            var finish = AccessTools.Method(typeof(TenementUpgradeProgress), "FinishUpgrade", new[] { typeof(bool) });
            if (finish == null) throw new MissingMethodException(typeof(TenementUpgradeProgress).Name, "FinishUpgrade");
            harmony.Patch(finish, postfix: new HarmonyMethod(typeof(TenementSync), "FinishPostfix"));
            installed = true;
            CoopLog.Log.Info("coop: tenement upgrade sync installed on TenementUpgradeProgress.FinishUpgrade");
            return true;
        }
        catch (Exception e)
        {
            CoopLog.Once("TenementSync.Install", e);
            try
            {
                harmony.UnpatchSelf();
            }
            catch (Exception)
            {
            }
            return false;
        }
    }

    public static void FinishPostfix(TenementUpgradeProgress __instance, bool silentUpgrade)
    {
        try
        {
            if (applying || __instance == null) return;
            if (!Session.IsInLobby || !Session.IsHost) return;
            if (silentUpgrade) return;
            string text = DoneTag + (__instance.generalUpgrade ? 1 : 0) + "|" + __instance.apartmentNumber;
            Session.SendAll(Channel, text, true);
            CoopLog.Log.Info("coop: tenement upgrade " + (__instance.generalUpgrade ? "general" : "apartment " + __instance.apartmentNumber) + " sent to the guests");
        }
        catch (Exception e)
        {
            CoopLog.Once("TenementSync.FinishPostfix", e);
        }
    }

    public static void Handle(ulong from, string text)
    {
        try
        {
            if (text == null || !text.StartsWith(DoneTag, StringComparison.Ordinal)) return;
            if (!Session.IsInLobby || !Session.IsGuest || !GuestSession.InHostWorld) return;
            if (from != Session.HostId) return;
            string[] f = text.Substring(DoneTag.Length).Split('|');
            if (f.Length != 2) return;
            bool general = f[0] == "1";
            int apartment;
            if (!int.TryParse(f[1], out apartment)) return;
            TenementController controller = TenementController.instance;
            if (controller == null || controller.currentUpgradeProgresses == null)
            {
                CoopLog.Once("TenementSync.noController", "coop: a tenement upgrade arrived but the controller is not loaded");
                return;
            }
            for (int i = 0; i < controller.currentUpgradeProgresses.Count; i++)
            {
                TenementUpgradeProgress progress = controller.currentUpgradeProgresses[i];
                if (progress == null) continue;
                if (progress.generalUpgrade != general) continue;
                if (!general && progress.apartmentNumber != apartment) continue;
                applying = true;
                try
                {
                    progress.FinishUpgrade(true);
                    CoopLog.Log.Info("coop: applied the host tenement upgrade " + (general ? "general" : "apartment " + apartment));
                }
                finally
                {
                    applying = false;
                }
                return;
            }
            CoopLog.Once("TenementSync.notFound", "coop: the host tenement upgrade " + (general ? "general" : "apartment " + apartment) + " has no progress object here");
        }
        catch (Exception e)
        {
            CoopLog.Once("TenementSync.Handle", e);
        }
    }
}

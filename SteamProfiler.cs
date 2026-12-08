using System;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

// Times Steamworks.NET's SteamAPI.RunCallbacks, which every frame goes through
// the native Steam client (and through the SteamFix hook when SpacewarLink is on).
internal static class SteamProfiler
{
    public static double TotalMs;
    public static int Calls;
    private static readonly Stopwatch watch = new Stopwatch();
    private static bool installed;

    public static string Install()
    {
        if (installed) return "already";
        Type t = Type.GetType("Steamworks.SteamAPI, Assembly-CSharp-firstpass");
        if (t == null)
        {
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length; i++)
            {
                t = all[i].GetType("Steamworks.SteamAPI", false);
                if (t != null) break;
            }
        }
        if (t == null) return "SteamAPI type not found";
        MethodInfo m = t.GetMethod("RunCallbacks", Type.EmptyTypes);
        if (m == null) return "RunCallbacks not found";
        Harmony h = new Harmony(Plugin.PluginGuid + ".steamprof");
        h.Patch(m,
            new HarmonyMethod(typeof(SteamProfiler).GetMethod("Prefix", BindingFlags.Public | BindingFlags.Static)),
            new HarmonyMethod(typeof(SteamProfiler).GetMethod("Postfix", BindingFlags.Public | BindingFlags.Static)));
        installed = true;
        return "ok";
    }

    public static void Prefix()
    {
        watch.Restart();
    }

    public static void Postfix()
    {
        watch.Stop();
        TotalMs += watch.Elapsed.TotalMilliseconds;
        Calls++;
    }

    public static void Reset()
    {
        TotalMs = 0.0;
        Calls = 0;
    }
}

using System;
using System.Diagnostics;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

// Two cheap things the Cities: Skylines multi-core mod also does: raise the process priority
// so the Windows scheduler does not park the game behind background work, and look at the
// A* Pathfinding Project that Obenseuer ships - if it is running single threaded, offer to
// switch its pathfinding onto worker threads, which takes path requests off the main thread.
internal static class Boost
{
    private static ConfigEntry<bool> highPriority;
    private static ConfigEntry<bool> astarThreads;
    private static ConfigEntry<bool> runInBackground;
    private static ConfigEntry<float> maxDelta;

    internal static void Bind(ConfigFile config)
    {
        highPriority = config.Bind("Performance", "HighPriority", true,
            "Raises the process priority to High on start, so the scheduler prefers the game over background apps.");
        maxDelta = config.Bind("Performance", "MaxDeltaTime", 0.1f, "Caps the frame time Unity feeds to physics and animation. After a hitch the engine otherwise runs a burst of catch up steps, which turns one slow frame into a long freeze. 0 leaves the game alone.");
        runInBackground = config.Bind("Performance", "RunInBackground", true, "Keeps the game running when the window loses focus. Unity pauses it otherwise, which stalls world loads and drops a guest out of the session.");
        astarThreads = config.Bind("Performance", "AstarMultithreading", false,
            "Experimental: turns on the multithreaded pathfinding of the A* Pathfinding Project the game ships, if it is off. Path requests then run on worker threads instead of the main one.");
    }

    internal static void Install()
    {
        if (highPriority != null && highPriority.Value) Priority();
        if (maxDelta != null && maxDelta.Value > 0f)
        {
            Time.maximumDeltaTime = maxDelta.Value;
            CoopLog.Log.Info("boost: frame time is capped at " + maxDelta.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " s");
        }
        if (runInBackground != null && runInBackground.Value)
        {
            Application.runInBackground = true;
            CoopLog.Log.Info("boost: the game keeps running in the background");
        }
    }

    // A* is not initialised when the plugin wakes up, so the pathfinding part waits for the
    // game to be up and runs once.
    private static bool lateDone;

    internal static void LateInstall()
    {
        if (lateDone) return;
        if (Time.realtimeSinceStartup < 20f) return;
        lateDone = true;
        if (astarThreads != null && astarThreads.Value) Astar();
        else Probe();
    }

    private static void Priority()
    {
        try
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
            CoopLog.Log.Info("boost: process priority set to High");
        }
        catch (Exception e)
        {
            CoopLog.Log.Error("boost: could not raise the process priority: " + e.Message);
        }
    }

    private static void Probe()
    {
        try
        {
            Type astar = Find("Pathfinding.AstarPath");
            if (astar == null) return;
            PropertyInfo active = astar.GetProperty("active", BindingFlags.Public | BindingFlags.Static);
            object instance = active == null ? null : active.GetValue(null, null);
            if (instance == null) return;
            PropertyInfo multi = astar.GetProperty("IsUsingMultithreading", BindingFlags.Public | BindingFlags.Instance);
            bool on = multi != null && (bool)multi.GetValue(instance, null);
            CoopLog.Log.Info("boost: A* pathfinding multithreading is " + (on ? "already on" : "off"));
        }
        catch
        {
        }
    }

    private static void Astar()
    {
        try
        {
            Type astar = Find("Pathfinding.AstarPath");
            if (astar == null)
            {
                CoopLog.Log.Error("boost: A* Pathfinding Project not found");
                return;
            }
            PropertyInfo active = astar.GetProperty("active", BindingFlags.Public | BindingFlags.Static);
            object instance = active == null ? null : active.GetValue(null, null);
            if (instance == null)
            {
                CoopLog.Log.Error("boost: A* pathfinding is not initialised yet");
                return;
            }
            PropertyInfo multi = astar.GetProperty("IsUsingMultithreading", BindingFlags.Public | BindingFlags.Instance);
            if (multi != null && (bool)multi.GetValue(instance, null))
            {
                CoopLog.Log.Info("boost: A* pathfinding is already multithreaded");
                return;
            }
            MethodInfo enable = astar.GetMethod("EnableMultithreading", BindingFlags.Public | BindingFlags.Instance);
            if (enable == null)
            {
                CoopLog.Log.Error("boost: EnableMultithreading not found on AstarPath");
                return;
            }
            enable.Invoke(instance, null);
            CoopLog.Log.Info("boost: A* pathfinding switched to multithreaded");
        }
        catch (Exception e)
        {
            CoopLog.Log.Error("boost: A* multithreading failed: " + (e.InnerException != null ? e.InnerException.Message : e.Message));
        }
    }

    private static Type Find(string name)
    {
        Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < all.Length; i++)
        {
            Type t = all[i].GetType(name, false);
            if (t != null) return t;
        }
        return null;
    }
}

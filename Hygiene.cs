using System;
using BepInEx.Configuration;
using UnityEngine;

// The slow creep that turns 60 FPS into 30 after an hour: Unity never drops an asset it has
// loaded until UnloadUnusedAssets runs, and Mono's heap only grows. Doing both at a scene
// change is free, because the game is loading anyway. The GC ballast raises the collection
// threshold, this keeps the heap from climbing past it.
internal static class Hygiene
{
    private static ConfigEntry<bool> unload;
    private static ConfigEntry<bool> collect;

    internal static void Bind(ConfigFile config)
    {
        unload = config.Bind("Performance", "UnloadOnSceneChange", true,
            "Calls Resources.UnloadUnusedAssets when a scene finishes loading, so textures and meshes from the previous area are actually released. This is what keeps a long session from slowing down.");
        collect = config.Bind("Performance", "CollectOnSceneChange", true,
            "Runs a full garbage collection when a scene finishes loading. Costs a short hitch during a load, and keeps the heap from growing into the ballast over an evening.");
    }

    internal static void OnSceneLoaded(string scene)
    {
        try
        {
            if (unload != null && unload.Value) Resources.UnloadUnusedAssets();
            if (collect == null || !collect.Value) return;
            long before = GC.GetTotalMemory(false);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long after = GC.GetTotalMemory(false);
            CoopLog.Log.Info("hygiene: " + (scene == null ? "scene" : scene) + " loaded, heap "
                + (before >> 20) + " -> " + (after >> 20) + " MB, gc runs " + GC.CollectionCount(0));
        }
        catch (Exception e)
        {
            CoopLog.Once("Hygiene.OnSceneLoaded", e);
        }
    }
}

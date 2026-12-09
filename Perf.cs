using System;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;

// Global pacing for the co-op sync. Every periodic interval in the mod goes through
// Scale(), so a single config value trades CPU time for coarser updates without touching
// the code of each system. Frame() also prints a plain FPS line so a settings change can
// be compared by numbers instead of by eye.
internal static class Perf
{
    private static ConfigEntry<float> syncScale;
    private static ConfigEntry<float> fixedDelta;
    private static ConfigEntry<float> logEvery;
    private static ConfigEntry<bool> hideOthers;
    private static ConfigEntry<string> otherModel;

    private static float nextLog;
    private static float nextBackground;
    private static bool backgroundLogged;
    private static float lastAt;
    private static int frames;
    private static float sum;
    private static float max;

    internal static void Bind(ConfigFile config)
    {
        syncScale = config.Bind("Performance", "SyncScale", 2f,
            "Multiplies every co-op sync interval. 1 = stock. 2 = twice as rare (less CPU, coarser sync). 0.5 = twice as often.");
        fixedDelta = config.Bind("Performance", "FixedDeltaTime", 0f,
            "Experimental: 0 leaves the game alone. 0.0333 runs physics at 30 Hz instead of 50 Hz, which frees main thread time but makes physics a little less precise.");
        logEvery = config.Bind("Performance", "PerfLogSeconds", 60f,
            "Writes a line with frames, average frame time, FPS and the worst frame to the co-op log every N seconds. 0 turns it off.");
        hideOthers = config.Bind("Performance", "HideOtherPlayers", false,
            "Old switch: true is the same as OtherPlayerModel = none. Kept so an existing config keeps working.");
        otherModel = config.Bind("Performance", "OtherPlayerModel", "box",
            "How the other players are drawn: full = the game's character model with its animator, box = one unlit cube with no animator and no shadows, none = nothing at all (position is still tracked, F5 teleport and the map keep working).");
        ApplyFixedDelta();
    }

    // "full" keeps the real character, "box" is a single cube, "none" draws nothing.
    internal static string OtherModel
    {
        get
        {
            if (hideOthers != null && hideOthers.Value) return "none";
            if (otherModel == null) return "full";
            string value = otherModel.Value;
            if (string.IsNullOrEmpty(value)) return "full";
            value = value.Trim().ToLowerInvariant();
            if (value == "box" || value == "none" || value == "full") return value;
            return "full";
        }
    }

    internal static bool NoBody
    {
        get { return OtherModel == "none"; }
    }

    internal static bool BoxModel
    {
        get { return OtherModel == "box"; }
    }

    internal static bool NeedsPoses
    {
        get { return OtherModel == "full"; }
    }

    internal static float Scale(float interval)
    {
        if (syncScale == null) return interval;
        float scale = syncScale.Value;
        if (scale < 0.1f) return interval;
        return interval * scale;
    }

    internal static void ApplyFixedDelta()
    {
        if (fixedDelta == null) return;
        float value = fixedDelta.Value;
        if (value > 0f) Time.fixedDeltaTime = value;
    }

    internal static void Frame()
    {
        if (logEvery == null) return;
        float every = logEvery.Value;
        if (every <= 0f) return;

        float now = Time.realtimeSinceStartup;
        // The game turns runInBackground back off when it applies its own display settings,
        // so it is re-asserted here instead of once at startup.
        if (now >= nextBackground)
        {
            nextBackground = now + 5f;
            if (!Application.runInBackground)
            {
                Application.runInBackground = true;
                if (!backgroundLogged)
                {
                    backgroundLogged = true;
                    CoopLog.Log.Info("boost: the game had switched background running off, it is on again");
                }
            }
        }
        float dt = lastAt <= 0f ? 0f : now - lastAt;
        lastAt = now;
        if (dt > 0f)
        {
            frames++;
            sum += dt;
            if (dt > max) max = dt;
        }
        if (nextLog <= 0f)
        {
            nextLog = now + every;
            return;
        }
        if (now < nextLog) return;
        nextLog = now + every;

        float avg = frames > 0 ? sum / frames : 0f;
        string fps = avg > 0f ? (1f / avg).ToString("0.0", CultureInfo.InvariantCulture) : "0";
        CoopLog.Log.Info("[perf] frames " + frames
            + ", avg " + (avg * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms (" + fps + " fps)"
            + ", max " + (max * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms"
            + ", scale " + (syncScale == null ? "1" : syncScale.Value.ToString("0.##", CultureInfo.InvariantCulture))
            + ", heap " + (GC.GetTotalMemory(false) >> 20) + " MB, gc " + GC.CollectionCount(0)
            + ", scene " + (GameRefs.AreaId == null ? "none" : GameRefs.AreaId));
        frames = 0;
        sum = 0f;
        max = 0f;
    }
}

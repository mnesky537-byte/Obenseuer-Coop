using System;
using System.Collections.Generic;
using BepInEx.Configuration;

// What a guest is allowed to do on their own. Everything here is a deliberate loosening of
// the stock gates, so each knob is documented with what it costs. Defaults keep the stock
// behaviour except the two the playtest asked for: the dialogue fallback (an NPC that never
// answers the host request should still talk) and the toilet, which the guard refused.
internal static class GuestRules
{
    private static ConfigEntry<bool> allowConsole;
    private static ConfigEntry<bool> dialogueFallback;
    private static ConfigEntry<bool> localCleanup;
    private static ConfigEntry<bool> allowTheft;
    private static ConfigEntry<bool> allowNpcTrade;
    private static ConfigEntry<bool> allowRefusedInteract;
    private static ConfigEntry<string> localInteract;
    private static HashSet<string> localTypes = new HashSet<string>(StringComparer.Ordinal);

    internal static void Bind(ConfigFile config)
    {
        allowConsole = config.Bind("Guest", "AllowConsole", false,
            "Lets a guest use the developer console. Off by default: console commands are not synced and can change the host's world behind their back.");
        dialogueFallback = config.Bind("Guest", "DialogueFallback", true,
            "When the host does not answer a talk request, the guest talks to the NPC locally instead of being refused. The dialogue runs only on the guest, the host does not see it.");
        allowRefusedInteract = config.Bind("Guest", "AllowRefusedInteract", true, "Lets a guest use interactables the mod has no sync for instead of refusing them with 'Not shared in co-op yet'. The action runs only on the guest machine, and the type is written to the log so the missing syncs are visible.");
        allowNpcTrade = config.Bind("Guest", "AllowNpcTrade", true, "Lets a guest trade with an NPC trader locally. The trader inventory comes from the host world copy, so the guest gets the goods, but the host does not see the money change.");
        allowTheft = config.Bind("Guest", "AllowTheft", true, "Host side: lets a guest take items out of a container the game marks as owned (theft), instead of the host refusing it with 'the owner does not allow it'.");
        localCleanup = config.Bind("Guest", "LocalCleanup", false,
            "Lets a guest pick up collectibles and trash without waiting for the host. The pickup is then not synced: the item stays for the host. Off by default.");
        localInteract = config.Bind("Guest", "LocalInteract", "Toilet,ToiletBucket",
            "Interactable types the guard lets a guest use locally, comma separated. The toilet lid lives here because it is local state and the guard refused it.");
        Parse();
    }

    internal static bool AllowConsole
    {
        get { return allowConsole != null && allowConsole.Value; }
    }

    internal static bool DialogueFallback
    {
        get { return dialogueFallback != null && dialogueFallback.Value; }
    }

    internal static bool LocalCleanup
    {
        get { return localCleanup != null && localCleanup.Value; }
    }

    internal static bool AllowTheft
    {
        get { return allowTheft == null || allowTheft.Value; }
    }

    internal static bool AllowNpcTrade
    {
        get { return allowNpcTrade == null || allowNpcTrade.Value; }
    }

    internal static bool AllowRefusedInteract
    {
        get { return allowRefusedInteract == null || allowRefusedInteract.Value; }
    }

    internal static bool AllowsLocal(string typeName)
    {
        return typeName != null && localTypes.Contains(typeName);
    }

    private static void Parse()
    {
        localTypes = new HashSet<string>(StringComparer.Ordinal);
        if (localInteract == null) return;
        string raw = localInteract.Value;
        if (string.IsNullOrEmpty(raw)) return;
        string[] parts = raw.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string name = parts[i].Trim();
            if (name.Length > 0) localTypes.Add(name);
        }
    }
}

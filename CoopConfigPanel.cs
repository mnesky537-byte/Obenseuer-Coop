using System;
using System.Globalization;
using BepInEx.Configuration;
using ObenseuerCore;
using UnityEngine;

internal static class CoopConfigPanel
{
    private const float Width = 430f;
    private const float MinScale = 0.8f;
    private const float MaxScale = 1.4f;
    private const float Pad = 14f;
    private const float RowHeight = 30f;
    private const float HeaderHeight = 52f;
    private const float FooterHeight = 28f;
    private const float ToggleWidth = 76f;
    private const float StepButton = 26f;
    private const float StepValue = 64f;
    private const float Margin = 22f;
    private const float SavedSeconds = 2f;
    private const int Rows = 8;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly Color Ink = new Color(0.91f, 0.894f, 0.855f, 1f);
    private static readonly Color InkDim = new Color(0.604f, 0.604f, 0.604f, 1f);
    private static readonly Color PanelFill = new Color(0.063f, 0.063f, 0.063f, 0.97f);
    private static readonly Color FrameFill = new Color(0.165f, 0.165f, 0.165f, 0.99f);
    private static readonly Color AmberLine = new Color(0.69f, 0.478f, 0.11f, 1f);
    private static readonly Color AmberLit = new Color(0.851f, 0.604f, 0.169f, 1f);
    private static readonly GUIContent Title = new GUIContent("CO-OP CONFIG");

    private static float styleScale = -1f;
    private static GUIStyle title;
    private static GUIStyle hint;
    private static GUIStyle rowLabel;
    private static GUIStyle value;
    private static GUIStyle toggleOn;
    private static GUIStyle toggleOff;
    private static GUIStyle step;
    private static GUIStyle stepValue;
    private static GUIStyle tipText;
    private static float savedAt;
    private static string savedWhat = "";
    private static string hoverTip;

    public static void Draw()
    {
        try
        {
            DrawInner();
        }
        catch (Exception e)
        {
            CoopLog.Once("CoopConfigPanel.Draw", e);
        }
    }

    private static void DrawInner()
    {
        float s = Mathf.Clamp(Screen.height / 1080f, MinScale, MaxScale);
        Styles(s);
        float width = Width * s;
        float height = (HeaderHeight + FooterHeight + Rows * RowHeight) * s + Pad * s;
        Rect card = new Rect(Margin * s, Margin * s, width, height);
        CoopPlayersPanel.Fill(new Rect(card.x - 1f, card.y - 1f, card.width + 2f, card.height + 2f), FrameFill);
        CoopPlayersPanel.DrawBox(card, PanelFill);
        CoopPlayersPanel.Fill(new Rect(card.x + 10f * s, card.y + 1f, card.width - 20f * s, 3f * s), AmberLine);
        GUI.Label(new Rect(card.x + Pad * s, card.y + 8f * s, card.width - 2f * Pad * s, 26f * s), Title, title);
        GUI.Label(new Rect(card.x + Pad * s, card.y + 32f * s, card.width - 2f * Pad * s, 16f * s), "Esc closes the pause menu", hint);
        int row = 0;
        hoverTip = null;
        ToggleRow(card, s, row++, "Send look", Plugin.SendLookEntry, OnSendLook,
            "Sends your character's look, clothes and face to the other players. A look received from another player is always applied to their puppet.");
        TimerRow(card, s, row++);
        ToggleRow(card, s, row++, "Players on map", CoopMap.ShowEntry, null,
            "Draws the other players on the game's map. The host is shown in gold.");
        StepRow(card, s, row++, "Clock snap, min (guest)", Plugin.ClockSnapEntry, 1f, 1f, 60f, "0", OnClockSnap,
            "Guest only. A drift from the host's clock above this many game minutes jumps straight to the host's time.");
        StepRow(card, s, row++, "Clock smooth, s (guest)", Plugin.ClockSmoothEntry, 0.5f, 0f, 10f, "0.0", OnClockSmooth,
            "Guest only. How quickly a smaller clock drift is smoothed out toward the host's time.");
        ToggleRow(card, s, row++, "Mirror puppet", Plugin.MirrorPuppetEntry, null,
            "Solo test. Spawns a puppet of your character two metres in front of you, with your look.");
        ToggleRow(card, s, row++, "Debug lines", CoopDebug.EnabledEntry, null,
            "Writes the co-op diagnostic lines to the log. F10 flips it in game as well.");
        ToggleRow(card, s, row++, "Debug verbose", CoopDebug.VerboseEntry, null,
            "Adds the per-event detail lines on top of the summaries: payload bodies and per-peer rows.");
        DrawFooter(card, s);
        if (hoverTip != null) DrawTip(s);
    }

    private static void DrawTip(float s)
    {
        float width = 330f * s;
        float height = tipText.CalcHeight(new GUIContent(hoverTip), width - 16f * s) + 12f * s;
        Vector2 mouse = Event.current.mousePosition;
        float x = Mathf.Min(mouse.x + 18f * s, Screen.width - width - 8f * s);
        float y = Mathf.Min(mouse.y + 18f * s, Screen.height - height - 8f * s);
        Rect r = new Rect(x, y, width, height);
        CoopPlayersPanel.Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), FrameFill);
        CoopPlayersPanel.DrawBox(r, PanelFill);
        CoopPlayersPanel.Fill(new Rect(r.x + 8f * s, r.y + 1f, r.width - 16f * s, 2f * s), AmberLine);
        GUI.Label(new Rect(r.x + 8f * s, r.y + 6f * s, r.width - 16f * s, r.height - 12f * s), hoverTip, tipText);
    }

    private static void TimerRow(Rect card, float s, int index)
    {
        Rect row = RowRect(card, index, s);
        if (row.Contains(Event.current.mousePosition)) hoverTip = "Scales timed gameplay: tenement and apartment upgrades, station crafting, furniture blueprints and plant growth. The host's value applies to the whole lobby.";
        bool guest = Session.IsInLobby && !Session.IsHost;
        GUI.Label(new Rect(row.x, row.y, row.width - 130f * s, row.height), guest ? "Timer speed (host)" : "Timer speed", rowLabel);
        if (guest)
        {
            GUI.Label(new Rect(row.xMax - 130f * s, row.y, 130f * s, row.height), "x" + TimerScale.Factor.ToString("0.###", Inv), value);
            return;
        }
        ConfigEntry<float> entry = TimerScale.SpeedEntry;
        if (entry == null) return;
        float current = entry.Value;
        float stepSize = current < 10f ? 0.25f : (current < 100f ? 1f : 10f);
        int dir = Stepper(row, s, "x" + current.ToString("0.##", Inv));
        if (dir == 0) return;
        float next = Mathf.Clamp(current + dir * stepSize, 1f, 1000f);
        entry.Value = next;
        Saved("Timer speed x" + next.ToString("0.##", Inv));
        CoopLog.Log.Info("coop: config TimerSpeed = " + next.ToString("0.###", Inv));
    }

    private static void ToggleRow(Rect card, float s, int index, string label, ConfigEntry<bool> entry, Action<bool> apply, string tip)
    {
        if (entry == null) return;
        Rect row = RowRect(card, index, s);
        if (row.Contains(Event.current.mousePosition)) hoverTip = tip;
        GUI.Label(new Rect(row.x, row.y, row.width - ToggleWidth * s - 8f * s, row.height), label, rowLabel);
        Rect button = new Rect(row.xMax - ToggleWidth * s, row.y + 3f * s, ToggleWidth * s, row.height - 6f * s);
        bool current = entry.Value;
        if (!GUI.Button(button, current ? "On" : "Off", current ? toggleOn : toggleOff)) return;
        current = !current;
        entry.Value = current;
        if (apply != null) apply(current);
        Saved(label + " " + (current ? "on" : "off"));
        CoopLog.Log.Info("coop: config " + label + " = " + (current ? "on" : "off"));
    }

    private static void StepRow(Rect card, float s, int index, string label, ConfigEntry<float> entry, float stepSize, float min, float max, string format, Action<float> apply, string tip)
    {
        if (entry == null) return;
        Rect row = RowRect(card, index, s);
        if (row.Contains(Event.current.mousePosition)) hoverTip = tip;
        GUI.Label(new Rect(row.x, row.y, row.width - 130f * s, row.height), label, rowLabel);
        float current = entry.Value;
        int dir = Stepper(row, s, current.ToString(format, Inv));
        if (dir == 0) return;
        float next = Mathf.Clamp(current + dir * stepSize, min, max);
        entry.Value = next;
        if (apply != null) apply(next);
        Saved(label + " " + next.ToString(format, Inv));
        CoopLog.Log.Info("coop: config " + label + " = " + next.ToString(format, Inv));
    }

    private static int Stepper(Rect row, float s, string text)
    {
        float width = (StepButton * 2f + StepValue) * s;
        Rect r = new Rect(row.xMax - width, row.y + 3f * s, width, row.height - 6f * s);
        float buttonWidth = StepButton * s;
        Rect minus = new Rect(r.x, r.y, buttonWidth, r.height);
        Rect plus = new Rect(r.xMax - buttonWidth, r.y, buttonWidth, r.height);
        Rect middle = new Rect(minus.xMax + 2f * s, r.y, r.width - 2f * buttonWidth - 4f * s, r.height);
        if (GUI.Button(minus, "-", step)) return -1;
        GUI.Label(middle, text, stepValue);
        if (GUI.Button(plus, "+", step)) return 1;
        return 0;
    }

    private static Rect RowRect(Rect card, int index, float s)
    {
        return new Rect(card.x + Pad * s, card.y + (HeaderHeight + index * RowHeight) * s, card.width - 2f * Pad * s, RowHeight * s);
    }

    private static void DrawFooter(Rect card, float s)
    {
        Rect r = new Rect(card.x + Pad * s, card.yMax - FooterHeight * s, card.width - 2f * Pad * s, FooterHeight * s);
        string text = Time.unscaledTime < savedAt ? "Saved: " + savedWhat : "Changes apply at once and are saved to obenseuer.coop.cfg";
        GUI.Label(r, text, hint);
    }

    private static void Saved(string what)
    {
        savedAt = Time.unscaledTime + SavedSeconds;
        savedWhat = what;
    }

    private static void OnSendLook(bool value)
    {
        AppearanceSync.Enabled = value;
    }

    private static void OnClockSnap(float value)
    {
        WorldSync.SnapMinutes = value;
    }

    private static void OnClockSmooth(float value)
    {
        WorldSync.SmoothSeconds = value;
    }

    private static void Styles(float s)
    {
        if (title != null && Mathf.Approximately(styleScale, s)) return;
        styleScale = s;
        title = Skin(18f * s, FontStyle.Bold, AmberLit, TextAnchor.UpperLeft);
        hint = Skin(12f * s, FontStyle.Normal, InkDim, TextAnchor.MiddleLeft);
        rowLabel = Skin(14f * s, FontStyle.Normal, Ink, TextAnchor.MiddleLeft);
        rowLabel.clipping = TextClipping.Clip;
        value = Skin(14f * s, FontStyle.Bold, Ink, TextAnchor.MiddleCenter);
        stepValue = Skin(14f * s, FontStyle.Bold, Ink, TextAnchor.MiddleCenter);
        toggleOn = ButtonSkin(14f * s, AmberLit);
        toggleOff = ButtonSkin(14f * s, InkDim);
        step = ButtonSkin(16f * s, Ink);
        tipText = Skin(12f * s, FontStyle.Normal, Ink, TextAnchor.UpperLeft);
        tipText.wordWrap = true;
    }

    private static GUIStyle Skin(float size, FontStyle style, Color color, TextAnchor anchor)
    {
        GUIStyle result = new GUIStyle(GUI.skin.label);
        result.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
        result.fontStyle = style;
        result.alignment = anchor;
        result.normal.textColor = color;
        return result;
    }

    private static GUIStyle ButtonSkin(float size, Color color)
    {
        GUIStyle result = new GUIStyle(GUI.skin.button);
        result.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
        result.normal.textColor = color;
        result.hover.textColor = color;
        result.active.textColor = color;
        return result;
    }
}

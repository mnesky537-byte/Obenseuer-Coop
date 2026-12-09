using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using ObenseuerCore;
using PixelCrushers.DialogueSystem;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

internal static class DialogLines
{
    public const string Channel = "dlg";

    private const float NpcHead = 1.7f;
    private const float PlayerHead = 1.6f;
    private const float ScreenGap = 75f;
    private const float LineFontSize = 24f;
    private const float LineWidth = 560f;
    private const float MaxDistance = 10f;
    private const float NearDistance = 3f;
    private const float MinScale = 0.3f;
    private const int MaxText = 280;
    private const int MaxLines = 8;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly Color TextColor = Color.white;
    private static readonly Dictionary<string, Line> lines = new Dictionary<string, Line>();
    private static readonly List<string> stale = new List<string>();
    private static TMP_FontAsset font;
    private static bool fontTried;
    private static Canvas canvas;
    private static string localKey;
    private static bool installed;

    private sealed class Line
    {
        public GameObject Go;
        public TextMeshProUGUI Text;
        public string Key;
        public Transform Target;
        public Transform HeadBone;
        public Transform LookAt;
        public SkinnedMeshRenderer[] Skins;
        public Vector3 Position;
        public float Head;
        public float At;
    }

    public static bool Install()
    {
        if (installed) return true;
        Harmony harmony = new Harmony(Plugin.PluginGuid + ".dlg");
        try
        {
            MethodInfo show = AccessTools.Method(typeof(StandardDialogueUI), "ShowSubtitle", new Type[] { typeof(Subtitle) });
            MethodInfo hide = AccessTools.Method(typeof(StandardDialogueUI), "HideSubtitle", new Type[] { typeof(Subtitle) });
            MethodInfo click = AccessTools.Method(typeof(AbstractDialogueUI), "OnClick", new Type[] { typeof(object) });
            if (show == null || hide == null || click == null) throw new MissingMethodException("the dialogue UI methods were not found");
            harmony.Patch(show, postfix: new HarmonyMethod(typeof(DialogLines), "ShowPostfix"));
            harmony.Patch(hide, postfix: new HarmonyMethod(typeof(DialogLines), "HidePostfix"));
            harmony.Patch(click, prefix: new HarmonyMethod(typeof(DialogLines), "ClickPrefix"));
            installed = true;
            CoopLog.Log.Info("coop: dialogue lines installed on StandardDialogueUI.ShowSubtitle, HideSubtitle and AbstractDialogueUI.OnClick");
            return true;
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.Install", e);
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

    public static void ShowPostfix(Subtitle subtitle)
    {
        try
        {
            if (subtitle == null || subtitle.formattedText == null) return;
            string text = Clean(subtitle.formattedText.text);
            if (text.Length == 0) return;
            bool player = subtitle.speakerInfo != null && subtitle.speakerInfo.isPlayer;
            InteractableTalk talk = Talk(subtitle);
            string key = talk != null ? TalkWire.NpcKey(talk) : null;
            if (key == null) key = localKey;
            if (key == null) return;
            localKey = key;
            if (player)
            {
                Transform target = GameRefs.LocalPlayer;
                ShowLocal(key, target, Vector3.zero, PlayerHead, text, null, null);
                Broadcast("L|p|" + Area() + "|" + Session.Me + "|" + key + "|" + text);
                CoopLog.Log.Info("dlg: player line " + text);
            }
            else
            {
                Transform target = subtitle.speakerInfo != null && subtitle.speakerInfo.transform != null ? subtitle.speakerInfo.transform : null;
                if (target == null && talk != null) target = talk.transform;
                Transform look = talk != null ? talk.transform : target;
                Vector3 pos = target != null ? target.position : Vector3.zero;
                ShowLocal(key, target, pos, NpcHead, text, look, talk != null ? talk.lookAtTarget : null);
                Broadcast("L|n|" + Area() + "|" + key + "|" + Pos(pos) + "|" + text);
                CoopLog.Log.Info("dlg: npc line " + text);
            }
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.Show", e);
        }
    }

    public static void HidePostfix(Subtitle subtitle)
    {
        try
        {
            string key = localKey;
            if (key == null) return;
            ClearLocal(key);
            Broadcast("X|" + key);
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.Hide", e);
        }
    }

    public static void ClickPrefix(object data)
    {
        try
        {
            Response response = data as Response;
            if (response == null || response.formattedText == null) return;
            string text = Clean(response.formattedText.text);
            if (text.Length == 0) return;
            if (text.Length >= 2 && text[0] == '(' && text[text.Length - 1] == ')') return;
            string key = localKey;
            if (key == null && DialogueController.instance != null && DialogueController.instance.currentInteractableTalk != null)
            {
                key = TalkWire.NpcKey(DialogueController.instance.currentInteractableTalk);
            }
            if (key == null) return;
            localKey = key;
            Transform target = GameRefs.LocalPlayer;
            ShowLocal(key, target, Vector3.zero, PlayerHead, text, null, null);
            Broadcast("L|p|" + Area() + "|" + Session.Me + "|" + key + "|" + text);
            CoopLog.Log.Info("dlg: reply " + text);
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.Click", e);
        }
    }

    public static void Handle(ulong from, string payload)
    {
        try
        {
            if (payload == null || payload.Length > 512) return;
            if (Session.IsHost && from != Session.Me)
            {
                foreach (ulong peer in Session.Peers)
                {
                    if (peer != from) Session.Send(peer, Channel, payload, true);
                }
            }
            string[] f = payload.Split('|');
            if (f.Length == 2 && f[0] == "X")
            {
                ClearLocal(f[1]);
                return;
            }
            if (f.Length != 6 || f[0] != "L") return;
            string area = f[2];
            if (area != Area()) return;
            string key = f[3];
            string text = f[5];
            if (text.Length == 0) return;
            if (f[1] == "n")
            {
                Vector3 pos = ParsePos(f[4]);
                InteractableTalk talk = FindTalk(key);
                ShowLocal(key, talk != null ? talk.transform : null, pos, NpcHead, text, talk != null ? talk.transform : null, talk != null ? talk.lookAtTarget : null);
            }
            else if (f[1] == "p")
            {
                ulong peer;
                if (!ulong.TryParse(f[3], NumberStyles.None, Inv, out peer)) return;
                Vector3 pos;
                if (PeerPos(peer, out pos)) ShowLocal(key, null, pos, PlayerHead, text, null, null);
            }
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.Handle", e);
        }
    }

    public static void Tick()
    {
        try
        {
            if (lines.Count > 0)
            {
                Camera cam = Camera.main;
                stale.Clear();
                foreach (KeyValuePair<string, Line> pair in lines)
                {
                    Line line = pair.Value;
                    if (line.Go == null || line.Text == null)
                    {
                        stale.Add(pair.Key);
                        continue;
                    }
                    Vector3 screen;
                    float factor;
                    bool centered = line.Key != null && line.Key == localKey && Active();
                    if (centered)
                    {
                        screen = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
                        factor = 1f;
                    }
                    else
                    {
                        Vector3 world = Anchor(line);
                        if (cam == null)
                        {
                            line.Text.enabled = false;
                            stale.Add(pair.Key);
                            continue;
                        }
                        float distance = Vector3.Distance(cam.transform.position, world);
                        if (distance > MaxDistance)
                        {
                            line.Text.enabled = false;
                            stale.Add(pair.Key);
                            continue;
                        }
                        screen = cam.WorldToScreenPoint(world);
                        if (screen.z <= 0f)
                        {
                            line.Text.enabled = false;
                            continue;
                        }
                        factor = distance <= NearDistance ? 1f : Mathf.Clamp(NearDistance / distance, MinScale, 1f);
                    }
                    float scale = Screen.height / 1080f;
                    line.Text.rectTransform.localScale = Vector3.one * factor;
                    float halfWidth = line.Text.rectTransform.sizeDelta.x * 0.5f * factor;
                    float halfHeight = line.Text.rectTransform.sizeDelta.y * 0.5f * factor;
                    screen.y += halfHeight + ScreenGap * scale;
                    screen.x = Mathf.Clamp(screen.x, halfWidth + 8f, Screen.width - halfWidth - 8f);
                    screen.y = Mathf.Clamp(screen.y, halfHeight + 8f, Screen.height - halfHeight - 8f);
                    line.Text.enabled = true;
                    line.Text.rectTransform.position = screen;
                }
                for (int i = 0; i < stale.Count; i++) ClearLocal(stale[i]);
            }
            if (localKey != null && !Active())
            {
                ClearLocal(localKey);
                Broadcast("X|" + localKey);
                localKey = null;
            }
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.Tick", e);
        }
    }

    public static void OnSceneChanged()
    {
        try
        {
            List<string> keys = new List<string>(lines.Keys);
            for (int i = 0; i < keys.Count; i++) ClearLocal(keys[i]);
            localKey = null;
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.OnSceneChanged", e);
        }
    }

    private static void ShowLocal(string key, Transform target, Vector3 pos, float head, string text, Transform headSource, Transform lookAt)
    {
        Line line;
        if (lines.TryGetValue(key, out line))
        {
            line.Target = target;
            line.HeadBone = HeadBone(target);
            if (line.HeadBone == null) line.HeadBone = HeadBone(headSource);
            line.Skins = Skins(headSource);
            if (line.Skins == null) line.Skins = Skins(target);
            line.LookAt = lookAt;
            line.Key = key;
            line.Position = pos;
            line.Head = head;
            line.At = Time.unscaledTime;
            if (line.Text != null)
            {
                line.Text.text = text;
                line.Text.enabled = true;
            }
            return;
        }
        if (lines.Count >= MaxLines) RemoveOldest();
        TMP_FontAsset asset = Font();
        if (asset == null) return;
        EnsureCanvas();
        GameObject go = new GameObject("CoopDialogLine", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(canvas.transform, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        float scale = Screen.height / 1080f;
        tmp.font = asset;
        tmp.fontSize = LineFontSize * scale;
        tmp.alignment = TextAlignmentOptions.Bottom;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.rectTransform.sizeDelta = new Vector2(LineWidth * scale, 140f * scale);
        tmp.color = TextColor;
        tmp.raycastTarget = false;
        if (asset.material != null)
        {
            Material outline = new Material(asset.material);
            outline.EnableKeyword("OUTLINE_ON");
            outline.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.18f);
            outline.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
            tmp.fontMaterial = outline;
        }
        tmp.outlineWidth = 0.18f;
        tmp.outlineColor = Color.black;
        tmp.text = text;
        line = new Line();
        line.Go = go;
        line.Text = tmp;
        line.Target = target;
        line.HeadBone = HeadBone(target);
        if (line.HeadBone == null) line.HeadBone = HeadBone(headSource);
        line.Skins = Skins(headSource);
        if (line.Skins == null) line.Skins = Skins(target);
        line.LookAt = lookAt;
        line.Key = key;
        line.Position = pos;
        line.Head = head;
        line.At = Time.unscaledTime;
        lines[key] = line;
    }

    private static void EnsureCanvas()
    {
        if (canvas != null) return;
        GameObject go = new GameObject("CoopDialogCanvas", typeof(RectTransform), typeof(Canvas));
        UnityEngine.Object.DontDestroyOnLoad(go);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
    }

    private static Vector3 Anchor(Line line)
    {
        if (line.LookAt != null) return line.LookAt.position;
        Vector3 p = line.Target != null ? line.Target.position : line.Position;
        if (line.HeadBone != null)
        {
            Vector3 head = line.HeadBone.position;
            float dy = head.y - p.y;
            if (dy >= 0.7f && dy <= 2.2f) return head;
        }
        if (line.Skins != null)
        {
            float top = float.MinValue;
            Vector3 center = Vector3.zero;
            int count = 0;
            for (int i = 0; i < line.Skins.Length; i++)
            {
                SkinnedMeshRenderer skin = line.Skins[i];
                if (skin == null || !skin.enabled || !skin.gameObject.activeInHierarchy) continue;
                Bounds bounds = skin.bounds;
                if (bounds.max.y > top) top = bounds.max.y;
                center += bounds.center;
                count++;
            }
            if (count > 0 && top - p.y >= 0.3f && top - p.y <= 2.2f)
            {
                center /= count;
                return new Vector3(center.x, top, center.z);
            }
        }
        if (line.Target != null) return p + Vector3.up * line.Head;
        return line.Position + Vector3.up * line.Head;
    }

    private static SkinnedMeshRenderer[] Skins(Transform root)
    {
        if (root == null) return null;
        SkinnedMeshRenderer[] found = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        return found != null && found.Length > 0 ? found : null;
    }

    private static Transform HeadBone(Transform target)
    {
        if (target == null) return null;
        try
        {
            Animator animator = target.GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) return head;
            }
        }
        catch (Exception)
        {
        }
        return FindHead(target, 0);
    }

    private static Transform FindHead(Transform root, int depth)
    {
        if (root == null || depth > 8) return null;
        if (string.Equals(root.name, "Head", StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindHead(root.GetChild(i), depth + 1);
            if (found != null) return found;
        }
        return null;
    }

    private static void ClearLocal(string key)
    {
        Line line;
        if (key == null || !lines.TryGetValue(key, out line)) return;
        lines.Remove(key);
        if (line.Go != null) UnityEngine.Object.Destroy(line.Go);
    }

    private static void RemoveOldest()
    {
        string oldest = null;
        float at = float.MaxValue;
        foreach (KeyValuePair<string, Line> pair in lines)
        {
            if (pair.Value.At >= at) continue;
            at = pair.Value.At;
            oldest = pair.Key;
        }
        if (oldest != null) ClearLocal(oldest);
    }

    private static bool Active()
    {
        try
        {
            return DialogueManager.isConversationActive;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static InteractableTalk Talk(Subtitle subtitle)
    {
        if (subtitle != null && subtitle.speakerInfo != null && subtitle.speakerInfo.transform != null)
        {
            InteractableTalk talk = subtitle.speakerInfo.transform.GetComponent<InteractableTalk>();
            if (talk == null) talk = subtitle.speakerInfo.transform.GetComponentInParent<InteractableTalk>();
            if (talk != null) return talk;
        }
        return DialogueController.instance != null ? DialogueController.instance.currentInteractableTalk : null;
    }

    private static InteractableTalk FindTalk(string key)
    {
        try
        {
            InteractableTalk[] all = UnityEngine.Object.FindObjectsByType<InteractableTalk>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (TalkWire.NpcKey(all[i]) == key) return all[i];
            }
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.FindTalk", e);
        }
        return null;
    }

    private static bool PeerPos(ulong peer, out Vector3 pos)
    {
        pos = Vector3.zero;
        List<PresenceRecord> records = Session.Remotes();
        for (int i = 0; i < records.Count; i++)
        {
            if (records[i].Peer != peer || records[i].Area != Area()) continue;
            pos = records[i].Position;
            return true;
        }
        return false;
    }

    private static TMP_FontAsset Font()
    {
        if (font != null) return font;
        if (fontTried) return font;
        fontTried = true;
        try
        {
            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string[] names = { "Erika Ormig.ttf", "ErikaOrmig.ttf", "erika-ormig.ttf" };
            for (int i = 0; i < names.Length; i++)
            {
                string path = Path.Combine(Path.Combine(dir, "fonts"), names[i]);
                if (!File.Exists(path)) path = Path.Combine(dir, names[i]);
                if (!File.Exists(path)) continue;
                font = TMP_FontAsset.CreateFontAsset(path, 0, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                if (font != null)
                {
                    CoopLog.Log.Info("coop: dialogue font loaded from " + path);
                    return font;
                }
            }
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.Font", e);
        }
        try
        {
            if (DialogueController.instance != null)
            {
                TMP_Text text = DialogueController.instance.GetComponentInChildren<TMP_Text>(true);
                if (text != null && text.font != null) font = text.font;
            }
        }
        catch (Exception)
        {
        }
        if (font == null)
        {
            try
            {
                if (Subtitles.instance != null)
                {
                    TMP_Text text = Subtitles.instance.GetComponentInChildren<TMP_Text>(true);
                    if (text != null && text.font != null) font = text.font;
                }
            }
            catch (Exception)
            {
            }
        }
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font != null) CoopLog.Log.Info("coop: dialogue font fallback " + font.name);
        return font;
    }

    private static void Broadcast(string payload)
    {
        try
        {
            if (!Session.IsInLobby) return;
            if (Session.IsHost) Session.SendAll(Channel, payload, true);
            else Session.Send(Session.HostId, Channel, payload, true);
        }
        catch (Exception e)
        {
            CoopLog.Once("DialogLines.Broadcast", e);
        }
    }

    private static string Area()
    {
        string area = GameRefs.AreaId;
        return area == null ? "" : area;
    }

    private static string Pos(Vector3 pos)
    {
        return pos.x.ToString("0.##", Inv) + "," + pos.y.ToString("0.##", Inv) + "," + pos.z.ToString("0.##", Inv);
    }

    private static Vector3 ParsePos(string text)
    {
        Vector3 pos = Vector3.zero;
        if (text == null) return pos;
        string[] parts = text.Split(',');
        if (parts.Length != 3) return pos;
        float x, y, z;
        float.TryParse(parts[0], NumberStyles.Float, Inv, out x);
        float.TryParse(parts[1], NumberStyles.Float, Inv, out y);
        float.TryParse(parts[2], NumberStyles.Float, Inv, out z);
        pos.x = x;
        pos.y = y;
        pos.z = z;
        return pos;
    }

    private static string Clean(string text)
    {
        if (text == null) return "";
        System.Text.StringBuilder sb = new System.Text.StringBuilder(text.Length);
        bool tag = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\')
            {
                i++;
                continue;
            }
            if (c == '<')
            {
                tag = true;
                continue;
            }
            if (c == '>')
            {
                tag = false;
                continue;
            }
            if (tag) continue;
            if (c == '|') c = '/';
            if (c == '\r' || c == '\n') c = ' ';
            sb.Append(c);
        }
        string plain = sb.ToString().Trim();
        return plain.Length > MaxText ? plain.Substring(0, MaxText) : plain;
    }
}

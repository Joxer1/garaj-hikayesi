using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DealerUI : MonoBehaviour
{
    public sealed class Option
    {
        public readonly string Text;
        public readonly Action Run;
        public readonly bool Enabled;
        public readonly string Detail;

        public Option(string text, Action run, bool enabled = true, string detail = null)
        {
            Text = text ?? "";
            Run = run;
            Enabled = enabled && run != null;
            Detail = detail;
        }
    }

    private enum View { Title, Game, Pause, Panel, Help, ConfirmNew }
    private enum Tone { Neutral, Accent, Quiet }
    private static readonly Color Ink = new Color32(12, 18, 22, 253);
    private static readonly Color Paper = new Color32(23, 34, 41, 252);
    private static readonly Color Soft = new Color32(177, 193, 201, 255);
    private static readonly Color White = new Color32(245, 249, 250, 255);
    private static readonly Color Accent = new Color32(238, 193, 101, 255);
    private static readonly Color Rule = new Color32(59, 77, 87, 255);
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly string[] DefaultHelp = {
        "W A S D   /   Hareket ve sürüş", "FARE   /   Etrafa bak",
        "E   /   Etkileşim, araca bin veya in", "SHIFT   /   Koş",
        "SPACE   /   Zıpla veya el frenini çek", "C   /   Sürüş kamerasını değiştir",
        "ESC   /   Duraklat veya geri dön", "↑ ↓  /  ENTER   /   Menüde seç"
    };

    private readonly List<Option> entries = new List<Option>();
    private readonly Dictionary<int, GUIStyle> labelStyles = new Dictionary<int, GUIStyle>();
    private View view = View.Title, helpReturn = View.Title;
    private Action start, resumeSaved, saveAndTitle;
    private Func<bool> hasSave;
    private Vector2 scroll;
    private string heading = "", body = "", objective = "", prompt = "", toast = "";
    private string[] helpRows = DefaultHelp;
    private string cashLabel = "$0", dayLabel = "01";
    private int cashValue, dayValue = 1, focus;
    private float toastUntil;
    private bool keyboardFocus;

    public bool BlocksControls { get { return view != View.Game; } }

    public void Configure(Action start, Action resumeSaved, Action saveAndTitle, Func<bool> hasSave)
    {
        this.start = start;
        this.resumeSaved = resumeSaved;
        this.saveAndTitle = saveAndTitle;
        this.hasSave = hasSave;
        ShowTitle();
    }

    public void SetControls(params string[] rows)
    {
        helpRows = rows == null || rows.Length == 0 ? DefaultHelp : (string[])rows.Clone();
    }

    public void ShowTitle() { Enter(View.Title); }
    public void ShowGame() { Enter(View.Game); }
    public void ShowPause() { Enter(View.Pause); }
    public void ShowPanel(string heading, string body, IEnumerable<Option> options)
    {
        this.heading = heading ?? "";
        this.body = body ?? "";
        entries.Clear();
        if (options != null)
            foreach (Option option in options)
                if (option != null) entries.Add(option);
        Enter(View.Panel);
    }

    public void SetHud(int cash, int day, string objective, string prompt)
    {
        if (cash != cashValue)
        {
            cashValue = cash;
            cashLabel = "$" + cash.ToString("N0", Turkish);
        }
        if (day != dayValue)
        {
            dayValue = day;
            dayLabel = day.ToString("00", Turkish);
        }
        this.objective = objective ?? "";
        this.prompt = prompt ?? "";
    }

    public void Toast(string text, float seconds = 3f)
    {
        toast = text ?? "";
        toastUntil = Time.unscaledTime + Mathf.Max(0f, seconds);
    }

    private void Awake() { ApplyCursor(); }
    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Enter(View next)
    {
        view = next;
        focus = 0;
        keyboardFocus = false;
        scroll = Vector2.zero;
        ApplyCursor();
    }

    private void ApplyCursor()
    {
        Cursor.lockState = BlocksControls ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = BlocksControls;
    }

    private void WhenGameReceivesFocus()
    {
        if (Application.isFocused) ApplyCursor();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            switch (view)
            {
                case View.Game: ShowPause(); break;
                case View.Pause:
                case View.Panel: ShowGame(); break;
                case View.Help: Enter(helpReturn); break;
                case View.ConfirmNew: ShowTitle(); break;
            }
        }
        else if (view == View.Game && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
        {
            WhenGameReceivesFocus();
        }
    }

    private bool CanLoad() { return resumeSaved != null && hasSave != null && hasSave(); }
    private void StartClicked()
    {
        if (CanLoad()) Enter(View.ConfirmNew);
        else if (start != null) start();
    }
    private void HelpClicked()
    {
        helpReturn = view;
        Enter(View.Help);
    }

    private void OnGUI()
    {
        Matrix4x4 oldMatrix = GUI.matrix;
        int oldDepth = GUI.depth;
        Color oldColor = GUI.color;
        bool oldEnabled = GUI.enabled;
        float scale = Mathf.Clamp(Mathf.Min(Screen.width / 960f, Screen.height / 540f), .35f, 1.8f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        GUI.depth = -30;
        GUI.color = Color.white;
        float w = Screen.width / scale, h = Screen.height / scale;
        Action next = null;

        try
        {
            switch (view)
            {
                case View.Title: next = Title(w, h); break;
                case View.Game: Hud(w, h); break;
                case View.Pause: next = Pause(w, h); break;
                case View.Panel: next = Panel(w, h); break;
                case View.Help: next = Help(w, h); break;
                case View.ConfirmNew: next = ConfirmNew(w, h); break;
            }
            if (!string.IsNullOrWhiteSpace(toast) && Time.unscaledTime < toastUntil)
            {
                float tw = Mathf.Min(520, w - 40);
                var r = new Rect((w - tw) * .5f, h - 68, tw, 46);
                PanelBacking(r);
                Paint(new Rect(r.x, r.y, 3, r.height), Accent);
                Label(new Rect(r.x + 14, r.y + 3, r.width - 28, r.height - 6), toast, 14,
                    White, TextAnchor.MiddleCenter, wrap: true);
            }
        }
        finally
        {
            GUI.matrix = oldMatrix;
            GUI.depth = oldDepth;
            GUI.color = oldColor;
            GUI.enabled = oldEnabled;
        }

        // Invoke outside GUI groups so callbacks can create or replace the panel safely.
        if (next != null) next();
    }

    private Action Title(float w, float h)
    {
        Paint(new Rect(0, 0, w, h), new Color32(8, 12, 16, 71));
        // The scene camera supplies the right-hand hero shot; don't cover it with a fullscreen panel.
        float width = Mathf.Min(486, w - 44), x = Mathf.Clamp(w * .067f, 22, 110), y = (h - 405) * .5f;
        var shell = new Rect(x, y, width, 405);
        PanelBacking(shell);
        Paint(new Rect(x, y, 5, 405), Accent);
        float tx = x + 31, cw = width - 62;
        Label(new Rect(tx, y + 32, cw, 20), "OTOMOBİL ALIM SATIM SİMÜLASYONU", 13, Accent, bold: true);
        Label(new Rect(tx, y + 62, cw, 64), "Garaj Hikâyesi", w < 620 ? 44 : 52, White, bold: true);
        Label(new Rect(tx, y + 135, cw, 50), "İkinci el pazarında iyi arabayı bul, pazarlık et ve küçük galerini büyüt.", 16,
            Soft, TextAnchor.UpperLeft, wrap: true);
        Paint(new Rect(tx, y + 202, cw, 1), Rule);
        MoveFocus(3);
        Action next = null;
        Choose(ref next, Row(new Rect(tx, y + 222, cw, 43), "Yeni oyun", "Ticaret kariyerine başla", start != null, 0, Tone.Accent), StartClicked);
        Choose(ref next, Row(new Rect(tx, y + 272, cw, 43), "Devam et", CanLoad() ? "Son kaydını aç" : "Kayıt bulunamadı", CanLoad(), 1), resumeSaved);
        Choose(ref next, Row(new Rect(tx, y + 322, cw, 43), "Kontroller", "Klavye ve fare", true, 2, Tone.Quiet), HelpClicked);
        Label(new Rect(tx, y + 375, cw, 19), "KARİYER  /  TEK OYUNCULU", 11, Soft, bold: true);
        return next;
    }

    private void Hud(float w, float h)
    {
        var stats = new Rect(24, 22, 190, 64);
        PanelBacking(stats);
        Paint(new Rect(stats.x, stats.y, 3, stats.height), Accent);
        Label(new Rect(38, 28, 90, 20), "KASA", 11, Soft, bold: true);
        Label(new Rect(38, 48, 115, 28), cashLabel, 22, White, bold: true);
        Paint(new Rect(152, 37, 1, 34), Rule);
        Label(new Rect(163, 28, 42, 20), "GÜN", 11, Soft, bold: true);
        Label(new Rect(163, 48, 42, 28), dayLabel, 21, Accent, bold: true);

        if (!string.IsNullOrEmpty(objective))
        {
            float ow = Mathf.Min(331, w * .46f);
            var mission = new Rect(w - ow - 24, 22, ow, 62);
            PanelBacking(mission);
            Label(new Rect(mission.x + 14, 28, ow - 28, 20), "SONRAKİ ADIM", 11, Accent, bold: true);
            Label(new Rect(mission.x + 14, 48, ow - 28, 30), objective, 13, White, TextAnchor.UpperLeft, wrap: true);
        }

        float cx = Mathf.Floor(w * .5f), cy = Mathf.Floor(h * .5f);
        Paint(new Rect(cx - 3, cy - 3, 7, 7), new Color32(8, 12, 14, 150));
        Paint(new Rect(cx - 1, cy - 1, 3, 3), White);
        if (!string.IsNullOrEmpty(prompt))
        {
            float pw = Mathf.Min(400, w - 48);
            var hint = new Rect(cx - pw * .5f, cy + 31, pw, 45);
            PanelBacking(hint);
            Label(new Rect(hint.x + 12, hint.y + 1, hint.width - 24, hint.height - 2),
                prompt, 15, White, TextAnchor.MiddleCenter, bold: true, wrap: true);
        }
    }

    private Action Pause(float w, float h)
    {
        var r = Modal(w, h, 470, 290);
        Kicker(r, "KARİYER  /  DURAKLATILDI", "Oyun duraklatıldı");
        float x = r.x + 26, width = r.width - 52;
        MoveFocus(3);
        Action next = null;
        Choose(ref next, Row(new Rect(x, r.y + 110, width, 42), "Oyuna dön", null, true, 0, Tone.Accent), ShowGame);
        Choose(ref next, Row(new Rect(x, r.y + 160, width, 42), "Kontroller", null, true, 1), HelpClicked);
        Choose(ref next, Row(new Rect(x, r.y + 210, width, 42), "Kaydet ve ana menüye dön", null, saveAndTitle != null, 2), saveAndTitle);
        return next;
    }

    private Action Help(float w, float h)
    {
        var r = Modal(w, h, 500, Mathf.Min(h - 20, 170 + (helpRows.Length * 33)));
        Kicker(r, "KLAVYE VE FARE", "Kontroller");
        var viewport = new Rect(r.x + 26, r.y + 102, r.width - 52, r.height - 172);
        scroll = GUI.BeginScrollView(viewport, scroll, new Rect(0, 0, viewport.width - 18, (helpRows.Length * 33) + 1));
        for (int i = 0; i < helpRows.Length; i++)
        {
            Paint(new Rect(0, i * 33 + 32, viewport.width - 18, 1), Rule);
            Label(new Rect(2, i * 33 + 1, viewport.width - 22, 31), helpRows[i], 15, White);
        }
        GUI.EndScrollView();
        MoveFocus(1);
        Action next = null;
        Choose(ref next, Row(new Rect(r.x + 26, r.yMax - 56, r.width - 52, 38), "Geri dön", "ESC", true, 0, Tone.Quiet),
            delegate { Enter(helpReturn); });
        return next;
    }

    private Action ConfirmNew(float w, float h)
    {
        var r = Modal(w, h, 530, 259);
        Kicker(r, "YENİ KARİYER", "Baştan başla?");
        Label(new Rect(r.x + 26, r.y + 103, r.width - 52, 42),
            "Yeni kariyer mevcut kayıt yuvasını değiştirebilir.", 15, Soft, TextAnchor.UpperLeft, wrap: true);
        MoveFocus(2);
        Action next = null;
        Choose(ref next, Row(new Rect(r.x + 26, r.y + 151, r.width - 52, 40), "Vazgeç", "Mevcut kaydı koru", true, 0), ShowTitle);
        Choose(ref next, Row(new Rect(r.x + 26, r.y + 201, r.width - 52, 40), "Yeni oyuna başla", null, start != null, 1, Tone.Accent), start);
        return next;
    }

    private Action Panel(float w, float h)
    {
        var r = Modal(w, h, 616, Mathf.Min(548, h - 36));
        Kicker(r, "GALERİ DEFTERİ", heading);
        float x = r.x + 25, width = r.width - 50;
        bool hasBody = !string.IsNullOrEmpty(body);
        float viewTop = r.y + 99;
        float bodyHeight = hasBody ? Mathf.Max(52, Style(15, TextAnchor.UpperLeft, false, true).CalcHeight(new GUIContent(body), width - 26) + 26) : 0;
        var viewport = new Rect(x, viewTop, width, r.yMax - viewTop - 68);
        float insideWidth = width - 18;
        int count = entries.Count;
        bool scrolledWithKeys = MoveFocus(count + 1);
        if (scrolledWithKeys && focus < count)
        {
            float top = bodyHeight + focus * 59f;
            if (top < scroll.y) scroll.y = top;
            if (top + 53 > scroll.y + viewport.height) scroll.y = top + 53 - viewport.height;
        }
        Action next = null;
        scroll = GUI.BeginScrollView(viewport, scroll, new Rect(0, 0, insideWidth, Mathf.Max(viewport.height, bodyHeight + (count * 59f))));
        if (hasBody)
        {
            Paint(new Rect(0, 0, insideWidth, bodyHeight - 9), Paper);
            Label(new Rect(10, 9, insideWidth - 20, bodyHeight - 18), body, 15, Soft, TextAnchor.UpperLeft, wrap: true);
        }
        for (int i = 0; i < count; i++)
        {
            Option option = entries[i];
            Choose(ref next, Row(new Rect(0, bodyHeight + i * 59, insideWidth, 52), option.Text, option.Detail, option.Enabled, i), option.Run);
        }
        GUI.EndScrollView();
        Paint(new Rect(x, r.yMax - 66, width, 1), Rule);
        Choose(ref next, Row(new Rect(x, r.yMax - 54, width, 38), "Sahaya dön", "ESC", true, count, Tone.Quiet), ShowGame);
        return next;
    }

    private Rect Modal(float w, float h, float width, float height)
    {
        Paint(new Rect(0, 0, w, h), new Color32(6, 11, 14, 157));
        width = Mathf.Min(width, w - 24);
        var r = new Rect((w - width) * .5f, (h - height) * .5f, width, height);
        PanelBacking(r);
        Paint(new Rect(r.x, r.y, r.width, 3), Accent);
        return r;
    }

    private void Kicker(Rect r, string label, string title)
    {
        Label(new Rect(r.x + 26, r.y + 22, r.width - 52, 20), label, 12, Accent, bold: true);
        Label(new Rect(r.x + 25, r.y + 45, r.width - 50, 44), title, 33, White, bold: true);
    }

    private bool MoveFocus(int count)
    {
        if (count <= 0 || Event.current.type != EventType.KeyDown) return false;
        var key = Event.current.keyCode;
        if (key != KeyCode.UpArrow && key != KeyCode.DownArrow && key != KeyCode.Tab) return false;
        int step = key == KeyCode.UpArrow || (key == KeyCode.Tab && Event.current.shift) ? -1 : 1;
        focus = keyboardFocus ? (focus + step + count) % count : (step > 0 ? 0 : count - 1);
        keyboardFocus = true;
        Event.current.Use();
        return true;
    }

    private bool Row(Rect rect, string label, string detail, bool enabled, int index, Tone tone = Tone.Neutral)
    {
        Event evt = Event.current;
        bool isHover = enabled && rect.Contains(evt.mousePosition);
        bool selected = keyboardFocus && enabled && focus == index;
        Color background = tone == Tone.Accent && enabled ? Accent : Paper;
        if ((selected || isHover) && tone != Tone.Accent) background = new Color32(44, 61, 70, 255);
        if ((selected || isHover) && tone == Tone.Accent) background = new Color32(255, 219, 139, 255);
        if (tone == Tone.Quiet && !isHover && !selected) background = Ink;
        if (!enabled) background = new Color32(18, 27, 32, 250);
        Paint(rect, background);
        Paint(new Rect(rect.x, rect.yMax - 1, rect.width, 1), selected ? Accent : Rule);
        Color textColor = tone == Tone.Accent && enabled ? Ink : enabled ? White : Soft;
        Color secondary = tone == Tone.Accent && enabled ? new Color32(48, 43, 31, 255) : Soft;
        if (rect.height >= 48 && !string.IsNullOrEmpty(detail))
        {
            Label(new Rect(rect.x + 12, rect.y + 4, rect.width - 24, 20), label, 16, textColor, bold: true);
            Label(new Rect(rect.x + 12, rect.y + 23, rect.width - 24, 26), detail, 12, secondary,
                TextAnchor.UpperLeft, wrap: true);
        }
        else
        {
            Label(new Rect(rect.x + 12, rect.y, rect.width - 20, rect.height), label, 16, textColor, bold: true);
            if (!string.IsNullOrEmpty(detail) && rect.width >= 295)
                Label(new Rect(rect.x + rect.width * .45f, rect.y, rect.width * .55f - 12, rect.height),
                    detail, 12, secondary, TextAnchor.MiddleRight);
        }

        bool keyboard = selected && evt.type == EventType.KeyDown &&
                        (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter);
        if (keyboard) evt.Use();
        bool old = GUI.enabled;
        GUI.enabled = old && enabled;
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.enabled = old;
        return clicked || keyboard;
    }

    private static void Choose(ref Action next, bool clicked, Action run)
    {
        if (next == null && clicked) next = run;
    }

    private static void PanelBacking(Rect r)
    {
        Paint(new Rect(r.x + 4, r.y + 6, r.width, r.height), new Color32(0, 0, 0, 78));
        Paint(r, Ink);
        Paint(new Rect(r.x, r.yMax - 1, r.width, 1), Rule);
    }

    private static void Paint(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private GUIStyle Style(int size, TextAnchor align, bool bold, bool wrap)
    {
        int key = (((size * 9) + (int)align) * 2 + (bold ? 1 : 0)) * 2 + (wrap ? 1 : 0);
        GUIStyle style;
        if (!labelStyles.TryGetValue(key, out style))
        {
            style = new GUIStyle(GUI.skin.label) {
                fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = align, wordWrap = wrap, clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0)
            };
            labelStyles.Add(key, style);
        }
        return style;
    }

    private void Label(Rect r, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft,
        bool bold = false, bool wrap = false)
    {
        GUIStyle style = Style(size, align, bold, wrap);
        style.normal.textColor = color;
        GUI.Label(r, text, style);
    }
}

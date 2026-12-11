using System;
using System.Collections.Generic;
using UnityEngine;

// Shared, resolution-scaled visual language for all gameplay overlays.
public static class HorrorUI
{
    public static readonly Color Ivory = new Color(0.89f, 0.87f, 0.82f);
    public static readonly Color Muted = new Color(0.60f, 0.60f, 0.58f);
    public static readonly Color Red = new Color(0.66f, 0.13f, 0.14f);
    static readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();
    static Font serif;
    static readonly Dictionary<string, Texture2D> frames = new Dictionary<string, Texture2D>();
    public static float Scale => Mathf.Max(0.35f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
    public static float Width => Screen.width / Scale;
    public static float Height => Screen.height / Scale;

    public struct Scope : IDisposable
    {
        Matrix4x4 matrix;
        Color color;
        public Scope(bool begin)
        {
            matrix = GUI.matrix;
            color = GUI.color;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * Scale);
            GUI.color = Color.white;
        }
        public void Dispose() { GUI.matrix = matrix; GUI.color = color; }
    }
    public static Scope Begin() { return new Scope(true); }

    static GUIStyle Style(int size, bool title, TextAnchor align, bool wrap)
    {
        string key = size + ":" + title + ":" + align + ":" + wrap;
        if (styles.TryGetValue(key, out var value)) return value;
        if (!serif) serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "Arial" }, 20);
        value = new GUIStyle(GUI.skin.label) {
            fontSize = size, font = title ? serif : GUI.skin.font,
            fontStyle = title ? FontStyle.Bold : FontStyle.Normal,
            alignment = align, wordWrap = wrap, padding = new RectOffset(0, 0, 0, 0)
        };
        styles[key] = value;
        return value;
    }

    public static void Text(Rect rect, string text, int size = 17, bool title = false,
        Color? color = null, TextAnchor align = TextAnchor.UpperLeft, bool wrap = true)
    {
        Color previous = GUI.color;
        GUI.color = color ?? Ivory;
        GUI.Label(rect, text, Style(size, title, align, wrap));
        GUI.color = previous;
    }

    static void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    public static void ProgressBar(Rect rect, float progress, Color color)
    {
        Fill(rect, new Color(0.21f, 0.21f, 0.22f));
        rect.width *= Mathf.Clamp01(progress);
        if (rect.width > 0f)
            Fill(rect, color);
    }

    public static void Frame(Rect r, bool accent = false)
    {
        if (r.width <= 0 || r.height <= 0) return;
        int width = Mathf.Max(2, Mathf.RoundToInt(r.width * Scale));
        int height = Mathf.Max(2, Mathf.RoundToInt(r.height * Scale));
        int cut = Mathf.Max(2, Mathf.RoundToInt(8 * Scale));
        string key = width + ":" + height + ":" + cut + ":" + accent;
        if (!frames.TryGetValue(key, out var texture) || !texture)
        {
            if (frames.Count >= 64)
            {
                foreach (var cached in frames.Values) if (cached) UnityEngine.Object.Destroy(cached);
                frames.Clear();
            }
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;
            var pixels = new Color32[width * height];
            Color border = accent ? Red : new Color(0.58f, 0.57f, 0.54f, 0.7f);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    if (!InsideFrame(px, py, width, height, cut)) continue;
                    bool inner = InsideFrame(px - 1, py - 1, width - 2, height - 2, Mathf.Max(0, cut - 0.6f));
                    float noise = ((x * 37 + y * 97 + x * y * 13) % 41) / 40f * 0.018f;
                    pixels[y * width + x] = inner
                        ? new Color(0.025f + noise, 0.025f + noise, 0.027f + noise, 0.93f)
                        : border;
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            frames[key] = texture;
        }
        // One clipped image, no rotated GUI matrices or decorative strokes outside its bounds.
        GUI.DrawTexture(r, texture);
    }

    static bool InsideFrame(float x, float y, float width, float height, float cut)
    {
        return x >= 0 && y >= 0 && x <= width && y <= height &&
            x + y >= cut && width - x + y >= cut &&
            x + height - y >= cut && width - x + height - y >= cut;
    }

    public static bool Button(Rect r, string label, bool primary = false)
    {
        bool hover = r.Contains(Event.current.mousePosition) && GUI.enabled;
        bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
        Frame(r, primary || hover);
        Text(new Rect(r.x + 8, r.y + 2, r.width - 16, r.height - 4), label, 18, true,
            GUI.enabled ? (hover ? Color.white : Ivory) : Muted, TextAnchor.MiddleCenter);
        return clicked;
    }

    public static void Hint(string key, string message, float? screenX = null, float? screenY = null)
    {
        using (Begin())
        {
            float width = Mathf.Min(520, Width - 48);
            float x = screenX.HasValue ? screenX.Value / Scale : Width / 2;
            float y = screenY.HasValue ? screenY.Value / Scale : Height * 0.76f;
            var r = new Rect(x - width / 2, y, width, 52);
            Frame(r);
            if (!string.IsNullOrEmpty(key))
            {
                Frame(new Rect(r.x + 12, r.y + 9, 34, 34), true);
                Text(new Rect(r.x + 12, r.y + 9, 34, 34), key, 18, true, align: TextAnchor.MiddleCenter);
            }
            float left = string.IsNullOrEmpty(key) ? 14 : 60;
            Text(new Rect(r.x + left, r.y + 8, r.width - left - 14, 36), message, 16,
                align: TextAnchor.MiddleLeft);
        }
    }

    public static Rect Modal(string title, string subtitle)
    {
        Fill(new Rect(0, 0, Width, Height), new Color(0, 0, 0, 0.72f));
        var r = new Rect((Width - 560) / 2, (Height - 540) / 2, 560, 540);
        Frame(r, true);
        Text(new Rect(r.x + 30, r.y + 22, 500, 22), subtitle, 12, color: Muted);
        Text(new Rect(r.x + 30, r.y + 56, 500, 46), title, 28, true);
        return r;
    }
}

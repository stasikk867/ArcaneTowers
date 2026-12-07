using System.Collections.Generic;
using UnityEngine;

// Процедурна графіка для інтерфейсу: заокруглені панелі та іконки карт.
// Малюється кодом через signed distance functions — без зовнішніх файлів.
public static class UiArt
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // У проєкті вимкнено Domain Reload (Enter Play Mode Options), тому статичні
    // кеші переживають вихід з Play Mode, а створені текстури — ні.
    // Очищаємо кеш на початку кожного запуску.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cache.Clear();

    // Заокруглений прямокутник для 9-slice (Image.Type.Sliced).
    public static Sprite RoundedRect(int radius = 24)
    {
        string key = "rr" + radius;
        if (cache.TryGetValue(key, out Sprite s) && s != null) return s;

        int size = radius * 2 + 4;
        Texture2D tex = NewTex(size);
        Color[] px = new Color[size * size];

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - new Vector2(size, size) * 0.5f;
                Vector2 half = new Vector2(size, size) * 0.5f - Vector2.one * radius;
                Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half;
                float d = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius + 1f;
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }

        tex.SetPixels(px);
        tex.Apply();

        float b = radius + 1;
        s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        cache[key] = s;
        return s;
    }

    public static Sprite Circle()
    {
        if (cache.TryGetValue("circle", out Sprite s) && s != null) return s;
        const int size = 64;
        Texture2D tex = NewTex(size);
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32)) - 31f;
                px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(0.5f - d));
            }
        tex.SetPixels(px);
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        cache["circle"] = s;
        return s;
    }

    // Вертикальний градієнт (для фону карт і панелей).
    public static Sprite Gradient()
    {
        if (cache.TryGetValue("grad", out Sprite s) && s != null) return s;
        Texture2D tex = new Texture2D(4, 64, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Lerp(0.0f, 1f, y / 63f)));
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, 4, 64), new Vector2(0.5f, 0.5f));
        cache["grad"] = s;
        return s;
    }

    // Промені світла (для сяйва за емблемою в меню).
    public static Sprite Rays()
    {
        if (cache.TryGetValue("rays", out Sprite s) && s != null) return s;
        const int size = 256;
        Texture2D tex = NewTex(size);
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float r = p.magnitude;
                float a = Mathf.Atan2(p.y, p.x);
                float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 8f)), 12f);
                float fall = Mathf.Clamp01(1f - r);
                px[y * size + x] = new Color(1f, 1f, 1f, (ray * 0.8f + 0.25f) * fall * fall);
            }
        tex.SetPixels(px);
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        cache["rays"] = s;
        return s;
    }

    // Маленькі білі гліфи для кнопок меню.
    public enum Glyph { Play, Cards, Book, Exit, Swords }

    public static Sprite GetGlyph(Glyph g)
    {
        string key = "glyph" + g;
        if (cache.TryGetValue(key, out Sprite s) && s != null) return s;

        const int size = 64;
        Texture2D tex = NewTex(size);
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float d = 10f;
                switch (g)
                {
                    case Glyph.Play:
                        d = Tri(Rotate(p + new Vector2(0.08f, 0f), 90f), 0.62f, 1.1f);
                        break;
                    case Glyph.Cards:
                        d = Mathf.Min(RoundBox(Rotate(p - new Vector2(-0.18f, 0f), 12f), new Vector2(0.32f, 0.5f), 0.08f),
                                      RoundBox(Rotate(p - new Vector2(0.18f, 0f), -12f), new Vector2(0.32f, 0.5f), 0.08f));
                        break;
                    case Glyph.Book:
                        d = Mathf.Min(RoundBox(p - new Vector2(-0.3f, 0f), new Vector2(0.28f, 0.55f), 0.05f),
                                      RoundBox(p - new Vector2(0.3f, 0f), new Vector2(0.28f, 0.55f), 0.05f));
                        break;
                    case Glyph.Exit:
                        d = Mathf.Min(Box(Rotate(p, 45f), new Vector2(0.12f, 0.7f)), Box(Rotate(p, -45f), new Vector2(0.12f, 0.7f)));
                        break;
                    case Glyph.Swords:
                        // Два схрещені мечі: лезо, гарда і руків'я.
                        d = Mathf.Min(Tri(Rotate(p, 45f) - new Vector2(0f, 0.12f), 0.16f, 1.25f),
                                      Tri(Rotate(p, -45f) - new Vector2(0f, 0.12f), 0.16f, 1.25f));
                        d = Mathf.Min(d, Box(Rotate(p - new Vector2(-0.36f, -0.36f), -45f), new Vector2(0.24f, 0.07f)));
                        d = Mathf.Min(d, Box(Rotate(p - new Vector2(0.36f, -0.36f), 45f), new Vector2(0.24f, 0.07f)));
                        d = Mathf.Min(d, Box(Rotate(p - new Vector2(-0.6f, -0.6f), 45f), new Vector2(0.06f, 0.16f)));
                        d = Mathf.Min(d, Box(Rotate(p - new Vector2(0.6f, -0.6f), -45f), new Vector2(0.06f, 0.16f)));
                        break;
                }
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d * 32f));
            }
        tex.SetPixels(px);
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        cache[key] = s;
        return s;
    }

    // ===================================================
    // ІКОНКИ КАРТ
    // ===================================================

    public enum Icon { Warrior, Archer, Golem, Drone, Fireball, Healing, Mage, Spirit, Frost, Crystal, Unknown }

    public static Icon IconForId(string id)
    {
        switch (id)
        {
            case "warrior": return Icon.Warrior;
            case "archer": return Icon.Archer;
            case "golem": return Icon.Golem;
            case "drone": return Icon.Drone;
            case "fireball": return Icon.Fireball;
            case "healing": return Icon.Healing;
            case "mage": return Icon.Mage;
            case "spirit": return Icon.Spirit;
            case "frost": return Icon.Frost;
            default: return Icon.Unknown;
        }
    }

    public static Sprite GetIcon(Icon icon)
    {
        string key = "icon" + icon;
        if (cache.TryGetValue(key, out Sprite s) && s != null) return s;

        const int size = 128;
        Texture2D tex = NewTex(size);
        Color[] px = new Color[size * size];

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                px[y * size + x] = Shade(icon, p);
            }

        tex.SetPixels(px);
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        cache[key] = s;
        return s;
    }

    private static Color Shade(Icon icon, Vector2 p)
    {
        switch (icon)
        {
            case Icon.Warrior:
            {
                // Меч: лезо, гарда, руків'я, навершя.
                Vector2 r = Rotate(p, -45f);
                float blade = Box(r - new Vector2(0f, 0.18f), new Vector2(0.09f, 0.55f));
                float tip = Tri(r - new Vector2(0f, 0.8f), 0.09f, 0.14f);
                float guard = Box(r - new Vector2(0f, -0.38f), new Vector2(0.3f, 0.06f));
                float grip = Box(r - new Vector2(0f, -0.58f), new Vector2(0.05f, 0.16f));
                float pommel = Vector2.Distance(r, new Vector2(0f, -0.78f)) - 0.08f;
                Color c = Clear;
                c = Over(c, new Color(0.85f, 0.9f, 1f), Mathf.Min(blade, tip));
                c = Over(c, new Color(1f, 0.8f, 0.3f), Mathf.Min(guard, pommel));
                c = Over(c, new Color(0.5f, 0.3f, 0.15f), grip);
                return Outline(c, Mathf.Min(Mathf.Min(blade, tip), Mathf.Min(Mathf.Min(guard, pommel), grip)));
            }
            case Icon.Archer:
            {
                // Лук і стріла.
                float arc = Mathf.Abs(Vector2.Distance(p, new Vector2(0.55f, 0f)) - 0.95f) - 0.06f;
                arc = Mathf.Max(arc, p.x - 0.0f);
                arc = Mathf.Max(arc, Mathf.Abs(p.y) - 0.8f);
                float stringLine = Mathf.Max(Mathf.Abs(p.x - 0.05f) - 0.015f, Mathf.Abs(p.y) - 0.72f);
                float shaft = Mathf.Max(Mathf.Abs(p.y) - 0.025f, Mathf.Abs(p.x - 0.1f) - 0.62f);
                float head = Tri(Rotate(p - new Vector2(0.78f, 0f), -90f), 0.1f, 0.16f);
                float fletch = Box(p - new Vector2(-0.48f, 0f), new Vector2(0.1f, 0.08f));
                Color c = Clear;
                c = Over(c, new Color(0.65f, 0.4f, 0.2f), arc);
                c = Over(c, new Color(0.95f, 0.95f, 0.9f), stringLine);
                c = Over(c, new Color(0.75f, 0.55f, 0.3f), shaft);
                c = Over(c, new Color(0.85f, 0.9f, 1f), head);
                c = Over(c, new Color(1f, 0.35f, 0.3f), fletch);
                return Outline(c, Mathf.Min(Mathf.Min(arc, shaft), Mathf.Min(head, fletch)));
            }
            case Icon.Golem:
            {
                // Кам'яна голова з палаючими очима.
                float head = RoundBox(p - new Vector2(0f, 0.05f), new Vector2(0.6f, 0.55f), 0.18f);
                float crack = Mathf.Abs(p.x * 0.6f + p.y * 0.2f - 0.25f) - 0.02f;
                float eye1 = Box(p - new Vector2(-0.25f, 0.12f), new Vector2(0.12f, 0.06f));
                float eye2 = Box(p - new Vector2(0.25f, 0.12f), new Vector2(0.12f, 0.06f));
                float mouth = Box(p - new Vector2(0f, -0.25f), new Vector2(0.3f, 0.05f));
                Color c = Clear;
                c = Over(c, new Color(0.55f, 0.5f, 0.45f), head);
                if (head < 0f && crack < 0f && p.y > -0.1f) c = Color.Lerp(c, new Color(0.3f, 0.27f, 0.25f), 0.8f);
                c = Over(c, new Color(1f, 0.6f, 0.15f), Mathf.Min(eye1, eye2));
                c = Over(c, new Color(0.25f, 0.2f, 0.18f), mouth);
                return Outline(c, head);
            }
            case Icon.Drone:
            {
                float body = Vector2.Distance(p, new Vector2(0f, -0.05f)) - 0.3f;
                float eye = Vector2.Distance(p, new Vector2(0f, -0.05f)) - 0.12f;
                float armL = Mathf.Max(Mathf.Abs(p.y - 0.15f) - 0.04f, Mathf.Abs(p.x + 0.45f) - 0.25f);
                float armR = Mathf.Max(Mathf.Abs(p.y - 0.15f) - 0.04f, Mathf.Abs(p.x - 0.45f) - 0.25f);
                float rotL = Box(p - new Vector2(-0.62f, 0.25f), new Vector2(0.28f, 0.04f));
                float rotR = Box(p - new Vector2(0.62f, 0.25f), new Vector2(0.28f, 0.04f));
                Color c = Clear;
                c = Over(c, new Color(0.6f, 0.65f, 0.75f), Mathf.Min(armL, armR));
                c = Over(c, new Color(0.85f, 0.9f, 1f), Mathf.Min(rotL, rotR));
                c = Over(c, new Color(0.45f, 0.5f, 0.6f), body);
                c = Over(c, new Color(0.3f, 0.9f, 1f), eye);
                return Outline(c, Mathf.Min(Mathf.Min(body, Mathf.Min(armL, armR)), Mathf.Min(rotL, rotR)));
            }
            case Icon.Fireball:
            {
                // Куля з полум'яним хвостом.
                Vector2 r = Rotate(p, 35f);
                float ball = Vector2.Distance(r, new Vector2(0f, -0.25f)) - 0.38f;
                float tail = Tri(r - new Vector2(0f, 0.15f), 0.36f, 0.75f) +
                             Mathf.Sin(r.x * 18f) * 0.03f;
                float flame = Mathf.Min(ball, tail);
                float core = Vector2.Distance(r, new Vector2(0f, -0.28f)) - 0.2f;
                Color c = Clear;
                c = Over(c, new Color(1f, 0.35f, 0.08f), flame);
                c = Over(c, new Color(1f, 0.75f, 0.2f), Vector2.Distance(r, new Vector2(0f, -0.26f)) - 0.3f);
                c = Over(c, new Color(1f, 0.97f, 0.7f), core);
                return Outline(c, flame);
            }
            case Icon.Healing:
            {
                // Хрест у колі-сяйві.
                float glow = Vector2.Distance(p, Vector2.zero) - 0.8f;
                float cross = Mathf.Min(RoundBox(p, new Vector2(0.18f, 0.55f), 0.06f),
                                        RoundBox(p, new Vector2(0.55f, 0.18f), 0.06f));
                Color c = Clear;
                float g = Mathf.Clamp01(-glow / 0.8f);
                c = new Color(0.4f, 1f, 0.5f, g * 0.35f);
                c = Over(c, new Color(0.45f, 1f, 0.45f), cross);
                c = Over(c, new Color(0.9f, 1f, 0.85f), cross + 0.08f);
                return Outline(c, cross);
            }
            case Icon.Crystal:
            {
                // Магічний кристал-емблема з гранями та сяйвом.
                float glow = Mathf.Clamp01(1f - p.magnitude / 0.95f);
                Vector2 q = new Vector2(Mathf.Abs(p.x), p.y);
                float gem = Mathf.Max(q.x * 1.6f + Mathf.Abs(p.y - 0.05f) - 0.85f, -1f);
                float face = p.x < 0f ? 0f : 1f;
                Color c = new Color(0.6f, 0.4f, 1f, glow * glow * 0.6f);
                Color gemCol = Color.Lerp(new Color(0.45f, 0.3f, 0.95f), new Color(0.75f, 0.85f, 1f), face * 0.6f + (p.y + 0.8f) * 0.25f);
                c = Over(c, gemCol, gem);
                c = Over(c, new Color(1f, 1f, 1f, 0.85f), Mathf.Max(gem + 0.12f, Mathf.Abs(p.x + 0.12f) - 0.03f));
                return Outline(c, gem);
            }
            case Icon.Mage:
            {
                // Чарівний капелюх із зіркою та посох.
                float brim = RoundBox(p - new Vector2(0f, -0.45f), new Vector2(0.62f, 0.07f), 0.05f);
                float cone = Tri(Rotate(p - new Vector2(0.05f, 0.05f), -8f), 0.4f, 0.95f);
                float band = Box(p - new Vector2(0f, -0.3f), new Vector2(0.36f, 0.06f));
                float star = Mathf.Min(Box(Rotate(p - new Vector2(0.02f, 0.05f), 45f), new Vector2(0.09f, 0.09f)),
                                       Box(p - new Vector2(0.02f, 0.05f), new Vector2(0.09f, 0.09f)));
                float hat = Mathf.Min(brim, cone);
                Color c = Clear;
                c = Over(c, new Color(0.3f, 0.3f, 0.9f), hat);
                c = Over(c, new Color(1f, 0.8f, 0.3f), band);
                c = Over(c, new Color(1f, 0.95f, 0.6f), star);
                return Outline(c, hat);
            }
            case Icon.Spirit:
            {
                // Палаюча куля з очима.
                float body = Vector2.Distance(p, new Vector2(0f, -0.2f)) - 0.42f;
                float flame = Tri(p - new Vector2(0f, 0.3f), 0.34f, 0.7f) + Mathf.Sin(p.x * 20f) * 0.025f;
                float shape = Mathf.Min(body, flame);
                float core = Vector2.Distance(p, new Vector2(0f, -0.22f)) - 0.27f;
                float eye1 = Vector2.Distance(p, new Vector2(-0.13f, -0.15f)) - 0.06f;
                float eye2 = Vector2.Distance(p, new Vector2(0.13f, -0.15f)) - 0.06f;
                Color c = Clear;
                c = Over(c, new Color(1f, 0.35f, 0.05f), shape);
                c = Over(c, new Color(1f, 0.75f, 0.25f), core);
                c = Over(c, new Color(0.1f, 0.05f, 0.05f), Mathf.Min(eye1, eye2));
                return Outline(c, shape);
            }
            case Icon.Frost:
            {
                // Сніжинка.
                float d = 10f;
                for (int k = 0; k < 3; k++)
                {
                    Vector2 r = Rotate(p, k * 60f);
                    d = Mathf.Min(d, Box(r, new Vector2(0.06f, 0.78f)));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 q = r - new Vector2(0f, 0.45f * s);
                        d = Mathf.Min(d, Box(Rotate(q, 45f), new Vector2(0.04f, 0.2f)));
                        d = Mathf.Min(d, Box(Rotate(q, -45f), new Vector2(0.04f, 0.2f)));
                    }
                }
                float center = Vector2.Distance(p, Vector2.zero) - 0.14f;
                d = Mathf.Min(d, center);
                Color c = Clear;
                c = Over(c, new Color(0.6f, 0.9f, 1f), d);
                c = Over(c, new Color(0.95f, 1f, 1f), d + 0.03f);
                return Outline(c, d);
            }
        }

        return Clear;
    }

    // ---------------- SDF helpers ----------------

    private static readonly Color Clear = new Color(0, 0, 0, 0);

    private static float Box(Vector2 p, Vector2 b)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - b;
        return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
    }

    private static float RoundBox(Vector2 p, Vector2 b, float r)
    {
        return Box(p, b - Vector2.one * r) - r;
    }

    // Рівнобедрений трикутник вершиною вгору: напівширина w, висота h.
    private static float Tri(Vector2 p, float w, float h)
    {
        float t = Mathf.Clamp01((p.y + h * 0.5f) / h);
        float halfWidth = w * (1f - t);
        float side = Mathf.Abs(p.x) - halfWidth;
        float bottom = -(p.y + h * 0.5f);
        float top = p.y - h * 0.5f;
        return Mathf.Max(side, Mathf.Max(bottom, top)) * 0.9f;
    }

    private static Vector2 Rotate(Vector2 p, float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
    }

    private static Color Over(Color dst, Color src, float dist)
    {
        float a = Mathf.Clamp01(0.5f - dist * 64f);
        if (a <= 0f) return dst;
        Color result = Color.Lerp(dst, src, a);
        result.a = Mathf.Max(dst.a, a);
        return result;
    }

    // Темний контур навколо силуету для читабельності.
    private static Color Outline(Color c, float dist)
    {
        float edge = Mathf.Clamp01(0.5f - (dist - 0.045f) * 64f);
        if (c.a >= 0.99f || edge <= 0f) return c;
        Color dark = new Color(0.08f, 0.06f, 0.1f, edge * 0.9f);
        return Color.Lerp(dark, new Color(c.r, c.g, c.b, 1f), c.a);
    }

    private static Texture2D NewTex(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }
}

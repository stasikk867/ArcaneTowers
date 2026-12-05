using System.Collections;
using TMPro;
using UnityEngine;

// Спливаючі числа шкоди та лікування над юнітами й будівлями.
public static class DamageNumbers
{
    public static bool Enabled = true;

    public static void Show(Vector3 position, string text, Color color, float scale = 1f)
    {
        if (!Enabled) return;

        GameObject go = new GameObject("DamageNumber");
        go.transform.position = position + new Vector3(Random.Range(-0.15f, 0.15f), 0f, 0f);

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = 3.2f * scale;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = new Color32(0, 0, 0, 200);
        tmp.rectTransform.sizeDelta = new Vector2(3f, 1f);

        VfxLibrary.Runner.StartCoroutine(Animate(go, tmp, color));
    }

    private static IEnumerator Animate(GameObject go, TextMeshPro tmp, Color color)
    {
        float t = 0f;
        const float life = 0.9f;
        Vector3 start = go.transform.position;

        while (t < life && go != null)
        {
            t += Time.deltaTime;
            float k = t / life;

            go.transform.position = start + Vector3.up * (k * 0.8f);

            Camera cam = Camera.main;
            if (cam != null)
                go.transform.rotation = cam.transform.rotation;

            float pop = k < 0.15f ? Mathf.Lerp(0.6f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 1f, (k - 0.15f) * 2f);
            go.transform.localScale = Vector3.one * Mathf.Max(0.8f, pop);

            tmp.color = new Color(color.r, color.g, color.b, 1f - Mathf.Clamp01((k - 0.6f) / 0.4f));
            yield return null;
        }

        if (go != null)
            Object.Destroy(go);
    }
}

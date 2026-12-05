using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Головне меню, що відкривається при запуску гри.
// Поки меню відкрите, гра стоїть на паузі (Time.timeScale = 0),
// камера повільно облітає арену, грає музика.
// "Грати" — камера повертається на позицію бою і матч починається.
public class MainMenuController : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    // Встановлюється кнопкою "Грати знову", щоб після перезапуску
    // одразу починати бій без меню.
    public static bool SkipNextMenu;

    // Складність AI: 0 — легка, 1 — нормальна, 2 — складна.
    public static int Difficulty
    {
        get => PlayerPrefs.GetInt("arcane_difficulty", 1);
        set => PlayerPrefs.SetInt("arcane_difficulty", Mathf.Clamp(value, 0, 2));
    }

    private static readonly string[] DifficultyNames = { "Легка", "Нормальна", "Складна" };

    private TMP_FontAsset font;
    private RectTransform root;
    private CanvasGroup group;
    private TMP_Text title;
    private TMP_Text difficultyLabel;
    private GameObject rulesPanel;

    private float orbitAngle;
    private bool closing;
    private bool startDemo;
    private float closeTime;
    private Vector3 closeFromPos;
    private Quaternion closeFromRot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
        SkipNextMenu = false;
    }

    internal static void Bootstrap()
    {
        if (FindAnyObjectByType<CardDeckManager>() == null)
            return;

        // Складність застосовуємо в будь-якому випадку.
        ApplyDifficulty();

#if UNITY_EDITOR
        // Автотест у редакторі (див. HudController) — без меню.
        if (System.IO.File.Exists("Temp/arcane_autotest"))
            SkipNextMenu = true;
#endif

        if (SkipNextMenu)
        {
            SkipNextMenu = false;
            IsOpen = false;
            return;
        }

        IsOpen = true;
        Time.timeScale = 0f;
        new GameObject("MainMenu").AddComponent<MainMenuController>();
    }

    private static void ApplyDifficulty()
    {
        EnemyAIController ai = FindAnyObjectByType<EnemyAIController>();
        if (ai != null)
            ai.ApplyDifficulty(Difficulty);
    }

    // ===================================================
    // ПОБУДОВА
    // ===================================================

    private void Start()
    {
        TMP_Text any = FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include);
        font = any != null ? any.font : TMP_Settings.defaultFontAsset;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.6f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();
        root = (RectTransform)transform;

        // Затемнення по краях, щоб текст читався на тлі арени.
        Image top = Img(root, UiArt.Gradient(), new Color(0.03f, 0.02f, 0.08f, 0.9f));
        Anchor(top.rectTransform, new Vector2(0f, 0.55f), new Vector2(1f, 1f));
        Image bottom = Img(root, UiArt.Gradient(), new Color(0.03f, 0.02f, 0.08f, 0.95f));
        Anchor(bottom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.6f));
        bottom.rectTransform.localScale = new Vector3(1f, -1f, 1f);

        // Назва гри.
        title = Txt(root, "ARCANE TOWERS", 150, Color.white);
        title.fontStyle = FontStyles.Bold;
        title.enableVertexGradient = true;
        title.colorGradient = new VertexGradient(
            new Color(1f, 0.92f, 0.55f), new Color(1f, 0.92f, 0.55f),
            new Color(1f, 0.55f, 0.15f), new Color(1f, 0.55f, 0.15f));
        title.outlineWidth = 0.18f;
        title.outlineColor = new Color32(40, 15, 60, 255);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(1600f, 200f));

        TMP_Text subtitle = Txt(root, "Тактична битва магічних веж", 40, new Color(0.85f, 0.8f, 1f));
        Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(1200f, 60f));

        // Кнопки.
        float y = 70f;
        MakeButton("ГРАТИ", new Color(0.22f, 0.62f, 0.3f), new Vector2(0f, y), new Vector2(460f, 100f), 52, OnPlay);
        difficultyLabel = MakeButton("", new Color(0.2f, 0.35f, 0.65f), new Vector2(0f, y - 120f), new Vector2(460f, 80f), 34, OnDifficulty);
        MakeButton("ДЕМО: AI проти AI", new Color(0.45f, 0.25f, 0.6f), new Vector2(0f, y - 220f), new Vector2(460f, 80f), 34, OnDemo);
        MakeButton("ЯК ГРАТИ", new Color(0.3f, 0.3f, 0.38f), new Vector2(-120f, y - 320f), new Vector2(220f, 72f), 30, OnRules);
        MakeButton("ВИХІД", new Color(0.55f, 0.22f, 0.22f), new Vector2(120f, y - 320f), new Vector2(220f, 72f), 30, OnQuit);
        UpdateDifficultyLabel();

        TMP_Text footer = Txt(root, "Звуки: Kenney.nl, RandomMind (CC0)  •  Unity 6", 20, new Color(1f, 1f, 1f, 0.45f));
        Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1000f, 30f));

        BuildRules();

        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }
    }

    private void BuildRules()
    {
        rulesPanel = new GameObject("Rules", typeof(RectTransform));
        rulesPanel.transform.SetParent(root, false);
        Anchor((RectTransform)rulesPanel.transform, Vector2.zero, Vector2.one);

        Image dim = Img(rulesPanel.transform, null, new Color(0f, 0f, 0f, 0.7f));
        dim.raycastTarget = true;
        Anchor(dim.rectTransform, Vector2.zero, Vector2.one);

        Image box = Img(rulesPanel.transform, UiArt.RoundedRect(), new Color(0.08f, 0.07f, 0.14f, 0.97f));
        box.type = Image.Type.Sliced;
        Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 760f));

        TMP_Text head = Txt(box.rectTransform, "ЯК ГРАТИ", 56, new Color(1f, 0.85f, 0.4f));
        head.fontStyle = FontStyles.Bold;
        Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1000f, 80f));

        TMP_Text body = Txt(box.rectTransform,
            "<b>Мета:</b> зруйнувати головну фортецю противника.\n" +
            "Якщо за 4 хвилини фортецю не зруйновано — перемагає той, хто знищив більше башт, " +
            "за рівності — у кого більше сумарного HP споруд.\n\n" +
            "<b>Енергія:</b> максимум 10, на старті 5, +1 кожні 2 с. В останню хвилину — удвічі швидше.\n\n" +
            "<b>Карти:</b> у руці 4 карти з 6. Оберіть карту (клік або клавіші 1–4), " +
            "потім клікніть на своїй (нижній) половині поля. Заклинання — у будь-якій точці. " +
            "ПКМ або Esc — скасувати.\n\n" +
            "<b>Воїн</b> — ближній бій, лише наземні цілі.   <b>Лучник</b> — б'є і наземних, і дронів.\n" +
            "<b>Голем</b> — багато HP, атакує лише будівлі.   <b>Дрон</b> — літає, воїни й голем його не дістають.\n" +
            "<b>Вогняна куля</b> — шкода по області.   <b>Лікування</b> — відновлює HP своїм військам.\n\n" +
            "<color=#9ab>F1 — думки AI   •   F9 — демо AI проти AI   •   F10 — швидкість ×3</color>",
            27, new Color(1f, 1f, 1f, 0.92f));
        body.alignment = TextAlignmentOptions.TopLeft;
        body.textWrappingMode = TextWrappingModes.Normal;
        Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(980f, 520f));

        MakeButton("ЗРОЗУМІЛО", new Color(0.22f, 0.62f, 0.3f), new Vector2(0f, -310f), new Vector2(300f, 76f), 32,
            () => rulesPanel.SetActive(false), box.rectTransform, new Vector2(0.5f, 0.5f));

        rulesPanel.SetActive(false);
    }

    // ===================================================
    // ОНОВЛЕННЯ
    // ===================================================

    private void Update()
    {
        if (!closing)
        {
            // GameResultManager при старті ставить timeScale = 1 — тримаємо паузу.
            Time.timeScale = 0f;
            title.rectTransform.anchoredPosition = new Vector2(0f, -200f + Mathf.Sin(Time.unscaledTime * 1.5f) * 8f);
        }
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null || !CameraFramer.HasPose) return;

        Vector3 center = CameraFramer.ArenaCenter;

        if (!closing)
        {
            orbitAngle += Time.unscaledDeltaTime * 6f;
            GetOrbitPose(center, out Vector3 pos, out Quaternion rot);
            cam.transform.SetPositionAndRotation(pos, rot);
            return;
        }

        // Плавний переліт камери на позицію бою.
        float k = Mathf.Clamp01((Time.unscaledTime - closeTime) / 1.1f);
        float e = k * k * (3f - 2f * k);
        cam.transform.SetPositionAndRotation(
            Vector3.Lerp(closeFromPos, CameraFramer.PosePosition, e),
            Quaternion.Slerp(closeFromRot, CameraFramer.PoseRotation, e));
        group.alpha = 1f - Mathf.Clamp01(k * 2.5f);

        if (k >= 1f)
            FinishClose();
    }

    private void GetOrbitPose(Vector3 center, out Vector3 pos, out Quaternion rot)
    {
        Vector3 framed = CameraFramer.PosePosition;
        Vector3 flat = framed - center;
        float height = flat.y * 0.8f;
        flat.y = 0f;
        float radius = flat.magnitude * 1.05f;

        float baseAngle = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        Quaternion q = Quaternion.Euler(0f, baseAngle + 25f + orbitAngle, 0f);

        pos = center + q * Vector3.forward * radius + Vector3.up * height;
        rot = Quaternion.LookRotation((center + Vector3.up * 1.5f) - pos);
    }

    // ===================================================
    // КНОПКИ
    // ===================================================

    private void OnPlay()
    {
        if (closing) return;
        GameAudio.Play(GameAudio.Sfx.UiClick);
        BeginClose(false);
    }

    private void OnDemo()
    {
        if (closing) return;
        GameAudio.Play(GameAudio.Sfx.UiClick);
        BeginClose(true);
    }

    private void OnDifficulty()
    {
        GameAudio.Play(GameAudio.Sfx.UiClick);
        Difficulty = (Difficulty + 1) % 3;
        UpdateDifficultyLabel();
        ApplyDifficulty();
    }

    private void OnRules()
    {
        GameAudio.Play(GameAudio.Sfx.UiClick);
        rulesPanel.SetActive(true);
    }

    private void OnQuit()
    {
        GameAudio.Play(GameAudio.Sfx.UiClick);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void UpdateDifficultyLabel()
    {
        difficultyLabel.text = "Складність: " + DifficultyNames[Difficulty];
    }

    private void BeginClose(bool demo)
    {
        closing = true;
        startDemo = demo;
        closeTime = Time.unscaledTime;
        group.interactable = false;
        group.blocksRaycasts = false;

        Camera cam = Camera.main;
        if (cam != null)
        {
            closeFromPos = cam.transform.position;
            closeFromRot = cam.transform.rotation;
        }

        if (!CameraFramer.HasPose)
            FinishClose();
    }

    private void FinishClose()
    {
        IsOpen = false;
        Time.timeScale = 1f;

        if (startDemo)
        {
            HudController hud = FindAnyObjectByType<HudController>();
            if (hud != null) hud.ToggleDemo();
        }

        Destroy(gameObject);
    }

    // ===================================================
    // ДОПОМІЖНЕ
    // ===================================================

    private TMP_Text MakeButton(string text, Color color, Vector2 pos, Vector2 size, float fontSize,
        UnityEngine.Events.UnityAction onClick, RectTransform parent = null, Vector2? anchor = null)
    {
        Image img = Img(parent != null ? parent : root, UiArt.RoundedRect(), color);
        img.type = Image.Type.Sliced;
        img.raycastTarget = true;
        Place(img.rectTransform, anchor ?? new Vector2(0.5f, 0.5f), pos, size);

        // Світла смуга зверху для об'єму.
        Image shine = Img(img.rectTransform, UiArt.Gradient(), new Color(1f, 1f, 1f, 0.18f));
        Anchor(shine.rectTransform, new Vector2(0f, 0.45f), new Vector2(1f, 1f));
        shine.rectTransform.offsetMin = new Vector2(6f, 0f);
        shine.rectTransform.offsetMax = new Vector2(-6f, -4f);

        TMP_Text t = Txt(img.rectTransform, text, fontSize, Color.white);
        t.fontStyle = FontStyles.Bold;
        t.outlineWidth = 0.15f;
        t.outlineColor = new Color32(0, 0, 0, 160);
        Anchor(t.rectTransform, Vector2.zero, Vector2.one);

        Button b = img.gameObject.AddComponent<Button>();
        ColorBlock cb = b.colors;
        cb.highlightedColor = new Color(1.2f, 1.2f, 1.2f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        cb.colorMultiplier = 1.2f;
        b.colors = cb;
        b.onClick.AddListener(onClick);

        // Невелике збільшення при наведенні.
        EventTrigger trigger = img.gameObject.AddComponent<EventTrigger>();
        RectTransform rt = img.rectTransform;
        AddTrigger(trigger, EventTriggerType.PointerEnter, () => rt.localScale = Vector3.one * 1.05f);
        AddTrigger(trigger, EventTriggerType.PointerExit, () => rt.localScale = Vector3.one);

        return t;
    }

    private static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }

    private static Image Img(Transform parent, Sprite sprite, Color color)
    {
        GameObject go = new GameObject("Image", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private TMP_Text Txt(Transform parent, string text, float size, Color color)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = new Vector2(0.5f, anchor.y >= 1f ? 1f : (anchor.y <= 0f ? 0f : 0.5f));
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Anchor(RectTransform r, Vector2 min, Vector2 max)
    {
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }
}

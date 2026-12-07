using System.Collections.Generic;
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
    private Image emblem;
    private Image rays;
    private readonly List<RectTransform> sparks = new List<RectTransform>();
    private readonly List<Vector3> sparkSeeds = new List<Vector3>();
    private TMP_Text titleShadow;
    private Image panel;
    private readonly Image[] difficultyButtons = new Image[3];
    private RectTransform deckStrip;
    private float openTime;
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

            // Без меню колоди застосовуємо одразу (до Start систем).
            CardLibrary.ApplyToDeck(FindAnyObjectByType<CardDeckManager>());
            CardLibrary.ApplyToEnemy(FindAnyObjectByType<EnemyAIController>(), Difficulty);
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

        // Промені світла, що повільно обертаються за емблемою.
        rays = Img(root, UiArt.Rays(), new Color(1f, 0.8f, 1f, 0.35f));
        Place(rays.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 60f), new Vector2(760f, 760f));
        rays.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rays.rectTransform.anchoredPosition = new Vector2(0f, -90f);

        // Магічні іскри, що піднімаються вгору по всьому екрану.
        for (int i = 0; i < 28; i++)
        {
            Image spark = Img(root, VfxLibrary.SoftCircleSprite, new Color(1f, 0.85f, 0.55f, 0.6f));
            Place(spark.rectTransform, new Vector2(0f, 0f), Vector2.zero, Vector2.one * Random.Range(6f, 16f));
            sparks.Add(spark.rectTransform);
            sparkSeeds.Add(new Vector3(Random.Range(0f, 1920f), Random.Range(0f, 1080f), Random.Range(25f, 70f)));
        }

        // Емблема-кристал над назвою.
        emblem = Img(root, UiArt.GetIcon(UiArt.Icon.Crystal), Color.white);
        Place(emblem.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(120f, 120f));

        // Назва гри з тінню.
        TMP_Text shadow = Txt(root, "ARCANE TOWERS", 140, new Color(0f, 0f, 0f, 0.55f));
        shadow.fontStyle = FontStyles.Bold;
        Place(shadow.rectTransform, new Vector2(0.5f, 1f), new Vector2(6f, -156f), new Vector2(1600f, 180f));
        titleShadow = shadow;

        title = Txt(root, "ARCANE TOWERS", 140, Color.white);
        title.fontStyle = FontStyles.Bold;
        title.enableVertexGradient = true;
        title.colorGradient = new VertexGradient(
            new Color(1f, 0.95f, 0.65f), new Color(1f, 0.95f, 0.65f),
            new Color(1f, 0.55f, 0.15f), new Color(1f, 0.55f, 0.15f));
        title.outlineWidth = 0.16f;
        title.outlineColor = new Color32(40, 15, 60, 255);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1600f, 180f));

        TMP_Text subtitle = Txt(root, "ТАКТИЧНА БИТВА МАГІЧНИХ ВЕЖ", 30, new Color(0.85f, 0.8f, 1f, 0.9f));
        subtitle.characterSpacing = 12f;
        Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -318f), new Vector2(1200f, 50f));

        // Панель з кнопками: тонка золота рамка (позаду) і темне тло.
        panel = Img(root, UiArt.RoundedRect(), new Color(0.07f, 0.06f, 0.14f, 0.97f));
        panel.type = Image.Type.Sliced;
        Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(560f, 440f));
        RectTransform pr = panel.rectTransform;
        Outline outline = panel.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.8f, 0.4f, 0.85f);
        outline.effectDistance = new Vector2(2.5f, -2.5f);

        AddGlyph(MakeButton("ГРАТИ", new Color(0.22f, 0.62f, 0.3f), new Vector2(0f, 150f), new Vector2(480f, 100f), 50, OnPlay, pr, new Vector2(0.5f, 0.5f)), UiArt.Glyph.Play, 44f);

        TMP_Text diffTitle = Txt(pr, "СКЛАДНІСТЬ", 20, new Color(1f, 1f, 1f, 0.55f));
        diffTitle.characterSpacing = 8f;
        Place(diffTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 72f), new Vector2(400f, 30f));

        for (int i = 0; i < 3; i++)
        {
            int level = i;
            TMP_Text t = MakeButton(DifficultyNames[i], new Color(0.2f, 0.25f, 0.4f), new Vector2((i - 1) * 158f, 28f),
                new Vector2(150f, 56f), 24, () => SetDifficulty(level), pr, new Vector2(0.5f, 0.5f));
            difficultyButtons[i] = t.transform.parent.GetComponent<Image>();
        }

        AddGlyph(MakeButton("ДЕМО: AI проти AI", new Color(0.45f, 0.25f, 0.6f), new Vector2(0f, -60f), new Vector2(480f, 72f), 30, OnDemo, pr, new Vector2(0.5f, 0.5f)), UiArt.Glyph.Swords, 34f);
        MakeButton("ЯК ГРАТИ", new Color(0.3f, 0.3f, 0.38f), new Vector2(-160f, -152f), new Vector2(150f, 64f), 24, OnRules, pr, new Vector2(0.5f, 0.5f));
        MakeButton("КОЛОДА", new Color(0.62f, 0.45f, 0.15f), new Vector2(0f, -152f), new Vector2(150f, 64f), 24, OnDeck, pr, new Vector2(0.5f, 0.5f));
        MakeButton("ВИХІД", new Color(0.55f, 0.22f, 0.22f), new Vector2(160f, -152f), new Vector2(150f, 64f), 24, OnQuit, pr, new Vector2(0.5f, 0.5f));
        UpdateDifficultyLabel();

        BuildDeckStrip();

        TMP_Text footer = Txt(root, "Звуки: Kenney.nl, RandomMind (CC0)  •  Unity 6", 18, new Color(1f, 1f, 1f, 0.4f));
        Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1000f, 26f));

        BuildRules();
        BuildDeckPanel();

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
            "<b>Вогняна куля</b> — шкода по області.   <b>Лікування</b> — відновлює HP своїм військам.\n" +
            "<color=#ffd060>Нове:</color> <b>Маг</b> — куля по області, <b>Вогняний дух</b> — вибухає, " +
            "<b>Крижана буря</b> — заморожує. Зберіть колоду в меню «Колода».\n\n" +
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
    // ВИБІР КОЛОДИ
    // ===================================================

    private GameObject deckPanel;
    private TMP_Text deckStatus;
    private Image deckDone;
    private readonly List<string> deckSelection = new List<string>();
    private readonly Dictionary<string, Image> deckFrames = new Dictionary<string, Image>();
    private readonly Dictionary<string, Image> deckChecks = new Dictionary<string, Image>();
    private readonly Dictionary<string, Image> deckTicks = new Dictionary<string, Image>();

    private void BuildDeckPanel()
    {
        deckPanel = new GameObject("DeckPanel", typeof(RectTransform));
        deckPanel.transform.SetParent(root, false);
        Anchor((RectTransform)deckPanel.transform, Vector2.zero, Vector2.one);

        Image dim = Img(deckPanel.transform, null, new Color(0f, 0f, 0f, 0.75f));
        dim.raycastTarget = true;
        Anchor(dim.rectTransform, Vector2.zero, Vector2.one);

        Image box = Img(deckPanel.transform, UiArt.RoundedRect(), new Color(0.08f, 0.07f, 0.14f, 0.97f));
        box.type = Image.Type.Sliced;
        Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 860f));

        TMP_Text head = Txt(box.rectTransform, "ВАША КОЛОДА", 54, new Color(1f, 0.85f, 0.4f));
        head.fontStyle = FontStyles.Bold;
        Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1000f, 70f));

        TMP_Text sub = Txt(box.rectTransform, "Оберіть 6 карт: щонайменше 4 війська та 1 заклинання", 26, new Color(1f, 1f, 1f, 0.7f));
        Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1000f, 40f));

        float cw = 200f, ch = 250f, gx = 22f, gy = 22f;
        for (int i = 0; i < CardLibrary.All.Length; i++)
        {
            CardLibrary.Def d = CardLibrary.All[i];
            int row = i < 5 ? 0 : 1;
            int col = row == 0 ? i : i - 5;
            int inRow = row == 0 ? 5 : 4;
            float x = (col - (inRow - 1) * 0.5f) * (cw + gx);
            float y = 150f - row * (ch + gy);

            Color baseColor = d.kind == CardLibrary.Kind.Spell ? new Color(0.42f, 0.2f, 0.5f) : new Color(0.18f, 0.3f, 0.55f);
            Image frame = Img(box.rectTransform, UiArt.RoundedRect(), baseColor);
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;
            Place(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y - 30f), new Vector2(cw, ch));

            Image icon = Img(frame.rectTransform, UiArt.GetIcon(UiArt.IconForId(d.id)), Color.white);
            Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(100f, 100f));

            TMP_Text t = Txt(frame.rectTransform, d.title, 24, Color.white);
            t.fontStyle = FontStyles.Bold;
            Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(cw - 10f, 32f));

            TMP_Text desc = Txt(frame.rectTransform, d.description.Replace("НОВИЙ. ", "").Replace("НОВА. ", ""), 16, new Color(1f, 1f, 1f, 0.8f));
            desc.textWrappingMode = TextWrappingModes.Normal;
            Place(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -156f), new Vector2(cw - 22f, 80f));
            desc.alignment = TextAlignmentOptions.Top;

            Image gem = Img(frame.rectTransform, UiArt.Circle(), new Color(0.85f, 0.35f, 1f));
            Place(gem.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -8f), new Vector2(44f, 44f));
            gem.rectTransform.pivot = new Vector2(0.5f, 1f);
            TMP_Text cost = Txt(gem.rectTransform, d.cost.ToString(), 28, Color.white);
            Anchor(cost.rectTransform, Vector2.zero, Vector2.one);

            if (d.description.StartsWith("НОВ"))
            {
                Image badge = Img(frame.rectTransform, UiArt.RoundedRect(8), new Color(1f, 0.75f, 0.2f));
                badge.type = Image.Type.Sliced;
                Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(-48f, -10f), new Vector2(78f, 26f));
                badge.rectTransform.pivot = new Vector2(0.5f, 1f);
                TMP_Text bt = Txt(badge.rectTransform, "НОВЕ", 16, new Color(0.25f, 0.12f, 0f));
                bt.fontStyle = FontStyles.Bold;
                Anchor(bt.rectTransform, Vector2.zero, Vector2.one);
            }

            // Золоте сяйво вибраної карти — ПОЗАДУ карти (як рамка).
            Image check = Img(box.rectTransform, UiArt.RoundedRect(), new Color(1f, 0.85f, 0.35f, 0f));
            check.type = Image.Type.Sliced;
            Place(check.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y - 30f), new Vector2(cw + 14f, ch + 14f));
            check.transform.SetSiblingIndex(frame.transform.GetSiblingIndex());

            // Позначка "✓" у куті вибраної карти.
            Image tick = Img(frame.rectTransform, UiArt.Circle(), new Color(0.3f, 0.85f, 0.4f));
            Place(tick.rectTransform, new Vector2(1f, 0f), new Vector2(-22f, 12f), new Vector2(34f, 34f));
            TMP_Text tickText = Txt(tick.rectTransform, "OK", 14, Color.white);
            tickText.fontStyle = FontStyles.Bold;
            Anchor(tickText.rectTransform, Vector2.zero, Vector2.one);
            deckTicks[d.id] = tick;

            string id = d.id;
            Button b = frame.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => ToggleDeckCard(id));

            deckFrames[id] = frame;
            deckChecks[id] = check;
        }

        deckStatus = Txt(box.rectTransform, "", 28, Color.white);
        Place(deckStatus.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1000f, 40f));

        MakeButton("ЗА ЗАМОВЧУВАННЯМ", new Color(0.3f, 0.3f, 0.38f), new Vector2(-180f, 55f), new Vector2(320f, 70f), 26,
            () => { deckSelection.Clear(); deckSelection.AddRange(CardLibrary.DefaultDeck); RefreshDeckPanel(); },
            box.rectTransform, new Vector2(0.5f, 0f));
        TMP_Text doneText = MakeButton("ГОТОВО", new Color(0.22f, 0.62f, 0.3f), new Vector2(180f, 55f), new Vector2(320f, 70f), 30,
            OnDeckDone, box.rectTransform, new Vector2(0.5f, 0f));
        deckDone = doneText.transform.parent.GetComponent<Image>();

        deckPanel.SetActive(false);
    }

    private void OnDeck()
    {
        GameAudio.Play(GameAudio.Sfx.UiClick);
        deckSelection.Clear();
        deckSelection.AddRange(CardLibrary.SelectedDeck);
        RefreshDeckPanel();
        deckPanel.SetActive(true);
    }

    private void ToggleDeckCard(string id)
    {
        if (deckSelection.Contains(id))
            deckSelection.Remove(id);
        else if (deckSelection.Count < 6)
            deckSelection.Add(id);
        else
        {
            GameAudio.Play(GameAudio.Sfx.Denied);
            return;
        }

        GameAudio.Play(GameAudio.Sfx.UiClick);
        RefreshDeckPanel();
    }

    private void RefreshDeckPanel()
    {
        foreach (var pair in deckChecks)
        {
            bool on = deckSelection.Contains(pair.Key);
            pair.Value.color = new Color(1f, 0.85f, 0.35f, on ? 1f : 0f);
            pair.Value.transform.localScale = Vector3.one * (on ? 1.04f : 0.96f);
            deckTicks[pair.Key].gameObject.SetActive(on);
            deckFrames[pair.Key].transform.localScale = Vector3.one * (on ? 1.04f : 0.96f);
            deckFrames[pair.Key].color = WithAlpha(deckFrames[pair.Key].color, on ? 1f : 0.55f);
        }

        bool valid = CardLibrary.IsValid(deckSelection, out string reason);
        deckStatus.text = reason;
        deckStatus.color = valid ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.7f, 0.5f);
        deckDone.color = valid ? new Color(0.22f, 0.62f, 0.3f) : new Color(0.3f, 0.35f, 0.3f);
    }

    private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    private void OnDeckDone()
    {
        if (!CardLibrary.IsValid(deckSelection, out _))
        {
            GameAudio.Play(GameAudio.Sfx.Denied);
            return;
        }

        GameAudio.Play(GameAudio.Sfx.UiClick);
        CardLibrary.SelectedDeck = new List<string>(deckSelection);
        deckPanel.SetActive(false);
        RefreshDeckStrip();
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

            if (openTime <= 0f) openTime = Time.unscaledTime;
            float intro = Mathf.Clamp01((Time.unscaledTime - openTime) / 0.9f);
            float e = 1f - Mathf.Pow(1f - intro, 3f);

            group.alpha = e;
            float bob = Mathf.Sin(Time.unscaledTime * 1.5f) * 6f;
            title.rectTransform.anchoredPosition = new Vector2(0f, -150f + bob + (1f - e) * 60f);
            titleShadow.rectTransform.anchoredPosition = new Vector2(6f, -156f + bob + (1f - e) * 60f);
            title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, e);
            titleShadow.rectTransform.localScale = title.rectTransform.localScale;

            panel.rectTransform.anchoredPosition = new Vector2(0f, -70f - (1f - e) * 80f);
            deckStrip.anchoredPosition = new Vector2(0f, 52f - (1f - e) * 60f);

            rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 8f);
            rays.color = new Color(1f, 0.85f, 0.6f, 0.55f + Mathf.Sin(Time.unscaledTime * 1.5f) * 0.12f);

            for (int i = 0; i < sparks.Count; i++)
            {
                Vector3 sd = sparkSeeds[i];
                float y = Mathf.Repeat(sd.y + Time.unscaledTime * sd.z, 1180f) - 50f;
                float x = sd.x + Mathf.Sin(Time.unscaledTime * 0.7f + i) * 20f;
                sparks[i].anchoredPosition = new Vector2(x, y) * (root.rect.width / 1920f);
                Image im = sparks[i].GetComponent<Image>();
                im.color = new Color(1f, 0.85f, 0.55f, 0.15f + 0.45f * Mathf.Sin(y / 1180f * Mathf.PI));
            }

            // Блиск, що пробігає по назві.
            float sweep = Mathf.Repeat(Time.unscaledTime * 0.35f, 1.6f) - 0.3f;
            Color hi = new Color(1f, 1f, 0.92f);
            Color top = new Color(1f, 0.95f, 0.65f);
            Color bottom = new Color(1f, 0.55f, 0.15f);
            float l = Mathf.Clamp01(1f - Mathf.Abs(sweep - 0.1f) * 3f);
            float r = Mathf.Clamp01(1f - Mathf.Abs(sweep - 0.9f) * 3f);
            title.colorGradient = new VertexGradient(Color.Lerp(top, hi, l), Color.Lerp(top, hi, r),
                Color.Lerp(bottom, hi, l * 0.6f), Color.Lerp(bottom, hi, r * 0.6f));

            emblem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 1.2f) * 6f);
            emblem.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 2.4f) * 0.05f) * e;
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
        for (int i = 0; i < 3; i++)
        {
            if (difficultyButtons[i] == null) continue;
            bool on = i == Difficulty;
            Color c = i == 0 ? new Color(0.25f, 0.6f, 0.35f) : (i == 1 ? new Color(0.25f, 0.45f, 0.8f) : new Color(0.75f, 0.28f, 0.25f));
            difficultyButtons[i].color = on ? c : new Color(0.16f, 0.16f, 0.24f);
            difficultyButtons[i].transform.localScale = Vector3.one * (on ? 1.05f : 1f);
        }
    }

    private void SetDifficulty(int level)
    {
        GameAudio.Play(GameAudio.Sfx.UiClick);
        Difficulty = level;
        UpdateDifficultyLabel();
        ApplyDifficulty();
    }

    // Прев'ю колоди внизу екрана (клік — відкрити вибір колоди).
    private void BuildDeckStrip()
    {
        GameObject go = new GameObject("DeckStrip", typeof(RectTransform));
        go.transform.SetParent(root, false);
        deckStrip = (RectTransform)go.transform;
        Place(deckStrip, new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(620f, 150f));
        RefreshDeckStrip();
    }

    private void RefreshDeckStrip()
    {
        if (deckStrip == null) return;
        for (int i = deckStrip.childCount - 1; i >= 0; i--)
            Destroy(deckStrip.GetChild(i).gameObject);

        TMP_Text label = Txt(deckStrip, "ВАША КОЛОДА", 18, new Color(1f, 0.85f, 0.45f, 0.85f));
        label.characterSpacing = 8f;
        Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(400f, 26f));

        List<string> ids = CardLibrary.SelectedDeck;
        for (int i = 0; i < ids.Count; i++)
        {
            CardLibrary.Def d = CardLibrary.Get(ids[i]);
            if (d == null) continue;

            float x = (i - (ids.Count - 1) * 0.5f) * 96f;
            Image frame = Img(deckStrip, UiArt.RoundedRect(), new Color(0.86f, 0.74f, 0.45f));
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;
            Place(frame.rectTransform, new Vector2(0.5f, 0f), new Vector2(x, 0f), new Vector2(84f, 108f));

            Image inner = Img(frame.rectTransform, UiArt.RoundedRect(), d.kind == CardLibrary.Kind.Spell ? new Color(0.5f, 0.24f, 0.62f) : new Color(0.2f, 0.38f, 0.7f));
            inner.type = Image.Type.Sliced;
            Anchor(inner.rectTransform, Vector2.zero, Vector2.one);
            inner.rectTransform.offsetMin = new Vector2(3f, 3f);
            inner.rectTransform.offsetMax = new Vector2(-3f, -3f);

            Image icon = Img(frame.rectTransform, UiArt.GetIcon(UiArt.IconForId(d.id)), Color.white);
            Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(62f, 62f));

            Image gem = Img(frame.rectTransform, UiArt.Circle(), new Color(0.85f, 0.35f, 1f));
            Place(gem.rectTransform, new Vector2(0f, 1f), new Vector2(14f, 2f), new Vector2(28f, 28f));
            TMP_Text cost = Txt(gem.rectTransform, d.cost.ToString(), 18, Color.white);
            Anchor(cost.rectTransform, Vector2.zero, Vector2.one);

            TMP_Text t = Txt(frame.rectTransform, d.title, 13, Color.white);
            t.enableAutoSizing = true; t.fontSizeMin = 9; t.fontSizeMax = 13;
            Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(78f, 18f));

            Button b = frame.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(OnDeck);
        }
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

        // Колода гравця з екрана вибору та колода AI за складністю.
        CardLibrary.ApplyToDeck(FindAnyObjectByType<CardDeckManager>());
        EnemyAIController enemy = FindAnyObjectByType<EnemyAIController>();
        if (enemy != null)
        {
            CardLibrary.ApplyToEnemy(enemy, Difficulty);
            enemy.RebuildDeck();
        }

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

    // Іконка-гліф ліворуч від тексту кнопки.
    private void AddGlyph(TMP_Text label, UiArt.Glyph glyph, float size)
    {
        RectTransform button = (RectTransform)label.transform.parent;
        Image g = Img(button, UiArt.GetGlyph(glyph), new Color(1f, 1f, 1f, 0.9f));
        Place(g.rectTransform, new Vector2(0f, 0.5f), new Vector2(size * 0.5f + 26f, 0f), new Vector2(size, size));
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

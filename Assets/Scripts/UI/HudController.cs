using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Новий ігровий інтерфейс, що будується з коду при старті сцени.
// Логіка гри не змінюється: картки HUD викликають ті самі кнопки
// CardDeckManager, а дані беруться з EnergySystem, MatchTimer,
// GameResultManager. Старий простий UI ховається.
public class HudController : MonoBehaviour
{
    // ---------- посилання на ігрові системи ----------
    private CardDeckManager deck;
    private EnergySystem energy;
    private MatchTimer timer;
    private GameResultManager result;
    private RestartManager restart;
    private EnemyAIController ai;
    private UnitPlacementController placement;
    private SpellController spells;

    private TMP_FontAsset font;
    private RectTransform root;

    // ---------- елементи HUD ----------
    private class CardView
    {
        public RectTransform rect;
        public Image frame;
        public Image glow;
        public Image icon;
        public Image inner;
        public Image iconShadow;
        public TMP_Text title;
        public TMP_Text cost;
        public Image costGem;
        public Image dim;
        public TMP_Text hotkey;
        public int slot;
        public Vector2 basePos;
        public float hover;
        public float pop;
        public CardDeckManager.Card shown;
    }

    private readonly List<CardView> cardViews = new List<CardView>();
    private Image nextIcon;
    private TMP_Text nextTitle;

    private readonly List<Image> energyCells = new List<Image>();
    private Image energyProgress;
    private TMP_Text energyText;

    private TMP_Text timerText;
    private Image timerPanel;
    private TMP_Text doubleEnergyLabel;

    private TMP_Text playerCrowns;
    private TMP_Text enemyCrowns;
    private TMP_Text aiLabel;

    private GameObject resultPanel;
    private TMP_Text resultTitle;
    private TMP_Text resultDetails;
    private CanvasGroup resultGroup;
    private float resultShownAt = -1f;

    private TMP_Text bannerText;
    private float bannerUntil;

    private TMP_Text hintText;

    private readonly Dictionary<BuildingHealth, WorldBar> buildingBars = new Dictionary<BuildingHealth, WorldBar>();

    private class WorldBar
    {
        public RectTransform rect;
        public Image fill;
        public Image lag;
        public TMP_Text label;
        public float shown;
    }

    private static readonly Color PlayerColor = new Color(0.25f, 0.6f, 1f);
    private static readonly Color EnemyColor = new Color(1f, 0.32f, 0.27f);
    private static readonly Color EnergyColor = new Color(0.85f, 0.35f, 1f);
    private static readonly Color PanelColor = new Color(0.07f, 0.06f, 0.12f, 0.82f);

    // ===================================================
    // АВТОЗАПУСК
    // ===================================================

    internal static void Bootstrap()
    {
        if (FindAnyObjectByType<CardDeckManager>() == null)
            return; // не ігрова сцена

        new GameObject("HUD").AddComponent<HudController>();
    }

    private void Start()
    {
        deck = FindAnyObjectByType<CardDeckManager>();
        energy = deck != null ? deck.energySystem : null;
        timer = FindAnyObjectByType<MatchTimer>();
        result = FindAnyObjectByType<GameResultManager>();
        restart = FindAnyObjectByType<RestartManager>();
        ai = FindAnyObjectByType<EnemyAIController>();
        placement = FindAnyObjectByType<UnitPlacementController>();
        spells = FindAnyObjectByType<SpellController>();

        PickFont();
        HideOldUi();
        BuildCanvas();
        BuildTopBar();
        BuildCards();
        BuildEnergyBar();
        BuildTooltip();
        BuildResultPanel();
        BuildBanner();
        BuildBuildingBars();

        group = gameObject.AddComponent<CanvasGroup>();
        menuWasOpen = MainMenuController.IsOpen;
        group.alpha = menuWasOpen ? 0f : 1f; // не "блимати" HUD під меню в першому кадрі
        if (!menuWasOpen)
            ShowBanner("БІЙ!", 1.4f);

#if UNITY_EDITOR
        // Автотест у редакторі: якщо існує файл Temp/arcane_autotest,
        // матч грається AI проти AI на швидкості ×3 (для перевірки балансу).
        if (System.IO.File.Exists("Temp/arcane_autotest"))
        {
            ToggleDemo();
            Time.timeScale = 3f;
        }
#endif
    }

    private void PickFont()
    {
        TMP_Text any = FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include);
        font = any != null ? any.font : TMP_Settings.defaultFontAsset;
    }

    // Старий інтерфейс лишається на сцені (на ньому тримаються посилання
    // в Inspector), але ми його не показуємо.
    private void HideOldUi()
    {
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
        {
            if (c.GetComponentInParent<HudController>() != null ||
                c.GetComponentInParent<MainMenuController>() != null)
                continue;
            c.enabled = false;
        }
    }

    // ===================================================
    // ПОБУДОВА
    // ===================================================

    private void BuildCanvas()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.6f;

        gameObject.AddComponent<GraphicRaycaster>();
        root = (RectTransform)transform;

        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }
    }

    private void BuildTopBar()
    {
        // Таймер.
        timerPanel = Panel(root, "Timer", new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(230f, 84f), PanelColor);
        timerText = Text(timerPanel.rectTransform, "04:00", 54, Color.white, TextAlignmentOptions.Center);
        Stretch(timerText.rectTransform, 0f);

        doubleEnergyLabel = Text(root, "×2 ЕНЕРГІЯ", 28, EnergyColor, TextAlignmentOptions.Center);
        Place(doubleEnergyLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(320f, 40f));
        doubleEnergyLabel.gameObject.SetActive(false);

        // Рахунок знищених башт ("корони").
        Image left = Panel(root, "PlayerScore", new Vector2(0.5f, 1f), new Vector2(-230f, -30f), new Vector2(190f, 64f), PanelColor);
        playerCrowns = Text(left.rectTransform, "Ви  0", 34, PlayerColor, TextAlignmentOptions.Center);
        Stretch(playerCrowns.rectTransform, 0f);

        Image right = Panel(root, "EnemyScore", new Vector2(0.5f, 1f), new Vector2(230f, -30f), new Vector2(190f, 64f), PanelColor);
        enemyCrowns = Text(right.rectTransform, "0  AI", 34, EnemyColor, TextAlignmentOptions.Center);
        Stretch(enemyCrowns.rectTransform, 0f);

        // Що зараз думає AI (корисно для демонстрації).
        aiLabel = Text(root, "", 20, new Color(1f, 0.75f, 0.7f, 0.85f), TextAlignmentOptions.TopRight);
        Place(aiLabel.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(620f, 120f));
        aiLabel.rectTransform.pivot = new Vector2(1f, 1f);

        hintText = Text(root, "", 26, new Color(1f, 1f, 1f, 0.9f), TextAlignmentOptions.Center);
        Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(900f, 40f));
    }

    private void BuildCards()
    {
        float cardW = 150f, cardH = 196f, gap = 18f;
        float totalW = cardW * 4 + gap * 3;

        Image tray = Panel(root, "CardTray", new Vector2(0.5f, 0f), new Vector2(40f, 18f),
            new Vector2(totalW + 230f, cardH + 86f), new Color(0.05f, 0.04f, 0.09f, 0.75f));
        tray.rectTransform.pivot = new Vector2(0.5f, 0f);

        // "Наступна" карта.
        Image next = Panel(tray.rectTransform, "Next", new Vector2(0f, 1f), new Vector2(26f + 50f, -18f), new Vector2(100f, 128f),
            new Color(0.18f, 0.16f, 0.26f, 1f));
        next.rectTransform.pivot = new Vector2(0.5f, 1f);
        TMP_Text nextLabel = Text(tray.rectTransform, "Далі", 20, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Center);
        Place(nextLabel.rectTransform, new Vector2(0f, 1f), new Vector2(76f, -158f), new Vector2(100f, 26f));

        nextIcon = NewImage(next.rectTransform, "Icon", null, Color.white);
        Place(nextIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(70f, 70f));
        nextTitle = Text(next.rectTransform, "", 16, Color.white, TextAlignmentOptions.Center);
        Place(nextTitle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(96f, 24f));

        for (int i = 0; i < 4; i++)
        {
            CardView v = new CardView { slot = i };

            float x = 180f + i * (cardW + gap) + cardW * 0.5f;
            Image frame = Panel(tray.rectTransform, "Card" + i, new Vector2(0f, 1f), new Vector2(x, -14f), new Vector2(cardW, cardH),
                new Color(0.86f, 0.74f, 0.45f)); // золота рамка
            frame.rectTransform.pivot = new Vector2(0.5f, 1f);
            v.rect = frame.rectTransform;
            v.frame = frame;
            v.basePos = v.rect.anchoredPosition;

            // Сяйво вибраної карти — окремий об'єкт ПОЗАДУ карти.
            v.glow = NewImage(tray.rectTransform, "Glow" + i, UiArt.RoundedRect(), new Color(1f, 0.9f, 0.4f, 0f));
            v.glow.type = Image.Type.Sliced;
            v.glow.rectTransform.SetSiblingIndex(v.rect.GetSiblingIndex());

            // Основне поле карти (колір залежить від типу) з градієнтом.
            v.inner = NewImage(v.rect, "Inner", UiArt.RoundedRect(), new Color(0.2f, 0.3f, 0.55f));
            v.inner.type = Image.Type.Sliced;
            Stretch(v.inner.rectTransform, 5f);

            Image shade = NewImage(v.rect, "Shade", UiArt.Gradient(), new Color(0f, 0f, 0f, 0.35f));
            Stretch(shade.rectTransform, 5f);
            shade.rectTransform.localScale = new Vector3(1f, -1f, 1f); // темніше донизу

            Image shine = NewImage(v.rect, "Shine", UiArt.Gradient(), new Color(1f, 1f, 1f, 0.16f));
            Stretch(shine.rectTransform, 6f);
            shine.rectTransform.anchorMin = new Vector2(0f, 0.55f);

            // Світле коло за іконкою.
            Image halo = NewImage(v.rect, "Halo", VfxLibrary.SoftCircleSprite, new Color(1f, 1f, 1f, 0.28f));
            Place(halo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(150f, 150f));

            Image iconShadow = NewImage(v.rect, "IconShadow", null, new Color(0f, 0f, 0f, 0.35f));
            Place(iconShadow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(4f, 9f), new Vector2(104f, 104f));
            v.iconShadow = iconShadow;

            v.icon = NewImage(v.rect, "Icon", null, Color.white);
            Place(v.icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(104f, 104f));

            // Стрічка з назвою внизу.
            Image ribbon = NewImage(v.rect, "Ribbon", UiArt.RoundedRect(10), new Color(0.05f, 0.04f, 0.1f, 0.75f));
            ribbon.type = Image.Type.Sliced;
            Place(ribbon.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(cardW - 16f, 34f));
            ribbon.rectTransform.pivot = new Vector2(0.5f, 0f);

            v.title = Text(v.rect, "", 22, Color.white, TextAlignmentOptions.Center);
            Place(v.title.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 27f), new Vector2(cardW - 20f, 30f));
            v.title.enableAutoSizing = true;
            v.title.fontSizeMin = 14;
            v.title.fontSizeMax = 22;

            v.costGem = NewImage(v.rect, "CostGem", UiArt.Circle(), EnergyColor);
            Place(v.costGem.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(46f, 46f));
            v.cost = Text(v.costGem.rectTransform, "3", 30, Color.white, TextAlignmentOptions.Center);
            Stretch(v.cost.rectTransform, 0f);

            v.hotkey = Text(v.rect, (i + 1).ToString(), 18, new Color(1f, 1f, 1f, 0.45f), TextAlignmentOptions.TopRight);
            Place(v.hotkey.rectTransform, new Vector2(1f, 1f), new Vector2(-12f, -8f), new Vector2(30f, 24f));

            v.dim = NewImage(v.rect, "Dim", UiArt.RoundedRect(), new Color(0f, 0f, 0f, 0f));
            v.dim.type = Image.Type.Sliced;
            Stretch(v.dim.rectTransform, 0f);
            v.dim.raycastTarget = false;

            frame.raycastTarget = true; // інакше кнопка не отримує кліки
            Button b = frame.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            int slot = i;
            b.onClick.AddListener(() => OnCardClicked(slot));

            EventTrigger trigger = frame.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerEnter, () => { v.hover = 1f; hoveredSlot = slot; });
            AddTrigger(trigger, EventTriggerType.PointerExit, () => { v.hover = 0f; if (hoveredSlot == slot) hoveredSlot = -1; });

            cardViews.Add(v);
        }
    }

    // ---------- підказка до карти ----------
    private int hoveredSlot = -1;
    private RectTransform tooltip;
    private TMP_Text tooltipTitle;
    private TMP_Text tooltipBody;

    private void BuildTooltip()
    {
        Image box = Panel(root, "Tooltip", new Vector2(0.5f, 0f), new Vector2(40f, 330f), new Vector2(520f, 150f),
            new Color(0.06f, 0.05f, 0.11f, 0.94f));
        box.rectTransform.pivot = new Vector2(0.5f, 0f);
        tooltip = box.rectTransform;

        tooltipTitle = Text(tooltip, "", 30, new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.TopLeft);
        tooltipTitle.fontStyle = FontStyles.Bold;
        Place(tooltipTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(480f, 40f));

        tooltipBody = Text(tooltip, "", 21, new Color(1f, 1f, 1f, 0.9f), TextAlignmentOptions.TopLeft);
        tooltipBody.textWrappingMode = TextWrappingModes.Normal;
        Place(tooltipBody.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(480f, 90f));

        tooltip.gameObject.SetActive(false);
    }

    private void UpdateTooltip()
    {
        if (tooltip == null) return;

        if (hoveredSlot < 0 || deck == null || hoveredSlot >= deck.cards.Count || deck.PendingCard != null)
        {
            tooltip.gameObject.SetActive(false);
            return;
        }

        CardDeckManager.Card card = deck.cards[hoveredSlot];
        string id = CardLibrary.IdFromName(card.cardName);
        CardLibrary.Def d = CardLibrary.Get(id);

        tooltip.gameObject.SetActive(true);
        tooltipTitle.text = (d != null ? d.title : card.cardName) + "  <size=22><color=#d58cff>" + card.energyCost + " енергії</color></size>";
        tooltipBody.text = (d != null ? d.description.Replace("НОВИЙ. ", "").Replace("НОВА. ", "") : "") + "\n<color=#9fb3c8>" + StatsLine(id) + "</color>";

        float x = cardViews[hoveredSlot].rect.position.x;
        tooltip.position = new Vector3(x, tooltip.position.y, 0f);
    }

    private string StatsLine(string id)
    {
        GameObject prefab = PrefabFor(id);
        if (prefab != null)
        {
            UnitHealth h = prefab.GetComponent<UnitHealth>();
            UnitCombat c = prefab.GetComponent<UnitCombat>();
            UnitTeam t = prefab.GetComponent<UnitTeam>();
            string targets = c == null ? "" :
                c.attacksBuildingsOnly ? "лише будівлі" :
                (c.attacksGround ? "наземні" : "") + (c.attacksAir ? (c.attacksGround ? " + повітряні" : "повітряні") : "") +
                (c.attacksBuildings ? " + будівлі" : "");
            return "HP " + (h != null ? h.maxHealth : 0) +
                   "  •  Шкода " + (c != null ? c.damage : 0) +
                   "  •  Дальність " + (c != null ? c.attackRange.ToString("0.#") : "-") +
                   (t != null && t.isFlying ? "  •  Літає" : "") +
                   "\nЦілі: " + targets;
        }

        if (spells != null)
        {
            if (id == "fireball") return "Шкода " + spells.fireballDamage + "  •  Радіус " + spells.fireballRadius;
            if (id == "healing") return "Лікує " + spells.healingAmount + " HP  •  Радіус " + spells.healingRadius;
            if (id == "frost") return "Шкода " + spells.frostDamage + "  •  Заморожує на " + spells.frostDuration + " с";
        }
        return "";
    }

    private GameObject PrefabFor(string id)
    {
        if (id == "mage" || id == "spirit") return CardLibrary.GetUnitPrefab(id);
        if (ai == null) return null;
        foreach (EnemyAIController.EnemyCard c in ai.cards)
            if (c != null && c.prefab != null && CardLibrary.IdFromName(c.cardName) == id)
                return c.prefab;
        return null;
    }

    private void BuildEnergyBar()
    {
        RectTransform tray = (RectTransform)root.Find("CardTray");
        float width = 150f * 4 + 18f * 3;

        Image bg = Panel(tray, "EnergyBar", new Vector2(0f, 0f), new Vector2(180f + width * 0.5f, 24f), new Vector2(width, 34f),
            new Color(0.12f, 0.08f, 0.18f, 1f));

        float cellW = (width - 8f) / 10f;
        for (int i = 0; i < 10; i++)
        {
            Image cell = NewImage(bg.rectTransform, "Cell" + i, UiArt.RoundedRect(8), EnergyColor);
            cell.type = Image.Type.Sliced;
            RectTransform r = cell.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(4f + i * cellW + 1.5f, 0f);
            r.sizeDelta = new Vector2(cellW - 3f, 24f);
            energyCells.Add(cell);
        }

        energyProgress = NewImage(bg.rectTransform, "Progress", UiArt.RoundedRect(8), new Color(EnergyColor.r, EnergyColor.g, EnergyColor.b, 0.35f));
        energyProgress.type = Image.Type.Sliced;
        RectTransform pr = energyProgress.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(0f, 0.5f);
        pr.pivot = new Vector2(0f, 0.5f);

        Image gem = NewImage(tray, "EnergyGem", UiArt.Circle(), EnergyColor);
        Place(gem.rectTransform, new Vector2(0f, 0f), new Vector2(140f, 41f), new Vector2(56f, 56f));
        energyText = Text(gem.rectTransform, "5", 34, Color.white, TextAlignmentOptions.Center);
        Stretch(energyText.rectTransform, 0f);
    }

    private void BuildResultPanel()
    {
        resultPanel = new GameObject("ResultPanel", typeof(RectTransform));
        resultPanel.transform.SetParent(root, false);
        Stretch((RectTransform)resultPanel.transform, 0f);
        resultGroup = resultPanel.AddComponent<CanvasGroup>();

        Image dim = NewImage(resultPanel.transform, "Dim", null, new Color(0f, 0f, 0f, 0.6f));
        Stretch(dim.rectTransform, 0f);

        Image box = Panel(resultPanel.transform, "Box", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 440f),
            new Color(0.08f, 0.07f, 0.14f, 0.95f));

        resultTitle = Text(box.rectTransform, "ПЕРЕМОГА!", 96, Color.white, TextAlignmentOptions.Center);
        Place(resultTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(700f, 130f));
        resultTitle.fontStyle = FontStyles.Bold;

        resultDetails = Text(box.rectTransform, "", 30, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center);
        Place(resultDetails.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(660f, 120f));

        Image btn = Panel(box.rectTransform, "Restart", new Vector2(0.5f, 0f), new Vector2(-130f, 70f), new Vector2(320f, 86f),
            new Color(0.25f, 0.65f, 0.3f));
        TMP_Text bt = Text(btn.rectTransform, "ГРАТИ ЗНОВУ", 36, Color.white, TextAlignmentOptions.Center);
        Stretch(bt.rectTransform, 0f);
        bt.fontStyle = FontStyles.Bold;

        btn.raycastTarget = true;
        Button b = btn.gameObject.AddComponent<Button>();
        ColorBlock cb = b.colors;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        b.colors = cb;
        b.onClick.AddListener(() =>
        {
            GameAudio.Play(GameAudio.Sfx.UiClick);
            MainMenuController.SkipNextMenu = true; // одразу новий бій
            if (restart != null) restart.RestartGame();
        });

        Image menuBtn = Panel(box.rectTransform, "Menu", new Vector2(0.5f, 0f), new Vector2(190f, 70f), new Vector2(220f, 86f),
            new Color(0.3f, 0.3f, 0.42f));
        TMP_Text mt = Text(menuBtn.rectTransform, "МЕНЮ", 34, Color.white, TextAlignmentOptions.Center);
        Stretch(mt.rectTransform, 0f);
        mt.fontStyle = FontStyles.Bold;
        menuBtn.raycastTarget = true;
        Button mb = menuBtn.gameObject.AddComponent<Button>();
        mb.colors = cb;
        mb.onClick.AddListener(() =>
        {
            GameAudio.Play(GameAudio.Sfx.UiClick);
            MainMenuController.SkipNextMenu = false;
            if (restart != null) restart.RestartGame();
        });

        resultPanel.SetActive(false);
    }

    private void BuildBanner()
    {
        bannerText = Text(root, "", 120, Color.white, TextAlignmentOptions.Center);
        Place(bannerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1200f, 180f));
        bannerText.fontStyle = FontStyles.Bold;
        bannerText.outlineWidth = 0.2f;
        bannerText.outlineColor = new Color32(20, 10, 40, 255);
    }

    // Смуги HP над баштами й фортецями (з числом HP).
    private void BuildBuildingBars()
    {
        foreach (BuildingHealth b in BuildingHealth.Snapshot())
        {
            BuildingTeam t = b.GetComponent<BuildingTeam>();
            bool player = t == null || t.isPlayerBuilding;

            Image bg = Panel(root, "HP_" + b.name, new Vector2(0f, 0f), Vector2.zero,
                new Vector2(b.isMainCastle ? 120f : 92f, 20f), new Color(0.05f, 0.05f, 0.08f, 0.85f));
            bg.transform.SetAsFirstSibling();

            Image lag = NewImage(bg.rectTransform, "Lag", UiArt.RoundedRect(8), new Color(1f, 0.9f, 0.6f, 0.9f));
            lag.type = Image.Type.Sliced;
            Image fill = NewImage(bg.rectTransform, "Fill", UiArt.RoundedRect(8), player ? PlayerColor : EnemyColor);
            fill.type = Image.Type.Sliced;

            foreach (Image img in new[] { lag, fill })
            {
                RectTransform r = img.rectTransform;
                r.anchorMin = new Vector2(0f, 0f);
                r.anchorMax = new Vector2(1f, 1f);
                r.pivot = new Vector2(0f, 0.5f);
                r.offsetMin = new Vector2(3f, 3f);
                r.offsetMax = new Vector2(-3f, -3f);
            }

            TMP_Text label = Text(bg.rectTransform, "", 15, Color.white, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 0f);
            label.outlineWidth = 0.25f;
            label.outlineColor = new Color32(0, 0, 0, 255);

            buildingBars[b] = new WorldBar { rect = bg.rectTransform, fill = fill, lag = lag, label = label, shown = 1f };
        }
    }

    // ===================================================
    // ОНОВЛЕННЯ
    // ===================================================

    private CanvasGroup group;
    private bool menuWasOpen;

    private float diagNext;
    private int diagFrames;

    private void Update()
    {
#if UNITY_EDITOR
        // Діагностика продуктивності (лише в Editor): FPS і кількість юнітів.
        diagFrames++;
        if (Time.unscaledTime >= diagNext)
        {
            if (diagNext > 0f)
                Debug.Log("DIAG fps=" + (diagFrames / 10f).ToString("0") + " units=" + UnitTeam.Snapshot().Length +
                          " time=" + (timer != null ? timer.timeRemaining.ToString("0") : "?"));
            diagNext = Time.unscaledTime + 10f;
            diagFrames = 0;
        }
#endif
        // Поки відкрите головне меню — HUD прихований.
        bool menuOpen = MainMenuController.IsOpen;
        group.alpha = Mathf.MoveTowards(group.alpha, menuOpen ? 0f : 1f, Time.unscaledDeltaTime * 3f);
        group.blocksRaycasts = !menuOpen;

        if (menuWasOpen && !menuOpen)
            ShowBanner("БІЙ!", 1.4f);
        menuWasOpen = menuOpen;

        if (menuOpen)
            return;

        HandleHotkeys();
        UpdateTimer();
        UpdateCards();
        UpdateEnergy();
        UpdateScore();
        UpdateBuildingBars();
        UpdateUnitBars();
        UpdateHint();
        UpdateTooltip();
        UpdateBanner();
        UpdateResult();
    }

    private void HandleHotkeys()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame) OnCardClicked(0);
        if (Keyboard.current.digit2Key.wasPressedThisFrame) OnCardClicked(1);
        if (Keyboard.current.digit3Key.wasPressedThisFrame) OnCardClicked(2);
        if (Keyboard.current.digit4Key.wasPressedThisFrame) OnCardClicked(3);

        if (Keyboard.current.f1Key.wasPressedThisFrame && aiLabel != null)
            aiLabel.enabled = !aiLabel.enabled;

        // F9 — демо-режим: за гравця теж грає AI (для показу та перевірки балансу).
        if (Keyboard.current.f9Key.wasPressedThisFrame)
            ToggleDemo();

        // F10 — прискорення часу ×3 (для тестування повного матчу).
        if (Keyboard.current.f10Key.wasPressedThisFrame && (result == null || !result.MatchEnded))
            Time.timeScale = Time.timeScale > 1.5f ? 1f : 3f;
    }

    private void UpdateTimer()
    {
        if (timer == null) return;

        int total = Mathf.CeilToInt(Mathf.Max(0f, timer.timeRemaining));
        timerText.text = $"{total / 60}:{total % 60:00}";

        bool final = timer.timeRemaining <= 60f && timer.timeRemaining > 0f;
        doubleEnergyLabel.gameObject.SetActive(final);

        if (final)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            timerText.color = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.35f), pulse);
            doubleEnergyLabel.alpha = 0.6f + 0.4f * pulse;
        }
        else
        {
            timerText.color = Color.white;
        }

        if (!final && timer.timeRemaining <= 61f && timer.timeRemaining > 60f && bannerUntil < Time.unscaledTime)
            ShowBanner("ОСТАННЯ ХВИЛИНА!", 1.6f);
    }

    private void UpdateCards()
    {
        if (deck == null) return;

        for (int i = 0; i < cardViews.Count; i++)
        {
            CardView v = cardViews[i];
            CardDeckManager.Card card = i < deck.cards.Count ? deck.cards[i] : null;

            if (card != v.shown)
            {
                v.shown = card;
                v.pop = 1f;
                ApplyCardLook(v, card);
            }

            if (card == null) continue;

            bool affordable = energy != null && energy.currentEnergy >= card.energyCost;
            bool selected = deck.PendingCard == card;

            v.dim.color = new Color(0f, 0f, 0f, affordable ? 0f : 0.5f);
            v.cost.color = affordable ? Color.white : new Color(1f, 0.6f, 0.6f);
            float glowPulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 8f);
            v.glow.color = new Color(1f, 0.85f, 0.35f, selected ? glowPulse : 0f);

            v.pop = Mathf.MoveTowards(v.pop, 0f, Time.unscaledDeltaTime * 3f);
            float lift = (selected ? 26f : 0f) + v.hover * 10f;
            v.rect.anchoredPosition = Vector2.Lerp(v.rect.anchoredPosition, v.basePos + new Vector2(0f, lift), Time.unscaledDeltaTime * 14f);
            float scale = 1f + v.hover * 0.04f + (selected ? 0.05f : 0f) - v.pop * 0.25f;
            v.rect.localScale = Vector3.one * scale;

            RectTransform g = v.glow.rectTransform;
            g.anchorMin = v.rect.anchorMin;
            g.anchorMax = v.rect.anchorMax;
            g.pivot = v.rect.pivot;
            g.anchoredPosition = v.rect.anchoredPosition + new Vector2(0f, 8f);
            g.sizeDelta = v.rect.sizeDelta + new Vector2(16f, 16f);
            g.localScale = v.rect.localScale;
        }

        // Наступна карта в черзі.
        int nextIndex = deck.availableCards;
        if (nextIndex < deck.cards.Count)
        {
            CardDeckManager.Card next = deck.cards[nextIndex];
            nextIcon.sprite = UiArt.GetIcon(IconFor(next));
            nextTitle.text = DisplayName(next);
        }
    }

    private void ApplyCardLook(CardView v, CardDeckManager.Card card)
    {
        if (card == null)
        {
            v.rect.gameObject.SetActive(false);
            return;
        }

        v.rect.gameObject.SetActive(true);
        UiArt.Icon icon = IconFor(card);
        bool spell = icon == UiArt.Icon.Fireball || icon == UiArt.Icon.Healing || icon == UiArt.Icon.Frost;

        v.icon.sprite = UiArt.GetIcon(icon);
        v.iconShadow.sprite = v.icon.sprite;
        v.title.text = DisplayName(card);
        v.cost.text = card.energyCost.ToString();
        v.inner.color = spell ? new Color(0.5f, 0.24f, 0.62f) : new Color(0.2f, 0.38f, 0.7f);
    }

    private void UpdateEnergy()
    {
        if (energy == null) return;

        int whole = Mathf.FloorToInt(energy.currentEnergy);
        energyText.text = whole.ToString();

        for (int i = 0; i < energyCells.Count; i++)
        {
            bool full = i < whole;
            Color c = full ? EnergyColor : new Color(0.25f, 0.15f, 0.32f);
            if (full && i == whole - 1)
                c = Color.Lerp(c, Color.white, 0.15f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f));
            energyCells[i].color = c;
        }

        // Заповнення наступної клітинки.
        if (whole < energyCells.Count)
        {
            RectTransform cell = energyCells[whole].rectTransform;
            RectTransform pr = energyProgress.rectTransform;
            pr.gameObject.SetActive(true);
            pr.anchoredPosition = cell.anchoredPosition;
            pr.sizeDelta = new Vector2(cell.sizeDelta.x * energy.RegenProgress, cell.sizeDelta.y);
        }
        else
        {
            energyProgress.gameObject.SetActive(false);
        }
    }

    private void UpdateScore()
    {
        if (result == null) return;

        // Кількість знищених ворожих башт кожною стороною.
        playerCrowns.text = "Ви:  " + result.DestroyedEnemyTowers;
        enemyCrowns.text = result.DestroyedPlayerTowers + "  :AI";

        if (ai != null && aiLabel.enabled)
            aiLabel.text = "AI: " + ai.LastDecision +
                (demoAi != null ? "\n<color=#7fb4ff>Ви (демо): " + demoAi.LastDecision + "</color>" : "") +
                (Time.timeScale > 1.5f ? "\n<color=#ffffff>Швидкість ×3</color>" : "");
    }

    private void UpdateBuildingBars()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        float scale = root.lossyScale.x > 0f ? root.lossyScale.x : 1f;

        foreach (var pair in buildingBars)
        {
            BuildingHealth b = pair.Key;
            WorldBar bar = pair.Value;

            if (b == null || b.IsDestroyed)
            {
                if (bar.rect != null) bar.rect.gameObject.SetActive(false);
                continue;
            }

            Bounds bounds = GetBounds(b.gameObject);
            Vector3 top = new Vector3(bounds.center.x, bounds.max.y + 0.25f, bounds.center.z);
            Vector3 screen = cam.WorldToScreenPoint(top);

            bar.rect.gameObject.SetActive(screen.z > 0f);
            bar.rect.position = new Vector3(screen.x, screen.y + 14f * scale, 0f);

            float k = b.maxHealth > 0 ? (float)b.CurrentHealth / b.maxHealth : 0f;
            bar.fill.rectTransform.anchorMax = new Vector2(k, 1f);

            bar.shown = Mathf.MoveTowards(bar.shown, k, Time.unscaledDeltaTime * 0.5f);
            if (bar.shown < k) bar.shown = k;
            bar.lag.rectTransform.anchorMax = new Vector2(bar.shown, 1f);

            bar.label.text = b.CurrentHealth.ToString();
        }
    }

    // ---------- Смужки здоров'я над бійцями ----------
    private class UnitBar
    {
        public RectTransform rect;
        public Image fill;
        public Image lag;
        public float shown = 1f;
        public float height;
    }

    private readonly Dictionary<UnitHealth, UnitBar> unitBars = new Dictionary<UnitHealth, UnitBar>();
    private readonly List<UnitHealth> unitBarsToRemove = new List<UnitHealth>();

    private UnitBar CreateUnitBar(UnitHealth h, bool player)
    {
        Image bg = Panel(root, "UnitHP", Vector2.zero, Vector2.zero, new Vector2(46f, 9f), new Color(0.04f, 0.04f, 0.07f, 0.85f));
        bg.transform.SetAsFirstSibling();
        bg.raycastTarget = false;

        Image lag = NewImage(bg.rectTransform, "Lag", UiArt.RoundedRect(8), new Color(1f, 0.92f, 0.65f, 0.95f));
        lag.type = Image.Type.Sliced;
        Image fill = NewImage(bg.rectTransform, "Fill", UiArt.RoundedRect(8), player ? PlayerColor : EnemyColor);
        fill.type = Image.Type.Sliced;
        foreach (Image img in new[] { lag, fill })
        {
            img.raycastTarget = false;
            RectTransform r = img.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0f, 0.5f);
            r.offsetMin = new Vector2(1.5f, 1.5f);
            r.offsetMax = new Vector2(-1.5f, -1.5f);
        }

        Bounds bounds = GetBounds(h.gameObject);
        return new UnitBar { rect = bg.rectTransform, fill = fill, lag = lag, height = Mathf.Max(0.6f, bounds.max.y - h.transform.position.y) };
    }

    private void UpdateUnitBars()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        foreach (UnitTeam t in UnitTeam.Snapshot())
        {
            if (t == null) continue;
            UnitHealth h = t.GetComponent<UnitHealth>();
            if (h == null || h.IsDestroyed || unitBars.ContainsKey(h)) continue;
            unitBars[h] = CreateUnitBar(h, t.isPlayerUnit);
        }

        unitBarsToRemove.Clear();
        foreach (var pair in unitBars)
        {
            UnitHealth h = pair.Key;
            UnitBar bar = pair.Value;
            if (h == null || h.IsDestroyed)
            {
                if (bar.rect != null) Destroy(bar.rect.gameObject);
                unitBarsToRemove.Add(h);
                continue;
            }

            Vector3 top = h.transform.position + Vector3.up * (bar.height + 0.18f);
            Vector3 screen = cam.WorldToScreenPoint(top);
            bar.rect.gameObject.SetActive(screen.z > 0f);
            bar.rect.position = new Vector3(screen.x, screen.y, 0f);

            float k = h.maxHealth > 0 ? Mathf.Clamp01((float)h.CurrentHealth / h.maxHealth) : 0f;
            bar.fill.rectTransform.anchorMax = new Vector2(k, 1f);
            bar.shown = Mathf.MoveTowards(bar.shown, k, Time.unscaledDeltaTime * 0.8f);
            if (bar.shown < k) bar.shown = k;
            bar.lag.rectTransform.anchorMax = new Vector2(bar.shown, 1f);
        }
        foreach (UnitHealth h in unitBarsToRemove) unitBars.Remove(h);
    }

    private void UpdateHint()
    {
        if (deck != null && deck.PendingCard != null)
        {

            bool spell = spells != null && spells.IsTargeting;
            hintText.text = spell
                ? "Оберіть ціль заклинання  •  ПКМ / Esc — скасувати"
                : "Оберіть місце на своїй половині  •  ПКМ / Esc — скасувати";
        }
        else
        {
            hintText.text = "";
        }
    }

    private void UpdateBanner()
    {
        float left = bannerUntil - Time.unscaledTime;
        if (left <= 0f)
        {
            bannerText.text = "";
            return;
        }

        float a = Mathf.Clamp01(left / 0.4f);
        bannerText.alpha = a;
        float s = 1f + Mathf.Max(0f, left - (bannerUntil - Time.unscaledTime)) * 0f;
        bannerText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((Time.unscaledTime - (bannerUntil - 1.5f)) * 4f)) * s;
    }

    private void ShowBanner(string text, float duration)
    {
        bannerText.text = text;
        bannerUntil = Time.unscaledTime + duration;
    }

    private void UpdateResult()
    {
        if (result == null || !result.MatchEnded)
            return;

        if (!resultPanel.activeSelf)
        {
            resultPanel.SetActive(true);
            resultShownAt = Time.unscaledTime;

            string r = result.LastResult;
            if (r == "VICTORY")
            {
                resultTitle.text = "ПЕРЕМОГА!";
                resultTitle.color = new Color(1f, 0.85f, 0.3f);
            }
            else if (r == "DEFEAT")
            {
                resultTitle.text = "ПОРАЗКА";
                resultTitle.color = EnemyColor;
            }
            else
            {
                resultTitle.text = "НІЧИЯ";
                resultTitle.color = new Color(0.8f, 0.85f, 1f);
            }

            resultDetails.text =
                "Знищено башт:  " + result.DestroyedEnemyTowers + " : " + result.DestroyedPlayerTowers +
                "\n" + ReasonText();

            if (placement != null) placement.CancelPlacement();
            if (spells != null) spells.CancelSpell();

            CelebrateResult(r);
        }

        float t = Mathf.Clamp01((Time.unscaledTime - resultShownAt) / 0.35f);
        resultGroup.alpha = t;
        resultTitle.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, 1f - Mathf.Pow(1f - t, 3f));
    }

    // Конфеті й зірки при перемозі, падаючий попіл при поразці.
    private void CelebrateResult(string r)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 front = cam.transform.position + cam.transform.forward * 6f + cam.transform.up * 2.5f;

        if (r == "VICTORY")
        {
            Color[] palette = { new Color(1f, 0.85f, 0.3f), new Color(0.4f, 0.75f, 1f), new Color(1f, 0.45f, 0.5f), new Color(0.5f, 1f, 0.55f) };
            foreach (Color c in palette)
            {
                VfxLibrary.Emit(front, new VfxLibrary.Burst
                {
                    count = 40, lifetime = new Vector2(2.5f, 4f), speed = new Vector2(2f, 5f),
                    size = new Vector2(0.06f, 0.12f), startColor = c, endColor = new Color(c.r, c.g, c.b, 0f),
                    gravity = 0.35f, radius = 2.5f, additive = false, noise = 0.6f,
                    shape = ParticleSystemShapeType.Hemisphere, rotation = new Vector3(-90f, 0f, 0f),
                    unscaledTime = true, drag = 0.8f
                });
            }

            VfxLibrary.Emit(front, new VfxLibrary.Burst
            {
                count = 30, lifetime = new Vector2(1f, 2f), speed = new Vector2(1f, 3f),
                size = new Vector2(0.1f, 0.25f), startColor = new Color(1f, 0.95f, 0.6f),
                endColor = new Color(1f, 0.8f, 0.3f, 0f), radius = 1.5f, unscaledTime = true, sizeEnd = 0.2f
            });
        }
        else if (r == "DEFEAT")
        {
            VfxLibrary.Emit(front + cam.transform.up * 2f, new VfxLibrary.Burst
            {
                count = 0, rate = 25f, duration = 4f,
                lifetime = new Vector2(3f, 5f), speed = new Vector2(0.1f, 0.4f),
                size = new Vector2(0.05f, 0.1f), startColor = new Color(0.4f, 0.38f, 0.42f, 0.8f),
                endColor = new Color(0.2f, 0.2f, 0.2f, 0f), gravity = 0.05f, radius = 4f,
                additive = false, noise = 0.3f, unscaledTime = true
            });
        }
    }

    private string ReasonText()
    {
        bool castleDown = result.playerCastle == null || result.playerCastle.IsDestroyed ||
                          result.enemyCastle == null || result.enemyCastle.IsDestroyed;

        if (castleDown)
            return "Головну фортецю зруйновано";

        if (result.DestroyedEnemyTowers != result.DestroyedPlayerTowers)
            return "Час вийшов — більше знищених башт";

        return "Час вийшов — порівняно сумарне HP споруд";
    }

    // ===================================================
    // КАРТИ
    // ===================================================

    private void OnCardClicked(int slot)
    {
        if (deck == null || slot >= deck.cards.Count || (result != null && result.MatchEnded))
            return;

        CardDeckManager.Card card = deck.cards[slot];
        if (card == null) return;

        // Повторний клік по вибраній карті — скасування.
        if (deck.PendingCard == card)
        {
            CancelPending();
            return;
        }

        // Клік по іншій карті — замінюємо вибір.
        if (deck.IsBusy)
            CancelPending();

        if (energy != null && energy.currentEnergy < card.energyCost)
        {
            GameAudio.Play(GameAudio.Sfx.Denied);
            cardViews[slot].pop = 0.4f;
            return;
        }

        GameAudio.Play(GameAudio.Sfx.UiClick);
        deck.PlayCard(card);
    }

    private EnemyAIController demoAi;

    public void ToggleDemo()
    {
        if (demoAi != null)
        {
            Destroy(demoAi.gameObject);
            demoAi = null;
            ShowBanner("ДЕМО ВИМКНЕНО", 1f);
            return;
        }

        if (ai == null || energy == null) return;

        GameObject go = new GameObject("DemoPlayerAI");
        go.SetActive(false); // налаштовуємо поля до Start()

        demoAi = go.AddComponent<EnemyAIController>();
        demoAi.isPlayerSide = true;
        demoAi.enemyEnergy = energy;
        demoAi.matchTimer = timer;
        demoAi.spellController = spells;
        // Демо-AI грає новими картами: Маг, Вогняний дух, Крижана буря.
        demoAi.cards = BuildDemoCards(ai.cards);
        demoAi.leftSpawnPoint = Mirror(ai.leftSpawnPoint, go.transform);
        demoAi.rightSpawnPoint = Mirror(ai.rightSpawnPoint, go.transform);

        go.SetActive(true);
        ShowBanner("ДЕМО: AI проти AI", 1.4f);
    }

    private static EnemyAIController.EnemyCard[] BuildDemoCards(EnemyAIController.EnemyCard[] source)
    {
        var list = new List<EnemyAIController.EnemyCard>();
        GameObject mage = CardLibrary.GetUnitPrefab("mage");
        GameObject spirit = CardLibrary.GetUnitPrefab("spirit");

        foreach (EnemyAIController.EnemyCard c in source)
        {
            if (c == null) continue;
            string n = (c.cardName ?? "").ToLowerInvariant();
            if (n.Contains("warrior") && spirit != null)
                list.Add(new EnemyAIController.EnemyCard { cardName = "FireSpirit", prefab = spirit, energyCost = 2 });
            else if (n.Contains("drone") && mage != null)
                list.Add(new EnemyAIController.EnemyCard { cardName = "Mage", prefab = mage, energyCost = 4 });
            else
                list.Add(c);
        }

        list.Add(new EnemyAIController.EnemyCard { cardName = "Frost", kind = EnemyAIController.CardKind.Frost, energyCost = 3 });
        list.Add(new EnemyAIController.EnemyCard { cardName = "Fireball", kind = EnemyAIController.CardKind.Fireball, energyCost = 4 });
        return list.ToArray();
    }

    // Дзеркальна точка появи на половині гравця.
    private static Transform Mirror(Transform source, Transform parent)
    {
        GameObject p = new GameObject("DemoSpawn");
        p.transform.SetParent(parent, false);
        Vector3 pos = source.position;
        p.transform.position = new Vector3(pos.x, pos.y, -Mathf.Max(Mathf.Abs(pos.z), 1.2f));
        return p.transform;
    }

    private void CancelPending()
    {
        if (placement != null && placement.IsPlacing) placement.CancelPlacement();
        if (spells != null && spells.IsTargeting) spells.CancelSpell();
    }

    private static UiArt.Icon IconFor(CardDeckManager.Card card)
    {
        return UiArt.IconForId(CardLibrary.IdFromName(card.cardName));
    }

    private static string DisplayName(CardDeckManager.Card card)
    {
        CardLibrary.Def d = CardLibrary.Get(CardLibrary.IdFromName(card.cardName));
        return d != null ? d.title : card.cardName;
    }

    // ===================================================
    // ДОПОМІЖНІ МЕТОДИ ДЛЯ UI
    // ===================================================

    private Image Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        Image img = NewImage(parent, name, UiArt.RoundedRect(), color);
        img.type = Image.Type.Sliced;
        Place(img.rectTransform, anchor, pos, size);
        return img;
    }

    private static Image NewImage(Transform parent, string name, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private TMP_Text Text(Transform parent, string text, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = new Vector2(0.5f, 0.5f);
        if (anchor.y >= 1f) r.pivot = new Vector2(r.pivot.x, 1f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Stretch(RectTransform r, float inset)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = new Vector2(inset, inset);
        r.offsetMax = new Vector2(-inset, -inset);
    }

    private static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }

    private static Bounds GetBounds(GameObject go)
    {
        Bounds b = new Bounds(go.transform.position, Vector3.one);
        bool first = true;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }
}

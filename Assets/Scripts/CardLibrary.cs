using System;
using System.Collections.Generic;
using UnityEngine;

// Бібліотека всіх карт гри та вибір колоди.
// Шість базових карт налаштовані на сцені (CardDeckManager), а три нові —
// Маг, Вогняний дух і Крижана буря — створюються тут з коду на основі
// існуючих префабів (щоб не ламати сцену й посилання в Inspector).
// Гравець збирає свою колоду з 6 карт у головному меню.
public static class CardLibrary
{
    public enum Kind { Unit, Spell }

    public class Def
    {
        public string id;
        public string title;
        public string description;
        public int cost;
        public Kind kind;
    }

    // Ціна, назва й опис бійців беруться з UnitData (Assets/Resources/Units);
    // значення нижче — запасні, на випадок якщо файлу даних немає.
    public static Def[] All
    {
        get
        {
            if (!synced)
            {
                synced = true;
                foreach (Def d in all)
                {
                    UnitData data = d.kind == Kind.Unit ? UnitData.Get(d.id) : null;
                    if (data == null) continue;
                    d.cost = data.energyCost;
                    if (!string.IsNullOrEmpty(data.title)) d.title = data.title;
                    if (!string.IsNullOrEmpty(data.description)) d.description = data.description;
                }
            }
            return all;
        }
    }

    private static bool synced;

    private static readonly Def[] all =
    {
        new Def { id = "warrior", title = "Воїн", cost = 3, kind = Kind.Unit, description = "Ближній бій. Б'є лише наземні цілі." },
        new Def { id = "archer", title = "Лучник", cost = 3, kind = Kind.Unit, description = "Стріляє здалеку, б'є і дронів." },
        new Def { id = "golem", title = "Голем", cost = 5, kind = Kind.Unit, description = "Багато HP. Атакує лише будівлі." },
        new Def { id = "drone", title = "Дрон", cost = 4, kind = Kind.Unit, description = "Літає. Воїни й голем його не дістають." },
        new Def { id = "mage", title = "Маг", cost = 4, kind = Kind.Unit, description = "НОВИЙ. Магічна куля б'є по області — проти груп." },
        new Def { id = "spirit", title = "Вогняний дух", cost = 2, kind = Kind.Unit, description = "НОВИЙ. Швидкий, вибухає при першій атаці." },
        new Def { id = "fireball", title = "Вогняна куля", cost = 4, kind = Kind.Spell, description = "Шкода по області." },
        new Def { id = "healing", title = "Лікування", cost = 3, kind = Kind.Spell, description = "Відновлює HP своїм військам." },
        new Def { id = "frost", title = "Крижана буря", cost = 3, kind = Kind.Spell, description = "НОВА. Заморожує ворогів і башти на 2.5 с." },
    };

    public static readonly string[] DefaultDeck = { "warrior", "archer", "golem", "drone", "fireball", "healing" };

    private static GameObject templateRoot;
    private static GameObject mageTemplate;
    private static GameObject spiritTemplate;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        templateRoot = null; mageTemplate = null; spiritTemplate = null;
        synced = false;
    }

    public static Def Get(string id) => Array.Find(All, d => d.id == id);

    // ===================================================
    // КОЛОДА ГРАВЦЯ
    // ===================================================

    public static List<string> SelectedDeck
    {
        get
        {
            string saved = PlayerPrefs.GetString("arcane_deck", "");
            List<string> ids = new List<string>();
            foreach (string s in saved.Split(','))
                if (Get(s) != null && !ids.Contains(s)) ids.Add(s);

            return IsValid(ids, out _) ? ids : new List<string>(DefaultDeck);
        }
        set => PlayerPrefs.SetString("arcane_deck", string.Join(",", value));
    }

    // Правила із завдання: рівно 6 карт, ≥4 різні війська і ≥1 заклинання.
    public static bool IsValid(List<string> ids, out string reason)
    {
        int units = 0, spells = 0;
        foreach (string id in ids)
        {
            Def d = Get(id);
            if (d == null) continue;
            if (d.kind == Kind.Unit) units++; else spells++;
        }

        if (ids.Count != 6) { reason = "Оберіть рівно 6 карт (" + ids.Count + "/6)"; return false; }
        if (units < 4) { reason = "Потрібно щонайменше 4 війська"; return false; }
        if (spells < 1) { reason = "Потрібно щонайменше 1 заклинання"; return false; }
        reason = "Колода готова!";
        return true;
    }

    // Будує колоду CardDeckManager з вибраних карт (до його Start).
    public static void ApplyToDeck(CardDeckManager deck)
    {
        if (deck == null) return;

        // Базові карти зі сцени (з кнопками й налаштованими діями).
        Dictionary<string, CardDeckManager.Card> sceneCards = new Dictionary<string, CardDeckManager.Card>();
        List<CardDeckManager.Card> originals = deck.OriginalCards ?? deck.cards;
        foreach (CardDeckManager.Card c in originals)
        {
            string id = IdFromName(c.cardName);
            if (id != null && !sceneCards.ContainsKey(id)) sceneCards[id] = c;
        }

        List<CardDeckManager.Card> result = new List<CardDeckManager.Card>();

        foreach (string id in SelectedDeck)
        {
            if (sceneCards.TryGetValue(id, out CardDeckManager.Card existing))
            {
                existing.id = id;
                existing.energyCost = Get(id).cost; // ціна з UnitData
                result.Add(existing);
                continue;
            }

            CardDeckManager.Card card = CreateRuntimeCard(id, deck.energySystem);
            if (card != null) result.Add(card);
        }

        if (result.Count != 6)
            return; // щось пішло не так — лишаємо стандартну колоду

        // Перемішуємо, щоб кожен матч починався з різних карт.
        for (int i = result.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (result[i], result[j]) = (result[j], result[i]);
        }

        // Кнопки карт, що не увійшли в колоду, ховаємо (старий UI і так прихований).
        foreach (CardDeckManager.Card c in originals)
            if (!result.Contains(c) && c.button != null)
                c.button.gameObject.SetActive(false);

        deck.ReplaceCards(result);
    }

    public static string IdFromName(string name)
    {
        string n = (name ?? "").ToLowerInvariant();
        if (n.Contains("warrior")) return "warrior";
        if (n.Contains("archer")) return "archer";
        if (n.Contains("golem")) return "golem";
        if (n.Contains("drone")) return "drone";
        if (n.Contains("fire") && n.Contains("ball")) return "fireball";
        if (n.Contains("heal")) return "healing";
        if (n.Contains("mage")) return "mage";
        if (n.Contains("spirit")) return "spirit";
        if (n.Contains("frost")) return "frost";
        return null;
    }

    private static CardDeckManager.Card CreateRuntimeCard(string id, EnergySystem energy)
    {
        Def d = Get(id);
        if (d == null) return null;

        CardDeckManager.Card card = new CardDeckManager.Card
        {
            cardName = id == "spirit" ? "FireSpirit" : (id == "mage" ? "Mage" : "Frost"),
            energyCost = d.cost,
            id = id
        };

        if (id == "frost")
        {
            card.runtimeSpell = "frost";
            return card;
        }

        GameObject prefab = GetUnitPrefab(id);
        if (prefab == null) return null;

        GameObject host = new GameObject("RuntimeSpawner_" + id);
        RuntimeUnitSpawner spawner = host.AddComponent<RuntimeUnitSpawner>();
        spawner.unitPrefab = prefab;
        spawner.energySystem = energy;
        spawner.energyCost = d.cost;
        card.runtimeSpawner = spawner;
        return card;
    }

    // ===================================================
    // ШАБЛОНИ НОВИХ ЮНІТІВ
    // ===================================================

    public static GameObject GetUnitPrefab(string id)
    {
        EnsureTemplates();
        if (id == "mage") return mageTemplate;
        if (id == "spirit") return spiritTemplate;
        return null;
    }

    private static GameObject FindBasePrefab(string name)
    {
        EnemyAIController ai = UnityEngine.Object.FindAnyObjectByType<EnemyAIController>();
        if (ai == null) return null;
        foreach (EnemyAIController.EnemyCard c in ai.cards)
            if (c != null && c.prefab != null && c.cardName.ToLowerInvariant().Contains(name))
                return c.prefab;
        return null;
    }

    private static void EnsureTemplates()
    {
        if (templateRoot != null) return;

        // Неактивний контейнер: шаблони не "живуть" на сцені (Awake не викликається).
        templateRoot = new GameObject("UnitTemplates");
        templateRoot.SetActive(false);

        GameObject archer = FindBasePrefab("archer");
        GameObject warrior = FindBasePrefab("warrior");

        if (archer != null) mageTemplate = BuildMage(archer);
        if (warrior != null) spiritTemplate = BuildSpirit(warrior);
    }

    private static Material Lit(Color c, Color emission = default)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Material m = new Material(lit);
        m.SetColor("_BaseColor", c);
        if (emission != default)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        return m;
    }

    private static GameObject Part(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material m, Vector3 euler = default)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    // МАГ: на основі Лучника — синя мантія, капелюх, посох зі світною кулею.
    private static GameObject BuildMage(GameObject archer)
    {
        GameObject t = UnityEngine.Object.Instantiate(archer, templateRoot.transform);
        t.name = "PlayerMage";

        Material robe = Lit(new Color(0.3f, 0.28f, 0.85f));
        Material robeDark = Lit(new Color(0.2f, 0.17f, 0.6f));
        Material wood = Lit(new Color(0.45f, 0.3f, 0.18f));
        Material orb = Lit(new Color(0.85f, 0.6f, 1f), new Color(0.9f, 0.45f, 1f) * 2.5f);
        Material gold = Lit(new Color(1f, 0.8f, 0.3f));

        // Лук і сагайдак Мага не потрібні.
        foreach (Transform child in t.GetComponentsInChildren<Transform>(true))
        {
            string n = child.name;
            if (n.Contains("Bow") || n.Contains("Quiver")) child.gameObject.SetActive(false);
            else if (n.Contains("Body")) child.GetComponent<Renderer>().sharedMaterial = robe;
            else if (n.Contains("Hood")) child.GetComponent<Renderer>().sharedMaterial = robeDark;
        }

        MeshRenderer root = t.GetComponent<MeshRenderer>();
        if (root != null) root.sharedMaterial = robe;

        Bounds b = LocalBounds(t);
        float top = b.max.y;

        // Капелюх: широкі криси та конус із кількох циліндрів.
        Part(t.transform, PrimitiveType.Cylinder, new Vector3(0f, top + 0.02f, 0f), new Vector3(0.75f, 0.02f, 0.75f), robeDark);
        Part(t.transform, PrimitiveType.Cylinder, new Vector3(0f, top + 0.12f, 0f), new Vector3(0.42f, 0.1f, 0.42f), robe);
        Part(t.transform, PrimitiveType.Cylinder, new Vector3(0f, top + 0.28f, 0f), new Vector3(0.28f, 0.08f, 0.28f), robe);
        Part(t.transform, PrimitiveType.Cylinder, new Vector3(0.03f, top + 0.42f, 0f), new Vector3(0.14f, 0.07f, 0.14f), robe, new Vector3(0f, 0f, -12f));
        Part(t.transform, PrimitiveType.Sphere, new Vector3(0.06f, top + 0.52f, 0f), Vector3.one * 0.08f, gold);

        // Посох із магічною кулею.
        float side = b.extents.x + 0.12f;
        Part(t.transform, PrimitiveType.Cylinder, new Vector3(side, b.center.y + 0.1f, 0.1f), new Vector3(0.05f, b.size.y * 0.55f, 0.05f), wood);
        GameObject staffOrb = Part(t.transform, PrimitiveType.Sphere, new Vector3(side, b.center.y + b.size.y * 0.6f, 0.1f), Vector3.one * 0.17f, orb);

        Light glow = staffOrb.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.8f, 0.5f, 1f);
        glow.range = 1.2f;
        glow.intensity = 1.5f;

        // Характеристики (HP, шкода, дальність, швидкість) — у UnitData "mage".
        // Тут лише те, що стосується вигляду: магічна куля з посоха замість стріли.
        UnitCombat c = t.GetComponent<UnitCombat>();
        if (c != null)
        {
            c.usesProjectile = true;
            c.projectilePrefab = null;
            c.projectileSpawnPoint = staffOrb.transform;
        }

        return t;
    }

    // ВОГНЯНИЙ ДУХ: палаюча куля, що швидко біжить і вибухає.
    private static GameObject BuildSpirit(GameObject warrior)
    {
        GameObject t = UnityEngine.Object.Instantiate(warrior, templateRoot.transform);
        t.name = "PlayerFireSpirit";

        foreach (Transform child in t.transform)
            child.gameObject.SetActive(false);

        MeshRenderer root = t.GetComponent<MeshRenderer>();
        if (root != null) root.enabled = false;

        Bounds b = LocalBounds(warrior);
        float y = b.min.y + 0.35f;

        Material core = Lit(new Color(1f, 0.7f, 0.25f), new Color(1f, 0.45f, 0.1f) * 3f);
        Material shell = Lit(new Color(1f, 0.35f, 0.05f), new Color(1f, 0.25f, 0.02f) * 1.5f);
        Material eyes = Lit(Color.black);

        GameObject body = Part(t.transform, PrimitiveType.Sphere, new Vector3(0f, y, 0f), Vector3.one * 0.5f, shell);
        Part(body.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.7f, core);
        Part(body.transform, PrimitiveType.Sphere, new Vector3(-0.15f, 0.08f, 0.42f), Vector3.one * 0.14f, eyes);
        Part(body.transform, PrimitiveType.Sphere, new Vector3(0.15f, 0.08f, 0.42f), Vector3.one * 0.14f, eyes);

        // Полум'я над головою (частинки) і тепле світло.
        GameObject flameHost = new GameObject("Flames");
        flameHost.transform.SetParent(t.transform, false);
        flameHost.transform.localPosition = new Vector3(0f, y + 0.15f, 0f);
        ParticleSystem flames = VfxLibrary.Emit(flameHost.transform.position, new VfxLibrary.Burst
        {
            count = 0, rate = 30f, duration = 5f,
            lifetime = new Vector2(0.3f, 0.5f), speed = new Vector2(0.3f, 0.7f),
            size = new Vector2(0.15f, 0.28f),
            startColor = new Color(1f, 0.75f, 0.3f), endColor = new Color(1f, 0.15f, 0f, 0f),
            radius = 0.12f, sizeEnd = 0.1f, gravity = -0.4f
        }, flameHost.transform);
        var main = flames.main;
        main.loop = true;
        main.playOnAwake = true;
        main.stopAction = ParticleSystemStopAction.None;

        Light l = flameHost.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.55f, 0.2f);
        l.range = 1.5f;
        l.intensity = 2f;

        // Характеристики (HP, шкода, вибух, швидкість) — у UnitData "spirit".
        UnitCombat c = t.GetComponent<UnitCombat>();
        if (c != null)
            c.usesProjectile = false;

        return t;
    }

    private static Bounds LocalBounds(GameObject go)
    {
        Bounds b = new Bounds(Vector3.zero, Vector3.one * 0.5f);
        bool first = true;
        Matrix4x4 toLocal = go.transform.worldToLocalMatrix;

        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = toLocal * mf.transform.localToWorldMatrix;
            Vector3 c = m.MultiplyPoint3x4(mb.center);
            Vector3 e = mb.extents;
            Vector3 ext = new Vector3(
                Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
                Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
                Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
            Bounds wb = new Bounds(c, ext * 2f);
            if (first) { b = wb; first = false; } else b.Encapsulate(wb);
        }

        return b;
    }

    // Колода AI на складному рівні використовує й нових бійців.
    public static void ApplyToEnemy(EnemyAIController ai, int difficulty)
    {
        if (ai == null) return;

        // Ціни карт AI — з тих самих UnitData, що й у гравця.
        foreach (EnemyAIController.EnemyCard c in ai.cards)
        {
            if (c == null || c.kind != EnemyAIController.CardKind.Unit) continue;
            Def d = Get(IdFromName(c.cardName) ?? IdFromName(c.prefab != null ? c.prefab.name : null));
            if (d != null) c.energyCost = d.cost;
        }

        if (difficulty < 2) return;

        GameObject mage = GetUnitPrefab("mage");
        if (mage == null) return;

        foreach (EnemyAIController.EnemyCard c in ai.cards)
            if (c != null && c.cardName == "Mage") return; // вже замінено

        // Воїна замінюємо на Мага.
        for (int i = 0; i < ai.cards.Length; i++)
        {
            EnemyAIController.EnemyCard c = ai.cards[i];
            if (c != null && c.cardName != null && c.cardName.ToLowerInvariant().Contains("warrior"))
            {
                ai.cards[i] = new EnemyAIController.EnemyCard { cardName = "Mage", kind = EnemyAIController.CardKind.Unit, prefab = mage, energyCost = Get("mage").cost };
                break;
            }
        }
    }
}

// Спавнер для нових карт: як UnitSpawner, але налаштовується з коду.
public class RuntimeUnitSpawner : MonoBehaviour, IUnitCardSpawner
{
    public GameObject unitPrefab;
    public EnergySystem energySystem;
    public int energyCost = 3;

    public int EnergyCost
    {
        get => energyCost;
        set => energyCost = value;
    }

    public bool BeginCardPlacement(Action onSuccess, Action onCancelled)
    {
        UnitPlacementController placement = FindAnyObjectByType<UnitPlacementController>();
        if (placement == null || unitPrefab == null || energySystem == null)
            return false;

        return placement.BeginPlacement(unitPrefab, energySystem, energyCost, onSuccess, onCancelled);
    }
}

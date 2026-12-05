using System.Collections.Generic;
using UnityEngine;

// Комп'ютерний противник.
// Грає за тими самими правилами, що й гравець:
//  • колода з 6 карт: 4 у руці + 2 у черзі, використана карта йде в кінець;
//  • витрачає власну енергію (EnemyEnergySystem);
//  • ставить війська лише на своїй половині (точки появи біля доріг).
//
// Кожні reactionInterval секунд AI оцінює всі можливі дії з руки
// (карта × дорога/точка) і виконує ту, що має найвищий score.
// Якщо жодна дія не варта енергії — чекає і накопичує її.
public class EnemyAIController : MonoBehaviour
{
    public enum CardKind
    {
        Unit,
        Fireball,
        Healing,
        Frost
    }

    [System.Serializable]
    public class EnemyCard
    {
        public string cardName;
        public CardKind kind = CardKind.Unit;
        public GameObject prefab;
        public int energyCost;
    }

    [Header("Side")]
    [Tooltip("false — AI грає за противника (звичайна гра). true — AI грає за гравця (демо-режим AI проти AI).")]
    public bool isPlayerSide = false;

    [Header("References")]
    public EnergySystem enemyEnergy;
    public MatchTimer matchTimer;
    public SpellController spellController;

    [Header("Spawn Points")]
    public Transform leftSpawnPoint;
    public Transform rightSpawnPoint;

    [Header("Enemy Deck (6 cards; spells are added automatically)")]
    public EnemyCard[] cards = new EnemyCard[4];
    public int handSize = 4;

    [Header("AI Settings")]
    [Tooltip("Як часто AI переоцінює ситуацію (с).")]
    public float reactionInterval = 1f;
    [Tooltip("Максимальна пауза між атакувальними ходами, якщо енергії вдосталь (с).")]
    public float decisionInterval = 3f;
    [Tooltip("Мінімальний score, за якого дія взагалі виконується.")]
    public float minimumScore = 1f;
    [Tooltip("Ймовірність пропустити хід (робить AI слабшим на легкій складності).")]
    [Range(0f, 1f)] public float mistakeChance = 0.05f;

    [Header("Spell Settings")]
    public int minimumFireballTargets = 2;
    public int minimumHealingMissingHp = 250;

    [Header("Defense")]
    [Tooltip("Ворог ближче за цю відстань до нашої будівлі = загроза.")]
    public float threatRadius = 4.5f;

    // Поля нижче залишені для сумісності зі старими налаштуваннями сцени.
    [HideInInspector] public int availableEnergyReserve = 1;
    [HideInInspector] public float spellCheckRadius = 3f;
    [HideInInspector] public int minimumHealingTargets = 1;
    [HideInInspector] public float laneCheckRadius = 3f;

    public string LastDecision { get; private set; } = "";

    private readonly List<EnemyCard> deck = new List<EnemyCard>();
    private float nextReactionTime;
    private float lastPlayTime;
    private bool isMatchFinished;

    // Знімок поля на момент рішення (щоб не шукати об'єкти багато разів).
    private readonly List<UnitTeam> playerUnits = new List<UnitTeam>();
    private readonly List<UnitTeam> aiUnits = new List<UnitTeam>();
    private readonly List<BuildingHealth> aiBuildings = new List<BuildingHealth>();
    private readonly List<BuildingHealth> playerBuildings = new List<BuildingHealth>();

    private struct Plan
    {
        public EnemyCard card;
        public Vector3 position;
        public Transform spawnPoint;
        public float score;
        public string reason;
    }

    // ===================================================
    // СТАРТ
    // ===================================================

    private void Start()
    {
        GameResultManager.OnMatchEnded += HandleMatchEnded;
        BuildDeck();
        lastPlayTime = Time.time;
        nextReactionTime = Time.time + 2f; // невелика пауза на початку
    }

    // Перебудова колоди (після зміни складності в меню).
    public void RebuildDeck()
    {
        BuildDeck();
    }

    private void BuildDeck()
    {
        deck.Clear();

        bool hasFireball = false;
        bool hasHealing = false;

        foreach (EnemyCard card in cards)
        {
            if (card == null)
                continue;

            if (card.kind == CardKind.Unit && card.prefab == null)
                continue;

            if (card.kind == CardKind.Fireball) hasFireball = true;
            if (card.kind == CardKind.Healing) hasHealing = true;

            deck.Add(card);
        }

        // Якщо в Inspector задано лише війська — додаємо заклинання,
        // щоб колода AI, як і в гравця, складалася з 6 карт.
        if (spellController != null)
        {
            if (!hasFireball && deck.Count < 6)
                deck.Add(new EnemyCard
                {
                    cardName = "Fireball",
                    kind = CardKind.Fireball,
                    energyCost = spellController.fireballCost
                });

            if (!hasHealing && deck.Count < 6)
                deck.Add(new EnemyCard
                {
                    cardName = "Healing",
                    kind = CardKind.Healing,
                    energyCost = spellController.healingCost
                });
        }

        // Перемішуємо, щоб кожен матч починався по-різному.
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }
    }

    // ===================================================
    // ЦИКЛ РІШЕНЬ
    // ===================================================

    private void Update()
    {
        if (isMatchFinished)
            return;

        if (matchTimer != null && matchTimer.timeRemaining <= 0f)
        {
            StopAI();
            return;
        }

        if (Time.time < nextReactionTime)
            return;

        nextReactionTime = Time.time + reactionInterval * Random.Range(0.8f, 1.2f);

        MakeDecision();
    }

    // Складність: 0 — легка, 1 — нормальна, 2 — складна.
    // Правила однакові, змінюється лише швидкість реакції й "уважність".
    public void ApplyDifficulty(int level)
    {
        switch (level)
        {
            case 0:
                reactionInterval = 2.2f; decisionInterval = 6f; minimumScore = 2.2f; mistakeChance = 0.35f;
                break;
            case 2:
                reactionInterval = 0.6f; decisionInterval = 2f; minimumScore = 0.8f; mistakeChance = 0f;
                break;
            default:
                reactionInterval = 1f; decisionInterval = 3f; minimumScore = 1f; mistakeChance = 0.08f;
                break;
        }
    }

    private void MakeDecision()
    {
        if (enemyEnergy == null || leftSpawnPoint == null || rightSpawnPoint == null)
            return;

        if (Random.value < mistakeChance)
        {
            LastDecision = "Роздумую...";
            return;
        }

        ScanField();

        Plan best = new Plan { score = 0f };
        int count = Mathf.Min(handSize, deck.Count);

        for (int i = 0; i < count; i++)
        {
            Plan plan = EvaluateCard(deck[i]);

            if (plan.card != null && plan.score > best.score)
                best = plan;
        }

        if (best.card == null || best.score < minimumScore)
        {
            LastDecision = "Чекаю, накопичую енергію (" +
                Mathf.FloorToInt(enemyEnergy.currentEnergy) + ")";
            return;
        }

        // Не вистачає енергії на найкращу дію — чекаємо її, а не
        // витрачаємо на щось гірше (накопичення для сильних карт).
        if (enemyEnergy.currentEnergy < best.card.energyCost)
        {
            LastDecision = "Збираю енергію на " + best.card.cardName;
            return;
        }

        if (Execute(best))
        {
            CycleCard(best.card);
            lastPlayTime = Time.time;
            LastDecision = best.card.cardName + " — " + best.reason +
                " (score " + best.score.ToString("0.0") + ")";
            Debug.Log((isPlayerSide ? "DEMO-AI: " : "AI: ") + LastDecision);
        }
    }

    private void CycleCard(EnemyCard card)
    {
        if (deck.Remove(card))
            deck.Add(card);
    }

    // ===================================================
    // ОЦІНКА ДІЙ
    // ===================================================

    private Plan EvaluateCard(EnemyCard card)
    {
        switch (card.kind)
        {
            case CardKind.Fireball: return EvaluateFireball(card);
            case CardKind.Healing: return EvaluateHealing(card);
            case CardKind.Frost: return EvaluateFrost(card);
            default: return EvaluateUnit(card);
        }
    }

    private Plan EvaluateUnit(EnemyCard card)
    {
        UnitCombat combat = card.prefab.GetComponent<UnitCombat>();
        UnitTeam team = card.prefab.GetComponent<UnitTeam>();
        UnitHealth health = card.prefab.GetComponent<UnitHealth>();

        bool buildingsOnly = combat != null && combat.attacksBuildingsOnly;
        bool hitsAir = combat != null && combat.attacksAir;
        bool hitsGround = combat != null && combat.attacksGround;
        bool flying = team != null && team.isFlying;
        int hp = health != null ? health.maxHealth : 300;

        Plan best = new Plan { card = null, score = 0f };

        foreach (Transform spawn in new[] { leftSpawnPoint, rightSpawnPoint })
        {
            float laneX = spawn.position.x;
            float score = 0f;
            string reason;

            float threat = LaneThreat(laneX, out bool airThreat, out bool golemThreat);

            if (threat > 0f)
            {
                // ЗАХИСТ: ворог підійшов до нашої будівлі.
                if (buildingsOnly)
                {
                    score = 0.5f; // голем не захищає
                    reason = "контратака під час загрози";
                }
                else
                {
                    score = 3f + threat * 0.01f;

                    if (airThreat && hitsAir) score += 3f;       // проти дрона — лучник
                    if (airThreat && !hitsAir) score -= 2f;
                    if (golemThreat && hitsGround) score += 2f;  // голем не б'є юнітів
                    if (!airThreat && hitsGround) score += 1f;

                    reason = "захист дороги " + LaneName(spawn);
                }
            }
            else
            {
                // АТАКА: тиснемо на слабшу ворожу башту.
                float weakness = LaneWeakness(laneX);  // 0..1, де 1 = башта майже знищена
                int alliesOnLane = CountUnits(aiUnits, laneX);

                score = 1f + weakness * 2f;

                if (buildingsOnly)
                {
                    // Голем — головна ударна сила. Найкраще, коли
                    // енергії вистачить ще й на підтримку.
                    score += 1.5f;
                    if (enemyEnergy.currentEnergy >= enemyEnergy.maxEnergy - 1f)
                        score += 1.5f;
                }

                // Підтримка вже атакуючих військ (лучник за големом тощо).
                if (alliesOnLane > 0 && !buildingsOnly)
                    score += 1f;

                if (flying)
                    score += 0.5f; // дрон обходить наземних захисників

                // Немає загроз — не поспішаємо, поки енергія не наближається до максимуму.
                bool energyNearlyFull = enemyEnergy.currentEnergy >= enemyEnergy.maxEnergy - 1f;
                bool waitedLongEnough = Time.time - lastPlayTime >= decisionInterval;

                if (!energyNearlyFull && !waitedLongEnough)
                    score *= 0.4f;

                reason = "атака на слабшу башту (" + LaneName(spawn) + ")";
            }

            // Остання хвилина — грати агресивніше.
            if (IsFinalMinute())
                score += 0.5f;

            // Невеликий випадковий шум, щоб AI не був передбачуваним.
            score += Random.Range(0f, 0.3f);

            // Дешевші карти трохи вигідніші за однакової користі.
            score += (5 - card.energyCost) * 0.1f;
            score += hp * 0.0002f;

            if (score > best.score)
            {
                best = new Plan
                {
                    card = card,
                    spawnPoint = spawn,
                    position = spawn.position,
                    score = score,
                    reason = reason
                };
            }
        }

        return best;
    }

    private Plan EvaluateFireball(EnemyCard card)
    {
        Plan best = new Plan { card = null, score = 0f };

        if (spellController == null)
            return best;

        float radius = spellController.fireballRadius;
        int damage = spellController.fireballDamage;

        // Кандидати — позиції ворожих юнітів і центри їхніх пар.
        List<Vector3> candidates = new List<Vector3>();

        for (int i = 0; i < playerUnits.Count; i++)
        {
            candidates.Add(playerUnits[i].transform.position);

            for (int j = i + 1; j < playerUnits.Count; j++)
                candidates.Add((playerUnits[i].transform.position +
                                playerUnits[j].transform.position) * 0.5f);
        }

        foreach (Vector3 point in candidates)
        {
            int targets = 0;
            float value = 0f;

            foreach (UnitTeam unit in playerUnits)
            {
                if (!InRadius(unit.transform.position, point, radius))
                    continue;

                UnitHealth h = unit.GetComponent<UnitHealth>();
                if (h == null) continue;

                targets++;
                // Наскільки вигідно: вбиті юніти цінуються вище.
                value += Mathf.Min(damage, h.CurrentHealth) / 100f;
                if (h.CurrentHealth <= damage) value += 1f;
            }

            foreach (BuildingHealth b in playerBuildings)
                if (InRadius(b.transform.position, point, radius))
                    value += 1f;

            if (targets < minimumFireballTargets)
                continue;

            float score = value + (IsFinalMinute() ? 0.5f : 0f);

            if (score > best.score)
                best = new Plan
                {
                    card = card,
                    position = point,
                    score = score,
                    reason = "Fireball по групі з " + targets + " юнітів"
                };
        }

        return best;
    }

    // Крижана буря: заморозити групу ворогів, що атакують нашу будівлю.
    private Plan EvaluateFrost(EnemyCard card)
    {
        Plan best = new Plan { card = null, score = 0f };
        if (spellController == null) return best;

        float radius = spellController.frostRadius;

        foreach (UnitTeam center in playerUnits)
        {
            bool nearOurBuilding = false;
            foreach (BuildingHealth b in aiBuildings)
                if (Flat(center.transform.position, b.transform.position) <= threatRadius) { nearOurBuilding = true; break; }
            if (!nearOurBuilding) continue;

            int count = 0;
            float hp = 0f;
            foreach (UnitTeam u in playerUnits)
            {
                if (!InRadius(u.transform.position, center.transform.position, radius)) continue;
                count++;
                UnitHealth h = u.GetComponent<UnitHealth>();
                if (h != null) hp += h.CurrentHealth;
            }

            if (count < 2 && hp < 900f) continue;

            float score = count * 1.5f + hp / 500f;
            if (score > best.score)
                best = new Plan { card = card, position = center.transform.position, score = score,
                    reason = "заморожую " + count + " ворогів біля башти" };
        }

        return best;
    }

    private Plan EvaluateHealing(EnemyCard card)
    {
        Plan best = new Plan { card = null, score = 0f };

        if (spellController == null)
            return best;

        float radius = spellController.healingRadius;
        int amount = spellController.healingAmount;

        foreach (UnitTeam center in aiUnits)
        {
            int missingTotal = 0;
            int wounded = 0;

            foreach (UnitTeam unit in aiUnits)
            {
                if (!InRadius(unit.transform.position, center.transform.position, radius))
                    continue;

                UnitHealth h = unit.GetComponent<UnitHealth>();
                if (h == null) continue;

                int missing = h.maxHealth - h.CurrentHealth;
                if (missing <= 0) continue;

                missingTotal += Mathf.Min(missing, amount);
                wounded++;
            }

            // Лікуємо лише тоді, коли це справді варте 3 енергії
            // і поруч є вороги (юніти в бою).
            if (missingTotal < minimumHealingMissingHp)
                continue;

            if (!AnyEnemyNear(center.transform.position, 4f))
                continue;

            float score = missingTotal / 100f + wounded * 0.5f;

            if (score > best.score)
                best = new Plan
                {
                    card = card,
                    position = center.transform.position,
                    score = score,
                    reason = "лікування " + wounded + " поранених"
                };
        }

        return best;
    }

    // ===================================================
    // ВИКОНАННЯ
    // ===================================================

    private bool Execute(Plan plan)
    {
        switch (plan.card.kind)
        {
            case CardKind.Fireball:
                return spellController.CastFireballForTeam(plan.position, isPlayerSide, enemyEnergy);

            case CardKind.Healing:
                return spellController.CastHealingForTeam(plan.position, isPlayerSide, enemyEnergy);

            case CardKind.Frost:
                return spellController.CastFrostForTeam(plan.position, isPlayerSide, enemyEnergy);

            default:
                return SpawnUnit(plan.card, plan.spawnPoint);
        }
    }

    private bool SpawnUnit(EnemyCard card, Transform spawnPoint)
    {
        if (!enemyEnergy.SpendEnergy(card.energyCost))
            return false;

        // Невеликий розкид, щоб юніти не з'являлися в одній точці.
        Vector3 offset = new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.2f, 0.2f));

        GameObject spawnedUnit = Instantiate(
            card.prefab,
            spawnPoint.position + offset,
            Quaternion.LookRotation(isPlayerSide ? Vector3.forward : Vector3.back)
        );

        UnitTeam team = spawnedUnit.GetComponent<UnitTeam>();

        if (team != null)
            team.isPlayerUnit = isPlayerSide;

        return true;
    }

    // ===================================================
    // АНАЛІЗ ПОЛЯ
    // ===================================================

    private void ScanField()
    {
        playerUnits.Clear();
        aiUnits.Clear();
        aiBuildings.Clear();
        playerBuildings.Clear();

        foreach (UnitTeam unit in FindObjectsByType<UnitTeam>())
        {
            UnitHealth h = unit.GetComponent<UnitHealth>();
            if (h == null || h.IsDestroyed) continue;

            if (unit.isPlayerUnit != isPlayerSide) playerUnits.Add(unit);
            else aiUnits.Add(unit);
        }

        foreach (BuildingHealth b in FindObjectsByType<BuildingHealth>())
        {
            if (b.IsDestroyed) continue;

            BuildingTeam t = b.GetComponent<BuildingTeam>();
            if (t == null) continue;

            if (t.isPlayerBuilding != isPlayerSide) playerBuildings.Add(b);
            else aiBuildings.Add(b);
        }
    }

    // Сумарне HP ворожих юнітів, що загрожують нашим будівлям на цій дорозі.
    private float LaneThreat(float laneX, out bool air, out bool golem)
    {
        air = false;
        golem = false;
        float threat = 0f;

        foreach (UnitTeam unit in playerUnits)
        {
            if (!IsOnLane(unit.transform.position, laneX))
                continue;

            bool near = false;
            foreach (BuildingHealth b in aiBuildings)
            {
                if (Flat(unit.transform.position, b.transform.position) <= threatRadius)
                {
                    near = true;
                    break;
                }
            }

            if (!near) continue;

            UnitHealth h = unit.GetComponent<UnitHealth>();
            threat += h != null ? h.CurrentHealth : 100;

            if (unit.isFlying) air = true;

            UnitCombat c = unit.GetComponent<UnitCombat>();
            if (c != null && c.attacksBuildingsOnly) golem = true;
        }

        return threat;
    }

    // 0..1 — наскільки ослаблена ворожа (гравця) башта на дорозі.
    // Якщо башту вже знищено — дорога відкрита до фортеці.
    private float LaneWeakness(float laneX)
    {
        BuildingHealth tower = null;

        foreach (BuildingHealth b in playerBuildings)
        {
            if (b.isMainCastle) continue;
            if (Mathf.Abs(b.transform.position.x - laneX) < 1.5f)
                tower = b;
        }

        if (tower == null)
            return 1f;

        return 1f - (float)tower.CurrentHealth / tower.maxHealth;
    }

    private int CountUnits(List<UnitTeam> units, float laneX)
    {
        int count = 0;
        foreach (UnitTeam u in units)
            if (IsOnLane(u.transform.position, laneX)) count++;
        return count;
    }

    private bool AnyEnemyNear(Vector3 position, float radius)
    {
        foreach (UnitTeam u in playerUnits)
            if (Flat(u.transform.position, position) <= radius) return true;
        return false;
    }

    private bool IsOnLane(Vector3 position, float laneX)
    {
        float other = Mathf.Approximately(laneX, leftSpawnPoint.position.x)
            ? rightSpawnPoint.position.x
            : leftSpawnPoint.position.x;

        return Mathf.Abs(position.x - laneX) <= Mathf.Abs(position.x - other);
    }

    private string LaneName(Transform spawn)
    {
        return spawn == leftSpawnPoint ? "ліва" : "права";
    }

    private bool IsFinalMinute()
    {
        return matchTimer != null && matchTimer.timeRemaining <= 60f;
    }

    private static bool InRadius(Vector3 a, Vector3 b, float radius)
    {
        return Flat(a, b) <= radius;
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // ===================================================
    // КІНЕЦЬ МАТЧУ
    // ===================================================

    private void OnDestroy()
    {
        GameResultManager.OnMatchEnded -= HandleMatchEnded;
    }

    private void HandleMatchEnded(string result)
    {
        StopAI();
    }

    public void StopAI()
    {
        if (isMatchFinished)
            return;

        isMatchFinished = true;
        LastDecision = "Матч завершено";
        Debug.Log("Enemy AI stopped.");
    }
}

using UnityEngine;

public class EnemyAIController : MonoBehaviour
{
    [System.Serializable]
    public class EnemyCard
    {
        public string cardName;
        public GameObject prefab;
        public int energyCost;
    }

    [Header("References")]
    public EnergySystem enemyEnergy;
    public MatchTimer matchTimer;
    public SpellController spellController;

    [Header("Spawn Points")]
    public Transform leftSpawnPoint;
    public Transform rightSpawnPoint;

    [Header("Enemy Cards")]
    public EnemyCard[] cards = new EnemyCard[4];

    [Header("AI Settings")]
    public float decisionInterval = 3f;
    public int availableEnergyReserve = 1;

    [Header("Spell Settings")]
    public float spellCheckRadius = 3f;
    public int minimumFireballTargets = 2;
    public int minimumHealingTargets = 1;

    [Header("Strategy")]
    public float laneCheckRadius = 3f;

    private float nextDecisionTime;
    private bool isMatchFinished;

    private void Update()
    {
        if (isMatchFinished)
            return;

        if (matchTimer != null &&
            matchTimer.timeRemaining <= 0f)
        {
            StopAI();
            return;
        }

        if (Time.time < nextDecisionTime)
            return;

        nextDecisionTime = Time.time + decisionInterval;

        MakeDecision();
    }

    private void MakeDecision()
    {
        if (enemyEnergy == null ||
            leftSpawnPoint == null ||
            rightSpawnPoint == null)
            return;

        // 1. Спочатку перевіряємо Fireball
        if (TryUseFireball())
            return;

        // 2. Потім Healing
        if (TryUseHealing())
            return;

        // 3. Якщо заклинання не потрібні — розміщуємо юніта
        PlayUnitCard();
    }

    // =========================================
    // UNIT CARDS
    // =========================================

    private void PlayUnitCard()
    {
        EnemyCard[] affordableCards =
            System.Array.FindAll(
                cards,
                card =>
                    card != null &&
                    card.prefab != null &&
                    enemyEnergy.currentEnergy >=
                    card.energyCost + availableEnergyReserve
            );

        if (affordableCards.Length == 0)
            return;

        EnemyCard selectedCard =
            SelectCard(affordableCards);

        if (selectedCard == null)
            return;

        Transform spawnPoint =
            SelectLane();

        if (spawnPoint == null)
            return;

        if (!enemyEnergy.SpendEnergy(selectedCard.energyCost))
            return;

        GameObject spawnedUnit = Instantiate(
            selectedCard.prefab,
            spawnPoint.position,
            spawnPoint.rotation
        );

        UnitTeam team =
            spawnedUnit.GetComponent<UnitTeam>();

        if (team != null)
            team.isPlayerUnit = false;

        Debug.Log(
            "AI deployed: " +
            selectedCard.cardName +
            " | Lane: " +
            (spawnPoint == leftSpawnPoint ? "Left" : "Right")
        );
    }

    private EnemyCard SelectCard(EnemyCard[] affordableCards)
    {
        // Спочатку намагаємося вибирати карту,
        // якої ще немає на полі.

        foreach (EnemyCard card in affordableCards)
        {
            if (card.cardName.ToLower().Contains("golem") &&
                !HasUnitOnField("Golem", false))
            {
                return card;
            }
        }

        // Якщо немає Golem — випадковий доступний юніт.
        return affordableCards[
            Random.Range(0, affordableCards.Length)
        ];
    }

    private bool HasUnitOnField(
        string unitName,
        bool playerTeam)
    {
        UnitTeam[] units =
            FindObjectsByType<UnitTeam>(
                FindObjectsSortMode.None
            );

        foreach (UnitTeam unit in units)
        {
            if (unit == null ||
                unit.isPlayerUnit != playerTeam)
                continue;

            if (unit.name.ToLower().Contains(
                unitName.ToLower()))
                return true;
        }

        return false;
    }

    // =========================================
    // LANE SELECTION
    // =========================================

    private Transform SelectLane()
    {
        int leftDefenders =
            CountPlayerUnitsNearLane(leftSpawnPoint);

        int rightDefenders =
            CountPlayerUnitsNearLane(rightSpawnPoint);

        if (leftDefenders < rightDefenders)
            return leftSpawnPoint;

        if (rightDefenders < leftDefenders)
            return rightSpawnPoint;

        // Якщо дороги приблизно однаково захищені —
        // вибираємо випадково.
        return Random.Range(0, 2) == 0
            ? leftSpawnPoint
            : rightSpawnPoint;
    }

    private int CountPlayerUnitsNearLane(
        Transform spawnPoint)
    {
        if (spawnPoint == null)
            return 0;

        UnitTeam[] units =
            FindObjectsByType<UnitTeam>(
                FindObjectsSortMode.None
            );

        int count = 0;

        foreach (UnitTeam unit in units)
        {
            if (unit == null || !unit.isPlayerUnit)
                continue;

            float distance = Vector3.Distance(
                unit.transform.position,
                spawnPoint.position
            );

            if (distance <= laneCheckRadius)
                count++;
        }

        return count;
    }

    // =========================================
    // FIREBALL
    // =========================================

    private bool TryUseFireball()
    {
        if (spellController == null ||
            enemyEnergy == null ||
            enemyEnergy.currentEnergy <
            spellController.fireballCost)
            return false;

        UnitTeam[] units =
            FindObjectsByType<UnitTeam>(
                FindObjectsSortMode.None
            );

        Vector3 bestPosition = Vector3.zero;
        int bestCount = 0;

        foreach (UnitTeam unit in units)
        {
            if (unit == null || !unit.isPlayerUnit)
                continue;

            int count = CountPlayerUnitsAround(
                unit.transform.position
            );

            if (count > bestCount)
            {
                bestCount = count;
                bestPosition = unit.transform.position;
            }
        }

        if (bestCount < minimumFireballTargets)
            return false;

        bool success =
            spellController.CastFireballForTeam(
                bestPosition,
                false,
                enemyEnergy
            );

        if (success)
        {
            Debug.Log(
                "AI used Fireball against " +
                bestCount +
                " player units!"
            );
        }

        return success;
    }

    private int CountPlayerUnitsAround(
        Vector3 position)
    {
        UnitTeam[] units =
            FindObjectsByType<UnitTeam>(
                FindObjectsSortMode.None
            );

        int count = 0;

        foreach (UnitTeam unit in units)
        {
            if (unit == null || !unit.isPlayerUnit)
                continue;

            float distance = Vector3.Distance(
                unit.transform.position,
                position
            );

            if (distance <= spellCheckRadius)
                count++;
        }

        return count;
    }

    // =========================================
    // HEALING
    // =========================================

    private bool TryUseHealing()
    {
        if (spellController == null ||
            enemyEnergy == null ||
            enemyEnergy.currentEnergy <
            spellController.healingCost)
            return false;

        UnitTeam[] units =
            FindObjectsByType<UnitTeam>(
                FindObjectsSortMode.None
            );

        Vector3 bestPosition = Vector3.zero;
        float bestScore = 0f;

        foreach (UnitTeam unit in units)
        {
            if (unit == null || unit.isPlayerUnit)
                continue;

            UnitHealth health =
                unit.GetComponent<UnitHealth>();

            if (health == null ||
                health.IsDestroyed ||
                health.CurrentHealth >= health.maxHealth)
                continue;

            float score =
                CalculateHealingScore(
                    unit.transform.position
                );

            if (score > bestScore)
            {
                bestScore = score;
                bestPosition = unit.transform.position;
            }
        }

        if (bestScore <= 0f)
            return false;

        bool success =
            spellController.CastHealingForTeam(
                bestPosition,
                false,
                enemyEnergy
            );

        if (success)
        {
            Debug.Log(
                "AI used Healing! Score: " +
                bestScore
            );
        }

        return success;
    }

    private float CalculateHealingScore(
        Vector3 position)
    {
        UnitTeam[] units =
            FindObjectsByType<UnitTeam>(
                FindObjectsSortMode.None
            );

        float score = 0f;
        int damagedCount = 0;

        foreach (UnitTeam unit in units)
        {
            if (unit == null || unit.isPlayerUnit)
                continue;

            UnitHealth health =
                unit.GetComponent<UnitHealth>();

            if (health == null ||
                health.IsDestroyed ||
                health.CurrentHealth >= health.maxHealth)
                continue;

            float distance = Vector3.Distance(
                unit.transform.position,
                position
            );

            if (distance > spellCheckRadius)
                continue;

            float missingHealth =
                health.maxHealth -
                health.CurrentHealth;

            float missingPercent =
                missingHealth /
                health.maxHealth;

            score += missingPercent;
            damagedCount++;
        }

        // Перевага лікуванню групи юнітів.
        if (damagedCount >= minimumHealingTargets)
            score += damagedCount * 0.5f;

        return score;
    }

    // =========================================
    // MATCH END
    // =========================================

    public void StopAI()
    {
        isMatchFinished = true;

        Debug.Log("Enemy AI stopped.");
    }
}
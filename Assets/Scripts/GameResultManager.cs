
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class GameResultManager : MonoBehaviour
{
    [Header("Match Settings")]
    public MatchTimer matchTimer;

    [Header("Buildings")]
    public BuildingHealth playerCastle;
    public BuildingHealth enemyCastle;

    [Header("AI")]
    public EnemyAIController enemyAI;

    [Header("UI")]
    public TMP_Text resultText;
    public Slider playerCastleHealthBar;
    public Slider enemyCastleHealthBar;

    private int destroyedPlayerTowers;
    private int destroyedEnemyTowers;

    private bool matchEnded;

    public bool MatchEnded => matchEnded;
    public string LastResult { get; private set; } = "";
    public int DestroyedPlayerTowers => destroyedPlayerTowers;
    public int DestroyedEnemyTowers => destroyedEnemyTowers;

    public static event System.Action<string> OnMatchEnded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => OnMatchEnded = null;

    private void OnEnable()
    {
        BuildingHealth.OnBuildingDestroyed += HandleBuildingDestroyed;
    }

    private void OnDisable()
    {
        BuildingHealth.OnBuildingDestroyed -= HandleBuildingDestroyed;
    }

    private void Start()
    {
        matchEnded = false;

        destroyedPlayerTowers = 0;
        destroyedEnemyTowers = 0;

        Time.timeScale = 1f;

        if (resultText != null)
            resultText.text = "";

        SetupHealthBar(playerCastleHealthBar, 3000);
        SetupHealthBar(enemyCastleHealthBar, 3000);
    }

    private void Update()
    {
        UpdateHealthBars();

        if (matchEnded)
            return;

        // Player castle destroyed
        if (playerCastle == null || playerCastle.IsDestroyed)
        {
            EndMatch("DEFEAT");
            return;
        }

        // Enemy castle destroyed
        if (enemyCastle == null || enemyCastle.IsDestroyed)
        {
            EndMatch("VICTORY");
            return;
        }

        // Time expired
        if (matchTimer != null &&
            matchTimer.timeRemaining <= 0f)
        {
            DetermineWinner();
        }
    }

    private void SetupHealthBar(Slider bar, int maxHealth)
    {
        if (bar == null)
            return;

        bar.minValue = 0;
        bar.maxValue = maxHealth;
        bar.value = maxHealth;
    }

    private void UpdateHealthBars()
    {
        if (playerCastleHealthBar != null &&
            playerCastle != null)
        {
            playerCastleHealthBar.value =
                playerCastle.CurrentHealth;
        }

        if (enemyCastleHealthBar != null &&
            enemyCastle != null)
        {
            enemyCastleHealthBar.value =
                enemyCastle.CurrentHealth;
        }
    }

    private void HandleBuildingDestroyed(BuildingHealth building)
    {
        if (building == null || building.isMainCastle)
            return;

        BuildingTeam team =
            building.GetComponent<BuildingTeam>();

        if (team == null)
            return;

        // Player tower destroyed
        if (team.isPlayerBuilding)
        {
            destroyedPlayerTowers++;
        }
        // Enemy tower destroyed
        else
        {
            destroyedEnemyTowers++;
        }

        Debug.Log(
            "Towers destroyed | Player: " +
            destroyedPlayerTowers +
            " | Enemy: " +
            destroyedEnemyTowers
        );
    }

    private void DetermineWinner()
    {
        // First compare destroyed towers
        if (destroyedEnemyTowers > destroyedPlayerTowers)
        {
            EndMatch("VICTORY");
            return;
        }

        if (destroyedPlayerTowers > destroyedEnemyTowers)
        {
            EndMatch("DEFEAT");
            return;
        }

        // Towers are equal - compare total building HP
        int playerHealth = GetTotalBuildingHealth(true);
        int enemyHealth = GetTotalBuildingHealth(false);

        Debug.Log(
            "Time expired | Player HP: " +
            playerHealth +
            " | Enemy HP: " +
            enemyHealth
        );

        if (playerHealth > enemyHealth)
        {
            EndMatch("VICTORY");
        }
        else if (playerHealth < enemyHealth)
        {
            EndMatch("DEFEAT");
        }
        else
        {
            EndMatch("DRAW");
        }
    }

    private int GetTotalBuildingHealth(bool playerTeam)
    {
        int totalHealth = 0;

        BuildingHealth[] buildings =
            FindObjectsByType<BuildingHealth>();

        foreach (BuildingHealth building in buildings)
        {
            if (building == null || building.IsDestroyed)
                continue;

            BuildingTeam team =
                building.GetComponent<BuildingTeam>();

            if (team == null)
                continue;

            if (team.isPlayerBuilding == playerTeam)
            {
                totalHealth += building.CurrentHealth;
            }
        }

        return totalHealth;
    }

    private void EndMatch(string result)
    {
        if (matchEnded)
            return;

        matchEnded = true;

        // Stop enemy AI
        if (enemyAI != null)
            enemyAI.StopAI();

        // Display result
        if (resultText != null)
            resultText.text = result;

        // Звук результату та затихання музики.
        GameAudio.Instance.StopMusic(0.8f);
        GameAudio.Play(result == "VICTORY" ? GameAudio.Sfx.Victory
            : result == "DEFEAT" ? GameAudio.Sfx.Defeat
            : GameAudio.Sfx.Draw);

        LastResult = result;
        OnMatchEnded?.Invoke(result);

        // Freeze game
        Time.timeScale = 0f;

        Debug.Log("MATCH FINISHED: " + result);
    }
}

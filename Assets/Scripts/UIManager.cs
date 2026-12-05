
using UnityEngine;
using TMPro;

public class UIManager : MonoBehaviour
{
    public MatchTimer matchTimer;
    public TMP_Text timerText;

    public EnergySystem energySystem;
    public TMP_Text energyText;

    private void Update()
    {
        if (matchTimer != null && timerText != null)
        {
            int totalSeconds = Mathf.CeilToInt(matchTimer.timeRemaining);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;

            timerText.text = $"{minutes:00}:{seconds:00}";
        }

        if (energySystem != null && energyText != null)
        {
            energyText.text =
                $"Energy: {Mathf.FloorToInt(energySystem.currentEnergy)} / " +
                $"{Mathf.FloorToInt(energySystem.maxEnergy)}";
        }
    }
}


using UnityEngine;

public class EnergySystem : MonoBehaviour
{
    [Header("Energy Settings")]
    public float maxEnergy = 10f;
    public float currentEnergy = 5f;

    [Header("Match Settings")]
    public float matchDuration = 240f;
    public float normalRegenInterval = 2f;
    public float finalMinuteRegenInterval = 1f;

    private float elapsedMatchTime = 0f;
    private float regenTimer = 0f;

    // Прогрес до наступної одиниці енергії (0..1) — для плавної шкали в UI.
    public float RegenProgress
    {
        get
        {
            if (currentEnergy >= maxEnergy) return 0f;
            float interval = elapsedMatchTime >= 180f ? finalMinuteRegenInterval : normalRegenInterval;
            return Mathf.Clamp01(regenTimer / interval);
        }
    }

    private void Update()
    {
        if (elapsedMatchTime < matchDuration)
        {
            elapsedMatchTime += Time.deltaTime;
            elapsedMatchTime = Mathf.Min(elapsedMatchTime, matchDuration);
        }

        if (currentEnergy >= maxEnergy)
            return;

        regenTimer += Time.deltaTime;

        float currentInterval =
            elapsedMatchTime >= 180f
            ? finalMinuteRegenInterval
            : normalRegenInterval;

        if (regenTimer >= currentInterval)
        {
            currentEnergy = Mathf.Min(currentEnergy + 1f, maxEnergy);
            regenTimer = 0f;
        }
    }

    public bool SpendEnergy(float amount)
    {
        if (amount <= 0 || currentEnergy < amount)
            return false;

        currentEnergy -= amount;
        return true;
    }

    public void ResetEnergy()
    {
        currentEnergy = 5f;
        elapsedMatchTime = 0f;
        regenTimer = 0f;
    }
}

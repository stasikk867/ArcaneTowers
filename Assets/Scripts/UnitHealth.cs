using System;
using UnityEngine;

public class UnitHealth : MonoBehaviour
{
    [Header("Unit Settings")]
    public int maxHealth = 500;

    [Header("Death")]
    [Tooltip("Скільки секунд триває анімація смерті перед видаленням об'єкта.")]
    public float deathDuration = 0.8f;

    private int currentHealth;
    private bool initialized;

    public int CurrentHealth => currentHealth;
    public bool IsDestroyed => initialized && currentHealth <= 0;

    // Події для візуальних ефектів, звуків і UI.
    public event Action<int> OnDamaged;   // кількість шкоди
    public event Action<int> OnHealed;    // скільки HP відновлено
    public event Action OnDied;

    public static event Action<UnitHealth> OnAnyUnitDied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => OnAnyUnitDied = null;

    private void Awake()
    {
        // Характеристики беруться з UnitData (Assets/Resources/Units), якщо файл є.
        UnitData.ApplyToUnit(gameObject);

        currentHealth = maxHealth;
        initialized = true;

        // Візуальна частина (колір команди, анімації, ефекти)
        // додається автоматично, щоб не змінювати кожен префаб вручну.
        if (GetComponent<UnitVisuals>() == null)
            gameObject.AddComponent<UnitVisuals>();
    }

    public void TakeDamage(int damage)
    {
        if (IsDestroyed || damage <= 0)
            return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0);

        OnDamaged?.Invoke(damage);

        if (IsDestroyed)
            Die();
    }

    public void Heal(int amount)
    {
        if (IsDestroyed || amount <= 0)
            return;

        int before = currentHealth;

        currentHealth += amount;
        currentHealth = Mathf.Min(currentHealth, maxHealth);

        int healed = currentHealth - before;

        if (healed > 0)
            OnHealed?.Invoke(healed);
    }

    private void Die()
    {
        // Юніт одразу перестає бути ціллю (IsDestroyed == true),
        // зупиняє рух і атаку, а об'єкт зникає після анімації смерті.
        UnitMovement movement = GetComponent<UnitMovement>();
        if (movement != null) movement.enabled = false;

        UnitCombat combat = GetComponent<UnitCombat>();
        if (combat != null) combat.enabled = false;

        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        OnDied?.Invoke();
        OnAnyUnitDied?.Invoke(this);

        Destroy(gameObject, deathDuration);
    }
}

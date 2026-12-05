
using UnityEngine;

public class UnitHealth : MonoBehaviour
{
    [Header("Unit Settings")]
    public int maxHealth = 500;

    private int currentHealth;

    public int CurrentHealth => currentHealth;
    public bool IsDestroyed => currentHealth <= 0;

    private void Start()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(int damage)
    {
        if (IsDestroyed || damage <= 0)
            return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0);

        Debug.Log(gameObject.name + " HP: " + currentHealth);

        if (IsDestroyed)
        {
            Destroy(gameObject);
        }
    }

    public void Heal(int amount)
    {
        if (IsDestroyed || amount <= 0)
            return;

        currentHealth += amount;
        currentHealth = Mathf.Min(currentHealth, maxHealth);

        Debug.Log(gameObject.name + " healed. HP: " + currentHealth);
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

public class BuildingHealth : MonoBehaviour
{
    [Header("Building Settings")]
    public int maxHealth = 1500;

    [Header("Building Type")]
    public bool isMainCastle = false;

    [Header("Health Bar")]
    public Slider healthBar;

    private int currentHealth;
    private bool destructionRegistered;

    public int CurrentHealth => currentHealth;
    public bool IsDestroyed => currentHealth <= 0;

    public static event Action<BuildingHealth> OnBuildingDestroyed;

    private void Start()
    {
        currentHealth = maxHealth;

        UpdateHealthBar();
    }

    public void TakeDamage(int damage)
    {
        if (IsDestroyed || damage <= 0)
            return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0);

        UpdateHealthBar();

        Debug.Log(gameObject.name + " HP: " + currentHealth);

        if (IsDestroyed)
        {
            RegisterDestruction();
        }
    }

    private void UpdateHealthBar()
    {
        if (healthBar == null)
            return;

        healthBar.maxValue = maxHealth;
        healthBar.value = currentHealth;
    }

    private void RegisterDestruction()
    {
        if (destructionRegistered)
            return;

        destructionRegistered = true;

        UpdateHealthBar();

        OnBuildingDestroyed?.Invoke(this);

        Debug.Log("Building destroyed: " + gameObject.name);

        Destroy(gameObject);
    }
}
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

    // Реєстр будівель (замість FindObjectsByType у кожному кадрі).
    private static readonly System.Collections.Generic.List<BuildingHealth> all =
        new System.Collections.Generic.List<BuildingHealth>();

    public static BuildingHealth[] Snapshot() => all.ToArray();

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnBuildingDestroyed = null;
        all.Clear();
    }

    // Подія для ефектів влучання (тремтіння, пил, числа шкоди).
    public event Action<int> OnDamaged;

    private void Start()
    {
        currentHealth = maxHealth;

        UpdateHealthBar();

        if (GetComponent<BuildingVisuals>() == null)
            gameObject.AddComponent<BuildingVisuals>();
    }

    public void TakeDamage(int damage)
    {
        if (IsDestroyed || damage <= 0)
            return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0);

        UpdateHealthBar();

        OnDamaged?.Invoke(damage);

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

        // Ефект руйнування: вибух, уламки, дим, руїни.
        BuildingVisuals.Collapse(this);

        if (healthBar != null)
            healthBar.gameObject.SetActive(false);

        Debug.Log("Building destroyed: " + gameObject.name);

        Destroy(gameObject);
    }
}
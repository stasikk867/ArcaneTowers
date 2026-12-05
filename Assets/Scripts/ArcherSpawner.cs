
using System;
using UnityEngine;

public class ArcherSpawner : MonoBehaviour, IUnitCardSpawner
{
    public GameObject archerPrefab;
    public Transform spawnPoint;
    public EnergySystem energySystem;

    public int energyCost = 3;

    public int EnergyCost
    {
        get => energyCost;
        set => energyCost = value;
    }

    [Header("Placement")]
    public UnitPlacementController placementController;

    private void Awake()
    {
        if (placementController == null)
            placementController = FindFirstObjectByType<UnitPlacementController>();
    }

    // Використовується карткою Archer.
    public bool BeginCardPlacement(
        Action onSuccess,
        Action onCancelled)
    {
        if (archerPrefab == null || energySystem == null)
        {
            Debug.LogWarning(
                "ArcherSpawner: не всі поля підключені!"
            );
            return false;
        }

        if (placementController == null)
        {
            placementController =
                FindFirstObjectByType<UnitPlacementController>();
        }

        if (placementController == null)
        {
            Debug.LogError("UnitPlacementController не знайдено!");
            return false;
        }

        return placementController.BeginPlacement(
            archerPrefab,
            energySystem,
            energyCost,
            onSuccess,
            onCancelled
        );
    }

    // Старий метод збережений.
    public void SpawnArcher()
    {
        if (archerPrefab == null ||
            spawnPoint == null ||
            energySystem == null)
        {
            Debug.LogWarning(
                "ArcherSpawner: не всі поля підключені!"
            );
            return;
        }

        if (!energySystem.SpendEnergy(energyCost))
        {
            Debug.Log("Недостатньо енергії для Лучника!");
            return;
        }

        Instantiate(
            archerPrefab,
            spawnPoint.position,
            spawnPoint.rotation
        );
    }
}

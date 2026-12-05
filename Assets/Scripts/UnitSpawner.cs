
using System;
using UnityEngine;

public class UnitSpawner : MonoBehaviour, IUnitCardSpawner
{
    public GameObject unitPrefab;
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

    // Метод для карток гравця.
    public bool BeginCardPlacement(
        Action onSuccess,
        Action onCancelled)
    {
        if (unitPrefab == null || energySystem == null)
        {
            Debug.LogWarning("UnitSpawner: не всі поля підключені!");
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
            unitPrefab,
            energySystem,
            energyCost,
            onSuccess,
            onCancelled
        );
    }

    // Старий метод збережений для AI та інших скриптів.
    public void SpawnUnit()
    {
        if (unitPrefab == null ||
            spawnPoint == null ||
            energySystem == null)
        {
            Debug.LogWarning("UnitSpawner: не всі поля підключені!");
            return;
        }

        if (!energySystem.SpendEnergy(energyCost))
        {
            Debug.Log("Недостатньо енергії!");
            return;
        }

        Instantiate(
            unitPrefab,
            spawnPoint.position,
            spawnPoint.rotation
        );
    }
}


using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class UnitPlacementController : MonoBehaviour
{
    [Header("Arena")]
    public BoxCollider battlefieldCollider;

    [Header("Placement Settings")]
    public float riverHalfWidth = 0.6f;
    public float spawnHeightOffset = 0.4f;
    public float minDistanceFromBuildings = 0.35f;

    private GameObject selectedPrefab;
    private EnergySystem selectedEnergySystem;
    private int selectedEnergyCost;

    private Action onSuccess;
    private Action onCancelled;

    private bool isPlacing;

    public bool IsPlacing => isPlacing;

    private void Update()
    {
        if (!isPlacing)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelPlacement();
            return;
        }

        if (Mouse.current == null)
            return;

        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            CancelPlacement();
            return;
        }

        if (!Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
            return;

        TryPlaceUnit();
    }

    public bool BeginPlacement(
        GameObject prefab,
        EnergySystem energySystem,
        int energyCost,
        Action successCallback,
        Action cancelCallback)
    {
        if (isPlacing)
        {
            Debug.LogWarning("Інше розміщення вже активне!");
            return false;
        }

        if (prefab == null ||
            energySystem == null ||
            battlefieldCollider == null)
        {
            Debug.LogError(
                "UnitPlacementController: не всі поля підключені!"
            );
            return false;
        }

        if (energySystem.currentEnergy < energyCost)
        {
            Debug.Log("Недостатньо енергії!");
            return false;
        }

        selectedPrefab = prefab;
        selectedEnergySystem = energySystem;
        selectedEnergyCost = energyCost;

        onSuccess = successCallback;
        onCancelled = cancelCallback;

        isPlacing = true;

        Debug.Log(
            "Вибери місце для " + prefab.name +
            ". Escape або права кнопка миші — скасувати."
        );

        return true;
    }

    private void TryPlaceUnit()
    {
        if (Camera.main == null)
        {
            Debug.LogError("Не знайдено Main Camera!");
            CancelPlacement();
            return;
        }

        Ray ray = Camera.main.ScreenPointToRay(
            Mouse.current.position.ReadValue()
        );

        if (!battlefieldCollider.Raycast(
            ray,
            out RaycastHit hit,
            200f))
        {
            Debug.Log("Натисни всередині арени.");
            return;
        }

        Vector3 position = hit.point;
        Bounds bounds = battlefieldCollider.bounds;

        // Перевірка меж арени.
        if (position.x < bounds.min.x ||
            position.x > bounds.max.x ||
            position.z < bounds.min.z ||
            position.z > bounds.max.z)
        {
            Debug.Log("Точка поза межами арени!");
            return;
        }

        // Забороняємо річку та територію ворога.
        if (position.z >= -riverHalfWidth)
        {
            Debug.Log(
                "Не можна розміщувати юнітів у річці " +
                "або на території ворога!"
            );
            return;
        }

        // Перевіряємо, чи не розміщуємо юніта
        // всередині або надто близько до будівлі.
        BuildingHealth[] buildings =
            FindObjectsByType<BuildingHealth>(
                FindObjectsSortMode.None
            );

        foreach (BuildingHealth building in buildings)
        {
            if (building == null || building.IsDestroyed)
                continue;

            Collider[] colliders =
                building.GetComponentsInChildren<Collider>();

            foreach (Collider buildingCollider in colliders)
            {
                if (buildingCollider == null ||
                    !buildingCollider.enabled ||
                    buildingCollider.isTrigger)
                    continue;

                Vector3 closestPoint =
                    buildingCollider.ClosestPoint(position);

                float distance = HorizontalDistance(
                    position,
                    closestPoint
                );

                if (distance < minDistanceFromBuildings)
                {
                    Debug.Log(
                        "Занадто близько до будівлі!"
                    );
                    return;
                }
            }
        }

        // Перевіряємо та списуємо енергію.
        if (selectedEnergySystem == null ||
            !selectedEnergySystem.SpendEnergy(
                selectedEnergyCost))
        {
            Debug.Log("Недостатньо енергії!");
            CancelPlacement();
            return;
        }

        // Встановлюємо висоту появи юніта.
        position.y = bounds.max.y + spawnHeightOffset;

        GameObject spawnedUnit = Instantiate(
            selectedPrefab,
            position,
            Quaternion.identity
        );

        // Юніт належить гравцю.
        UnitTeam team =
            spawnedUnit.GetComponent<UnitTeam>();

        if (team != null)
            team.isPlayerUnit = true;

        Debug.Log(
            "Юніта розміщено: " + spawnedUnit.name
        );

        CompletePlacement(true);
    }

    private float HorizontalDistance(
        Vector3 first,
        Vector3 second)
    {
        first.y = 0f;
        second.y = 0f;

        return Vector3.Distance(first, second);
    }

    public void CancelPlacement()
    {
        if (!isPlacing)
            return;

        Debug.Log("Розміщення скасовано.");

        CompletePlacement(false);
    }

    private void CompletePlacement(bool successful)
    {
        isPlacing = false;

        Action callback = successful
            ? onSuccess
            : onCancelled;

        selectedPrefab = null;
        selectedEnergySystem = null;
        selectedEnergyCost = 0;

        onSuccess = null;
        onCancelled = null;

        callback?.Invoke();
    }
}

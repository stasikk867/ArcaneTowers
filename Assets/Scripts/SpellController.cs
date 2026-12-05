
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class SpellController : MonoBehaviour
{
    [Header("References")]
    public EnergySystem energySystem;
    public Camera mainCamera;

    [Header("Fireball")]
    public int fireballCost = 4;
    public int fireballDamage = 300;
    public float fireballRadius = 2.5f;

    [Header("Healing")]
    public int healingCost = 3;
    public int healingAmount = 200;
    public float healingRadius = 2.5f;

    [Header("Frost (нове заклинання)")]
    public int frostCost = 3;
    public int frostDamage = 60;
    public float frostRadius = 2.2f;
    public float frostDuration = 2.5f;

    private enum SpellType
    {
        None,
        Fireball,
        Healing,
        Frost
    }

    private SpellType selectedSpell = SpellType.None;

    private Action onSuccessfulCast;
    private Action onCancelled;

    // Коло зони ураження під курсором під час вибору цілі.
    private readonly TargetIndicator indicator = new TargetIndicator();

    public bool IsTargeting => selectedSpell != SpellType.None;

    private void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    private void Update()
    {
        if (selectedSpell == SpellType.None)
        {
            indicator.Hide();
            return;
        }

        UpdateIndicator();

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelSpell();
            return;
        }

        if (Mouse.current == null ||
            !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
            return;

        CastAtCursor();
    }

    private void UpdateIndicator()
    {
        if (mainCamera == null || Mouse.current == null)
            return;

        Ray ray = mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());

        if (Physics.Raycast(ray, out RaycastHit hit, 200f))
        {
            bool fire = selectedSpell == SpellType.Fireball;
            bool frost = selectedSpell == SpellType.Frost;
            indicator.Show(
                hit.point,
                frost ? frostRadius : (fire ? fireballRadius : healingRadius),
                frost ? new Color(0.5f, 0.85f, 1f, 0.9f)
                    : (fire ? new Color(1f, 0.45f, 0.15f, 0.9f) : new Color(0.45f, 1f, 0.45f, 0.9f)),
                VfxLibrary.RuneCircle);
        }
        else
        {
            indicator.Hide();
        }
    }

    public void BeginCardSpell(
        bool isFireball,
        Action successCallback,
        Action cancelCallback = null)
    {
        if (energySystem == null)
        {
            Debug.LogError("SpellController: EnergySystem is missing!");
            cancelCallback?.Invoke();
            return;
        }

        int cost = isFireball ? fireballCost : healingCost;

        if (energySystem.currentEnergy < cost)
        {
            Debug.Log("Недостатньо енергії для заклинання!");
            cancelCallback?.Invoke();
            return;
        }

        selectedSpell = isFireball
            ? SpellType.Fireball
            : SpellType.Healing;

        onSuccessfulCast = successCallback;
        onCancelled = cancelCallback;
    }

    // Універсальний старт заклинання за назвою (для нових карт).
    public void BeginCardSpellById(string id, Action successCallback, Action cancelCallback)
    {
        if (id == "frost")
        {
            if (energySystem == null || energySystem.currentEnergy < frostCost)
            {
                cancelCallback?.Invoke();
                return;
            }

            selectedSpell = SpellType.Frost;
            onSuccessfulCast = successCallback;
            onCancelled = cancelCallback;
            return;
        }

        BeginCardSpell(id == "fireball", successCallback, cancelCallback);
    }

    public void SelectFireball()
    {
        BeginCardSpell(true, null);
    }

    public void SelectHealing()
    {
        BeginCardSpell(false, null);
    }

    public void CancelSpell()
    {
        if (selectedSpell == SpellType.None)
            return;

        selectedSpell = SpellType.None;
        indicator.Hide();

        Action callback = onCancelled;

        onSuccessfulCast = null;
        onCancelled = null;

        callback?.Invoke();

        Debug.Log("Заклинання скасовано.");
    }

    private void CastAtCursor()
    {
        if (mainCamera == null || energySystem == null)
        {
            CancelSpell();
            return;
        }

        Ray ray = mainCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue()
        );

        if (!Physics.Raycast(ray, out RaycastHit hit, 200f))
            return;

        Vector3 position = hit.point;

        UnitTeam unit =
            hit.collider.GetComponentInParent<UnitTeam>();

        if (unit != null)
            position = unit.transform.position;

        BuildingTeam building =
            hit.collider.GetComponentInParent<BuildingTeam>();

        if (unit == null && building != null)
            position = building.transform.position;

        bool isFireball = selectedSpell == SpellType.Fireball;
        bool isFrost = selectedSpell == SpellType.Frost;

        int cost = isFrost ? frostCost : (isFireball ? fireballCost : healingCost);

        if (!energySystem.SpendEnergy(cost))
        {
            CancelSpell();
            return;
        }

        if (isFrost)
            ApplyFrost(position, true);
        else if (isFireball)
            ApplyFireball(position, true);
        else
            ApplyHealing(position, true);

        selectedSpell = SpellType.None;
        indicator.Hide();
        GameAudio.Play(GameAudio.Sfx.CardPlay);

        Action callback = onSuccessfulCast;

        onSuccessfulCast = null;
        onCancelled = null;

        callback?.Invoke();
    }

    // Публічні методи для AI

    public bool CastFrostForTeam(Vector3 position, bool casterIsPlayer, EnergySystem casterEnergy)
    {
        if (casterEnergy == null || !casterEnergy.SpendEnergy(frostCost))
            return false;

        ApplyFrost(position, casterIsPlayer);
        return true;
    }

    // Крижана буря: невелика шкода і заморожування ворожих військ
    // та будівель у зоні (не рухаються й не атакують).
    private void ApplyFrost(Vector3 position, bool casterIsPlayer)
    {
        SpellVfx.Frost(position, frostRadius);

        foreach (UnitTeam unit in FindObjectsByType<UnitTeam>())
        {
            if (unit == null || unit.isPlayerUnit == casterIsPlayer) continue;
            if (!IsInsideRadius(unit.transform.position, position, frostRadius)) continue;

            UnitHealth health = unit.GetComponent<UnitHealth>();
            if (health == null || health.IsDestroyed) continue;

            health.TakeDamage(frostDamage);
            UnitStatus.Freeze(unit.gameObject, frostDuration);
        }

        foreach (BuildingHealth building in FindObjectsByType<BuildingHealth>())
        {
            if (building == null || building.IsDestroyed) continue;
            BuildingTeam team = building.GetComponent<BuildingTeam>();
            if (team == null || team.isPlayerBuilding == casterIsPlayer) continue;
            if (!IsInsideRadius(building.transform.position, position, frostRadius)) continue;

            UnitStatus.Freeze(building.gameObject, frostDuration);
        }
    }

    public bool CastFireballForTeam(
        Vector3 position,
        bool casterIsPlayer,
        EnergySystem casterEnergy)
    {
        if (casterEnergy == null ||
            !casterEnergy.SpendEnergy(fireballCost))
            return false;

        ApplyFireball(position, casterIsPlayer);

        Debug.Log("AI або гравець застосував Fireball.");

        return true;
    }

    public bool CastHealingForTeam(
        Vector3 position,
        bool casterIsPlayer,
        EnergySystem casterEnergy)
    {
        if (casterEnergy == null ||
            !casterEnergy.SpendEnergy(healingCost))
            return false;

        ApplyHealing(position, casterIsPlayer);

        Debug.Log("AI або гравець застосував Healing.");

        return true;
    }

    private bool IsInsideRadius(
        Vector3 target,
        Vector3 center,
        float radius)
    {
        Vector2 a = new Vector2(target.x, target.z);
        Vector2 b = new Vector2(center.x, center.z);

        return Vector2.Distance(a, b) <= radius;
    }

    // Fireball: спершу падає метеор, шкода — у момент вибуху.
    private void ApplyFireball(
        Vector3 position,
        bool casterIsPlayer)
    {
        SpellVfx.Fireball(position, fireballRadius, casterIsPlayer,
            () => DealFireballDamage(position, casterIsPlayer));
    }

    private void DealFireballDamage(
        Vector3 position,
        bool casterIsPlayer)
    {
        int affected = 0;

        UnitTeam[] units =
            FindObjectsByType<UnitTeam>();

        foreach (UnitTeam unit in units)
        {
            if (unit == null ||
                unit.isPlayerUnit == casterIsPlayer)
                continue;

            if (!IsInsideRadius(
                unit.transform.position,
                position,
                fireballRadius))
                continue;

            UnitHealth health =
                unit.GetComponent<UnitHealth>();

            if (health == null || health.IsDestroyed)
                continue;

            health.TakeDamage(fireballDamage);
            affected++;
        }

        BuildingHealth[] buildings =
            FindObjectsByType<BuildingHealth>();

        foreach (BuildingHealth building in buildings)
        {
            if (building == null || building.IsDestroyed)
                continue;

            BuildingTeam team =
                building.GetComponent<BuildingTeam>();

            if (team == null ||
                team.isPlayerBuilding == casterIsPlayer)
                continue;

            if (!IsInsideRadius(
                building.transform.position,
                position,
                fireballRadius))
                continue;

            building.TakeDamage(fireballDamage);
            affected++;
        }

        Debug.Log("Fireball: цілей уражено — " + affected);
    }

    private void ApplyHealing(
        Vector3 position,
        bool casterIsPlayer)
    {
        SpellVfx.Healing(position, healingRadius);

        int healed = 0;

        UnitTeam[] units =
            FindObjectsByType<UnitTeam>();

        foreach (UnitTeam unit in units)
        {
            if (unit == null ||
                unit.isPlayerUnit != casterIsPlayer)
                continue;

            if (!IsInsideRadius(
                unit.transform.position,
                position,
                healingRadius))
                continue;

            UnitHealth health =
                unit.GetComponent<UnitHealth>();

            if (health == null || health.IsDestroyed)
                continue;

            int previousHealth = health.CurrentHealth;

            health.Heal(healingAmount);

            if (health.CurrentHealth > previousHealth)
                healed++;
        }

        Debug.Log("Healing: вилікувано юнітів — " + healed);
    }
}

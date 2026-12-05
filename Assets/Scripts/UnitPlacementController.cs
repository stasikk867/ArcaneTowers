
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

    // Підсвітка дозволеної зони та маркер під курсором.
    private readonly TargetIndicator cursorIndicator = new TargetIndicator();
    private GameObject zoneOverlay;

    public bool IsPlacing => isPlacing;

    private void Update()
    {
        if (!isPlacing)
        {
            cursorIndicator.Hide();
            rangeIndicator.Hide();
            if (ghost != null) ghost.SetActive(false);
            if (zoneOverlay != null) zoneOverlay.SetActive(false);
            return;
        }

        UpdatePlacementPreview();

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

    private void UpdatePlacementPreview()
    {
        ShowZoneOverlay();

        if (Camera.main == null || Mouse.current == null)
            return;

        Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());

        if (!battlefieldCollider.Raycast(ray, out RaycastHit hit, 200f))
        {
            cursorIndicator.Hide();
            return;
        }

        bool valid = IsValidPosition(hit.point, false);
        Color c = valid ? new Color(0.3f, 0.7f, 1f, 0.95f) : new Color(1f, 0.25f, 0.2f, 0.95f);
        cursorIndicator.Show(hit.point, 0.45f, c, VfxLibrary.Ring);

        // Прев'ю: напівпрозорий "привид" юніта та коло його дальності атаки.
        if (ghost == null || ghostSource != selectedPrefab)
            BuildGhost();

        if (ghost != null)
        {
            ghost.SetActive(true);
            Vector3 p = hit.point;
            p.y = battlefieldCollider.bounds.max.y + spawnHeightOffset;
            ghost.transform.position = p;
            ghost.transform.rotation = Quaternion.identity;
            VfxLibrary.SetColor(ghostMaterial, valid ? new Color(0.45f, 0.75f, 1f, 0.45f) : new Color(1f, 0.3f, 0.25f, 0.45f));
        }

        UnitCombat combat = selectedPrefab != null ? selectedPrefab.GetComponent<UnitCombat>() : null;
        if (combat != null && combat.attackRange > 1.2f)
            rangeIndicator.Show(hit.point, combat.attackRange, new Color(1f, 1f, 1f, valid ? 0.25f : 0.1f), VfxLibrary.Ring);
        else
            rangeIndicator.Hide();
    }

    private GameObject ghost;
    private GameObject ghostSource;
    private Material ghostMaterial;
    private readonly TargetIndicator rangeIndicator = new TargetIndicator();

    // Копія лише видимої частини префаба (без скриптів), напівпрозора.
    private void BuildGhost()
    {
        if (ghost != null) Destroy(ghost);
        ghostSource = selectedPrefab;
        if (selectedPrefab == null) return;

        if (ghostMaterial == null)
            ghostMaterial = VfxLibrary.CreateMaterial(false, null);

        ghost = new GameObject("PlacementGhost");
        Matrix4x4 rootInv = selectedPrefab.transform.worldToLocalMatrix;

        foreach (MeshFilter mf in selectedPrefab.GetComponentsInChildren<MeshFilter>(true))
        {
            Renderer r = mf.GetComponent<Renderer>();
            if (mf.sharedMesh == null || r == null || !mf.gameObject.activeSelf) continue;
            AddGhostPart(mf.sharedMesh, rootInv * mf.transform.localToWorldMatrix);
        }

        foreach (SkinnedMeshRenderer smr in selectedPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            AddGhostPart(smr.sharedMesh, rootInv * smr.transform.localToWorldMatrix);
        }

        ghost.transform.localScale = selectedPrefab.transform.localScale;
    }

    private void AddGhostPart(Mesh mesh, Matrix4x4 local)
    {
        GameObject part = new GameObject("Part");
        part.transform.SetParent(ghost.transform, false);
        part.transform.localPosition = local.GetColumn(3);
        part.transform.localRotation = local.rotation;
        part.transform.localScale = local.lossyScale;

        // Колір вершин потрібен частинковому шейдеру.
        Mesh copy = Instantiate(mesh);
        Color[] colors = new Color[copy.vertexCount];
        for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        copy.colors = colors;

        part.AddComponent<MeshFilter>().sharedMesh = copy;
        MeshRenderer mr = part.AddComponent<MeshRenderer>();
        Material[] mats = new Material[Mathf.Max(1, copy.subMeshCount)];
        for (int i = 0; i < mats.Length; i++) mats[i] = ghostMaterial;
        mr.sharedMaterials = mats;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void ShowZoneOverlay()
    {
        Bounds b = battlefieldCollider.bounds;

        if (zoneOverlay == null)
        {
            zoneOverlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            zoneOverlay.name = "PlacementZone";
            Destroy(zoneOverlay.GetComponent<Collider>());
            zoneOverlay.layer = 2;

            MeshFilter mf = zoneOverlay.GetComponent<MeshFilter>();
            Mesh mesh = Instantiate(mf.sharedMesh);
            Color[] colors = new Color[mesh.vertexCount];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
            mesh.colors = colors;
            mf.sharedMesh = mesh;

            Material m = VfxLibrary.CreateMaterial(true, null);
            MeshRenderer mr = zoneOverlay.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        float zMin = b.min.z;
        float zMax = -riverHalfWidth;

        zoneOverlay.SetActive(true);
        zoneOverlay.transform.position = new Vector3(b.center.x, b.max.y + 0.06f, (zMin + zMax) * 0.5f);
        zoneOverlay.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        zoneOverlay.transform.localScale = new Vector3(b.size.x, zMax - zMin, 1f);

        float pulse = 0.22f + Mathf.Sin(Time.unscaledTime * 4f) * 0.06f;
        VfxLibrary.SetColor(zoneOverlay.GetComponent<MeshRenderer>().sharedMaterial,
            new Color(0.3f, 0.65f, 1f, pulse));
    }

    // Чи можна поставити юніта в цю точку (ті самі правила, що й у TryPlaceUnit).
    private bool IsValidPosition(Vector3 position, bool log)
    {
        Bounds bounds = battlefieldCollider.bounds;

        if (position.x < bounds.min.x || position.x > bounds.max.x ||
            position.z < bounds.min.z || position.z > bounds.max.z)
        {
            if (log) Debug.Log("Точка поза межами арени!");
            return false;
        }

        if (position.z >= -riverHalfWidth)
        {
            if (log) Debug.Log("Не можна розміщувати юнітів у річці або на території ворога!");
            return false;
        }

        foreach (BuildingHealth building in FindObjectsByType<BuildingHealth>())
        {
            if (building == null || building.IsDestroyed)
                continue;

            foreach (Collider buildingCollider in building.GetComponentsInChildren<Collider>())
            {
                if (buildingCollider == null || !buildingCollider.enabled || buildingCollider.isTrigger)
                    continue;

                Vector3 closestPoint = buildingCollider.ClosestPoint(position);

                if (HorizontalDistance(position, closestPoint) < minDistanceFromBuildings)
                {
                    if (log) Debug.Log("Занадто близько до будівлі!");
                    return false;
                }
            }
        }

        return true;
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

        if (!IsValidPosition(position, true))
        {
            GameAudio.Play(GameAudio.Sfx.Denied);
            return;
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

        GameAudio.Play(GameAudio.Sfx.CardPlay);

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

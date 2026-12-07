using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Візуальна частина юніта (додається автоматично з UnitHealth):
//  • колір команди: синій — гравець, червоний — противник;
//  • кільце команди під ногами;
//  • поворот у бік руху, похитування під час ходьби;
//  • анімація атаки (випад / віддача), спалах при отриманні шкоди;
//  • анімація смерті (падіння, зменшення, дим);
//  • керування Animator для моделей з анімаціями (Голем, Дрон).
public class UnitVisuals : MonoBehaviour
{
    private UnitTeam team;
    private UnitHealth health;
    private UnitCombat combat;
    private Animator animator;

    private Transform model;         // дочірні об'єкти, які ми анімуємо
    private Vector3 modelBasePos;
    private Quaternion modelBaseRot;
    private Vector3 modelBaseScale;

    private Vector3 lastPosition;
    private float moveBlend;
    private float walkPhase;
    private float attackAnim;        // 1 -> 0 після атаки
    private float hitFlash;          // 1 -> 0 після отримання шкоди
    private bool dead;

    private readonly List<Renderer> renderers = new List<Renderer>();
    private MaterialPropertyBlock block;
    private Transform ring;
    private Material ringMaterial;

    private string currentState = "";
    private bool hasDroneParams;
    private float bobPhase;
    private float spawnAnim;

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }
    private const float visualScale = 1.0f;

    private void Start()
    {
        bobPhase = Random.Range(0f, 10f);
        team = GetComponent<UnitTeam>();
        health = GetComponent<UnitHealth>();
        combat = GetComponent<UnitCombat>();
        animator = GetComponentInChildren<Animator>();

        if (animator != null)
        {
            animator.applyRootMotion = false;
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == "isWalk") hasDroneParams = true;
        }

        block = new MaterialPropertyBlock();

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            if (!(r is ParticleSystemRenderer) && !r.GetType().Name.Contains("VFX"))
                renderers.Add(r);

        CreateModelPivot();
        ApplyTeamColors();
        CreateTeamRing();

        lastPosition = transform.position;

        if (health != null)
        {
            health.OnDamaged += HandleDamaged;
            health.OnHealed += HandleHealed;
            health.OnDied += HandleDied;
        }

        if (combat != null)
            combat.OnAttack += HandleAttack;

        bool isPlayer = team == null || team.isPlayerUnit;
        VfxLibrary.SpawnBurst(transform.position, isPlayer);
        GameAudio.Play(GameAudio.Sfx.Spawn, transform.position);
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnDamaged -= HandleDamaged;
            health.OnHealed -= HandleHealed;
            health.OnDied -= HandleDied;
        }

        if (combat != null)
            combat.OnAttack -= HandleAttack;
    }

    // Усі дочірні об'єкти переносимо під окремий "Model",
    // щоб анімувати модель, не заважаючи руху самого юніта.
    private void CreateModelPivot()
    {
        // Animator на корені (Голем) анімує кістки за шляхами в ієрархії,
        // тому таку модель не переносимо.
        if (animator != null && animator.transform == transform)
            return;

        GameObject pivot = new GameObject("Model");
        model = pivot.transform;
        model.SetParent(transform, false);

        List<Transform> children = new List<Transform>();
        foreach (Transform child in transform)
            if (child != model)
                children.Add(child);

        foreach (Transform child in children)
            child.SetParent(model, true);

        // Якщо меш (тіло) висить на самому корені, переносимо його
        // копію в Model, а кореневий рендерер вимикаємо. Колайдер лишається.
        MeshFilter rootFilter = GetComponent<MeshFilter>();
        MeshRenderer rootRenderer = GetComponent<MeshRenderer>();

        if (rootFilter != null && rootRenderer != null && rootRenderer.enabled)
        {
            GameObject body = new GameObject("BodyVisual");
            body.transform.SetParent(model, false);
            body.AddComponent<MeshFilter>().sharedMesh = rootFilter.sharedMesh;
            MeshRenderer bodyRenderer = body.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterials = rootRenderer.sharedMaterials;

            rootRenderer.enabled = false;
            renderers.Remove(rootRenderer);
            renderers.Add(bodyRenderer);
        }

        // Трохи збільшуємо модель, щоб юнітів було краще видно на полі
        // (колайдер і характеристики не змінюються).
        float feetBefore = GetBounds().min.y;
        model.localScale = Vector3.one * visualScale;
        float feetAfter = GetBounds().min.y;
        model.position += Vector3.up * (feetBefore - feetAfter);

        modelBasePos = model.localPosition;
        modelBaseRot = model.localRotation;
        modelBaseScale = model.localScale;
    }

    private void ApplyTeamColors()
    {
        bool isPlayer = team == null || team.isPlayerUnit;
        if (isPlayer)
            return;

        // Противник: синій колір матеріалів замінюємо на червоний.
        foreach (Renderer r in renderers)
        {
            Material[] mats = r.materials; // створює копії для цього юніта
            foreach (Material m in mats)
            {
                string colorProp = m.HasProperty("_BaseColor") ? "_BaseColor"
                    : (m.HasProperty("_Color") ? "_Color" : null);
                if (colorProp == null) continue;

                Color c = m.GetColor(colorProp);
                Color.RGBToHSV(c, out float h, out float s, out float v);

                bool isBlue = s > 0.25f && h > 0.5f && h < 0.75f;
                bool textured = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null;

                if (isBlue)
                    m.SetColor(colorProp, Color.HSVToRGB(0.0f, s, v));
                else if (textured)
                    m.SetColor(colorProp, Color.Lerp(c, new Color(1f, 0.55f, 0.5f), 0.45f));
            }
        }
    }

    private void CreateTeamRing()
    {
        bool isPlayer = team == null || team.isPlayerUnit;
        Color c = VfxLibrary.TeamColor(isPlayer);

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "TeamRing";
        Destroy(go.GetComponent<Collider>());

        MeshFilter mf = go.GetComponent<MeshFilter>();
        Mesh mesh = Instantiate(mf.sharedMesh);
        Color[] colors = new Color[mesh.vertexCount];
        for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        mesh.colors = colors;
        mf.sharedMesh = mesh;

        ringMaterial = VfxLibrary.CreateMaterial(true, VfxLibrary.Ring);
        VfxLibrary.SetColor(ringMaterial, new Color(c.r, c.g, c.b, 0.8f));

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = ringMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ring = go.transform;
        ring.SetParent(transform, false);
        ring.localRotation = Quaternion.Euler(90f, 0f, 0f);

        float size = 0.7f;
        Bounds b = GetBounds();
        if (b.size.sqrMagnitude > 0.001f)
            size = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 1.1f, 0.5f, 1.6f);

        Vector3 lossy = transform.lossyScale;
        ring.localScale = new Vector3(size / Mathf.Max(0.01f, lossy.x), size / Mathf.Max(0.01f, lossy.z), 1f);
        UpdateRingPosition();
    }

    private void UpdateRingPosition()
    {
        if (ring == null) return;

        float groundY = team != null && team.isFlying
            ? VfxLibrary.GroundY(transform.position)
            : GetBounds().min.y;

        ring.position = new Vector3(transform.position.x, groundY + 0.04f, transform.position.z);
        ring.rotation = Quaternion.Euler(90f, 0f, 0f);
    }

    private Bounds GetBounds()
    {
        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool first = true;

        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }

        return b;
    }

    // ===================================================
    // КАДР
    // ===================================================

    private void LateUpdate()
    {
        if (dead)
            return;

        Vector3 delta = transform.position - lastPosition;
        delta.y = 0f;
        float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
        lastPosition = transform.position;

        bool moving = speed > 0.05f;
        moveBlend = Mathf.MoveTowards(moveBlend, moving ? 1f : 0f, Time.deltaTime * 6f);

        // Поворот у бік руху або цілі атаки.
        if (moving)
        {
            Quaternion look = Quaternion.LookRotation(delta.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, Time.deltaTime * 10f);
        }

        attackAnim = Mathf.MoveTowards(attackAnim, 0f, Time.deltaTime * 4f);
        hitFlash = Mathf.MoveTowards(hitFlash, 0f, Time.deltaTime * 6f);

        if (animator != null)
            UpdateAnimator(moving);
        else
            UpdateProcedural(speed);

        UpdateFlash();
        UpdateRingPosition();
    }

    private void UpdateProcedural(float speed)
    {
        if (model == null)
            return;

        walkPhase += Time.deltaTime * (6f + speed * 4f);

        bool flying = team != null && team.isFlying;

        float bob = flying
            ? Mathf.Sin(Time.time * 3f + bobPhase) * 0.08f
            : Mathf.Abs(Mathf.Sin(walkPhase)) * 0.08f * moveBlend;

        float sway = Mathf.Sin(walkPhase) * 6f * moveBlend;

        // Випад вперед і нахил під час атаки.
        float lunge = Mathf.Sin(attackAnim * Mathf.PI) * 0.18f;
        float tilt = Mathf.Sin(attackAnim * Mathf.PI) * 18f;

        model.localPosition = modelBasePos + new Vector3(0f, bob, lunge);
        model.localRotation = modelBaseRot * Quaternion.Euler(tilt, 0f, sway);

        float squash = 1f + Mathf.Sin(attackAnim * Mathf.PI) * 0.08f;

        // Дихання, коли юніт стоїть.
        float breathe = 1f + Mathf.Sin(Time.time * 2.2f + bobPhase) * 0.018f * (1f - moveBlend);

        // Поява: юніт "вистрибує" з порталу з легким перебільшенням масштабу.
        spawnAnim = Mathf.MoveTowards(spawnAnim, 1f, Time.deltaTime * 3.5f);
        float s = spawnAnim < 1f ? EaseOutBack(spawnAnim) : 1f;

        model.localScale = new Vector3(modelBaseScale.x * squash, modelBaseScale.y / squash * breathe, modelBaseScale.z * squash) * Mathf.Max(0.01f, s);
        model.localPosition += Vector3.up * (1f - Mathf.Clamp01(spawnAnim * 1.4f)) * 0.5f;
    }

    private void UpdateAnimator(bool moving)
    {
        if (hasDroneParams)
        {
            animator.SetBool("isWalk", moving);
            animator.SetBool("isIdle", !moving);
            UpdateProcedural(0f); // плавне похитування дрона
            return;
        }

        // Важкі кроки голема здіймають пил.
        if (moving && Time.time >= nextStepDust)
        {
            nextStepDust = Time.time + 0.45f;
            VfxLibrary.Emit(transform.position + Vector3.up * 0.05f, new VfxLibrary.Burst
            {
                count = 4, lifetime = new Vector2(0.4f, 0.7f), speed = new Vector2(0.2f, 0.5f),
                size = new Vector2(0.15f, 0.25f), startColor = new Color(0.7f, 0.65f, 0.55f, 0.4f),
                endColor = new Color(0.6f, 0.6f, 0.6f, 0f), additive = false, texture = VfxLibrary.Smoke,
                sizeEnd = 1.6f, radius = 0.2f
            });
        }

        // Анімацію удару доводимо до кінця, а не обриваємо через 0.25 с.
        string state = Time.time < attackHoldUntil ? currentState : (moving ? "Walk" : "Idle");

        if (state != currentState)
            CrossFade(state);
    }

    private void CrossFade(string state)
    {
        int hash = Animator.StringToHash(state);
        if (animator.HasState(0, hash))
        {
            animator.CrossFadeInFixedTime(hash, 0.15f, 0);
            currentState = state;
        }
    }

    private void UpdateFlash()
    {
        Color emission = Color.white * (hitFlash * 0.8f);

        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", emission);
            r.SetPropertyBlock(block);

            if (hitFlash > 0f)
                foreach (Material m in r.materials)
                    m.EnableKeyword("_EMISSION");
        }
    }

    // ===================================================
    // ПОДІЇ
    // ===================================================

    private void HandleAttack(Transform target)
    {
        attackAnim = 1f;

        if (target != null)
        {
            Vector3 dir = target.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(dir.normalized);
        }

        if (animator != null && !hasDroneParams)
        {
            CrossFade(Random.value > 0.5f ? "Attack01" : "Attack02");
            attackHoldUntil = Time.time + 0.95f;
            if (target != null)
                StartCoroutine(HeavySlam(target));
        }

        bool ranged = combat != null && combat.usesProjectile;
        GameAudio.Play(ranged ? GameAudio.Sfx.Bow : GameAudio.Sfx.Sword, transform.position);

        // Дуга удару для бійців ближнього бою.
        if (!ranged && target != null && (combat == null || !combat.explodeOnAttack))
        {
            Vector3 dir = target.position - transform.position;
            dir.y = 0f;
            VfxLibrary.Slash(transform.position + Vector3.up * 0.35f + dir.normalized * 0.25f, dir,
                team != null && !team.isPlayerUnit);
        }
    }

    // Удар голема: у момент, коли кулак "дістає" ціль — пил, уламки, тремтіння.
    private IEnumerator HeavySlam(Transform target)
    {
        yield return new WaitForSeconds(0.38f);
        if (dead || target == null) yield break;

        Vector3 dir = target.position - transform.position;
        dir.y = 0f;
        Collider c = target.GetComponentInChildren<Collider>();
        Vector3 hit = c != null ? c.ClosestPoint(transform.position + Vector3.up * 0.5f) : transform.position + dir.normalized * 0.6f;
        Vector3 ground = new Vector3(hit.x, VfxLibrary.GroundY(hit), hit.z);

        VfxLibrary.GroundDecal(ground, 0.7f, VfxLibrary.Ring, new Color(0.9f, 0.8f, 0.6f, 0.8f), 0.4f, 1.6f, true);
        VfxLibrary.Emit(ground + Vector3.up * 0.15f, new VfxLibrary.Burst
        {
            count = 14, lifetime = new Vector2(0.5f, 0.9f), speed = new Vector2(0.6f, 1.6f),
            size = new Vector2(0.25f, 0.45f), startColor = new Color(0.72f, 0.66f, 0.56f, 0.6f),
            endColor = new Color(0.6f, 0.6f, 0.6f, 0f), additive = false, texture = VfxLibrary.Smoke,
            sizeEnd = 1.8f, drag = 2f, shape = ParticleSystemShapeType.Hemisphere, radius = 0.2f
        });
        VfxLibrary.Emit(hit, new VfxLibrary.Burst
        {
            count = 10, lifetime = new Vector2(0.4f, 0.8f), speed = new Vector2(1.5f, 3f),
            size = new Vector2(0.05f, 0.1f), startColor = new Color(0.5f, 0.45f, 0.4f),
            endColor = new Color(0.4f, 0.4f, 0.4f, 0f), additive = false, gravity = 1.5f, radius = 0.1f
        });
        CameraShake.Shake(0.08f, 0.2f);
    }

    private float nextStepDust;
    private float attackHoldUntil;

    private void HandleDamaged(int amount)
    {
        hitFlash = 1f;
        DamageNumbers.Show(transform.position + Vector3.up * 0.9f, "-" + amount, new Color(1f, 0.85f, 0.3f));
    }

    private void HandleHealed(int amount)
    {
        VfxLibrary.HealSparkles(transform);
        DamageNumbers.Show(transform.position + Vector3.up * 0.9f, "+" + amount, new Color(0.45f, 1f, 0.45f));
        StartCoroutine(HealGlow());
    }

    private IEnumerator HealGlow()
    {
        float t = 0f;
        while (t < 0.8f && !dead)
        {
            t += Time.deltaTime;
            float k = Mathf.Sin(t / 0.8f * Mathf.PI);

            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", new Color(0.2f, 0.9f, 0.3f) * k);
                r.SetPropertyBlock(block);
                foreach (Material m in r.materials) m.EnableKeyword("_EMISSION");
            }

            yield return null;
        }
    }

    private void HandleDied()
    {
        dead = true;
        bool isPlayer = team == null || team.isPlayerUnit;

        VfxLibrary.DeathPuff(transform.position + Vector3.up * 0.3f, isPlayer);
        GameAudio.Play(GameAudio.Sfx.UnitDeath, transform.position);

        if (ring != null)
            Destroy(ring.gameObject);

        if (animator != null && !hasDroneParams)
            CrossFade("Die");
        else
            StartCoroutine(FallOver());
    }

    private IEnumerator FallOver()
    {
        Transform t = model != null ? model : transform;
        Quaternion startRot = t.localRotation;
        Vector3 startScale = t.localScale;
        Vector3 startPos = t.localPosition;
        float duration = health != null ? health.deathDuration : 0.8f;
        bool flying = team != null && team.isFlying;

        float time = 0f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / duration);
            float ease = k * k;

            t.localRotation = startRot * Quaternion.Euler(Mathf.Lerp(0f, 85f, Mathf.Clamp01(k * 2f)), 0f, 0f);
            t.localScale = startScale * Mathf.Lerp(1f, 0.1f, ease);

            if (flying)
                t.localPosition = startPos + Vector3.down * ease * 1.5f;

            yield return null;
        }
    }
}

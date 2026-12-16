using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using TMPro;

public class TowerController : MonoBehaviour
{
    [Header("Tower Identity")]
    [SerializeField] private TeamSide team = TeamSide.Blue;
    [SerializeField] private bool isMainTower = false;
    [SerializeField] private float maxHP = 500f;

    [Header("Archer Attack")]
    [SerializeField] private bool canShoot = true;
    [SerializeField] private float attackRange = 11f;
    [SerializeField] private float attackDamage = 24f;
    [SerializeField] private float attackCooldown = 0.9f;
    [SerializeField] private Transform arrowSpawnPoint;

    [Header("Destruction & Path Links")]
    [SerializeField] private Transform blocksRoot;
    [SerializeField] private GameObject revealPathOnDestroy;
    [SerializeField] private GameObject[] disableOnDestroy;
    [SerializeField] private TMP_Text optionalHpText;

    [Header("Collapse Physics")]
    [SerializeField] private float explosionForce = 7.5f;
    [SerializeField] private float explosionRadius = 6f;
    [SerializeField] private float upwardsModifier = 0.8f;
    [SerializeField] private float debrisStayDuration = 2.0f;
    [SerializeField] private float fadeDuration = 1.2f;

    [Header("Auto Health Bar")]
    [SerializeField] private float hpBarHeightOffset = 5.5f;
    [SerializeField] private float hpBarWidth = 2.8f;

    public TeamSide Team => team;
    public bool IsMainTower => isMainTower;
    public float CurrentHP { get; private set; }
    public float MaxHP => maxHP;
    public bool IsDestroyed { get; private set; }
    public bool IsCompletelyGone { get; private set; }
    public bool PreventDeath { get; set; }

    public event Action<TowerController> OnTowerDestroyed;

    private NavMeshObstacle obstacle;
    private Quest6Manager manager;
    private float attackTimer;
    private Transform hpBarRoot;
    private Transform hpBarFill;

    public void BindManager(Quest6Manager questManager)
    {
        manager = questManager;
    }

    void Awake()
    {
        CurrentHP = maxHP;
        obstacle = GetComponent<NavMeshObstacle>();

        if (blocksRoot == null)
        {
            Transform found = transform.Find("Blocks");
            if (found != null) blocksRoot = found;
        }
    }

    void Start()
    {
        if (revealPathOnDestroy != null)
        {
            revealPathOnDestroy.SetActive(false);
        }

        CreateHealthBar();
        UpdateHealthUI();
    }

    void Update()
    {
        if (IsDestroyed || !canShoot || manager == null || !manager.IsBattleActive) return;

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f) return;

        TroopUnit target = FindNearestEnemyTroop();
        if (target != null)
        {
            attackTimer = attackCooldown;
            Vector3 origin = arrowSpawnPoint != null
                ? arrowSpawnPoint.position
                : transform.position + Vector3.up * (hpBarHeightOffset * 0.7f);

            Color arrowColor = team == TeamSide.Blue
                ? new Color(0.4f, 0.85f, 1f)
                : new Color(1f, 0.45f, 0.35f);

            Quest6Manager.SpawnVisualProjectile(
                origin,
                target.transform.position + Vector3.up * 0.9f,
                arrowColor,
                0.2f,
                0.22f
            );

            target.TakeDamage(attackDamage);
        }
    }

    void LateUpdate()
    {
        if (hpBarRoot != null && manager != null && manager.ActiveCamera != null)
        {
            hpBarRoot.rotation = manager.ActiveCamera.transform.rotation;
        }
    }

    private TroopUnit FindNearestEnemyTroop()
    {
        List<TroopUnit> enemies = manager.GetOpposingTroops(team);
        TroopUnit best = null;
        float bestDist = attackRange;

        foreach (TroopUnit enemy in enemies)
        {
            if (enemy == null || enemy.IsDead) continue;
            float dist = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(enemy.transform.position.x, 0f, enemy.transform.position.z)
            );
            if (dist < bestDist)
            {
                bestDist = dist;
                best = enemy;
            }
        }
        return best;
    }

    public Vector3 GetClosestPoint(Vector3 worldPos)
    {
        if (obstacle != null)
        {
            Vector3 localPos = obstacle.transform.InverseTransformPoint(worldPos);
            Vector3 half = obstacle.size * 0.5f;
            Vector3 min = obstacle.center - half;
            Vector3 max = obstacle.center + half;

            Vector3 clamped = new Vector3(
                Mathf.Clamp(localPos.x, min.x, max.x),
                Mathf.Clamp(localPos.y, min.y, max.y),
                Mathf.Clamp(localPos.z, min.z, max.z)
            );

            return obstacle.transform.TransformPoint(clamped);
        }

        return transform.position;
    }

    public void TakeDamage(float amount)
    {
        if (IsDestroyed) return;

        CurrentHP -= amount;
        if (PreventDeath && CurrentHP < 1f)
        {
            CurrentHP = 1f;
        }
        else
        {
            CurrentHP = Mathf.Max(0f, CurrentHP);
        }

        UpdateHealthUI();

        if (CurrentHP <= 0f)
        {
            DestroyTower();
        }
    }

    public void DestroyTower(Action onCompletelyGone = null)
    {
        if (IsDestroyed)
        {
            if (IsCompletelyGone) onCompletelyGone?.Invoke();
            return;
        }

        IsDestroyed = true;
        CurrentHP = 0f;

        SFXManager.Instance?.PlayTowerCollapse();

        if (obstacle != null) obstacle.enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);
        if (optionalHpText != null) optionalHpText.gameObject.SetActive(false);

        if (disableOnDestroy != null)
        {
            foreach (GameObject go in disableOnDestroy)
            {
                if (go != null) go.SetActive(false);
            }
        }

        if (revealPathOnDestroy != null)
        {
            revealPathOnDestroy.SetActive(true);
        }

        OnTowerDestroyed?.Invoke(this);
        StartCoroutine(CollapseAndFadeRoutine(onCompletelyGone));
    }

    private IEnumerator CollapseAndFadeRoutine(Action onCompletelyGone)
    {
        if (blocksRoot == null)
        {
            IsCompletelyGone = true;
            onCompletelyGone?.Invoke();
            yield break;
        }

        GameObject debrisParent = new GameObject(name + "_Debris");
        MeshRenderer[] brickRenderers = blocksRoot.GetComponentsInChildren<MeshRenderer>();
        List<MeshRenderer> activeBricks = new List<MeshRenderer>();

        Vector3 explosionOrigin = transform.position + Vector3.up * 1.2f;

        foreach (MeshRenderer mr in brickRenderers)
        {
            if (!mr.gameObject.activeInHierarchy) continue;

            Transform brick = mr.transform;
            brick.SetParent(debrisParent.transform, true);

            Collider col = brick.GetComponent<Collider>();
            if (col == null)
            {
                brick.gameObject.AddComponent<BoxCollider>();
            }
            else if (col is MeshCollider mc)
            {
                mc.convex = true;
            }

            Rigidbody rb = brick.GetComponent<Rigidbody>();
            if (rb == null) rb = brick.gameObject.AddComponent<Rigidbody>();

            rb.mass = 1f;
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.AddExplosionForce(explosionForce, explosionOrigin, explosionRadius, upwardsModifier, ForceMode.Impulse);

            activeBricks.Add(mr);
        }

        blocksRoot.gameObject.SetActive(false);

        yield return new WaitForSeconds(debrisStayDuration);

        // Switch bricks to URP transparent mode and fade them out smoothly
        List<Material> fadeMats = new List<Material>();
        List<Color> startColors = new List<Color>();

        foreach (MeshRenderer mr in activeBricks)
        {
            if (mr == null) continue;
            Material mat = mr.material;
            MakeMaterialTransparent(mat);
            fadeMats.Add(mat);

            if (mat.HasProperty("_BaseColor")) startColors.Add(mat.GetColor("_BaseColor"));
            else if (mat.HasProperty("_Color")) startColors.Add(mat.GetColor("_Color"));
            else startColors.Add(Color.white);
        }

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);

            for (int i = 0; i < fadeMats.Count; i++)
            {
                Material mat = fadeMats[i];
                if (mat == null) continue;
                Color c = startColors[i];
                c.a = alpha;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            }

            yield return null;
        }

        Destroy(debrisParent);
        IsCompletelyGone = true;
        onCompletelyGone?.Invoke();
    }

    private void MakeMaterialTransparent(Material mat)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);

        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    private void CreateHealthBar()
    {
        GameObject root = new GameObject("TowerHPBar");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Vector3.up * hpBarHeightOffset;
        hpBarRoot = root.transform;

        GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(bg.GetComponent<Collider>());
        bg.transform.SetParent(hpBarRoot, false);
        bg.transform.localScale = new Vector3(hpBarWidth, 0.28f, 0.1f);
        SetColor(bg.GetComponent<Renderer>(), new Color(0.08f, 0.08f, 0.08f));

        GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(fill.GetComponent<Collider>());
        fill.transform.SetParent(hpBarRoot, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.04f);
        fill.transform.localScale = new Vector3(hpBarWidth - 0.1f, 0.2f, 0.1f);
        Color barColor = team == TeamSide.Blue ? new Color(0.2f, 0.72f, 1f) : new Color(0.95f, 0.25f, 0.25f);
        SetColor(fill.GetComponent<Renderer>(), barColor);
        hpBarFill = fill.transform;
    }

    private void SetColor(Renderer rend, Color c)
    {
        Material mat = rend.material;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
    }

    private void UpdateHealthUI()
    {
        float ratio = Mathf.Clamp01(CurrentHP / maxHP);
        if (hpBarFill != null)
        {
            float maxW = hpBarWidth - 0.1f;
            hpBarFill.localScale = new Vector3(maxW * ratio, 0.2f, 0.1f);
            hpBarFill.localPosition = new Vector3(-(maxW * 0.5f) * (1f - ratio), 0f, -0.04f);
        }

        if (optionalHpText != null)
        {
            optionalHpText.text = $"{Mathf.CeilToInt(CurrentHP)}/{Mathf.CeilToInt(maxHP)}";
        }
    }
}
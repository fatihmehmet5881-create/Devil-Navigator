using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum TeamSide { Blue, Red }
public enum LaneSide { Left, Right }
public enum TroopType { Warrior, Archer, Cavalry, Healer }

[RequireComponent(typeof(NavMeshAgent))]
public class TroopUnit : MonoBehaviour
{
    [Header("Troop Stats")]
    [SerializeField] private TroopType troopType = TroopType.Warrior;
    [SerializeField] private float maxHP = 100f;
    [SerializeField] private float moveSpeed = 3.2f;
    [SerializeField] private float attackDamage = 18f;
    [SerializeField] private float attackRange = 1.6f;
    [SerializeField] private float attackCooldown = 1.1f;
    [SerializeField] private float aggroRange = 6.5f;
    [SerializeField] private bool prioritizeTowers = false;

    [Header("Healer Settings")]
    [SerializeField] private float healAmount = 22f;
    [SerializeField] private float followAllyDistance = 2.6f;

    [Header("Visuals")]
    [SerializeField] private Transform visualChild;
    [SerializeField] private float hpBarHeight = 2.3f;

    public TeamSide Team { get; private set; }
    public LaneSide Lane { get; private set; }
    public TroopType Type => troopType;
    public float CurrentHP { get; private set; }
    public float MaxHP => scaledMaxHP;
    public bool IsDead { get; private set; }

    private NavMeshAgent agent;
    private Quest6Manager manager;
    private float scaledMaxHP;
    private float scaledDamage;
    private float attackTimer;

    private Transform hpBarRoot;
    private Transform hpBarFill;
    private Vector3 visualBaseLocalPos;
    private Coroutine lungeRoutine;

    public void Initialize(TeamSide team, LaneSide lane, Quest6Manager questManager, float statMultiplier = 1f)
    {
        Team = team;
        Lane = lane;
        manager = questManager;

        scaledMaxHP = maxHP * statMultiplier;
        scaledDamage = attackDamage * statMultiplier;
        CurrentHP = scaledMaxHP;

        agent = GetComponent<NavMeshAgent>();
        agent.speed = moveSpeed;
        agent.stoppingDistance = Mathf.Max(0.5f, attackRange * 0.75f);

        if (visualChild == null && transform.childCount > 0)
        {
            visualChild = transform.GetChild(0);
        }

        if (visualChild != null)
        {
            visualBaseLocalPos = visualChild.localPosition;
        }

        SnapToTroopNavMesh();
        ApplyTeamVisuals();
        CreateHealthBar();
    }

    private void SnapToTroopNavMesh()
    {
        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = NavMesh.AllAreas
        };

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, filter))
        {
            agent.Warp(hit.position);
        }
    }

    private void ApplyTeamVisuals()
    {
        Color teamColor = Team == TeamSide.Blue
            ? new Color(0.18f, 0.52f, 0.95f)
            : new Color(0.92f, 0.22f, 0.22f);

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (Renderer rend in renderers)
        {
            if (rend.gameObject.name.ToLower().Contains("plus") || rend.gameObject.name.ToLower().Contains("cross"))
            {
                continue;
            }

            Material mat = rend.material;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", teamColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", teamColor);
        }
    }

    private void CreateHealthBar()
    {
        GameObject root = new GameObject("TroopHPBar");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Vector3.up * hpBarHeight;
        hpBarRoot = root.transform;

        GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(bg.GetComponent<Collider>());
        bg.transform.SetParent(hpBarRoot, false);
        bg.transform.localScale = new Vector3(1.1f, 0.14f, 0.06f);
        SetUnlitColor(bg.GetComponent<Renderer>(), new Color(0.1f, 0.1f, 0.1f));

        GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(fill.GetComponent<Collider>());
        fill.transform.SetParent(hpBarRoot, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.02f);
        fill.transform.localScale = new Vector3(1.04f, 0.1f, 0.06f);
        Color fillColor = Team == TeamSide.Blue ? new Color(0.2f, 0.85f, 0.35f) : new Color(0.95f, 0.25f, 0.2f);
        SetUnlitColor(fill.GetComponent<Renderer>(), fillColor);
        hpBarFill = fill.transform;
    }

    private void SetUnlitColor(Renderer rend, Color color)
    {
        Material mat = rend.material;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
    }

    void Update()
    {
        if (IsDead || manager == null || !manager.IsBattleActive) return;
        if (agent == null || !agent.isOnNavMesh) return;

        attackTimer -= Time.deltaTime;

        if (troopType == TroopType.Healer)
        {
            UpdateHealerAI();
        }
        else
        {
            UpdateCombatAI();
        }
    }

    void LateUpdate()
    {
        if (hpBarRoot != null && manager != null && manager.ActiveCamera != null)
        {
            hpBarRoot.rotation = manager.ActiveCamera.transform.rotation;
        }
    }

    private void UpdateHealerAI()
    {
        TroopUnit woundedAlly = FindMostWoundedAlly();

        if (woundedAlly != null)
        {
            float dist = Vector3.Distance(transform.position, woundedAlly.transform.position);
            if (dist <= attackRange)
            {
                StopMoving();
                FacePosition(woundedAlly.transform.position);

                if (attackTimer <= 0f)
                {
                    attackTimer = attackCooldown;
                    woundedAlly.Heal(healAmount);
                    Quest6Manager.SpawnVisualProjectile(
                        transform.position + Vector3.up * 1.1f,
                        woundedAlly.transform.position + Vector3.up * 1.0f,
                        new Color(0.25f, 1f, 0.45f),
                        0.22f,
                        0.24f
                    );
                }
            }
            else
            {
                MoveTo(woundedAlly.transform.position);
            }
            return;
        }

        // Follow the nearest allied combatant if nobody needs healing
        TroopUnit allyToFollow = FindNearestAllyToFollow();
        if (allyToFollow != null)
        {
            float dist = Vector3.Distance(transform.position, allyToFollow.transform.position);
            if (dist > followAllyDistance)
            {
                MoveTo(allyToFollow.transform.position);
            }
            else
            {
                StopMoving();
            }
            return;
        }

        // Fallback: advance toward the enemy tower if no allies are alive
        TowerController enemyTower = manager.GetTargetTower(Team, Lane);
        if (enemyTower != null && !enemyTower.IsDestroyed)
        {
            Vector3 edgePoint = enemyTower.GetClosestPoint(transform.position);
            if (Vector3.Distance(transform.position, edgePoint) > attackRange)
            {
                MoveTo(edgePoint);
            }
            else
            {
                StopMoving();
            }
        }
    }

    private void UpdateCombatAI()
    {
        TroopUnit enemyTroop = prioritizeTowers ? null : FindNearestEnemyTroop();

        if (enemyTroop != null)
        {
            float dist = Vector3.Distance(transform.position, enemyTroop.transform.position);
            if (dist <= attackRange)
            {
                StopMoving();
                FacePosition(enemyTroop.transform.position);

                if (attackTimer <= 0f)
                {
                    attackTimer = attackCooldown;
                    PerformAttackOnTroop(enemyTroop);
                }
            }
            else
            {
                MoveTo(enemyTroop.transform.position);
            }
            return;
        }

        TowerController targetTower = manager.GetTargetTower(Team, Lane);
        if (targetTower != null && !targetTower.IsDestroyed)
        {
            Vector3 edgePoint = targetTower.GetClosestPoint(transform.position);
            float distToWall = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(edgePoint.x, 0f, edgePoint.z)
            );

            if (distToWall <= attackRange)
            {
                StopMoving();
                FacePosition(targetTower.transform.position);

                if (attackTimer <= 0f)
                {
                    attackTimer = attackCooldown;
                    PerformAttackOnTower(targetTower, edgePoint);
                }
            }
            else
            {
                MoveTo(edgePoint);
            }
        }
    }

    private void PerformAttackOnTroop(TroopUnit target)
    {
        if (troopType == TroopType.Archer)
        {
            Quest6Manager.SpawnVisualProjectile(
                transform.position + Vector3.up * 1.1f,
                target.transform.position + Vector3.up * 0.9f,
                new Color(1f, 0.9f, 0.45f),
                0.18f,
                0.16f
            );
        }
        else
        {
            TriggerMeleeLunge();
        }

        target.TakeDamage(scaledDamage);
    }

    private void PerformAttackOnTower(TowerController tower, Vector3 hitPoint)
    {
        if (troopType == TroopType.Archer)
        {
            Quest6Manager.SpawnVisualProjectile(
                transform.position + Vector3.up * 1.1f,
                hitPoint + Vector3.up * 1.5f,
                new Color(1f, 0.9f, 0.45f),
                0.2f,
                0.16f
            );
        }
        else
        {
            TriggerMeleeLunge();
        }

        tower.TakeDamage(scaledDamage);
    }

    private void TriggerMeleeLunge()
    {
        if (visualChild == null) return;
        if (lungeRoutine != null) StopCoroutine(lungeRoutine);
        lungeRoutine = StartCoroutine(MeleeLungeRoutine());
    }

    private IEnumerator MeleeLungeRoutine()
    {
        Vector3 forwardOffset = visualBaseLocalPos + Vector3.forward * 0.35f;
        float t = 0f;
        while (t < 0.08f)
        {
            t += Time.deltaTime;
            visualChild.localPosition = Vector3.Lerp(visualBaseLocalPos, forwardOffset, t / 0.08f);
            yield return null;
        }
        t = 0f;
        while (t < 0.12f)
        {
            t += Time.deltaTime;
            visualChild.localPosition = Vector3.Lerp(forwardOffset, visualBaseLocalPos, t / 0.12f);
            yield return null;
        }
        visualChild.localPosition = visualBaseLocalPos;
    }

    private TroopUnit FindNearestEnemyTroop()
    {
        List<TroopUnit> enemies = manager.GetOpposingTroops(Team);
        TroopUnit best = null;
        float bestDist = aggroRange;

        foreach (TroopUnit enemy in enemies)
        {
            if (enemy == null || enemy.IsDead) continue;
            float dist = Vector3.Distance(transform.position, enemy.transform.position);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = enemy;
            }
        }
        return best;
    }

    private TroopUnit FindMostWoundedAlly()
    {
        List<TroopUnit> allies = manager.GetFriendlyTroops(Team);
        TroopUnit best = null;
        float lowestRatio = 0.99f;

        foreach (TroopUnit ally in allies)
        {
            if (ally == null || ally.IsDead || ally == this) continue;
            float dist = Vector3.Distance(transform.position, ally.transform.position);
            if (dist > aggroRange * 1.3f) continue;

            float ratio = ally.CurrentHP / ally.MaxHP;
            if (ratio < lowestRatio)
            {
                lowestRatio = ratio;
                best = ally;
            }
        }
        return best;
    }

    private TroopUnit FindNearestAllyToFollow()
    {
        List<TroopUnit> allies = manager.GetFriendlyTroops(Team);
        TroopUnit best = null;
        float bestDist = float.MaxValue;

        foreach (TroopUnit ally in allies)
        {
            if (ally == null || ally.IsDead || ally == this || ally.Type == TroopType.Healer) continue;
            float dist = Vector3.Distance(transform.position, ally.transform.position);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = ally;
            }
        }
        return best;
    }

    private void MoveTo(Vector3 target)
    {
        agent.isStopped = false;
        agent.SetDestination(target);
    }

    private void StopMoving()
    {
        if (!agent.isStopped)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private void FacePosition(Vector3 targetPos)
    {
        Vector3 dir = targetPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 10f);
        }
    }

    public void TakeDamage(float amount)
    {
        if (IsDead) return;

        CurrentHP = Mathf.Max(0f, CurrentHP - amount);
        UpdateHealthBar();

        if (CurrentHP <= 0f)
        {
            Die();
        }
    }

    public void Heal(float amount)
    {
        if (IsDead) return;
        CurrentHP = Mathf.Min(scaledMaxHP, CurrentHP + amount);
        UpdateHealthBar();
    }

    private void UpdateHealthBar()
    {
        if (hpBarFill == null) return;
        float ratio = Mathf.Clamp01(CurrentHP / scaledMaxHP);
        hpBarFill.localScale = new Vector3(1.04f * ratio, 0.1f, 0.06f);
        hpBarFill.localPosition = new Vector3(-0.52f * (1f - ratio), 0f, -0.02f);
    }

    public void ForceKill(bool playSound = true)
    {
        if (IsDead) return;
        Die(playSound);
    }

    private void Die(bool playSound = true)
    {
        IsDead = true;
        if (playSound)
        {
            SFXManager.Instance?.PlayTroopDeath();
        }

        if (manager != null)
        {
            manager.UnregisterTroop(this);
        }

        Destroy(gameObject);
    }
}
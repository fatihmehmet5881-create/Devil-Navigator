using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using TMPro;

public class Quest6Manager : MonoBehaviour
{
    private enum Quest6State
    {
        WaitingToClimb,
        Climbing,
        Battle,
        DefeatTransition,
        BridgeCrossing,
        RedTowersCollapsing,
        Completed
    }

    [Header("Player & Camera")]
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private NavMeshAgent playerAgent;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Camera topDownCamera;
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private Key cameraToggleKey = Key.Tab;
    [SerializeField] private float interactDistance = 6f;
    [SerializeField] private bool enableFreeRoamOnTower = true;

    [Header("Companion Dialogues")]
    [SerializeField] private string introDialogueId = "Quest6_Intro";
    [SerializeField] private string defeatDialogueId = "Quest6_Defeat";
    [SerializeField] private string bridgeBlockedDialogueId = "Quest6_BridgeBlocked";

    [Header("Ladder Points")]
    [SerializeField] private Transform ladderTopEdge;
    [SerializeField] private Transform ladderLandingPoint;
    [SerializeField] private float climbDuration = 1.4f;
    [SerializeField] private float stepOverDuration = 0.7f;

    [Header("Elixir Table")]
    [SerializeField] private Transform[] elixirCubes; // Elixir1 .. Elixir10 in order
    [SerializeField] private TMP_Text elixirText;
    [SerializeField] private int maxElixir = 10;
    [SerializeField] private int startingElixir = 4;
    [SerializeField] private float elixirRegenInterval = 1.7f;

    [Header("Troop Buttons")]
    [SerializeField] private Quest6Interactable[] troopButtons;

    [Header("Towers (Player Perspective Left / Right)")]
    [SerializeField] private TowerController blueMainTower;
    [SerializeField] private TowerController blueLeftTower;
    [SerializeField] private TowerController blueRightTower;
    [SerializeField] private TowerController redMainTower;
    [SerializeField] private TowerController redLeftTower;
    [SerializeField] private TowerController redRightTower;

    [Header("Spawn Points & Prefabs")]
    [SerializeField] private Transform blueLeftSpawn;
    [SerializeField] private Transform blueRightSpawn;
    [SerializeField] private Transform redLeftSpawn;
    [SerializeField] private Transform redRightSpawn;
    [SerializeField] private TroopUnit warriorPrefab;
    [SerializeField] private TroopUnit archerPrefab;
    [SerializeField] private TroopUnit cavalryPrefab;
    [SerializeField] private TroopUnit healerPrefab;

    [Header("Enemy AI Settings")]
    [SerializeField] private float aiStartSpawnInterval = 4.2f;
    [SerializeField] private float aiMinSpawnInterval = 1.5f;
    [SerializeField] private float aiRampDuration = 50f;
    [SerializeField] private float aiStatMultiplier = 1.25f;
    [Tooltip("If enabled, the red main tower stops at 1 HP so the player is guaranteed to lose and trigger the Bridge3 sequence.")]
    [SerializeField] private bool guaranteePlayerDefeatStory = true;

    [Header("Defeat & Bridge3 Final Sequence")]
    [SerializeField] private Transform postDefeatPoint;
    [SerializeField] private GameObject bridge3Object;
    [SerializeField] private GameObject[] postDefeatBluePathVisuals; // Circle + bridge path visuals
    [SerializeField] private Transform bridge3CP;
    [SerializeField] private float bridge3CPTriggerRadius = 1.8f;
    [SerializeField] private GameObject[] exitBlockersAfterBridge;
    [SerializeField] private GameObject[] exitBluePathVisuals; // Blue path cubes revealed after red towers vanish
    [SerializeField] private GameObject yellowNavVisualRoot;
    [SerializeField] private GameObject[] hideOnBlueMainDestroyed; // Ladder, ElixirTable, Buttons, etc.

    [Header("Editor-Only Visuals")]
    [SerializeField] private GameObject[] hideRenderersOnStart; // Optional extra checkpoints or blockers

    public bool IsBattleActive => state == Quest6State.Battle;
    public Camera ActiveCamera => isTopDownView && topDownCamera != null ? topDownCamera : mainCamera;

    private Quest6State state = Quest6State.WaitingToClimb;
    private bool isTopDownView = false;
    private int currentElixir;
    private float elixirTimer;
    private float battleElapsed;
    private float aiSpawnTimer;

    private Vector3[] elixirBaseScales;
    private Quaternion[] elixirBaseRots;
    private Coroutine[] elixirAnimRoutines;

    private readonly List<TroopUnit> blueTroops = new List<TroopUnit>();
    private readonly List<TroopUnit> redTroops = new List<TroopUnit>();

    private static Quest6Manager instance;

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        if (playerAgent == null && playerNavController != null)
        {
            playerAgent = playerNavController.GetComponent<NavMeshAgent>();
        }

        if (mainCamera == null) mainCamera = Camera.main;
        if (topDownCamera != null) topDownCamera.gameObject.SetActive(false);

        if (bridge3Object != null)
        {
            bridge3Object.SetActive(false);
        }

        if (postDefeatBluePathVisuals != null)
        {
            foreach (GameObject visual in postDefeatBluePathVisuals)
            {
                if (visual != null) visual.SetActive(false);
            }
        }

        if (exitBluePathVisuals != null)
        {
            foreach (GameObject visual in exitBluePathVisuals)
            {
                if (visual != null) visual.SetActive(false);
            }
        }

        HideEditorOnlyVisuals();
        BindAllTowers();
        InitElixirTable();

        if (guaranteePlayerDefeatStory && redMainTower != null)
        {
            redMainTower.PreventDeath = true;
        }
    }

    private void HideEditorOnlyVisuals()
    {
        DisableMeshRenderers(ladderTopEdge);
        DisableMeshRenderers(ladderLandingPoint);
        DisableMeshRenderers(postDefeatPoint);
        DisableMeshRenderers(bridge3CP);
        DisableMeshRenderers(blueLeftSpawn);
        DisableMeshRenderers(blueRightSpawn);
        DisableMeshRenderers(redLeftSpawn);
        DisableMeshRenderers(redRightSpawn);

        DisableMeshRenderers(transform.Find("CheckPoints"));
        DisableMeshRenderers(transform.Find("Blockers"));

        if (exitBlockersAfterBridge != null)
        {
            foreach (GameObject blocker in exitBlockersAfterBridge)
            {
                if (blocker != null) DisableMeshRenderers(blocker.transform);
            }
        }

        if (hideRenderersOnStart != null)
        {
            foreach (GameObject obj in hideRenderersOnStart)
            {
                if (obj != null) DisableMeshRenderers(obj.transform);
            }
        }
    }

    private void DisableMeshRenderers(Transform root)
    {
        if (root == null) return;

        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer mr in renderers)
        {
            mr.enabled = false;
        }
    }

    private void BindAllTowers()
    {
        TowerController[] all = { blueMainTower, blueLeftTower, blueRightTower, redMainTower, redLeftTower, redRightTower };
        foreach (TowerController tower in all)
        {
            if (tower == null) continue;
            tower.BindManager(this);
            tower.OnTowerDestroyed += HandleTowerDestroyed;
        }
    }

    private void InitElixirTable()
    {
        if (elixirCubes == null) return;

        int count = elixirCubes.Length;
        elixirBaseScales = new Vector3[count];
        elixirBaseRots = new Quaternion[count];
        elixirAnimRoutines = new Coroutine[count];

        for (int i = 0; i < count; i++)
        {
            if (elixirCubes[i] == null) continue;
            elixirBaseScales[i] = elixirCubes[i].localScale;
            elixirBaseRots[i] = elixirCubes[i].localRotation;
            elixirCubes[i].gameObject.SetActive(false);
        }

        currentElixir = 0;
        UpdateElixirUI();
    }

    void Update()
    {
        if (Keyboard.current == null) return;
        if (CompanionDialogueManager.Instance != null && CompanionDialogueManager.Instance.IsDialogueActive) return;

        switch (state)
        {
            case Quest6State.WaitingToClimb:
                HandleInteractInput();
                break;

            case Quest6State.Battle:
                HandleCameraToggle();
                if (!isTopDownView) HandleInteractInput();
                UpdateElixirGeneration();
                UpdateEnemyAI();
                break;

            case Quest6State.BridgeCrossing:
                CheckBridge3Checkpoint();
                break;
        }
    }

    private IEnumerator PlayDialogueAndWait(string dialogueId)
    {
        if (string.IsNullOrWhiteSpace(dialogueId) || CompanionDialogueManager.Instance == null)
        {
            yield break;
        }

        while (CompanionDialogueManager.Instance.IsDialogueActive)
        {
            yield return null;
        }

        bool done = false;
        bool started = CompanionDialogueManager.Instance.StartDialogue(dialogueId, () => done = true);
        if (started)
        {
            yield return new WaitUntil(() => done);
        }
    }

    private void HandleCameraToggle()
    {
        if (topDownCamera == null || mainCamera == null) return;

        if (Keyboard.current[cameraToggleKey].wasPressedThisFrame)
        {
            SetTopDownView(!isTopDownView);
        }
    }

    private void SetTopDownView(bool topDown)
    {
        isTopDownView = topDown;

        if (topDown)
        {
            if (playerNavController != null) playerNavController.enabled = false;
            mainCamera.enabled = false;
            topDownCamera.gameObject.SetActive(true);
            topDownCamera.enabled = true;
        }
        else
        {
            topDownCamera.enabled = false;
            topDownCamera.gameObject.SetActive(false);
            mainCamera.enabled = true;
            if (playerNavController != null) playerNavController.enabled = true;
        }
    }

    private void HandleInteractInput()
    {
        if (!Keyboard.current[interactKey].wasPressedThisFrame) return;
        if (mainCamera == null) return;

        Ray ray = new Ray(mainCamera.transform.position, mainCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            Quest6Interactable interactable = hit.collider.GetComponentInParent<Quest6Interactable>();
            if (interactable == null) return;

            if (state == Quest6State.WaitingToClimb && interactable.Kind == InteractableKind.Ladder)
            {
                StartCoroutine(ClimbLadderRoutine());
            }
            else if (state == Quest6State.Battle && interactable.Kind == InteractableKind.TroopButton)
            {
                TryUseTroopButton(interactable);
            }
        }
    }

    private IEnumerator ClimbLadderRoutine()
    {
        state = Quest6State.Climbing;

        if (playerNavController != null) playerNavController.enabled = false;
        if (playerAgent != null) playerAgent.enabled = false;

        Transform playerTr = playerNavController.transform;
        Vector3 startPos = playerTr.position;
        Vector3 edgePos = ladderTopEdge != null ? ladderTopEdge.position : startPos + Vector3.up * 5f;
        Vector3 landPos = ladderLandingPoint != null ? ladderLandingPoint.position : edgePos + playerTr.forward * 2f;

        // Stage 1: Climb up the ladder with subtle step bobbing
        float elapsed = 0f;
        while (elapsed < climbDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / climbDuration);
            Vector3 pos = Vector3.Lerp(startPos, edgePos, t);
            pos.y += Mathf.Sin(t * Mathf.PI * 10f) * 0.04f;
            playerTr.position = pos;
            yield return null;
        }

        // Stage 2: Step over the battlements onto the top blue circle
        elapsed = 0f;
        while (elapsed < stepOverDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / stepOverDuration);
            float smooth = t * t * (3f - 2f * t);
            Vector3 pos = Vector3.Lerp(edgePos, landPos, smooth);
            pos.y += Mathf.Sin(t * Mathf.PI) * 0.35f;
            playerTr.position = pos;
            yield return null;
        }

        playerTr.position = landPos;

        if (playerAgent != null)
        {
            playerAgent.enabled = true;
            playerAgent.Warp(landPos);
        }

        if (playerNavController != null)
        {
            if (enableFreeRoamOnTower) playerNavController.SetFreeRoam(true);
            playerNavController.enabled = true;
        }

        // Play intro briefing before the enemy AI starts spawning troops
        yield return StartCoroutine(PlayDialogueAndWait(introDialogueId));

        StartBattle();
    }

    private void StartBattle()
    {
        state = Quest6State.Battle;
        battleElapsed = 0f;
        elixirTimer = 0f;
        aiSpawnTimer = 2.5f;

        for (int i = 0; i < startingElixir; i++)
        {
            AddElixir(1);
        }

        SyncedMusicPlayer.Instance?.SetMusicMode(MusicMode.Action);
    }

    private void UpdateElixirGeneration()
    {
        if (currentElixir >= maxElixir) return;

        elixirTimer += Time.deltaTime;
        if (elixirTimer >= elixirRegenInterval)
        {
            elixirTimer -= elixirRegenInterval;
            AddElixir(1);
        }
    }

    private void AddElixir(int amount)
    {
        int oldVal = currentElixir;
        currentElixir = Mathf.Clamp(currentElixir + amount, 0, maxElixir);

        for (int i = oldVal; i < currentElixir; i++)
        {
            ShowElixirCubeWithWobble(i);
        }

        UpdateElixirUI();
    }

    private void SpendElixir(int amount)
    {
        int oldVal = currentElixir;
        currentElixir = Mathf.Max(0, currentElixir - amount);

        for (int i = currentElixir; i < oldVal; i++)
        {
            HideElixirCube(i);
        }

        UpdateElixirUI();
    }

    private void ShowElixirCubeWithWobble(int index)
    {
        if (elixirCubes == null || index < 0 || index >= elixirCubes.Length) return;
        Transform cube = elixirCubes[index];
        if (cube == null) return;

        if (elixirAnimRoutines[index] != null) StopCoroutine(elixirAnimRoutines[index]);
        cube.gameObject.SetActive(true);
        elixirAnimRoutines[index] = StartCoroutine(WobbleCubeRoutine(index));
    }

    private void HideElixirCube(int index)
    {
        if (elixirCubes == null || index < 0 || index >= elixirCubes.Length) return;
        Transform cube = elixirCubes[index];
        if (cube == null) return;

        if (elixirAnimRoutines[index] != null)
        {
            StopCoroutine(elixirAnimRoutines[index]);
            elixirAnimRoutines[index] = null;
        }

        cube.localScale = elixirBaseScales[index];
        cube.localRotation = elixirBaseRots[index];
        cube.gameObject.SetActive(false);
    }

    private IEnumerator WobbleCubeRoutine(int index)
    {
        Transform cube = elixirCubes[index];
        Vector3 targetScale = elixirBaseScales[index];
        Quaternion baseRot = elixirBaseRots[index];

        float duration = 0.48f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Spring pop-in scale + damped wobble rotation
            float pop = 1f - Mathf.Exp(-7f * t) * Mathf.Cos(t * Mathf.PI * 3f);
            float wobbleAngle = Mathf.Exp(-5f * t) * Mathf.Sin(t * Mathf.PI * 5f) * 18f;

            cube.localScale = targetScale * Mathf.Max(0.05f, pop);
            cube.localRotation = baseRot * Quaternion.Euler(0f, 0f, wobbleAngle);
            yield return null;
        }

        cube.localScale = targetScale;
        cube.localRotation = baseRot;
        elixirAnimRoutines[index] = null;
    }

    private void UpdateElixirUI()
    {
        if (elixirText != null)
        {
            elixirText.text = $"{currentElixir}/{maxElixir}";
        }

        if (troopButtons != null)
        {
            foreach (Quest6Interactable btn in troopButtons)
            {
                if (btn == null) continue;
                btn.SetAffordable(currentElixir >= btn.ElixirCost);
            }
        }
    }

    private void TryUseTroopButton(Quest6Interactable btn)
    {
        if (currentElixir < btn.ElixirCost) return;

        SpendElixir(btn.ElixirCost);
        btn.PlayPressFeedback();
        SpawnTroop(TeamSide.Blue, btn.Lane, btn.TroopType, 1f);
    }

    private void UpdateEnemyAI()
    {
        battleElapsed += Time.deltaTime;
        aiSpawnTimer -= Time.deltaTime;
        if (aiSpawnTimer > 0f) return;

        float rampT = Mathf.Clamp01(battleElapsed / aiRampDuration);
        float nextInterval = Mathf.Lerp(aiStartSpawnInterval, aiMinSpawnInterval, rampT);
        aiSpawnTimer = nextInterval * Random.Range(0.85f, 1.15f);

        LaneSide chosenLane = ChooseAILane();
        TroopType chosenType = ChooseAITroopType(rampT);
        float dynamicScale = Mathf.Lerp(aiStatMultiplier, aiStatMultiplier + 0.45f, rampT);

        SpawnTroop(TeamSide.Red, chosenLane, chosenType, dynamicScale);
    }

    private LaneSide ChooseAILane()
    {
        int leftThreat = 0;
        int rightThreat = 0;
        foreach (TroopUnit unit in blueTroops)
        {
            if (unit == null || unit.IsDead) continue;
            if (unit.Lane == LaneSide.Left) leftThreat++;
            else rightThreat++;
        }

        if (leftThreat > rightThreat && Random.value < 0.75f) return LaneSide.Left;
        if (rightThreat > leftThreat && Random.value < 0.75f) return LaneSide.Right;
        return Random.value < 0.5f ? LaneSide.Left : LaneSide.Right;
    }

    private TroopType ChooseAITroopType(float rampT)
    {
        float r = Random.value;
        if (rampT > 0.45f && r < 0.35f) return TroopType.Cavalry;
        if (r < 0.45f) return TroopType.Warrior;
        if (r < 0.72f) return TroopType.Archer;
        if (r < 0.90f) return TroopType.Cavalry;
        return TroopType.Healer;
    }

    public void SpawnTroop(TeamSide team, LaneSide lane, TroopType type, float statMultiplier)
    {
        TroopUnit prefab = GetTroopPrefab(type);
        Transform spawnPoint = GetSpawnPoint(team, lane);
        if (prefab == null || spawnPoint == null) return;

        Vector3 jitter = new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f));
        TroopUnit unit = Instantiate(prefab, spawnPoint.position + jitter, spawnPoint.rotation);
        unit.Initialize(team, lane, this, statMultiplier);

        if (team == TeamSide.Blue) blueTroops.Add(unit);
        else redTroops.Add(unit);

        SFXManager.Instance?.PlayTroopSpawn();
    }

    private TroopUnit GetTroopPrefab(TroopType type)
    {
        switch (type)
        {
            case TroopType.Warrior: return warriorPrefab;
            case TroopType.Archer: return archerPrefab;
            case TroopType.Cavalry: return cavalryPrefab;
            case TroopType.Healer: return healerPrefab;
            default: return warriorPrefab;
        }
    }

    private Transform GetSpawnPoint(TeamSide team, LaneSide lane)
    {
        if (team == TeamSide.Blue)
            return lane == LaneSide.Left ? blueLeftSpawn : blueRightSpawn;
        else
            return lane == LaneSide.Left ? redLeftSpawn : redRightSpawn;
    }

    public TowerController GetTargetTower(TeamSide attackerTeam, LaneSide lane)
    {
        if (attackerTeam == TeamSide.Blue)
        {
            TowerController side = lane == LaneSide.Left ? redLeftTower : redRightTower;
            if (side != null && !side.IsDestroyed) return side;
            return redMainTower;
        }
        else
        {
            TowerController side = lane == LaneSide.Left ? blueLeftTower : blueRightTower;
            if (side != null && !side.IsDestroyed) return side;
            return blueMainTower;
        }
    }

    public List<TroopUnit> GetFriendlyTroops(TeamSide team) => team == TeamSide.Blue ? blueTroops : redTroops;
    public List<TroopUnit> GetOpposingTroops(TeamSide team) => team == TeamSide.Blue ? redTroops : blueTroops;

    public void UnregisterTroop(TroopUnit unit)
    {
        blueTroops.Remove(unit);
        redTroops.Remove(unit);
    }

    private void HandleTowerDestroyed(TowerController tower)
    {
        if (state != Quest6State.Battle) return;

        if (tower == blueMainTower)
        {
            StartCoroutine(PlayerDefeatSequence());
        }
        else if (!guaranteePlayerDefeatStory && tower == redMainTower)
        {
            StartCoroutine(PlayerDefeatSequence());
        }
    }

    private IEnumerator PlayerDefeatSequence()
    {
        state = Quest6State.DefeatTransition;

        SyncedMusicPlayer.Instance?.SetMusicMode(MusicMode.Lab);

        if (isTopDownView) SetTopDownView(false);

        ClearAllTroops();

        if (blueLeftTower != null && !blueLeftTower.IsDestroyed) blueLeftTower.DestroyTower();
        if (blueRightTower != null && !blueRightTower.IsDestroyed) blueRightTower.DestroyTower();

        // Hide tower-top objects (ladder, elixir table, buttons) so they do not float
        if (hideOnBlueMainDestroyed != null)
        {
            foreach (GameObject go in hideOnBlueMainDestroyed)
            {
                if (go != null) go.SetActive(false);
            }
        }

        // Smoothly bring the player down to the second blue circle
        if (playerNavController != null) playerNavController.enabled = false;
        if (playerAgent != null) playerAgent.enabled = false;

        Transform playerTr = playerNavController.transform;
        Vector3 startPos = playerTr.position;
        Vector3 targetPos = postDefeatPoint != null ? postDefeatPoint.position : startPos;

        float dropDuration = 0.85f;
        float elapsed = 0f;
        while (elapsed < dropDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dropDuration);
            float smooth = t * t * (3f - 2f * t);
            playerTr.position = Vector3.Lerp(startPos, targetPos, smooth);
            yield return null;
        }

        playerTr.position = targetPos;

        if (playerAgent != null)
        {
            playerAgent.enabled = true;
            playerAgent.Warp(targetPos);
        }

        if (playerNavController != null)
        {
            playerNavController.enabled = true;
        }

        // Activate Bridge3 and reveal the initial post-defeat blue path visuals (up to the bridge)
        if (bridge3Object != null)
        {
            bridge3Object.SetActive(true);
        }

        if (postDefeatBluePathVisuals != null)
        {
            foreach (GameObject visual in postDefeatBluePathVisuals)
            {
                if (visual != null) visual.SetActive(true);
            }
        }

        yield return StartCoroutine(PlayDialogueAndWait(defeatDialogueId));

        state = Quest6State.BridgeCrossing;
    }

    private void ClearAllTroops()
    {
        for (int i = blueTroops.Count - 1; i >= 0; i--)
        {
            if (blueTroops[i] != null) blueTroops[i].ForceKill(false);
        }
        for (int i = redTroops.Count - 1; i >= 0; i--)
        {
            if (redTroops[i] != null) redTroops[i].ForceKill(false);
        }
        blueTroops.Clear();
        redTroops.Clear();
    }

    private void CheckBridge3Checkpoint()
    {
        if (bridge3CP == null || playerNavController == null) return;

        Vector3 p = playerNavController.transform.position;
        Vector3 c = bridge3CP.position;
        float distXZ = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z));

        if (distXZ <= bridge3CPTriggerRadius)
        {
            StartCoroutine(CollapseAllRedTowersSequence());
        }
    }

    private IEnumerator CollapseAllRedTowersSequence()
    {
        state = Quest6State.RedTowersCollapsing;

        // Companion comments on the blocked path right before blowing up the red towers
        yield return StartCoroutine(PlayDialogueAndWait(bridgeBlockedDialogueId));

        TowerController[] redTowers = { redLeftTower, redRightTower, redMainTower };
        List<TowerController> aliveRed = new List<TowerController>();

        foreach (TowerController t in redTowers)
        {
            if (t != null && !t.IsDestroyed)
            {
                t.PreventDeath = false;
                aliveRed.Add(t);
            }
        }

        int remainingToVanish = aliveRed.Count;

        foreach (TowerController t in aliveRed)
        {
            t.DestroyTower(() => remainingToVanish--);
            yield return new WaitForSeconds(0.28f);
        }

        // Wait until all enemy tower debris has completely vanished
        while (remainingToVanish > 0)
        {
            yield return null;
        }

        if (yellowNavVisualRoot != null)
        {
            yellowNavVisualRoot.SetActive(false);
        }

        // Open exit blockers and reveal the final blue path visuals ahead
        if (exitBlockersAfterBridge != null)
        {
            foreach (GameObject blocker in exitBlockersAfterBridge)
            {
                if (blocker != null) blocker.SetActive(false);
            }
        }

        if (exitBluePathVisuals != null)
        {
            foreach (GameObject visual in exitBluePathVisuals)
            {
                if (visual != null) visual.SetActive(true);
            }
        }

        state = Quest6State.Completed;
    }

    public static void SpawnVisualProjectile(Vector3 start, Vector3 end, Color color, float duration, float size)
    {
        if (instance == null) return;
        instance.StartCoroutine(VisualProjectileRoutine(start, end, color, duration, size));
    }

    private static IEnumerator VisualProjectileRoutine(Vector3 start, Vector3 end, Color color, float duration, float size)
    {
        GameObject proj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(proj.GetComponent<Collider>());
        proj.transform.position = start;
        proj.transform.localScale = Vector3.one * size;

        Renderer rend = proj.GetComponent<Renderer>();
        Material mat = rend.material;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Vector3 pos = Vector3.Lerp(start, end, t);
            pos.y += Mathf.Sin(t * Mathf.PI) * 0.65f;
            proj.transform.position = pos;
            yield return null;
        }

        Destroy(proj);
    }
}
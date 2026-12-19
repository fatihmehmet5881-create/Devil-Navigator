using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum Part1Difficulty
{
    Easy,
    Medium,
    Hard
}

public enum Part1SegmentType
{
    LandingRunoff,
    Straight,
    RampUp,
    RampDown,
    Hump,
    TurnLeft,
    TurnRight,
    JumpGap,
    DropJump,
    Fork2Way,
    Fork3Way,
    Fork4Way3D,
    Fork5Way3D,
    Checkpoint
}

[Serializable]
public class Part1SegmentBlueprint
{
    public Part1SegmentType segmentType = Part1SegmentType.Straight;
    public Part1Difficulty difficulty = Part1Difficulty.Easy;
    [Tooltip("Set to 0 to use the default length for this segment type.")]
    public float customLength = 0f;
    [Tooltip("Used by RampUp/RampDown/Hump/DropJump/3D Forks (0 = automatic default).")]
    public float elevationDelta = 0f;
}

public class GeneratedTrackSegment
{
    public int index;
    public Part1SegmentType type;
    public Part1Difficulty difficulty;
    public GameObject rootObject;

    // World frame at entry & exit
    public Vector3 startPos;
    public Quaternion startHeading;
    public Vector3 endPos;
    public Quaternion endHeading;
    public float totalLength;
    public float minGroundY;
    public Bounds worldBounds;

    // Elevation / Hump / Turn parameters
    public float elevationDelta;
    public float humpHeight;
    public float turnRadius;

    // JumpGap / DropJump parameters
    public float gapStartDist;
    public float gapEndDist;
    public float takeoffY;
    public float landingY;

    // Fork geometry & runtime state (all distances relative to segment start)
    public bool isFork;
    public bool is3DFork;
    public float approachEndDist;
    public float laneStartDist;
    public float entryRampEndDist;
    public float flatLaneEndDist;
    public float laneEndDist;
    public float mergeEndDist;
    public readonly List<RunnerPathBranch> branches = new List<RunnerPathBranch>();
    public readonly List<int> scheduledWrongOrder = new List<int>();
    public int nextScheduledDropIndex = 0;
    public RunnerPathBranch lockedBranch;
    public RunnerPathBranch fallbackWrongBranch;
    public bool passedMerge;

    // Checkpoint parameters
    public int checkpointNumber;
    public float checkpointSpawnDist;
    public bool checkpointReached;
    public bool isFinalPart1Platform;
    public Part1Difficulty nextTierLabel;

    public void EvaluatePath(float dist, out Vector3 worldPos, out Vector3 worldForward, out bool hasGround, out float groundY)
    {
        float d = Mathf.Clamp(dist, 0f, Mathf.Max(0.001f, totalLength));
        Vector3 fwd = startHeading * Vector3.forward;
        Vector3 right = startHeading * Vector3.right;

        hasGround = true;
        worldForward = fwd;

        switch (type)
        {
            case Part1SegmentType.TurnRight:
            case Part1SegmentType.TurnLeft:
            {
                float sign = type == Part1SegmentType.TurnRight ? 1f : -1f;
                float theta = (d / totalLength) * (Mathf.PI * 0.5f);
                Vector3 pivot = startPos + right * (sign * turnRadius);
                worldPos = pivot - right * (sign * Mathf.Cos(theta) * turnRadius) + fwd * (Mathf.Sin(theta) * turnRadius);
                worldForward = (fwd * Mathf.Cos(theta) + right * (sign * Mathf.Sin(theta))).normalized;
                groundY = startPos.y;
                return;
            }

            case Part1SegmentType.RampUp:
            case Part1SegmentType.RampDown:
            {
                float t = d / totalLength;
                float y = startPos.y + elevationDelta * t;
                worldPos = startPos + fwd * d + Vector3.up * (elevationDelta * t);
                groundY = y;
                return;
            }

            case Part1SegmentType.Hump:
            {
                float t = d / totalLength;
                float yOffset = Mathf.Sin(t * Mathf.PI) * humpHeight;
                worldPos = startPos + fwd * d + Vector3.up * yOffset;
                groundY = startPos.y + yOffset;
                return;
            }

            case Part1SegmentType.JumpGap:
            case Part1SegmentType.DropJump:
            {
                if (d > gapStartDist && d < gapEndDist)
                {
                    hasGround = false;
                    float gapT = Mathf.InverseLerp(gapStartDist, gapEndDist, d);
                    groundY = Mathf.Lerp(takeoffY, landingY, gapT);
                    worldPos = startPos + fwd * d;
                    worldPos.y = groundY;
                }
                else
                {
                    groundY = d <= gapStartDist ? takeoffY : landingY;
                    worldPos = startPos + fwd * d;
                    worldPos.y = groundY;
                }
                return;
            }

            case Part1SegmentType.Fork2Way:
            case Part1SegmentType.Fork3Way:
            case Part1SegmentType.Fork4Way3D:
            case Part1SegmentType.Fork5Way3D:
            {
                RunnerPathBranch activeBranch = lockedBranch != null ? lockedBranch : fallbackWrongBranch;
                float laneX = activeBranch != null ? activeBranch.LocalLaneX : 0f;
                float peakY = (is3DFork && activeBranch != null) ? activeBranch.PeakLocalY : 0f;

                float localX = 0f;
                float localY = 0f;

                if (d < approachEndDist)
                {
                    localX = 0f;
                    localY = 0f;
                }
                else if (d < laneStartDist)
                {
                    float t = Mathf.InverseLerp(approachEndDist, laneStartDist, d);
                    localX = Mathf.Lerp(0f, laneX, Mathf.SmoothStep(0f, 1f, t));
                    localY = 0f;
                }
                else if (d <= laneEndDist)
                {
                    localX = laneX;
                    if (!is3DFork)
                    {
                        localY = 0f;
                    }
                    else if (d < entryRampEndDist)
                    {
                        float t = Mathf.InverseLerp(laneStartDist, entryRampEndDist, d);
                        localY = Mathf.Lerp(0f, peakY, t);
                    }
                    else if (d <= flatLaneEndDist)
                    {
                        localY = peakY;
                    }
                    else
                    {
                        float t = Mathf.InverseLerp(flatLaneEndDist, laneEndDist, d);
                        localY = Mathf.Lerp(peakY, elevationDelta, t);
                    }
                }
                else if (d < mergeEndDist)
                {
                    float t = Mathf.InverseLerp(laneEndDist, mergeEndDist, d);
                    localX = Mathf.Lerp(laneX, 0f, Mathf.SmoothStep(0f, 1f, t));
                    localY = elevationDelta;
                }
                else
                {
                    localX = 0f;
                    localY = elevationDelta;
                }

                worldPos = startPos + fwd * d + right * localX + Vector3.up * localY;
                groundY = worldPos.y;
                return;
            }

            default:
            {
                worldPos = startPos + fwd * d;
                groundY = startPos.y;
                return;
            }
        }
    }
}

public class Part1TrackGenerator : MonoBehaviour
{
    [Header("Part 1 Extended Track Blueprint (Easy -> Medium -> Hard, 3x Length)")]
    [SerializeField] private List<Part1SegmentBlueprint> trackBlueprint = new List<Part1SegmentBlueprint>
    {
        // ==========================================
        // EASY TIER (Section 1 & 2 — 12 segments)
        // ==========================================
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Straight, difficulty = Part1Difficulty.Easy, customLength = 14f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork2Way, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.JumpGap, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork2Way, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Straight, difficulty = Part1Difficulty.Easy, customLength = 12f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork3Way, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.JumpGap, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Checkpoint, difficulty = Part1Difficulty.Easy },

        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork3Way, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.JumpGap, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork2Way, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.JumpGap, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork3Way, difficulty = Part1Difficulty.Easy },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Checkpoint, difficulty = Part1Difficulty.Easy },

        // ==========================================
        // MEDIUM TIER (Section 1, 2 & 3 — 22 segments)
        // ==========================================
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.RampUp, difficulty = Part1Difficulty.Medium, customLength = 20f, elevationDelta = 5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnRight, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork4Way3D, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Hump, difficulty = Part1Difficulty.Medium, customLength = 26f, elevationDelta = 4.2f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnLeft, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.JumpGap, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork5Way3D, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Checkpoint, difficulty = Part1Difficulty.Medium },

        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnLeft, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork4Way3D, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.RampDown, difficulty = Part1Difficulty.Medium, customLength = 20f, elevationDelta = -5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.JumpGap, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnRight, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Hump, difficulty = Part1Difficulty.Medium, customLength = 26f, elevationDelta = 4.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork5Way3D, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Checkpoint, difficulty = Part1Difficulty.Medium },

        new Part1SegmentBlueprint { segmentType = Part1SegmentType.RampUp, difficulty = Part1Difficulty.Medium, customLength = 20f, elevationDelta = 5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.JumpGap, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnRight, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork5Way3D, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Hump, difficulty = Part1Difficulty.Medium, customLength = 24f, elevationDelta = 4.2f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnLeft, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork4Way3D, difficulty = Part1Difficulty.Medium },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.RampDown, difficulty = Part1Difficulty.Medium, customLength = 20f, elevationDelta = -5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Checkpoint, difficulty = Part1Difficulty.Medium },

        // ==========================================
        // HARD TIER (Section 1, 2 & 3 — 26 segments)
        // ==========================================
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.RampUp, difficulty = Part1Difficulty.Hard, customLength = 22f, elevationDelta = 7f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.DropJump, difficulty = Part1Difficulty.Hard, elevationDelta = -7f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnLeft, difficulty = Part1Difficulty.Hard },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork5Way3D, difficulty = Part1Difficulty.Hard, elevationDelta = 4.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.DropJump, difficulty = Part1Difficulty.Hard, elevationDelta = -6.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnRight, difficulty = Part1Difficulty.Hard },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Hump, difficulty = Part1Difficulty.Hard, customLength = 24f, elevationDelta = 4.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork5Way3D, difficulty = Part1Difficulty.Hard, elevationDelta = 5.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Checkpoint, difficulty = Part1Difficulty.Hard },

        new Part1SegmentBlueprint { segmentType = Part1SegmentType.RampUp, difficulty = Part1Difficulty.Hard, customLength = 18f, elevationDelta = 5.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.DropJump, difficulty = Part1Difficulty.Hard, elevationDelta = -7.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.JumpGap, difficulty = Part1Difficulty.Hard },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnRight, difficulty = Part1Difficulty.Hard },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork5Way3D, difficulty = Part1Difficulty.Hard, elevationDelta = 5.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.DropJump, difficulty = Part1Difficulty.Hard, elevationDelta = -7f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnLeft, difficulty = Part1Difficulty.Hard },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork5Way3D, difficulty = Part1Difficulty.Hard, elevationDelta = 5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Checkpoint, difficulty = Part1Difficulty.Hard },

        new Part1SegmentBlueprint { segmentType = Part1SegmentType.DropJump, difficulty = Part1Difficulty.Hard, elevationDelta = -7f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Hump, difficulty = Part1Difficulty.Hard, customLength = 24f, elevationDelta = 4.8f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnLeft, difficulty = Part1Difficulty.Hard },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.RampUp, difficulty = Part1Difficulty.Hard, customLength = 20f, elevationDelta = 7f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork5Way3D, difficulty = Part1Difficulty.Hard, elevationDelta = 4.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.DropJump, difficulty = Part1Difficulty.Hard, elevationDelta = -7.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.TurnRight, difficulty = Part1Difficulty.Hard },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.JumpGap, difficulty = Part1Difficulty.Hard },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Fork5Way3D, difficulty = Part1Difficulty.Hard, elevationDelta = 5.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.DropJump, difficulty = Part1Difficulty.Hard, elevationDelta = -7.5f },
        new Part1SegmentBlueprint { segmentType = Part1SegmentType.Checkpoint, difficulty = Part1Difficulty.Hard }
    };

    [Header("Platform Dimensions")]
    [SerializeField] private float platformWidth = 4.6f;
    [SerializeField] private float platformThickness = 1.2f;
    [SerializeField] private float neonEdgeThickness = 0.14f;
    [SerializeField] private float navStripWidth = 1.45f;
    [SerializeField] private float navStripHeight = 0.05f;

    [Header("Segment Dimensions")]
    [SerializeField] private float defaultStraightLength = 18f;
    [SerializeField] private float defaultTurnRadius = 15f;
    [SerializeField] private int turnArcSegments = 10;
    [SerializeField] private int humpCurveSegments = 10;
    [SerializeField] private float checkpointLength = 16f;
    [SerializeField] private float checkpointWidth = 7.6f;

    [Header("Jump Dimensions (Easy / Medium / Hard)")]
    [SerializeField] private float jumpTakeoffLength = 11f;
    [SerializeField] private float jumpLandingLength = 12f;
    [SerializeField] private float easyJumpGap = 6.0f;
    [SerializeField] private float mediumJumpGap = 7.5f;
    [SerializeField] private float hardJumpGap = 9.5f;
    [SerializeField] private float hardDropJumpGap = 14.2f;

    [Header("Non-Overlapping Fork Dimensions")]
    [SerializeField] private float forkApproachSmall = 24f;
    [SerializeField] private float forkApproachLarge = 29f;
    [SerializeField] private float forkHubLengthSmall = 5.5f;
    [SerializeField] private float forkHubLengthLarge = 7.2f;
    [SerializeField] private float forkFlatLaneLength = 16f;
    [SerializeField] private float fork3DRampLength = 7.5f;
    [SerializeField] private float fork3DFlatMiddleLength = 11f;
    [SerializeField] private float forkExitDeckLength = 7f;
    [Tooltip("Center-to-center spacing between adjacent branches (larger than branchWidth so zero overlap).")]
    [SerializeField] private float forkLaneSpacing = 5.0f;
    [SerializeField] private float forkBranchWidth = 2.8f;

    [Header("Trap Cube Settings")]
    [SerializeField] private float trapDropHeight = 14f;
    [SerializeField] private float trapDropDuration = 0.26f;
    [SerializeField] private Vector3 trapCubeScale = new Vector3(2.6f, 3.2f, 3.2f);

    [Header("Neon Visual Palette")]
    [SerializeField] private Color platformCoreColor = new Color(0.06f, 0.08f, 0.13f, 1f);
    [SerializeField] private Color neonCyanEdgeColor = new Color(0.05f, 0.85f, 1f, 1f);
    [SerializeField] private Color neonMediumEdgeColor = new Color(0.55f, 0.35f, 1f, 1f);
    [SerializeField] private Color neonHardEdgeColor = new Color(1f, 0.32f, 0.12f, 1f);
    [SerializeField] private Color neonCheckpointEdgeColor = new Color(0.12f, 1f, 0.55f, 1f);
    [SerializeField] private Color neonJumpLipColor = new Color(1f, 0.82f, 0.15f, 1f);
    [SerializeField] private Color navBlueColor = new Color(0.12f, 0.62f, 1f, 1f);
    [SerializeField] private Color navGreenColor = new Color(0.12f, 1f, 0.42f, 1f);
    [SerializeField] private Color trapRedColor = new Color(1f, 0.14f, 0.22f, 1f);
    [SerializeField] private float edgeEmissionIntensity = 2.6f;
    [SerializeField] private float navEmissionIntensity = 2.1f;

    public bool IsInitialized { get; private set; }
    public IReadOnlyList<GeneratedTrackSegment> ActiveSegments => activeSegments;

    private readonly List<GeneratedTrackSegment> activeSegments = new List<GeneratedTrackSegment>();
    private readonly List<UnityEngine.Object> runtimeMaterials = new List<UnityEngine.Object>();

    private Transform trackRoot;
    private GameObject landingDecorRoot;
    private Transform cachedLandingPlatform;
    private bool landingPlatformCleanedUp = false;

    private Material coreMat;
    private Material easyEdgeMat;
    private Material mediumEdgeMat;
    private Material hardEdgeMat;
    private Material checkpointEdgeMat;
    private Material jumpLipMat;
    private Material staticNavBlueMat;
    private Material trapCubeCoreMat;
    private Material trapCubeEdgeMat;

    private Vector3 initialLandingFootPos;
    private Vector3 initialLandingEndPos;

    void OnDestroy()
    {
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null)
            {
                Destroy(runtimeMaterials[i]);
            }
        }
        runtimeMaterials.Clear();
    }

    public Vector3 InitializeTrackFromLandingPlatform(Transform landingPlatform)
    {
        EnsureMaterials();

        if (trackRoot == null)
        {
            GameObject root = new GameObject("Part1_ProceduralTrack");
            root.transform.SetParent(transform, false);
            trackRoot = root.transform;
        }

        cachedLandingPlatform = landingPlatform;
        landingPlatformCleanedUp = false;

        Bounds bounds = GetObjectWorldBounds(landingPlatform);
        float landingZ = Mathf.Lerp(bounds.min.z, bounds.max.z, 0.35f);
        initialLandingFootPos = new Vector3(bounds.center.x, bounds.max.y, landingZ);
        initialLandingEndPos = new Vector3(bounds.center.x, bounds.max.y, bounds.max.z);

        StyleLandingPlatform(landingPlatform, bounds);

        ClearAllSegments();

        // Segment 0: virtual runoff deck across the player's landing platform
        GeneratedTrackSegment landingSeg = CreateLandingRunoffSegment();
        activeSegments.Add(landingSeg);

        BuildBlueprintsFromIndex(0, landingSeg.endPos, landingSeg.endHeading);

        IsInitialized = true;
        return initialLandingFootPos;
    }

    public void RebuildFromCheckpoint(int checkpointSegmentIndex)
    {
        EnsureMaterials();

        GeneratedTrackSegment checkpointSeg = GetSegmentByIndex(checkpointSegmentIndex);
        if (checkpointSeg == null)
        {
            ClearAllSegments();
            GeneratedTrackSegment landingSeg = CreateLandingRunoffSegment();
            activeSegments.Add(landingSeg);
            BuildBlueprintsFromIndex(0, landingSeg.endPos, landingSeg.endHeading);
            return;
        }

        int nextBlueprintIdx = checkpointSegmentIndex; // Segment 0 is LandingRunoff, so Segment i maps to blueprint[i - 1]
        Vector3 cursorPos = checkpointSeg.endPos;
        Quaternion cursorHeading = checkpointSeg.endHeading;

        for (int i = activeSegments.Count - 1; i >= 0; i--)
        {
            if (activeSegments[i].index > checkpointSegmentIndex)
            {
                if (activeSegments[i].rootObject != null)
                {
                    Destroy(activeSegments[i].rootObject);
                }
                activeSegments.RemoveAt(i);
            }
        }

        BuildBlueprintsFromIndex(nextBlueprintIdx, cursorPos, cursorHeading);
    }

    public void CleanupBehindSegment(int keepFromSegmentIndex)
    {
        for (int i = activeSegments.Count - 1; i >= 0; i--)
        {
            if (activeSegments[i].index < keepFromSegmentIndex - 1)
            {
                if (activeSegments[i].rootObject != null)
                {
                    Destroy(activeSegments[i].rootObject);
                }
                activeSegments.RemoveAt(i);
            }
        }

        if (keepFromSegmentIndex >= 2 && !landingPlatformCleanedUp)
        {
            landingPlatformCleanedUp = true;
            if (landingDecorRoot != null) Destroy(landingDecorRoot);
            if (cachedLandingPlatform != null) cachedLandingPlatform.gameObject.SetActive(false);
        }
    }

    public GeneratedTrackSegment GetSegmentByIndex(int segmentIndex)
    {
        for (int i = 0; i < activeSegments.Count; i++)
        {
            if (activeSegments[i].index == segmentIndex) return activeSegments[i];
        }
        return null;
    }

    public bool IsPointNearTrack(Vector3 worldPos, float padding)
    {
        for (int i = 0; i < activeSegments.Count; i++)
        {
            Bounds b = activeSegments[i].worldBounds;
            b.Expand(padding * 2f);
            if (b.Contains(worldPos))
            {
                return true;
            }
        }
        return false;
    }

    private GeneratedTrackSegment CreateLandingRunoffSegment()
    {
        float len = Mathf.Max(1f, initialLandingEndPos.z - initialLandingFootPos.z);
        Bounds b = new Bounds((initialLandingFootPos + initialLandingEndPos) * 0.5f, new Vector3(8f, 6f, len + 4f));

        return new GeneratedTrackSegment
        {
            index = 0,
            type = Part1SegmentType.LandingRunoff,
            difficulty = Part1Difficulty.Easy,
            startPos = initialLandingFootPos,
            startHeading = Quaternion.identity,
            endPos = initialLandingEndPos,
            endHeading = Quaternion.identity,
            totalLength = len,
            minGroundY = initialLandingFootPos.y,
            worldBounds = b,
            checkpointNumber = 0,
            checkpointSpawnDist = 0f,
            checkpointReached = true
        };
    }

    private void ClearAllSegments()
    {
        for (int i = activeSegments.Count - 1; i >= 0; i--)
        {
            if (activeSegments[i].rootObject != null)
            {
                Destroy(activeSegments[i].rootObject);
            }
        }
        activeSegments.Clear();
    }

    private void BuildBlueprintsFromIndex(int startBlueprintIndex, Vector3 startPos, Quaternion startHeading)
    {
        Vector3 cursorPos = startPos;
        Quaternion cursorHeading = startHeading;

        int checkpointCounter = 0;
        for (int i = 0; i < startBlueprintIndex && i < trackBlueprint.Count; i++)
        {
            if (trackBlueprint[i].segmentType == Part1SegmentType.Checkpoint)
            {
                checkpointCounter++;
            }
        }

        for (int i = startBlueprintIndex; i < trackBlueprint.Count; i++)
        {
            Part1SegmentBlueprint bp = trackBlueprint[i];
            int segIndex = i + 1;

            GeneratedTrackSegment seg = new GeneratedTrackSegment
            {
                index = segIndex,
                type = bp.segmentType,
                difficulty = bp.difficulty,
                startPos = cursorPos,
                startHeading = cursorHeading,
                endHeading = cursorHeading,
                minGroundY = cursorPos.y
            };

            GameObject segObj = new GameObject($"Segment_{segIndex:00}_{bp.difficulty}_{bp.segmentType}");
            segObj.transform.SetParent(trackRoot, false);
            seg.rootObject = segObj;

            Material tierEdgeMat = GetEdgeMaterialForDifficulty(bp.difficulty);

            switch (bp.segmentType)
            {
                case Part1SegmentType.Straight:
                    BuildStraightSegment(seg, bp.customLength > 0f ? bp.customLength : defaultStraightLength, tierEdgeMat);
                    break;

                case Part1SegmentType.RampUp:
                {
                    float len = bp.customLength > 0f ? bp.customLength : 20f;
                    float dy = bp.elevationDelta != 0f ? Mathf.Abs(bp.elevationDelta) : 5f;
                    BuildRampSegment(seg, len, dy, tierEdgeMat);
                    break;
                }

                case Part1SegmentType.RampDown:
                {
                    float len = bp.customLength > 0f ? bp.customLength : 20f;
                    float dy = bp.elevationDelta != 0f ? -Mathf.Abs(bp.elevationDelta) : -5f;
                    BuildRampSegment(seg, len, dy, tierEdgeMat);
                    break;
                }

                case Part1SegmentType.Hump:
                {
                    float len = bp.customLength > 0f ? bp.customLength : 26f;
                    float height = bp.elevationDelta != 0f ? Mathf.Abs(bp.elevationDelta) : 4.2f;
                    BuildHumpSegment(seg, len, height, tierEdgeMat);
                    break;
                }

                case Part1SegmentType.TurnLeft:
                    BuildTurnSegment(seg, false, bp.customLength > 0f ? bp.customLength : defaultTurnRadius, tierEdgeMat);
                    break;

                case Part1SegmentType.TurnRight:
                    BuildTurnSegment(seg, true, bp.customLength > 0f ? bp.customLength : defaultTurnRadius, tierEdgeMat);
                    break;

                case Part1SegmentType.JumpGap:
                {
                    float gap = bp.difficulty == Part1Difficulty.Easy ? easyJumpGap
                        : (bp.difficulty == Part1Difficulty.Medium ? mediumJumpGap : hardJumpGap);
                    BuildJumpSegment(seg, gap, 0f, tierEdgeMat);
                    break;
                }

                case Part1SegmentType.DropJump:
                {
                    float dropY = bp.elevationDelta != 0f ? -Mathf.Abs(bp.elevationDelta) : -7f;
                    BuildJumpSegment(seg, hardDropJumpGap, dropY, tierEdgeMat);
                    break;
                }

                case Part1SegmentType.Fork2Way:
                    BuildForkSegment(seg, 2, false, bp.elevationDelta, tierEdgeMat);
                    break;

                case Part1SegmentType.Fork3Way:
                    BuildForkSegment(seg, 3, false, bp.elevationDelta, tierEdgeMat);
                    break;

                case Part1SegmentType.Fork4Way3D:
                    BuildForkSegment(seg, 4, true, bp.elevationDelta, tierEdgeMat);
                    break;

                case Part1SegmentType.Fork5Way3D:
                    BuildForkSegment(seg, 5, true, bp.elevationDelta, tierEdgeMat);
                    break;

                case Part1SegmentType.Checkpoint:
                {
                    checkpointCounter++;
                    seg.checkpointNumber = checkpointCounter;
                    seg.isFinalPart1Platform = (i == trackBlueprint.Count - 1);
                    seg.nextTierLabel = (i + 1 < trackBlueprint.Count) ? trackBlueprint[i + 1].difficulty : bp.difficulty;
                    BuildCheckpointSegment(seg, bp.customLength > 0f ? bp.customLength : checkpointLength);
                    break;
                }
            }

            ComputeSegmentBounds(seg);
            activeSegments.Add(seg);

            cursorPos = seg.endPos;
            cursorHeading = seg.endHeading;
        }
    }

    private void BuildStraightSegment(GeneratedTrackSegment seg, float length, Material edgeMat)
    {
        Vector3 fwd = seg.startHeading * Vector3.forward;
        seg.totalLength = length;
        seg.endPos = seg.startPos + fwd * length;
        seg.endHeading = seg.startHeading;
        seg.minGroundY = seg.startPos.y;

        CreateOrientedPlatform(
            seg.rootObject.transform,
            seg.startPos + fwd * (length * 0.5f),
            seg.startHeading,
            new Vector3(platformWidth, platformThickness, length),
            edgeMat,
            true
        );
    }

    private void BuildRampSegment(GeneratedTrackSegment seg, float length, float deltaY, Material edgeMat)
    {
        Vector3 fwd = seg.startHeading * Vector3.forward;
        seg.totalLength = length;
        seg.elevationDelta = deltaY;
        seg.endPos = seg.startPos + fwd * length + Vector3.up * deltaY;
        seg.endHeading = seg.startHeading;
        seg.minGroundY = Mathf.Min(seg.startPos.y, seg.endPos.y);

        CreateSlopedPlatform(seg.rootObject.transform, seg.startPos, seg.endPos, platformWidth, edgeMat, true, false);
    }

    private void BuildHumpSegment(GeneratedTrackSegment seg, float length, float height, Material edgeMat)
    {
        Vector3 fwd = seg.startHeading * Vector3.forward;
        seg.totalLength = length;
        seg.humpHeight = height;
        seg.endPos = seg.startPos + fwd * length;
        seg.endHeading = seg.startHeading;
        seg.minGroundY = seg.startPos.y;

        int steps = Mathf.Max(6, humpCurveSegments);
        for (int s = 0; s < steps; s++)
        {
            float t0 = (float)s / steps;
            float t1 = (float)(s + 1) / steps;

            Vector3 p0 = seg.startPos + fwd * (t0 * length) + Vector3.up * (Mathf.Sin(t0 * Mathf.PI) * height);
            Vector3 p1 = seg.startPos + fwd * (t1 * length) + Vector3.up * (Mathf.Sin(t1 * Mathf.PI) * height);

            float stagger = (s % 2) * 0.004f;
            p0.y += stagger;
            p1.y += stagger;

            CreateSlopedPlatform(seg.rootObject.transform, p0, p1, platformWidth, edgeMat, true, false);
        }
    }

    private void BuildTurnSegment(GeneratedTrackSegment seg, bool turnRight, float radius, Material edgeMat)
    {
        float sign = turnRight ? 1f : -1f;
        Vector3 fwd = seg.startHeading * Vector3.forward;
        Vector3 right = seg.startHeading * Vector3.right;
        Vector3 pivot = seg.startPos + right * (sign * radius);

        seg.turnRadius = radius;
        seg.totalLength = (Mathf.PI * 0.5f) * radius;
        seg.endPos = seg.startPos + fwd * radius + right * (sign * radius);
        seg.endHeading = seg.startHeading * Quaternion.Euler(0f, sign * 90f, 0f);
        seg.minGroundY = seg.startPos.y;

        int steps = Mathf.Max(6, turnArcSegments);
        for (int s = 0; s < steps; s++)
        {
            float a0 = ((float)s / steps) * (Mathf.PI * 0.5f);
            float a1 = ((float)(s + 1) / steps) * (Mathf.PI * 0.5f);

            Vector3 p0 = pivot - right * (sign * Mathf.Cos(a0) * radius) + fwd * (Mathf.Sin(a0) * radius);
            Vector3 p1 = pivot - right * (sign * Mathf.Cos(a1) * radius) + fwd * (Mathf.Sin(a1) * radius);

            float stagger = (s % 2) * 0.005f;
            p0.y += stagger;
            p1.y += stagger;

            CreateSlopedPlatform(seg.rootObject.transform, p0, p1, platformWidth, edgeMat, true, false, 0.35f);
        }
    }

    private void BuildJumpSegment(GeneratedTrackSegment seg, float gapLength, float dropDeltaY, Material edgeMat)
    {
        Vector3 fwd = seg.startHeading * Vector3.forward;

        seg.gapStartDist = jumpTakeoffLength;
        seg.gapEndDist = jumpTakeoffLength + gapLength;
        seg.totalLength = seg.gapEndDist + jumpLandingLength;
        seg.takeoffY = seg.startPos.y;
        seg.landingY = seg.startPos.y + dropDeltaY;
        seg.elevationDelta = dropDeltaY;
        seg.endPos = seg.startPos + fwd * seg.totalLength + Vector3.up * dropDeltaY;
        seg.endHeading = seg.startHeading;
        seg.minGroundY = Mathf.Min(seg.takeoffY, seg.landingY);

        CreateOrientedPlatform(
            seg.rootObject.transform,
            seg.startPos + fwd * (jumpTakeoffLength * 0.5f),
            seg.startHeading,
            new Vector3(platformWidth, platformThickness, jumpTakeoffLength),
            edgeMat,
            true
        );

        CreateOrientedBox(
            seg.rootObject.transform,
            "JumpLaunchLip",
            seg.startPos + fwd * (jumpTakeoffLength - 0.35f) + Vector3.up * 0.04f,
            seg.startHeading,
            new Vector3(platformWidth - 0.2f, 0.14f, 0.7f),
            jumpLipMat,
            false
        );

        Vector3 landingStart = seg.startPos + fwd * seg.gapEndDist + Vector3.up * dropDeltaY;
        CreateOrientedPlatform(
            seg.rootObject.transform,
            landingStart + fwd * (jumpLandingLength * 0.5f),
            seg.startHeading,
            new Vector3(platformWidth, platformThickness, jumpLandingLength),
            edgeMat,
            true
        );

        CreateOrientedBox(
            seg.rootObject.transform,
            "JumpLandLip",
            landingStart + fwd * 0.35f + Vector3.up * 0.04f,
            seg.startHeading,
            new Vector3(platformWidth - 0.2f, 0.14f, 0.6f),
            jumpLipMat,
            false
        );
    }

    private void BuildCheckpointSegment(GeneratedTrackSegment seg, float length)
    {
        Vector3 fwd = seg.startHeading * Vector3.forward;
        Vector3 right = seg.startHeading * Vector3.right;

        seg.totalLength = length;
        seg.endPos = seg.startPos + fwd * length;
        seg.endHeading = seg.startHeading;
        seg.minGroundY = seg.startPos.y;
        seg.checkpointSpawnDist = length * 0.42f;

        CreateOrientedPlatform(
            seg.rootObject.transform,
            seg.startPos + fwd * (length * 0.5f),
            seg.startHeading,
            new Vector3(checkpointWidth, platformThickness, length),
            checkpointEdgeMat,
            true
        );

        float archDist = length * 0.42f;
        float postOffset = checkpointWidth * 0.5f - 0.35f;
        Vector3 archCenter = seg.startPos + fwd * archDist;

        CreateOrientedBox(seg.rootObject.transform, "ArchLeft", archCenter - right * postOffset + Vector3.up * 2.1f, seg.startHeading, new Vector3(0.32f, 4.2f, 0.32f), checkpointEdgeMat, false);
        CreateOrientedBox(seg.rootObject.transform, "ArchRight", archCenter + right * postOffset + Vector3.up * 2.1f, seg.startHeading, new Vector3(0.32f, 4.2f, 0.32f), checkpointEdgeMat, false);
        CreateOrientedBox(seg.rootObject.transform, "ArchTop", archCenter + Vector3.up * 4.2f, seg.startHeading, new Vector3(checkpointWidth - 0.38f, 0.32f, 0.32f), checkpointEdgeMat, false);
    }

    private void BuildForkSegment(GeneratedTrackSegment seg, int laneCount, bool is3D, float endDeltaY, Material edgeMat)
    {
        Vector3 fwd = seg.startHeading * Vector3.forward;
        Vector3 right = seg.startHeading * Vector3.right;

        float approachLen = laneCount >= 4 ? forkApproachLarge : forkApproachSmall;
        float hubLen = laneCount >= 4 ? forkHubLengthLarge : forkHubLengthSmall;
        float laneTotalLen = is3D ? (fork3DRampLength * 2f + fork3DFlatMiddleLength) : forkFlatLaneLength;

        seg.isFork = true;
        seg.is3DFork = is3D;
        seg.elevationDelta = is3D ? endDeltaY : 0f;

        seg.approachEndDist = approachLen;
        seg.laneStartDist = approachLen + hubLen;
        seg.entryRampEndDist = seg.laneStartDist + (is3D ? fork3DRampLength : 0f);
        seg.flatLaneEndDist = seg.entryRampEndDist + (is3D ? fork3DFlatMiddleLength : forkFlatLaneLength);
        seg.laneEndDist = seg.laneStartDist + laneTotalLen;
        seg.mergeEndDist = seg.laneEndDist + hubLen;
        seg.totalLength = seg.mergeEndDist + forkExitDeckLength;

        seg.endPos = seg.startPos + fwd * seg.totalLength + Vector3.up * seg.elevationDelta;
        seg.endHeading = seg.startHeading;

        // 1. Approach deck
        CreateOrientedPlatform(
            seg.rootObject.transform,
            seg.startPos + fwd * (approachLen * 0.5f),
            seg.startHeading,
            new Vector3(platformWidth, platformThickness, approachLen),
            edgeMat,
            true
        );

        // 2. Wide Split Hub Plaza
        float totalSpanX = (laneCount - 1) * forkLaneSpacing;
        float hubWidth = totalSpanX + forkBranchWidth + 1.2f;
        Vector3 splitHubCenter = seg.startPos + fwd * (approachLen + hubLen * 0.5f);

        CreateOrientedPlatform(
            seg.rootObject.transform,
            splitHubCenter,
            seg.startHeading,
            new Vector3(hubWidth, platformThickness, hubLen),
            edgeMat,
            false
        );

        CreateOrientedBox(
            seg.rootObject.transform,
            "SplitDividerBar",
            seg.startPos + fwd * (approachLen + 0.5f) + Vector3.up * (navStripHeight * 0.5f),
            seg.startHeading,
            new Vector3(hubWidth - 0.8f, navStripHeight, 0.55f),
            staticNavBlueMat,
            false
        );

        // 3. Randomize ONE safe lane and shuffle wrong lane drop order
        int safeLaneIndex = UnityEngine.Random.Range(0, laneCount);
        seg.scheduledWrongOrder.Clear();
        for (int i = 0; i < laneCount; i++)
        {
            if (i != safeLaneIndex) seg.scheduledWrongOrder.Add(i);
        }

        for (int i = seg.scheduledWrongOrder.Count - 1; i > 0; i--)
        {
            int swap = UnityEngine.Random.Range(0, i + 1);
            int tmp = seg.scheduledWrongOrder[i];
            seg.scheduledWrongOrder[i] = seg.scheduledWrongOrder[swap];
            seg.scheduledWrongOrder[swap] = tmp;
        }

        float minY = Mathf.Min(seg.startPos.y, seg.endPos.y);

        // 4. Build completely separated parallel lanes
        for (int i = 0; i < laneCount; i++)
        {
            float laneX = (i - (laneCount - 1) * 0.5f) * forkLaneSpacing;
            bool isSafe = (i == safeLaneIndex);

            float peakY = 0f;
            if (is3D)
            {
                if (endDeltaY > 1f)
                {
                    peakY = (i % 2 == 0) ? (endDeltaY + 1.4f) : -1.6f;
                }
                else
                {
                    peakY = (i % 2 == 0) ? 3.4f : -2.2f;
                }
            }

            minY = Mathf.Min(minY, seg.startPos.y + peakY);

            GameObject branchObj = new GameObject($"Branch_{i}_{(isSafe ? "SAFE" : "TRAP")}");
            branchObj.transform.SetParent(seg.rootObject.transform, false);

            List<Renderer> navStrips = new List<Renderer>();
            Vector3 laneEntryPos = seg.startPos + fwd * seg.laneStartDist + right * laneX;

            if (!is3D)
            {
                Renderer strip = CreateOrientedPlatformWithReturnStrip(
                    branchObj.transform,
                    laneEntryPos + fwd * (forkFlatLaneLength * 0.5f),
                    seg.startHeading,
                    new Vector3(forkBranchWidth, platformThickness, forkFlatLaneLength),
                    edgeMat
                );
                if (strip != null) navStrips.Add(strip);
            }
            else
            {
                Vector3 rampTopStart = seg.startPos + fwd * seg.entryRampEndDist + right * laneX + Vector3.up * peakY;
                Vector3 rampTopEnd = seg.startPos + fwd * seg.flatLaneEndDist + right * laneX + Vector3.up * peakY;
                Vector3 mergeConnectPos = seg.startPos + fwd * seg.laneEndDist + right * laneX + Vector3.up * seg.elevationDelta;

                Renderer r1 = CreateSlopedPlatform(branchObj.transform, laneEntryPos, rampTopStart, forkBranchWidth, edgeMat, false, true);
                if (r1 != null) navStrips.Add(r1);

                Renderer r2 = CreateOrientedPlatformWithReturnStrip(
                    branchObj.transform,
                    (rampTopStart + rampTopEnd) * 0.5f,
                    seg.startHeading,
                    new Vector3(forkBranchWidth, platformThickness, fork3DFlatMiddleLength),
                    edgeMat
                );
                if (r2 != null) navStrips.Add(r2);

                Renderer r3 = CreateSlopedPlatform(branchObj.transform, rampTopEnd, mergeConnectPos, forkBranchWidth, edgeMat, false, true);
                if (r3 != null) navStrips.Add(r3);
            }

            GameObject rayTarget = new GameObject("SelectionCollider");
            rayTarget.transform.SetParent(branchObj.transform, false);
            float midDist = (seg.laneStartDist + seg.laneEndDist) * 0.5f;
            float midY = is3D ? (peakY * 0.65f + 1.3f) : 1.3f;
            rayTarget.transform.position = seg.startPos + fwd * midDist + right * laneX + Vector3.up * midY;
            rayTarget.transform.rotation = seg.startHeading;

            BoxCollider rayBox = rayTarget.AddComponent<BoxCollider>();
            rayBox.isTrigger = true;
            rayBox.size = new Vector3(forkBranchWidth + 0.35f, is3D ? 4.4f : 3.4f, laneTotalLen);

            float trapDist = is3D
                ? (seg.entryRampEndDist + fork3DFlatMiddleLength * 0.25f)
                : (seg.laneStartDist + forkFlatLaneLength * 0.28f);
            float trapY = is3D ? peakY : 0f;
            Vector3 trapWorldPos = seg.startPos + fwd * trapDist + right * laneX + Vector3.up * (trapY + trapCubeScale.y * 0.5f);

            GameObject trapCubeObj = null;
            if (!isSafe)
            {
                trapCubeObj = CreateTrapCubeVisual(branchObj.transform, trapWorldPos, seg.startHeading);
            }

            RunnerPathBranch branch = branchObj.AddComponent<RunnerPathBranch>();
            branch.Initialize(
                seg.index,
                i,
                laneX,
                peakY,
                trapDist,
                isSafe,
                navStrips,
                trapCubeObj,
                trapWorldPos,
                trapDropHeight,
                trapDropDuration,
                navBlueColor,
                navGreenColor,
                trapRedColor,
                navEmissionIntensity
            );

            seg.branches.Add(branch);
            if (!isSafe && seg.fallbackWrongBranch == null)
            {
                seg.fallbackWrongBranch = branch;
            }
        }

        seg.minGroundY = minY;

        // 5. Merge Hub Plaza
        Vector3 mergeHubCenter = seg.startPos + fwd * (seg.laneEndDist + hubLen * 0.5f) + Vector3.up * seg.elevationDelta;
        CreateOrientedPlatform(
            seg.rootObject.transform,
            mergeHubCenter,
            seg.startHeading,
            new Vector3(hubWidth, platformThickness, hubLen),
            edgeMat,
            false
        );

        // 6. Merge Exit Deck
        Vector3 exitCenter = seg.startPos + fwd * (seg.mergeEndDist + forkExitDeckLength * 0.5f) + Vector3.up * seg.elevationDelta;
        CreateOrientedPlatform(
            seg.rootObject.transform,
            exitCenter,
            seg.startHeading,
            new Vector3(platformWidth, platformThickness, forkExitDeckLength),
            edgeMat,
            true
        );
    }

    private void ComputeSegmentBounds(GeneratedTrackSegment seg)
    {
        Renderer[] renderers = seg.rootObject.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            seg.worldBounds = new Bounds((seg.startPos + seg.endPos) * 0.5f, new Vector3(12f, 8f, 12f));
            return;
        }

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            b.Encapsulate(renderers[i].bounds);
        }
        seg.worldBounds = b;
    }

    private void StyleLandingPlatform(Transform landingPlatform, Bounds bounds)
    {
        if (landingPlatform == null) return;

        Renderer[] renderers = landingPlatform.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].sharedMaterial = coreMat;
        }

        if (landingDecorRoot != null)
        {
            Destroy(landingDecorRoot);
        }

        landingDecorRoot = new GameObject("LandingPlatformNeonDecor");
        landingDecorRoot.transform.SetParent(trackRoot, false);

        Vector3 size = bounds.size;
        Vector3 topCenter = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        AddOrientedNeonFrame(landingDecorRoot.transform, topCenter, Quaternion.identity, size.x, size.z, checkpointEdgeMat);

        CreateOrientedBox(
            landingDecorRoot.transform,
            "LandingNavStrip",
            new Vector3(bounds.center.x, bounds.max.y + navStripHeight * 0.5f, bounds.center.z),
            Quaternion.identity,
            new Vector3(navStripWidth, navStripHeight, size.z - 0.3f),
            staticNavBlueMat,
            false
        );
    }

    private void CreateOrientedPlatform(Transform parent, Vector3 topCenterPos, Quaternion rot, Vector3 size, Material edgeMat, bool addStaticNavStrip)
    {
        Vector3 bodyCenter = topCenterPos - Vector3.up * (size.y * 0.5f);
        CreateOrientedBox(parent, "PlatformBody", bodyCenter, rot, size, coreMat, true);
        AddOrientedNeonFrame(parent, topCenterPos, rot, size.x, size.z, edgeMat);

        if (addStaticNavStrip)
        {
            CreateOrientedBox(
                parent,
                "NavStrip",
                topCenterPos + Vector3.up * (navStripHeight * 0.5f),
                rot,
                new Vector3(navStripWidth, navStripHeight, size.z),
                staticNavBlueMat,
                false
            );
        }
    }

    private Renderer CreateOrientedPlatformWithReturnStrip(Transform parent, Vector3 topCenterPos, Quaternion rot, Vector3 size, Material edgeMat)
    {
        CreateOrientedPlatform(parent, topCenterPos, rot, size, edgeMat, false);

        GameObject strip = CreateOrientedBox(
            parent,
            "SelectableNavStrip",
            topCenterPos + Vector3.up * (navStripHeight * 0.5f),
            rot,
            new Vector3(navStripWidth, navStripHeight, size.z),
            staticNavBlueMat,
            false
        );

        return strip.GetComponent<Renderer>();
    }

    private Renderer CreateSlopedPlatform(
        Transform parent,
        Vector3 startTopPos,
        Vector3 endTopPos,
        float width,
        Material edgeMat,
        bool addStaticNavStrip,
        bool returnDynamicStrip,
        float extraLengthPad = 0.14f)
    {
        Vector3 delta = endTopPos - startTopPos;
        float slopeLen = delta.magnitude + extraLengthPad;
        Vector3 midTop = (startTopPos + endTopPos) * 0.5f;
        Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

        GameObject slopeRoot = new GameObject("SlopedDeck");
        slopeRoot.transform.SetParent(parent, false);
        slopeRoot.transform.position = midTop;
        slopeRoot.transform.rotation = rot;

        CreateLocalBox(slopeRoot.transform, "DeckBody", new Vector3(0f, -platformThickness * 0.5f, 0f), new Vector3(width, platformThickness, slopeLen), coreMat, true);

        float halfW = width * 0.5f - neonEdgeThickness * 0.5f;
        CreateLocalBox(slopeRoot.transform, "EdgeL", new Vector3(-halfW, 0.02f, 0f), new Vector3(neonEdgeThickness, neonEdgeThickness, slopeLen), edgeMat, false);
        CreateLocalBox(slopeRoot.transform, "EdgeR", new Vector3(halfW, 0.02f, 0f), new Vector3(neonEdgeThickness, neonEdgeThickness, slopeLen), edgeMat, false);

        if (addStaticNavStrip || returnDynamicStrip)
        {
            GameObject strip = CreateLocalBox(
                slopeRoot.transform,
                returnDynamicStrip ? "SelectableSlopeNavStrip" : "SlopeNavStrip",
                new Vector3(0f, navStripHeight * 0.5f + 0.004f, 0f),
                new Vector3(navStripWidth, navStripHeight, slopeLen),
                staticNavBlueMat,
                false
            );
            return returnDynamicStrip ? strip.GetComponent<Renderer>() : null;
        }

        return null;
    }

    private GameObject CreateTrapCubeVisual(Transform parent, Vector3 targetPos, Quaternion rot)
    {
        GameObject trapRoot = new GameObject("TrapCube");
        trapRoot.transform.SetParent(parent, false);
        trapRoot.transform.position = targetPos;
        trapRoot.transform.rotation = rot;

        CreateLocalBox(trapRoot.transform, "TrapCore", Vector3.zero, trapCubeScale, trapCubeCoreMat, false);

        float bandThick = 0.18f;
        CreateLocalBox(trapRoot.transform, "BandTop", new Vector3(0f, trapCubeScale.y * 0.45f, 0f), new Vector3(trapCubeScale.x + 0.08f, bandThick, trapCubeScale.z + 0.08f), trapCubeEdgeMat, false);
        CreateLocalBox(trapRoot.transform, "BandMid", Vector3.zero, new Vector3(trapCubeScale.x + 0.08f, bandThick, trapCubeScale.z + 0.08f), trapCubeEdgeMat, false);
        CreateLocalBox(trapRoot.transform, "BandBot", new Vector3(0f, -trapCubeScale.y * 0.45f, 0f), new Vector3(trapCubeScale.x + 0.08f, bandThick, trapCubeScale.z + 0.08f), trapCubeEdgeMat, false);

        return trapRoot;
    }

    private void AddOrientedNeonFrame(Transform parent, Vector3 topCenter, Quaternion rot, float width, float length, Material edgeMat)
    {
        Vector3 right = rot * Vector3.right;
        Vector3 fwd = rot * Vector3.forward;
        float halfW = width * 0.5f - neonEdgeThickness * 0.5f;
        float halfL = length * 0.5f - neonEdgeThickness * 0.5f;
        Vector3 yOff = Vector3.up * 0.02f;

        CreateOrientedBox(parent, "EdgeLeft", topCenter - right * halfW + yOff, rot, new Vector3(neonEdgeThickness, neonEdgeThickness, length), edgeMat, false);
        CreateOrientedBox(parent, "EdgeRight", topCenter + right * halfW + yOff, rot, new Vector3(neonEdgeThickness, neonEdgeThickness, length), edgeMat, false);
        CreateOrientedBox(parent, "EdgeFront", topCenter + fwd * halfL + yOff, rot, new Vector3(width, neonEdgeThickness, neonEdgeThickness), edgeMat, false);
        CreateOrientedBox(parent, "EdgeBack", topCenter - fwd * halfL + yOff, rot, new Vector3(width, neonEdgeThickness, neonEdgeThickness), edgeMat, false);
    }

    private GameObject CreateOrientedBox(Transform parent, string objName, Vector3 worldPos, Quaternion worldRot, Vector3 scale, Material mat, bool keepCollider)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = objName;
        cube.transform.SetParent(parent, false);
        cube.transform.position = worldPos;
        cube.transform.rotation = worldRot;
        cube.transform.localScale = scale;

        if (!keepCollider)
        {
            Collider col = cube.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        MeshRenderer rend = cube.GetComponent<MeshRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return cube;
    }

    private GameObject CreateLocalBox(Transform parent, string objName, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = objName;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPos;
        cube.transform.localRotation = Quaternion.identity;
        cube.transform.localScale = scale;

        if (!keepCollider)
        {
            Collider col = cube.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        MeshRenderer rend = cube.GetComponent<MeshRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return cube;
    }

    private Material GetEdgeMaterialForDifficulty(Part1Difficulty difficulty)
    {
        switch (difficulty)
        {
            case Part1Difficulty.Medium: return mediumEdgeMat;
            case Part1Difficulty.Hard: return hardEdgeMat;
            default: return easyEdgeMat;
        }
    }

    private Bounds GetObjectWorldBounds(Transform target)
    {
        Collider col = target.GetComponentInChildren<Collider>();
        if (col != null) return col.bounds;

        Renderer rend = target.GetComponentInChildren<Renderer>();
        if (rend != null) return rend.bounds;

        return new Bounds(target.position, new Vector3(platformWidth, platformThickness, 10f));
    }

    private void EnsureMaterials()
    {
        if (coreMat != null) return;

        coreMat = CreateLitMaterial(platformCoreColor, Color.black, 0f, 0.45f, 0.65f);
        easyEdgeMat = CreateLitMaterial(neonCyanEdgeColor, neonCyanEdgeColor, edgeEmissionIntensity, 0.1f, 0.85f);
        mediumEdgeMat = CreateLitMaterial(neonMediumEdgeColor, neonMediumEdgeColor, edgeEmissionIntensity, 0.1f, 0.85f);
        hardEdgeMat = CreateLitMaterial(neonHardEdgeColor, neonHardEdgeColor, edgeEmissionIntensity, 0.1f, 0.85f);
        checkpointEdgeMat = CreateLitMaterial(neonCheckpointEdgeColor, neonCheckpointEdgeColor, edgeEmissionIntensity, 0.1f, 0.85f);
        jumpLipMat = CreateLitMaterial(neonJumpLipColor, neonJumpLipColor, edgeEmissionIntensity, 0.1f, 0.85f);
        staticNavBlueMat = CreateLitMaterial(navBlueColor, navBlueColor, navEmissionIntensity, 0.1f, 0.8f);
        trapCubeCoreMat = CreateLitMaterial(new Color(0.14f, 0.04f, 0.06f, 1f), Color.black, 0f, 0.35f, 0.55f);
        trapCubeEdgeMat = CreateLitMaterial(trapRedColor, trapRedColor, edgeEmissionIntensity * 1.15f, 0.1f, 0.85f);
    }

    private Material CreateLitMaterial(Color baseColor, Color emissionColor, float emissionIntensity, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (emissionIntensity > 0.001f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor * emissionIntensity);
        }

        runtimeMaterials.Add(mat);
        return mat;
    }
}
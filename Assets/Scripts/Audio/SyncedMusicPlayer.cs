using UnityEngine;
using UnityEngine.Audio;

public enum MusicMode
{
    Lab,
    Action,
    Tension,
    Escape,
    BossPhase3
}

public class SyncedMusicPlayer : MonoBehaviour
{
    public static SyncedMusicPlayer Instance { get; private set; }

    private static bool hasPendingTransitionTrack = false;
    private static MusicMode pendingTransitionMode = MusicMode.Lab;
    private static float pendingTransitionTime = 0f;

    [Header("Mixer")]
    [SerializeField] private AudioMixerGroup musicMixerGroup;

    [Header("Initial Mode")]
    [SerializeField] private MusicMode initialMusicMode = MusicMode.Lab;

    [Header("Audio Sources")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource vocalSource;
    [SerializeField] private AudioSource actionMusicSource;
    [SerializeField] private AudioSource tensionMusicSource;
    [SerializeField] private AudioSource escapeMusicSource;
    [SerializeField] private AudioSource bossPhase3MusicSource;

    [Header("Normal Volumes")]
    [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.6f;
    [Range(0f, 1f)] [SerializeField] private float normalVocalVolume = 0.25f;
    [Range(0f, 1f)] [SerializeField] private float actionMusicVolume = 0.55f;
    [Range(0f, 1f)] [SerializeField] private float tensionMusicVolume = 0.6f;
    [Range(0f, 1f)] [SerializeField] private float escapeMusicVolume = 0.65f;
    [Range(0f, 1f)] [SerializeField] private float bossPhase3MusicVolume = 0.7f;

    [Header("Dialogue Volumes")]
    [Range(0f, 1f)] [SerializeField] private float dialogueMusicVolume = 0.2f;
    [Range(0f, 1f)] [SerializeField] private float dialogueVocalVolume = 0.0f;
    [SerializeField] private float duckFadeSpeed = 5f;

    [Header("Track Transition")]
    [SerializeField] private float crossfadeDuration = 1.5f;

    private MusicMode currentMode = MusicMode.Lab;
    private float labWeight = 1f;
    private float actionWeight = 0f;
    private float tensionWeight = 0f;
    private float escapeWeight = 0f;
    private float bossPhase3Weight = 0f;

    private float currentLabMusicBaseVol;
    private float currentLabVocalBaseVol;
    private float currentActionBaseVol;
    private float currentTensionBaseVol;
    private float currentEscapeBaseVol;
    private float currentBossPhase3BaseVol;

    void Awake()
    {
        Instance = this;

        currentLabMusicBaseVol = musicVolume;
        currentLabVocalBaseVol = normalVocalVolume;
        currentActionBaseVol = actionMusicVolume;
        currentTensionBaseVol = tensionMusicVolume;
        currentEscapeBaseVol = escapeMusicVolume;
        currentBossPhase3BaseVol = bossPhase3MusicVolume;

        AssignMixerGroup(musicSource);
        AssignMixerGroup(vocalSource);
        AssignMixerGroup(actionMusicSource);
        AssignMixerGroup(tensionMusicSource);
        AssignMixerGroup(escapeMusicSource);
        AssignMixerGroup(bossPhase3MusicSource);

        PrepareSecondarySource(actionMusicSource);
        PrepareSecondarySource(tensionMusicSource);
        PrepareSecondarySource(escapeMusicSource);
        PrepareSecondarySource(bossPhase3MusicSource);
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void AssignMixerGroup(AudioSource source)
    {
        if (source != null && musicMixerGroup != null)
        {
            source.outputAudioMixerGroup = musicMixerGroup;
        }
    }

    private void PrepareSecondarySource(AudioSource source)
    {
        if (source == null) return;
        source.Stop();
        source.loop = true;
        source.volume = 0f;
    }

    void Start()
    {
        if (musicMixerGroup != null)
        {
            GameSettingsManager.ApplyAllAudioSettings(musicMixerGroup.audioMixer);
        }

        MusicMode startMode = initialMusicMode;
        float startOffset = 0f;

        if (hasPendingTransitionTrack)
        {
            startMode = pendingTransitionMode;
            startOffset = pendingTransitionTime;
            hasPendingTransitionTrack = false;
        }

        currentMode = startMode;
        labWeight = currentMode == MusicMode.Lab ? 1f : 0f;
        actionWeight = currentMode == MusicMode.Action ? 1f : 0f;
        tensionWeight = currentMode == MusicMode.Tension ? 1f : 0f;
        escapeWeight = currentMode == MusicMode.Escape ? 1f : 0f;
        bossPhase3Weight = currentMode == MusicMode.BossPhase3 ? 1f : 0f;

        if (musicSource != null)
        {
            musicSource.Stop();
            musicSource.loop = true;
            musicSource.volume = currentMode == MusicMode.Lab ? musicVolume : 0f;

            double startTime = AudioSettings.dspTime + 0.1;
            if (currentMode == MusicMode.Lab && startOffset > 0f)
            {
                SetClampedSourceTime(musicSource, startOffset);
            }
            musicSource.PlayScheduled(startTime);

            if (vocalSource != null)
            {
                vocalSource.Stop();
                vocalSource.loop = true;
                vocalSource.volume = currentMode == MusicMode.Lab ? normalVocalVolume : 0f;
                if (currentMode == MusicMode.Lab && startOffset > 0f)
                {
                    SetClampedSourceTime(vocalSource, startOffset);
                }
                vocalSource.PlayScheduled(startTime);
            }
        }

        if (currentMode == MusicMode.Action)
        {
            StartSecondaryAtOffset(actionMusicSource, actionMusicVolume, startOffset);
        }
        else if (currentMode == MusicMode.Tension)
        {
            StartSecondaryAtOffset(tensionMusicSource, tensionMusicVolume, startOffset);
        }
        else if (currentMode == MusicMode.Escape)
        {
            StartSecondaryAtOffset(escapeMusicSource, escapeMusicVolume, startOffset);
        }
        else if (currentMode == MusicMode.BossPhase3)
        {
            StartSecondaryAtOffset(bossPhase3MusicSource, bossPhase3MusicVolume, startOffset);
        }
    }

    private void StartSecondaryAtOffset(AudioSource source, float volume, float offset)
    {
        if (source == null) return;
        source.loop = true;
        source.volume = volume;
        if (offset > 0f)
        {
            SetClampedSourceTime(source, offset);
        }
        source.Play();
    }

    private void SetClampedSourceTime(AudioSource source, float timeSeconds)
    {
        if (source == null || source.clip == null || source.clip.length <= 0.1f) return;
        source.time = Mathf.Repeat(timeSeconds, source.clip.length - 0.05f);
    }

    public void CaptureMusicStateForTransition()
    {
        AudioSource activeSource = GetSourceForMode(currentMode);
        pendingTransitionMode = currentMode;
        pendingTransitionTime = (activeSource != null && activeSource.isPlaying) ? activeSource.time : 0f;
        hasPendingTransitionTrack = true;
    }

    public static void ClearPendingTransition()
    {
        hasPendingTransitionTrack = false;
        pendingTransitionTime = 0f;
    }

    private AudioSource GetSourceForMode(MusicMode mode)
    {
        switch (mode)
        {
            case MusicMode.Action: return actionMusicSource;
            case MusicMode.Tension: return tensionMusicSource;
            case MusicMode.Escape: return escapeMusicSource;
            case MusicMode.BossPhase3: return bossPhase3MusicSource;
            default: return musicSource;
        }
    }

    public void SetMusicMode(MusicMode newMode)
    {
        if (currentMode == newMode) return;
        currentMode = newMode;

        if (newMode == MusicMode.Action && actionMusicSource != null && !actionMusicSource.isPlaying)
        {
            actionMusicSource.Play();
        }
        else if (newMode == MusicMode.Tension && tensionMusicSource != null && !tensionMusicSource.isPlaying)
        {
            tensionMusicSource.Play();
        }
        else if (newMode == MusicMode.Escape && escapeMusicSource != null && !escapeMusicSource.isPlaying)
        {
            escapeMusicSource.Play();
        }
        else if (newMode == MusicMode.BossPhase3 && bossPhase3MusicSource != null && !bossPhase3MusicSource.isPlaying)
        {
            bossPhase3MusicSource.Play();
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool inDialogue = CompanionDialogueManager.Instance != null &&
                          CompanionDialogueManager.Instance.IsDialogueActive;

        float duckStep = dt * duckFadeSpeed;
        float fadeStep = crossfadeDuration > 0.01f ? dt / crossfadeDuration : 1f;

        labWeight = Mathf.MoveTowards(labWeight, currentMode == MusicMode.Lab ? 1f : 0f, fadeStep);
        actionWeight = Mathf.MoveTowards(actionWeight, currentMode == MusicMode.Action ? 1f : 0f, fadeStep);
        tensionWeight = Mathf.MoveTowards(tensionWeight, currentMode == MusicMode.Tension ? 1f : 0f, fadeStep);
        escapeWeight = Mathf.MoveTowards(escapeWeight, currentMode == MusicMode.Escape ? 1f : 0f, fadeStep);
        bossPhase3Weight = Mathf.MoveTowards(bossPhase3Weight, currentMode == MusicMode.BossPhase3 ? 1f : 0f, fadeStep);

        float targetLabMusic = inDialogue ? Mathf.Min(musicVolume, dialogueMusicVolume) : musicVolume;
        float targetLabVocal = inDialogue ? Mathf.Min(normalVocalVolume, dialogueVocalVolume) : normalVocalVolume;
        float targetAction = inDialogue ? Mathf.Min(actionMusicVolume, dialogueMusicVolume) : actionMusicVolume;
        float targetTension = inDialogue ? Mathf.Min(tensionMusicVolume, dialogueMusicVolume) : tensionMusicVolume;
        float targetEscape = inDialogue ? Mathf.Min(escapeMusicVolume, dialogueMusicVolume) : escapeMusicVolume;
        float targetBossPhase3 = inDialogue ? Mathf.Min(bossPhase3MusicVolume, dialogueMusicVolume) : bossPhase3MusicVolume;

        currentLabMusicBaseVol = Mathf.MoveTowards(currentLabMusicBaseVol, targetLabMusic, duckStep);
        currentLabVocalBaseVol = Mathf.MoveTowards(currentLabVocalBaseVol, targetLabVocal, duckStep);
        currentActionBaseVol = Mathf.MoveTowards(currentActionBaseVol, targetAction, duckStep);
        currentTensionBaseVol = Mathf.MoveTowards(currentTensionBaseVol, targetTension, duckStep);
        currentEscapeBaseVol = Mathf.MoveTowards(currentEscapeBaseVol, targetEscape, duckStep);
        currentBossPhase3BaseVol = Mathf.MoveTowards(currentBossPhase3BaseVol, targetBossPhase3, duckStep);

        if (musicSource != null)
        {
            musicSource.volume = currentLabMusicBaseVol * labWeight;
        }

        if (vocalSource != null)
        {
            vocalSource.volume = currentLabVocalBaseVol * labWeight;
        }

        ApplySecondarySource(actionMusicSource, currentActionBaseVol, actionWeight, MusicMode.Action);
        ApplySecondarySource(tensionMusicSource, currentTensionBaseVol, tensionWeight, MusicMode.Tension);
        ApplySecondarySource(escapeMusicSource, currentEscapeBaseVol, escapeWeight, MusicMode.Escape);
        ApplySecondarySource(bossPhase3MusicSource, currentBossPhase3BaseVol, bossPhase3Weight, MusicMode.BossPhase3);
    }

    private void ApplySecondarySource(AudioSource source, float baseVol, float weight, MusicMode mode)
    {
        if (source == null) return;

        source.volume = baseVol * weight;
        if (currentMode != mode && weight <= 0.001f && source.isPlaying)
        {
            source.Stop();
        }
    }
}
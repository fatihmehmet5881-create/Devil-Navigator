using UnityEngine;
using UnityEngine.Audio;

public enum MusicMode
{
    Lab,
    Action,
    Tension,
    Escape
}

public class SyncedMusicPlayer : MonoBehaviour
{
    public static SyncedMusicPlayer Instance { get; private set; }

    [Header("Mixer")]
    [SerializeField] private AudioMixerGroup musicMixerGroup;

    [Header("Audio Sources")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource vocalSource;
    [SerializeField] private AudioSource actionMusicSource;
    [SerializeField] private AudioSource tensionMusicSource;
    [SerializeField] private AudioSource escapeMusicSource;

    [Header("Normal Volumes")]
    [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.6f;
    [Range(0f, 1f)] [SerializeField] private float normalVocalVolume = 0.25f;
    [Range(0f, 1f)] [SerializeField] private float actionMusicVolume = 0.55f;
    [Range(0f, 1f)] [SerializeField] private float tensionMusicVolume = 0.6f;
    [Range(0f, 1f)] [SerializeField] private float escapeMusicVolume = 0.65f;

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

    private float currentLabMusicBaseVol;
    private float currentLabVocalBaseVol;
    private float currentActionBaseVol;
    private float currentTensionBaseVol;
    private float currentEscapeBaseVol;

    void Awake()
    {
        Instance = this;

        currentLabMusicBaseVol = musicVolume;
        currentLabVocalBaseVol = normalVocalVolume;
        currentActionBaseVol = actionMusicVolume;
        currentTensionBaseVol = tensionMusicVolume;
        currentEscapeBaseVol = escapeMusicVolume;

        AssignMixerGroup(musicSource);
        AssignMixerGroup(vocalSource);
        AssignMixerGroup(actionMusicSource);
        AssignMixerGroup(tensionMusicSource);
        AssignMixerGroup(escapeMusicSource);

        PrepareSecondarySource(actionMusicSource);
        PrepareSecondarySource(tensionMusicSource);
        PrepareSecondarySource(escapeMusicSource);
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

        if (musicSource == null) return;

        musicSource.Stop();
        musicSource.loop = true;
        musicSource.volume = currentMode == MusicMode.Lab ? musicVolume : 0f;

        double startTime = AudioSettings.dspTime + 0.1;
        musicSource.PlayScheduled(startTime);

        if (vocalSource != null)
        {
            vocalSource.Stop();
            vocalSource.loop = true;
            vocalSource.volume = currentMode == MusicMode.Lab ? normalVocalVolume : 0f;
            vocalSource.PlayScheduled(startTime);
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

        float targetLabMusic = inDialogue ? Mathf.Min(musicVolume, dialogueMusicVolume) : musicVolume;
        float targetLabVocal = inDialogue ? Mathf.Min(normalVocalVolume, dialogueVocalVolume) : normalVocalVolume;
        float targetAction = inDialogue ? Mathf.Min(actionMusicVolume, dialogueMusicVolume) : actionMusicVolume;
        float targetTension = inDialogue ? Mathf.Min(tensionMusicVolume, dialogueMusicVolume) : tensionMusicVolume;
        float targetEscape = inDialogue ? Mathf.Min(escapeMusicVolume, dialogueMusicVolume) : escapeMusicVolume;

        currentLabMusicBaseVol = Mathf.MoveTowards(currentLabMusicBaseVol, targetLabMusic, duckStep);
        currentLabVocalBaseVol = Mathf.MoveTowards(currentLabVocalBaseVol, targetLabVocal, duckStep);
        currentActionBaseVol = Mathf.MoveTowards(currentActionBaseVol, targetAction, duckStep);
        currentTensionBaseVol = Mathf.MoveTowards(currentTensionBaseVol, targetTension, duckStep);
        currentEscapeBaseVol = Mathf.MoveTowards(currentEscapeBaseVol, targetEscape, duckStep);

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
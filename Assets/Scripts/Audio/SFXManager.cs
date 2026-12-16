using UnityEngine;
using UnityEngine.Audio;

public class SFXManager : MonoBehaviour
{
    public static SFXManager Instance { get; private set; }

    [Header("Mixer (For Settings Menu - Optional)")]
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    public AudioMixerGroup SfxMixerGroup => sfxMixerGroup;

    [Header("Core & UI SFX")]
    [SerializeField] private AudioClip uiTypeBeepClip;
    [SerializeField] private AudioClip buttonPressClip;
    [SerializeField] private AudioClip doorSlideClip;
    [SerializeField] private AudioClip checkpointCompleteClip;

    [Header("Quest 2 & 3 SFX")]
    [SerializeField] private AudioClip cubeDropClip;
    [SerializeField] private AudioClip cargoPickupClip;
    [SerializeField] private AudioClip cargoDropClip;

    [Header("Volumes")]
    [Range(0f, 1f)] [SerializeField] private float typeBeepVolume = 0.45f;
    [Range(0f, 1f)] [SerializeField] private float buttonPressVolume = 0.75f;
    [Range(0f, 1f)] [SerializeField] private float doorSlideVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float checkpointCompleteVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float cubeDropVolume = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float cargoPickupVolume = 0.75f;
    [Range(0f, 1f)] [SerializeField] private float cargoDropVolume = 0.8f;

    [Header("Typewriter Beep Settings")]
    [Tooltip("Keep OFF for a single short beep, turn ON for a continuous multi-second typing audio loop.")]
    [SerializeField] private bool loopTypeSoundWhileTalking = false;
    [SerializeField] private float typeBeepCooldown = 0.055f;

    private AudioSource sfxSource;
    private AudioSource typeLoopSource;
    private float lastTypeBeepTime = -10f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.outputAudioMixerGroup = sfxMixerGroup;

        typeLoopSource = gameObject.AddComponent<AudioSource>();
        typeLoopSource.playOnAwake = false;
        typeLoopSource.loop = true;
        typeLoopSource.spatialBlend = 0f;
        typeLoopSource.outputAudioMixerGroup = sfxMixerGroup;
    }

    public void PlayTypeBeep()
    {
        if (uiTypeBeepClip == null || loopTypeSoundWhileTalking) return;
        if (Time.unscaledTime - lastTypeBeepTime < typeBeepCooldown) return;

        lastTypeBeepTime = Time.unscaledTime;
        sfxSource.pitch = Random.Range(0.95f, 1.05f);
        sfxSource.PlayOneShot(uiTypeBeepClip, typeBeepVolume);
    }

    public void SetTypingLoopActive(bool active)
    {
        if (!loopTypeSoundWhileTalking || uiTypeBeepClip == null) return;

        if (active)
        {
            typeLoopSource.clip = uiTypeBeepClip;
            typeLoopSource.volume = typeBeepVolume;
            if (!typeLoopSource.isPlaying) typeLoopSource.Play();
        }
        else if (typeLoopSource.isPlaying)
        {
            typeLoopSource.Stop();
        }
    }

    public void PlayButtonPress()
    {
        PlayOneShot(buttonPressClip, buttonPressVolume, 0.05f);
    }

    public void PlayDoorSlide()
    {
        PlayOneShot(doorSlideClip, doorSlideVolume, 0.04f);
    }

    public void PlayCheckpointComplete()
    {
        PlayOneShot(checkpointCompleteClip, checkpointCompleteVolume, 0.03f);
    }

    public void PlayCubeDrop()
    {
        PlayOneShot(cubeDropClip, cubeDropVolume, 0.06f);
    }

    public void PlayCargoPickup()
    {
        PlayOneShot(cargoPickupClip, cargoPickupVolume, 0.05f);
    }

    public void PlayCargoDrop()
    {
        PlayOneShot(cargoDropClip, cargoDropVolume, 0.05f);
    }

    public void PlayOneShot(AudioClip clip, float volume = 1f, float pitchJitter = 0f)
    {
        if (clip == null || sfxSource == null) return;

        sfxSource.pitch = pitchJitter > 0f
            ? Random.Range(1f - pitchJitter, 1f + pitchJitter)
            : 1f;

        sfxSource.PlayOneShot(clip, volume);
    }
}
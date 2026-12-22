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

    [Header("Quest 4 & 5 SFX")]
    [SerializeField] private AudioClip quizCorrectClip;
    [SerializeField] private AudioClip quizWrongClip;
    [SerializeField] private AudioClip gateDropClip;
    [SerializeField] private AudioClip quest4JumpscareClip;

    [Header("Quest 6 & 7 SFX")]
    [SerializeField] private AudioClip troopSpawnClip;
    [SerializeField] private AudioClip troopDeathClip;
    [SerializeField] private AudioClip towerCollapseClip;
    [SerializeField] private AudioClip laserPistolClip;
    [SerializeField] private AudioClip rangeStepClip;

    [Header("Quest 8 & 9 SFX")]
    [SerializeField] private AudioClip gunShotClip;
    [SerializeField] private AudioClip bloodSplashClip;
    [SerializeField] private AudioClip innocentFailClip;

    [Header("Chapter 2 SFX")]
    [SerializeField] private AudioClip bossLaserChargeClip;
    [SerializeField] private AudioClip bossLaserFireClip;
    [SerializeField] private AudioClip bossTrackBreakClip;
    [SerializeField] private AudioClip glitchDodgeClip;
    [SerializeField] private AudioClip bossShieldDeflectClip;
    [SerializeField] private AudioClip bossOverloadDeathClip;
    [SerializeField] private AudioClip obstacleShatterClip;
    [SerializeField] private AudioClip ammoPickupClip;

    [Header("Volumes")]
    [Range(0f, 1f)] [SerializeField] private float typeBeepVolume = 0.45f;
    [Range(0f, 1f)] [SerializeField] private float buttonPressVolume = 0.75f;
    [Range(0f, 1f)] [SerializeField] private float doorSlideVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float checkpointCompleteVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float cubeDropVolume = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float cargoPickupVolume = 0.75f;
    [Range(0f, 1f)] [SerializeField] private float cargoDropVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float quizCorrectVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float quizWrongVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float gateDropVolume = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float quest4JumpscareVolume = 1f;
    [Range(0f, 1f)] [SerializeField] private float troopSpawnVolume = 0.65f;
    [Range(0f, 1f)] [SerializeField] private float troopDeathVolume = 0.6f;
    [Range(0f, 1f)] [SerializeField] private float towerCollapseVolume = 0.95f;
    [Range(0f, 1f)] [SerializeField] private float laserPistolVolume = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float rangeStepVolume = 0.45f;
    [Range(0f, 1f)] [SerializeField] private float gunShotVolume = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float bloodSplashVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float innocentFailVolume = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float bossLaserChargeVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float bossLaserFireVolume = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float bossTrackBreakVolume = 0.95f;
    [Range(0f, 1f)] [SerializeField] private float glitchDodgeVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float bossShieldDeflectVolume = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float bossOverloadDeathVolume = 1f;
    [Range(0f, 1f)] [SerializeField] private float obstacleShatterVolume = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float ammoPickupVolume = 0.8f;

    [Header("Typewriter Beep Settings")]
    [Tooltip("Keep OFF for a single short beep, turn ON for a continuous multi-second typing audio loop.")]
    [SerializeField] private bool loopTypeSoundWhileTalking = false;
    [SerializeField] private float typeBeepCooldown = 0.055f;

    private AudioSource sfxSource;
    private AudioSource typeLoopSource;
    private float lastTypeBeepTime = -10f;
    private float lastTroopSpawnTime = -10f;
    private float lastTroopDeathTime = -10f;
    private float lastTowerCollapseTime = -10f;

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

    void Start()
    {
        if (sfxMixerGroup != null)
        {
            GameSettingsManager.ApplyAllAudioSettings(sfxMixerGroup.audioMixer);
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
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
        if (!loopTypeSoundWhileTalking || uiTypeBeepClip == null || typeLoopSource == null) return;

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

    public void PlayQuizCorrect()
    {
        PlayOneShot(quizCorrectClip, quizCorrectVolume, 0.02f);
    }

    public void PlayQuizWrong()
    {
        PlayOneShot(quizWrongClip, quizWrongVolume, 0.02f);
    }

    public void PlayGateDrop()
    {
        PlayOneShot(gateDropClip, gateDropVolume, 0.05f);
    }

    public void PlayQuest4Jumpscare()
    {
        PlayOneShot(quest4JumpscareClip, quest4JumpscareVolume, 0f);
    }

    public void PlayTroopSpawn()
    {
        if (Time.unscaledTime - lastTroopSpawnTime < 0.06f) return;
        lastTroopSpawnTime = Time.unscaledTime;
        PlayOneShot(troopSpawnClip, troopSpawnVolume, 0.07f);
    }

    public void PlayTroopDeath()
    {
        if (Time.unscaledTime - lastTroopDeathTime < 0.06f) return;
        lastTroopDeathTime = Time.unscaledTime;
        PlayOneShot(troopDeathClip, troopDeathVolume, 0.08f);
    }

    public void PlayTowerCollapse()
    {
        if (Time.unscaledTime - lastTowerCollapseTime < 0.12f) return;
        lastTowerCollapseTime = Time.unscaledTime;
        PlayOneShot(towerCollapseClip, towerCollapseVolume, 0.06f);
    }

    public void PlayLaserPistol()
    {
        PlayOneShot(laserPistolClip, laserPistolVolume, 0.05f);
    }

    public void PlayRangeStep()
    {
        PlayOneShot(rangeStepClip, rangeStepVolume, 0.03f);
    }

    public void PlayGunShot()
    {
        PlayOneShot(gunShotClip, gunShotVolume, 0.05f);
    }

    public void PlayBloodSplash()
    {
        PlayOneShot(bloodSplashClip, bloodSplashVolume, 0.04f);
    }

    public void PlayInnocentFail()
    {
        PlayOneShot(innocentFailClip, innocentFailVolume, 0f);
    }

    public void PlayBossLaserCharge() => PlayOneShot(bossLaserChargeClip, bossLaserChargeVolume, 0.04f);
    public void PlayBossLaserFire() => PlayOneShot(bossLaserFireClip, bossLaserFireVolume, 0.04f);
    public void PlayBossTrackBreak() => PlayOneShot(bossTrackBreakClip, bossTrackBreakVolume, 0.05f);
    public void PlayGlitchDodge() => PlayOneShot(glitchDodgeClip, glitchDodgeVolume, 0.05f);
    public void PlayBossShieldDeflect() => PlayOneShot(bossShieldDeflectClip, bossShieldDeflectVolume, 0.05f);
    public void PlayBossOverloadDeath() => PlayOneShot(bossOverloadDeathClip, bossOverloadDeathVolume, 0f);
    public void PlayObstacleShatter() => PlayOneShot(obstacleShatterClip, obstacleShatterVolume, 0.06f);
    public void PlayAmmoPickup() => PlayOneShot(ammoPickupClip, ammoPickupVolume, 0.04f);

    public void PlayOneShot(AudioClip clip, float volume = 1f, float pitchJitter = 0f)
    {
        if (clip == null || sfxSource == null) return;

        sfxSource.pitch = pitchJitter > 0f
            ? Random.Range(1f - pitchJitter, 1f + pitchJitter)
            : 1f;

        sfxSource.PlayOneShot(clip, volume);
    }
}
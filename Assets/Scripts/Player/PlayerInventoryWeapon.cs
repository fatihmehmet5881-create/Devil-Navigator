using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public interface IShootableTarget
{
    void OnShot(RaycastHit hit, float damage, Vector3 shooterPosition);
}

public class PlayerInventoryWeapon : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private PlayerNavController playerNavController;
    [SerializeField] private PlayerCargoController cargoController;

    [Header("Controls")]
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private Key weaponSlotKey = Key.Digit1;
    [SerializeField] private Key reloadKey = Key.R;
    [SerializeField] private float pickupDistance = 6f;

    [Header("Weapon Placement")]
    [SerializeField] private Vector3 equippedLocalPos = new Vector3(0.32f, -0.26f, 0.58f);
    [SerializeField] private Vector3 equippedLocalEuler = new Vector3(0f, 0f, 0f);
    [SerializeField] private float recoilKickZ = 0.08f;
    [SerializeField] private float recoilKickPitch = 6f;
    [SerializeField] private float recoilRecoverSpeed = 12f;

    [Header("Shooting & Magazine Settings")]
    [SerializeField] private float fireCooldown = 0.22f;
    [SerializeField] private float shootRange = 120f;
    [SerializeField] private float weaponDamage = 25f;
    [SerializeField] private int magazineSize = 12;
    [SerializeField] private int reserveMagazines = 5;
    [SerializeField] private bool infiniteReserveMagazines = true;
    [SerializeField] private float reloadDuration = 1.2f;
    [SerializeField] private float tracerDuration = 0.08f;

    [Header("Crosshair")]
    [SerializeField] private bool showCrosshairWithWeapon = true;
    [SerializeField] private string crosshairSymbol = "+";
    [SerializeField] private float crosshairFontSize = 38f;
    [SerializeField] private Color crosshairColor = Color.white;

    [Header("Player Health (Active After Chapter 1)")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth = 100f;
    [SerializeField] private bool showHealthBar = false;

    [Header("HUD Options")]
    [SerializeField] private bool autoCreateHUD = true;
    [SerializeField] private int hotbarSlotCount = 3;

    public bool HasWeapon => ownedWeapon != null;
    public bool IsWeaponEquipped => ownedWeapon != null && isWeaponEquipped;
    public bool IsHoldingAnyItem => IsWeaponEquipped;
    public bool IsHandsEmpty => !IsHoldingAnyItem;
    public int CurrentAmmoInMag => currentAmmoInMag;
    public int ReserveMagazines => reserveMagazines;
    public float CurrentHealth => currentHealth;
    public bool IsSurvivalMode => !infiniteReserveMagazines;

    public event System.Action<IShootableTarget> OnWeaponFired;

    private WeaponPickup ownedWeapon;
    private Transform weaponTransform;
    private bool isWeaponEquipped = false;
    private bool isReloading = false;
    private int currentAmmoInMag;
    private float fireTimer = 0f;
    private bool allowCombatWithoutNavController = false;
    private bool hideCrosshairExternally = false;
    private Coroutine reloadRoutine;

    private Vector3 currentRecoilOffset;
    private float currentRecoilPitch;
    private float reloadTiltAngle;

    // Auto-generated HUD references
    private GameObject hudRoot;
    private GameObject hotbarPanel;
    private Image[] slotBackgrounds;
    private TMP_Text[] slotLabels;
    private Image[] slotBorders;
    private Image[] slotAccentBars;
    private Image[] slotKeyBadges;
    private TMP_Text[] slotKeyTexts;
    private GameObject ammoPanel;
    private TMP_Text ammoText;
    private TMP_Text crosshairText;
    private GameObject healthPanel;
    private Image healthFillImage;
    private TMP_Text healthText;

    void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (playerNavController == null)
        {
            playerNavController = GetComponent<PlayerNavController>();
        }

        if (cargoController == null)
        {
            cargoController = GetComponent<PlayerCargoController>();
        }

        currentAmmoInMag = magazineSize;
        currentHealth = maxHealth;
    }

    void Start()
    {
        if (autoCreateHUD)
        {
            BuildHUD();
            RefreshHUD();
        }
    }

    void OnValidate()
    {
        if (Application.isPlaying)
        {
            RefreshHUD();
        }
    }

    void Update()
    {
        if (Time.timeScale == 0f || PauseMenuController.IsPaused) return;

        if (fireTimer > 0f)
        {
            fireTimer -= Time.unscaledDeltaTime;
        }

        UpdateWeaponTransform();

        if (!allowCombatWithoutNavController && playerNavController != null && !playerNavController.enabled) return;
        if (Keyboard.current == null) return;

        HandlePickupInput();
        HandleSlotToggleInput();
        HandleCombatInput();
    }

    public void SetAllowCombatWithoutNavController(bool allow)
    {
        allowCombatWithoutNavController = allow;
    }

    public void SetExternalCrosshairHidden(bool hidden)
    {
        hideCrosshairExternally = hidden;
        RefreshHUD();
    }

    private void HandlePickupInput()
    {
        if (!Keyboard.current[interactKey].wasPressedThisFrame) return;
        if (HasWeapon || cameraTransform == null) return;

        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, pickupDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            WeaponPickup pickup = hit.collider.GetComponentInParent<WeaponPickup>();
            if (pickup != null && !pickup.IsPickedUp)
            {
                AcquireWeapon(pickup);
            }
        }
    }

    private void AcquireWeapon(WeaponPickup pickup)
    {
        ownedWeapon = pickup;
        ownedWeapon.OnPickedUp();

        weaponTransform = ownedWeapon.transform;
        weaponTransform.SetParent(cameraTransform, false);

        if (ownedWeapon.UseCustomHoldTransform)
        {
            equippedLocalPos = ownedWeapon.CustomLocalPosition;
            equippedLocalEuler = ownedWeapon.CustomLocalEuler;
        }

        weaponTransform.localPosition = equippedLocalPos;
        weaponTransform.localRotation = Quaternion.Euler(equippedLocalEuler);

        currentAmmoInMag = magazineSize;
        SetWeaponEquipped(true);
    }

    public void ForceAcquireWeapon(WeaponPickup pickup, bool equipImmediately = true)
    {
        if (pickup == null || HasWeapon) return;

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform == null) return;

        pickup.gameObject.SetActive(true);
        AcquireWeapon(pickup);

        if (!equipImmediately)
        {
            SetWeaponEquipped(false);
        }
    }

    public void RestoreSavedState(int ammoInMag, int reserveMags, float health, bool survivalMode)
    {
        CancelActiveReload();
        fireTimer = 0f;

        infiniteReserveMagazines = !survivalMode;
        showHealthBar = survivalMode;
        currentAmmoInMag = Mathf.Clamp(ammoInMag, 0, magazineSize);
        reserveMagazines = Mathf.Max(0, reserveMags);
        currentHealth = Mathf.Clamp(health, 0f, maxHealth);
        RefreshHUD();
    }

    private void HandleSlotToggleInput()
    {
        if (!HasWeapon) return;

        if (Keyboard.current[weaponSlotKey].wasPressedThisFrame)
        {
            SetWeaponEquipped(!isWeaponEquipped);
        }
    }

    public void SetWeaponEquipped(bool equipped)
    {
        if (!HasWeapon) return;

        isWeaponEquipped = equipped;

        if (!isWeaponEquipped)
        {
            CancelActiveReload();
        }

        if (weaponTransform != null)
        {
            weaponTransform.gameObject.SetActive(isWeaponEquipped);
        }

        if (cargoController != null)
        {
            cargoController.SetInputLocked(isWeaponEquipped);
        }

        RefreshHUD();
    }

    private void CancelActiveReload()
    {
        if (reloadRoutine != null)
        {
            StopCoroutine(reloadRoutine);
            reloadRoutine = null;
        }

        isReloading = false;
        reloadTiltAngle = 0f;
    }

    private void HandleCombatInput()
    {
        if (!IsWeaponEquipped || isReloading) return;

        if (Keyboard.current[reloadKey].wasPressedThisFrame && currentAmmoInMag < magazineSize)
        {
            TryStartReload();
            return;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && fireTimer <= 0f)
        {
            if (currentAmmoInMag > 0)
            {
                FireWeapon();
            }
            else
            {
                TryStartReload();
            }
        }
    }

    private void FireWeapon()
    {
        fireTimer = fireCooldown;
        currentAmmoInMag--;

        SFXManager.Instance?.PlayGunShot();

        currentRecoilOffset = new Vector3(0f, 0f, -recoilKickZ);
        currentRecoilPitch = -recoilKickPitch;

        Vector3 muzzlePos = ownedWeapon.MuzzlePoint != null
            ? ownedWeapon.MuzzlePoint.position
            : cameraTransform.TransformPoint(equippedLocalPos + Vector3.forward * 0.35f);

        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
        Vector3 hitPoint = ray.origin + ray.direction * shootRange;

        IShootableTarget hitTarget = null;

        if (Physics.Raycast(ray, out RaycastHit hit, shootRange, ~0, QueryTriggerInteraction.Ignore))
        {
            hitPoint = hit.point;

            IShootableTarget target = hit.collider.GetComponentInParent<IShootableTarget>();
            if (target != null)
            {
                hitTarget = target;
                target.OnShot(hit, weaponDamage, transform.position);
            }
        }

        OnWeaponFired?.Invoke(hitTarget);

        StartCoroutine(SpawnTracerRoutine(muzzlePos, hitPoint));
        RefreshHUD();

        if (currentAmmoInMag <= 0)
        {
            TryStartReload();
        }
    }

    private void TryStartReload()
    {
        if (isReloading) return;
        if (!infiniteReserveMagazines && reserveMagazines <= 0) return;

        reloadRoutine = StartCoroutine(ReloadRoutine());
    }

    private IEnumerator ReloadRoutine()
    {
        isReloading = true;
        RefreshHUD();

        float elapsed = 0f;
        while (elapsed < reloadDuration)
        {
            if (Time.timeScale > 0f && !PauseMenuController.IsPaused)
            {
                elapsed += Time.unscaledDeltaTime;
            }

            float t = Mathf.Clamp01(elapsed / reloadDuration);
            reloadTiltAngle = Mathf.Sin(t * Mathf.PI) * 35f;
            yield return null;
        }

        reloadTiltAngle = 0f;
        currentAmmoInMag = magazineSize;

        if (!infiniteReserveMagazines)
        {
            reserveMagazines = Mathf.Max(0, reserveMagazines - 1);
        }

        isReloading = false;
        reloadRoutine = null;
        RefreshHUD();
    }

    private void UpdateWeaponTransform()
    {
        if (!IsWeaponEquipped || weaponTransform == null) return;

        float dt = Time.unscaledDeltaTime;
        currentRecoilOffset = Vector3.Lerp(currentRecoilOffset, Vector3.zero, dt * recoilRecoverSpeed);
        currentRecoilPitch = Mathf.Lerp(currentRecoilPitch, 0f, dt * recoilRecoverSpeed);

        weaponTransform.localPosition = equippedLocalPos + currentRecoilOffset;
        weaponTransform.localRotation = Quaternion.Euler(equippedLocalEuler)
            * Quaternion.Euler(currentRecoilPitch + reloadTiltAngle, 0f, 0f);
    }

    private IEnumerator SpawnTracerRoutine(Vector3 start, Vector3 end)
    {
        GameObject tracerObj = new GameObject("PlayerBulletTracer");
        LineRenderer lr = tracerObj.AddComponent<LineRenderer>();

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material mat = new Material(shader);
        Color tracerColor = new Color(1f, 0.92f, 0.45f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tracerColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tracerColor);

        lr.material = mat;
        lr.positionCount = 2;
        lr.startWidth = 0.03f;
        lr.endWidth = 0.015f;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);

        yield return new WaitForSecondsRealtime(tracerDuration);

        Destroy(mat);
        Destroy(tracerObj);
    }

    public void EndChapter1AndEnableSurvivalMode(int startingReserveMags = 5)
    {
        CancelActiveReload();
        infiniteReserveMagazines = false;
        currentAmmoInMag = magazineSize;
        reserveMagazines = startingReserveMags;
        currentHealth = maxHealth;
        showHealthBar = true;
        RefreshHUD();
    }

    public void AddReserveMagazines(int count)
    {
        reserveMagazines += Mathf.Max(0, count);
        RefreshHUD();
    }

    public void ModifyHealth(float delta)
    {
        currentHealth = Mathf.Clamp(currentHealth + delta, 0f, maxHealth);
        RefreshHUD();
    }

    private void BuildHUD()
    {
        GameObject canvasObj = new GameObject("PlayerHUDCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        hudRoot = canvasObj;

        // 1. Center Crosshair (+)
        crosshairText = CreateText("Crosshair", hudRoot.transform, crosshairSymbol, crosshairFontSize, TextAlignmentOptions.Center);
        RectTransform crossRect = crosshairText.GetComponent<RectTransform>();
        crossRect.anchorMin = new Vector2(0.5f, 0.5f);
        crossRect.anchorMax = new Vector2(0.5f, 0.5f);
        crossRect.pivot = new Vector2(0.5f, 0.5f);
        crossRect.anchoredPosition = Vector2.zero;
        crossRect.sizeDelta = new Vector2(120f, 120f);
        crosshairText.color = crosshairColor;

        // 2. Bottom-center Hotbar Slots (Sleek Framed Tactical Cards)
        int slots = Mathf.Max(1, hotbarSlotCount);
        slotBackgrounds = new Image[slots];
        slotLabels = new TMP_Text[slots];
        slotBorders = new Image[slots];
        slotAccentBars = new Image[slots];
        slotKeyBadges = new Image[slots];
        slotKeyTexts = new TMP_Text[slots];

        float slotWidth = 128f;
        float slotHeight = 52f;
        float spacing = 14f;
        float totalWidth = slots * slotWidth + (slots - 1) * spacing;

        hotbarPanel = CreateUIObject("Hotbar", hudRoot.transform);
        RectTransform hotbarRect = hotbarPanel.GetComponent<RectTransform>();
        hotbarRect.anchorMin = new Vector2(0.5f, 0f);
        hotbarRect.anchorMax = new Vector2(0.5f, 0f);
        hotbarRect.pivot = new Vector2(0.5f, 0f);
        hotbarRect.anchoredPosition = new Vector2(0f, 28f);
        hotbarRect.sizeDelta = new Vector2(totalWidth, slotHeight);

        for (int i = 0; i < slots; i++)
        {
            // Outer neon frame
            GameObject slotObj = CreateUIObject($"Slot_{i + 1}", hotbarPanel.transform);
            RectTransform rect = slotObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(slotWidth, slotHeight);
            rect.anchoredPosition = new Vector2(i * (slotWidth + spacing), 0f);

            Image borderImg = slotObj.AddComponent<Image>();
            borderImg.color = new Color(0.18f, 0.24f, 0.32f, 0.85f);
            borderImg.raycastTarget = false;
            slotBorders[i] = borderImg;

            // Inner dark glass panel (2px inset for crisp frame)
            GameObject innerObj = CreateUIObject("InnerBG", slotObj.transform);
            RectTransform innerRect = innerObj.GetComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(2f, 2f);
            innerRect.offsetMax = new Vector2(-2f, -2f);

            Image bg = innerObj.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.11f, 0.88f);
            bg.raycastTarget = false;
            slotBackgrounds[i] = bg;

            // Bottom glowing accent strip
            GameObject accentObj = CreateUIObject("AccentBar", innerObj.transform);
            RectTransform accentRect = accentObj.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(1f, 0f);
            accentRect.pivot = new Vector2(0.5f, 0f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(0f, 4f);

            Image accentImg = accentObj.AddComponent<Image>();
            accentImg.color = new Color(0.18f, 0.24f, 0.32f, 0.7f);
            accentImg.raycastTarget = false;
            slotAccentBars[i] = accentImg;

            // Left keycap badge (1, 2, 3)
            GameObject badgeObj = CreateUIObject("KeyBadge", innerObj.transform);
            RectTransform badgeRect = badgeObj.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 0.5f);
            badgeRect.anchorMax = new Vector2(0f, 0.5f);
            badgeRect.pivot = new Vector2(0f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(8f, 2f);
            badgeRect.sizeDelta = new Vector2(26f, 26f);

            Image badgeImg = badgeObj.AddComponent<Image>();
            badgeImg.color = new Color(0.12f, 0.16f, 0.22f, 0.95f);
            badgeImg.raycastTarget = false;
            slotKeyBadges[i] = badgeImg;

            TMP_Text keyNum = CreateText($"Key_{i + 1}", badgeObj.transform, (i + 1).ToString(), 16, TextAlignmentOptions.Center);
            RectTransform keyRect = keyNum.GetComponent<RectTransform>();
            keyRect.anchorMin = Vector2.zero;
            keyRect.anchorMax = Vector2.one;
            keyRect.offsetMin = Vector2.zero;
            keyRect.offsetMax = Vector2.zero;
            keyNum.fontStyle = FontStyles.Bold;
            keyNum.color = new Color(0.65f, 0.72f, 0.80f, 1f);
            slotKeyTexts[i] = keyNum;

            // Item label on the right
            TMP_Text label = CreateText($"Label_{i + 1}", innerObj.transform, "--", 18, TextAlignmentOptions.MidlineLeft);
            RectTransform labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(44f, 4f);
            labelRect.offsetMax = new Vector2(-8f, 0f);
            label.fontStyle = FontStyles.Bold;
            label.color = new Color(0.45f, 0.52f, 0.62f, 0.85f);
            slotLabels[i] = label;
        }

        // 3. Bottom-right Ammo Panel
        ammoPanel = CreateUIObject("AmmoPanel", hudRoot.transform);
        RectTransform ammoRect = ammoPanel.GetComponent<RectTransform>();
        ammoRect.anchorMin = new Vector2(1f, 0f);
        ammoRect.anchorMax = new Vector2(1f, 0f);
        ammoRect.pivot = new Vector2(1f, 0f);
        ammoRect.anchoredPosition = new Vector2(-36f, 28f);
        ammoRect.sizeDelta = new Vector2(240f, 76f);

        Image ammoBg = ammoPanel.AddComponent<Image>();
        ammoBg.color = new Color(0.08f, 0.09f, 0.12f, 0.78f);

        ammoText = CreateText("AmmoText", ammoPanel.transform, "12 / 5", 38, TextAlignmentOptions.Center);
        RectTransform ammoTextRect = ammoText.GetComponent<RectTransform>();
        ammoTextRect.anchorMin = Vector2.zero;
        ammoTextRect.anchorMax = Vector2.one;
        ammoTextRect.offsetMin = Vector2.zero;
        ammoTextRect.offsetMax = Vector2.zero;

        // 4. Bottom-left Health Bar Panel
        healthPanel = CreateUIObject("HealthPanel", hudRoot.transform);
        RectTransform hpRect = healthPanel.GetComponent<RectTransform>();
        hpRect.anchorMin = new Vector2(0f, 0f);
        hpRect.anchorMax = new Vector2(0f, 0f);
        hpRect.pivot = new Vector2(0f, 0f);
        hpRect.anchoredPosition = new Vector2(36f, 28f);
        hpRect.sizeDelta = new Vector2(320f, 44f);

        Image hpBg = healthPanel.AddComponent<Image>();
        hpBg.color = new Color(0.08f, 0.09f, 0.12f, 0.82f);

        GameObject fillObj = CreateUIObject("HealthFill", healthPanel.transform);
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(1f, 1f);
        fillRect.offsetMin = new Vector2(5f, 5f);
        fillRect.offsetMax = new Vector2(-5f, -5f);

        healthFillImage = fillObj.AddComponent<Image>();
        healthFillImage.color = new Color(0.2f, 0.82f, 0.35f, 1f);
        healthFillImage.type = Image.Type.Filled;
        healthFillImage.fillMethod = Image.FillMethod.Horizontal;

        healthText = CreateText("HealthText", healthPanel.transform, "100 / 100", 22, TextAlignmentOptions.Center);
        RectTransform hpTextRect = healthText.GetComponent<RectTransform>();
        hpTextRect.anchorMin = Vector2.zero;
        hpTextRect.anchorMax = Vector2.one;
        hpTextRect.offsetMin = Vector2.zero;
        hpTextRect.offsetMax = Vector2.zero;
    }

    private GameObject CreateUIObject(string objName, Transform parent)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private TMP_Text CreateText(string objName, Transform parent, string text, float fontSize, TextAlignmentOptions align)
    {
        GameObject go = CreateUIObject(objName, parent);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    private void RefreshHUD()
    {
        if (hudRoot == null) return;

        bool shouldShowHud = IsHoldingAnyItem || showHealthBar;
        hudRoot.SetActive(shouldShowHud);
        if (!shouldShowHud) return;

        if (hotbarPanel != null)
        {
            hotbarPanel.SetActive(IsHoldingAnyItem);
            if (IsHoldingAnyItem && slotBackgrounds != null && slotBackgrounds.Length > 0)
            {
                bool activeSlot0 = IsWeaponEquipped;
                slotLabels[0].text = HasWeapon ? "GUN" : "--";
                slotLabels[0].color = activeSlot0 ? Color.white : new Color(0.45f, 0.52f, 0.62f, 0.85f);

                slotBackgrounds[0].color = activeSlot0
                    ? new Color(0.05f, 0.14f, 0.22f, 0.94f)
                    : new Color(0.05f, 0.07f, 0.11f, 0.85f);

                if (slotBorders != null && slotBorders[0] != null)
                    slotBorders[0].color = activeSlot0
                        ? new Color(0.12f, 0.85f, 1f, 1f)
                        : new Color(0.18f, 0.24f, 0.32f, 0.85f);

                if (slotAccentBars != null && slotAccentBars[0] != null)
                    slotAccentBars[0].color = activeSlot0
                        ? new Color(0.12f, 0.85f, 1f, 1f)
                        : new Color(0.18f, 0.24f, 0.32f, 0.7f);

                if (slotKeyBadges != null && slotKeyBadges[0] != null)
                    slotKeyBadges[0].color = activeSlot0
                        ? new Color(0.12f, 0.85f, 1f, 1f)
                        : new Color(0.12f, 0.16f, 0.22f, 0.95f);

                if (slotKeyTexts != null && slotKeyTexts[0] != null)
                    slotKeyTexts[0].color = activeSlot0
                        ? new Color(0.03f, 0.06f, 0.10f, 1f)
                        : new Color(0.65f, 0.72f, 0.80f, 1f);
            }
        }

        if (crosshairText != null)
        {
            bool showCross = showCrosshairWithWeapon && IsWeaponEquipped && !hideCrosshairExternally;
            crosshairText.gameObject.SetActive(showCross);
            if (showCross)
            {
                crosshairText.text = crosshairSymbol;
                crosshairText.fontSize = crosshairFontSize;
                crosshairText.color = crosshairColor;
            }
        }

        if (ammoPanel != null)
        {
            ammoPanel.SetActive(IsWeaponEquipped);
            if (IsWeaponEquipped && ammoText != null)
            {
                ammoText.text = isReloading ? "RELOAD..." : $"{currentAmmoInMag} / {reserveMagazines}";
                ammoText.color = currentAmmoInMag == 0 ? new Color(1f, 0.35f, 0.3f) : Color.white;
            }
        }

        if (healthPanel != null)
        {
            healthPanel.SetActive(showHealthBar);
            if (showHealthBar)
            {
                float ratio = maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
                if (healthFillImage != null)
                {
                    healthFillImage.fillAmount = ratio;
                    healthFillImage.color = Color.Lerp(new Color(0.92f, 0.22f, 0.2f), new Color(0.2f, 0.82f, 0.35f), ratio);
                }

                if (healthText != null)
                {
                    healthText.text = $"{Mathf.CeilToInt(currentHealth)} / {Mathf.CeilToInt(maxHealth)}";
                }
            }
        }
    }
}
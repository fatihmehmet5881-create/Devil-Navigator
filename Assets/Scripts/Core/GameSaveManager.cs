using UnityEngine;

public static class GameSaveManager
{
    private const string HasSaveKey = "Save_HasData";
    private const string SceneKey = "Save_SceneName";
    private const string QuestIndexKey = "Save_QuestIndex";

    private const string HasPlayerStateKey = "Save_HasPlayerState";
    private const string HasWeaponKey = "Save_HasWeapon";
    private const string AmmoInMagKey = "Save_AmmoInMag";
    private const string ReserveMagsKey = "Save_ReserveMags";
    private const string HealthKey = "Save_Health";
    private const string SurvivalModeKey = "Save_SurvivalMode";

    public const string DefaultFirstScene = "Chapter1";

    public static bool ShouldLoadFromSave { get; private set; } = false;
    public static bool HasSave => PlayerPrefs.GetInt(HasSaveKey, 0) == 1;
    public static string SavedScene => PlayerPrefs.GetString(SceneKey, DefaultFirstScene);
    public static int SavedQuestIndex => PlayerPrefs.GetInt(QuestIndexKey, 0);

    public static bool HasSavedPlayerState => PlayerPrefs.GetInt(HasPlayerStateKey, 0) == 1;
    public static bool SavedHasWeapon => PlayerPrefs.GetInt(HasWeaponKey, 0) == 1;
    public static int SavedAmmoInMag => PlayerPrefs.GetInt(AmmoInMagKey, 0);
    public static int SavedReserveMags => PlayerPrefs.GetInt(ReserveMagsKey, 0);
    public static float SavedHealth => PlayerPrefs.GetFloat(HealthKey, 100f);
    public static bool SavedSurvivalMode => PlayerPrefs.GetInt(SurvivalModeKey, 0) == 1;

    public static void SaveProgress(string sceneName, int questIndex, PlayerInventoryWeapon playerInventory = null)
    {
        PlayerPrefs.SetInt(HasSaveKey, 1);
        PlayerPrefs.SetString(SceneKey, sceneName);
        PlayerPrefs.SetInt(QuestIndexKey, Mathf.Max(0, questIndex));

        if (playerInventory != null)
        {
            SavePlayerState(playerInventory);
        }

        PlayerPrefs.Save();
    }

    public static void SavePlayerState(PlayerInventoryWeapon playerInventory)
    {
        if (playerInventory == null) return;

        PlayerPrefs.SetInt(HasPlayerStateKey, 1);
        PlayerPrefs.SetInt(HasWeaponKey, playerInventory.HasWeapon ? 1 : 0);
        PlayerPrefs.SetInt(AmmoInMagKey, playerInventory.CurrentAmmoInMag);
        PlayerPrefs.SetInt(ReserveMagsKey, playerInventory.ReserveMagazines);
        PlayerPrefs.SetFloat(HealthKey, playerInventory.CurrentHealth);
        PlayerPrefs.SetInt(SurvivalModeKey, playerInventory.IsSurvivalMode ? 1 : 0);
    }

    public static void ClearSave()
    {
        PlayerPrefs.DeleteKey(HasSaveKey);
        PlayerPrefs.DeleteKey(SceneKey);
        PlayerPrefs.DeleteKey(QuestIndexKey);

        PlayerPrefs.DeleteKey(HasPlayerStateKey);
        PlayerPrefs.DeleteKey(HasWeaponKey);
        PlayerPrefs.DeleteKey(AmmoInMagKey);
        PlayerPrefs.DeleteKey(ReserveMagsKey);
        PlayerPrefs.DeleteKey(HealthKey);
        PlayerPrefs.DeleteKey(SurvivalModeKey);

        PlayerPrefs.Save();
        ShouldLoadFromSave = false;
    }

    public static void PrepareContinue()
    {
        ShouldLoadFromSave = HasSave;
    }

    public static void PrepareNewGame()
    {
        ClearSave();
        ShouldLoadFromSave = false;
    }

    public static void ConsumeLoadFlag()
    {
        ShouldLoadFromSave = false;
    }
}
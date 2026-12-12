using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Editor commands to wipe local PlayerPrefs saves (same buckets as in-game "RESET ALL GAME DATA").</summary>
public static class GameSaveEditorMenu
{
    const string MenuReset = "Tools/Gods/Reset All Game Data (Fresh Start)...";
    const string MenuResetAndPlay = "Tools/Gods/Reset All Game Data && Play Town...";

    [MenuItem(MenuReset, false, 200)]
    static void ResetAllGameData()
    {
        if (!ConfirmReset()) return;

        GameSave.ResetAll();
        AfterReset(reloadTownIfPlaying: false);
    }

    [MenuItem(MenuResetAndPlay, false, 201)]
    static void ResetAllGameDataAndPlayTown()
    {
        if (!ConfirmReset()) return;

        GameSave.ResetAll();

        if (Application.isPlaying)
        {
            AfterReset(reloadTownIfPlaying: true);
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EditorSceneManager.OpenScene($"Assets/Scenes/{GameScenes.Town}.unity");
        EditorApplication.isPlaying = true;
    }

    [MenuItem(MenuReset, true)]
    [MenuItem(MenuResetAndPlay, true)]
    static bool ResetMenusEnabled() => !EditorApplication.isCompiling;

    static bool ConfirmReset()
    {
        return EditorUtility.DisplayDialog(
            "Reset all game data?",
            "Wipes every local save on this computer:\n\n" +
            "• Inventory, heroes, skills, shards, lineups\n" +
            "• Campaign / stars / fight progress\n" +
            "• Town buildings, research, quests, sign-in\n" +
            "• Onboarding (tutorial from step 0), player name, avatar\n" +
            "• Mail, deals, store, alliance, arena, PvP, chat\n\n" +
            "Audio and display settings are not cleared.\n\n" +
            "This cannot be undone.",
            "Reset everything",
            "Cancel");
    }

    static void AfterReset(bool reloadTownIfPlaying)
    {
        Debug.Log("[Gods] All game data reset — fresh new game (PlayerPrefs on this device).");

        if (!Application.isPlaying)
        {
            Debug.Log("[Gods] Enter Play Mode from Town to start the tutorial from the beginning.");
            return;
        }

        if (reloadTownIfPlaying && SceneManager.GetActiveScene().name == GameScenes.Town)
            SceneManager.LoadScene(GameScenes.Town);
        else
            Debug.Log("[Gods] Exit and re-enter Play Mode if any screens still show old data.");
    }
}
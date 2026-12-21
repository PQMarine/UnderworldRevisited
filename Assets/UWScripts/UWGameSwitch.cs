using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnderworldRevisited;
using UWDataImport.Install;
using UWDataImport.UWData;

/// <summary>
/// SWITCHING BETWEEN THE GAMES (Docs/UW2-PLAN.md section 4.1, phase 0 step 5, 2026-10-28): the
/// installation's game.gog holds both (UWGogInstall.HasGame); the Game window of the menu bar offers
/// the ones it holds, and a switch is the same as a new start - the choice is kept in settings.json
/// (UWUserSettings.Game) and the scene starts again, so the level loader builds the chosen game on
/// the one path every start takes (UWLevelLoader.Start: Chosen, then the data of that game, or its
/// main menu screen only while the port cannot play it yet, IUWGameProfile.IsPlayable).
///
/// Offered over the main menu only, as the game folder is: in a running game a switch would end it
/// without the question whether to save, which the original's Quit does not ask either.
/// </summary>
public static class UWGameSwitch
{
    private static string msOfferedFor;

    private static List<IUWGameProfile> mOOffered;

    /// <summary>
    /// The games the installation holds, the first first: those of its game.gog whose folder and
    /// program are there, each asked of its own image (the second game may have a folder of its own).
    /// Without an image (a developer's DATA folder, UW_DATA naming one) the first only. Asked once per
    /// choice of folders: KEYED ON THE SETTINGS (Procmon after issue 49, per user 2026-12-05), not on the images found,
    /// so a menu shown or a scene started again does not look at the installation folders and their game.gog; a folder
    /// chosen in the Game window or the setup changes the key and asks again.
    /// </summary>
    public static IReadOnlyList<IUWGameProfile> Offered()
    {
        // Under the start's lock and the asset compared by reference: the start asks it on a worker (UWBusy, 2026-12-06).
        lock (UWSettings.PrepareLock)
        {
            UWSettings lOSettings = UWSettings.Instance;
            bool lbSettings = (object)lOSettings != null;
            string lsKey = lbSettings ? lOSettings.GogImageChoiceKey() : string.Empty;

            if (mOOffered != null && msOfferedFor == lsKey)
                return mOOffered;

            List<IUWGameProfile> lOOffered = new List<IUWGameProfile>();

            Lookups++;

            foreach (IUWGameProfile lOGame in UWGameProfiles.All)
            {
                string lsImage = lbSettings ? lOSettings.FindGogImage(lOGame) : null;

                if (lOGame == UWGameProfiles.Uw1 || (lsImage != null && UWGogInstall.HasGame(lsImage, lOGame)))
                    lOOffered.Add(lOGame);
            }

            mOOffered = lOOffered;
            msOfferedFor = lsKey;

            return mOOffered;
        }
    }

    /// <summary>How often Offered looked at the installation for the games it holds (the smoke run's "menu asks").</summary>
    public static int Lookups { get; private set; }

    /// <summary>The game this start builds: the one chosen last (settings.json's Game) when the
    /// installation holds it, else the first.</summary>
    public static IUWGameProfile Chosen()
    {
        IUWGameProfile lOStored = fParse(UWUserSettings.Game);

        if (lOStored == null || lOStored == UWGameProfiles.Uw1)
            return UWGameProfiles.Uw1;

        foreach (IUWGameProfile lOGame in Offered())
        {
            if (lOGame == lOStored)
                return lOGame;
        }

        Debug.LogWarning("[Game] " + lOStored.Title + " was chosen last, but the installation does not hold it - starting "
            + UWGameProfiles.Uw1.Title + ".");

        return UWGameProfiles.Uw1;
    }

    /// <summary>Keeps pOGame as the chosen one and starts the scene again, which builds it. Nothing
    /// for the game already running.</summary>
    public static void Switch(IUWGameProfile pOGame)
    {
        if (pOGame == null || pOGame == UWSettings.Game)
            return;

        UWUserSettings.Game = pOGame == UWGameProfiles.Uw1 ? string.Empty : pOGame.Game.ToString();
        UWUserSettings.Save();

        Debug.Log("[Game] Switching to " + pOGame.Title + ".");

        SwitchedAt = Time.realtimeSinceStartup;

        // The line under the black before the new start stops to load (UWBusy, 2026-12-06).
        UWScreenUi.ShowLoadingCover(true);

        // What this run was started from stays behind: the new start is the game's first.
        UWGameStart.ForgetStart();

        // NO OPENING AFTER A SWITCH (per user 2026-12-05: "Beim Wechsel Intros überspringen"): with the opening on, every
        // switch to the first game played its logos and title again, about 13 s; the second game's plays once a run.
        UWSplashSequence.SkipOpeningOnce();

        // The one leaving point (G-e1): the session ends, time runs again (otherwise the scene starts frozen, as for a
        // load) and the game's statics go.
        UWGameStart.EndSession();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>When the last switch was asked for (Time.realtimeSinceStartup), or below 0 before any: the main menu tells the
    /// log how long the way to it took (UWMainMenu.Show, per user 2026-12-05).</summary>
    public static float SwitchedAt { get; private set; } = -1f;

    /// <summary>The switch's time taken by the menu that ended it, so the next show is not counted again.</summary>
    public static float TakeSwitchTime()
    {
        float lfAt = SwitchedAt;

        SwitchedAt = -1f;

        return lfAt < 0f ? -1f : Time.realtimeSinceStartup - lfAt;
    }

    /// <summary>The profile a stored id names ("Uw2"), or null for an empty or unknown one.</summary>
    private static IUWGameProfile fParse(string psId)
    {
        if (string.IsNullOrEmpty(psId) || !Enum.TryParse(psId, true, out UWGame leGame))
            return null;

        return UWGameProfiles.Of(leGame);
    }
}

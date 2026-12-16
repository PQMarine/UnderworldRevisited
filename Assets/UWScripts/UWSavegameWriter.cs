using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// Writes a savegame into one of the four slots - from the options panel (see
/// UWGameUI, section "Options panel").
///
/// Until 2026-09-10 this ran via F9 in UWDebugTools, as a tool for relocating the character.
/// The core moved here from there and was extended by what a real save
/// needs: attributes, skills, experience, rune bag and the INVENTORY.
///
/// WHAT GOES IN
///
///   DESC           the typed-in name, raw ASCII text
///   PLAYER.DAT     position, heading, level, hunger, fatigue, clock, vitality, mana,
///                  poison, intoxication, active spells, quest flags, game variables, rune shelf,
///                  attributes, skills, experience, rune bag, inventory including contents
///   LEV.ARK        the levels (tiles and objects), map notes and automap
///
/// THE STATE OF THE WORLD goes in as well: DataImport.SaveMapData writes the tiles and
/// objects of all nine levels back via UWLevelWriter (since 2026-09-10). Creatures, door
/// states, locks and switches are carried from their components into the data first
/// (see UWWorldCapture.CaptureLevel).
///
/// INTO AN EMPTY SLOT the loaded savegame is copied first and then
/// overwritten - the same base as when saving into its own slot. Without a
/// loaded savegame there is no base - EXCEPT for a newly created character
/// (since 2026-09-11, see UWSavegameStore): then LEV.ARK from the data folder and the
/// PLAYER.DAT from character creation are the base, and the slot becomes the loaded state.
///
/// BACKUPS: the first write into a slot creates PLAYER.DAT.bak and
/// LEV.ARK.bak. The slots are the original game's savegames.
///
/// SINCE 2026-09-17 (P2 of the engine separation) this class only reads the camera and the
/// components into a snapshot; the files are written by UWSavegameStore.
///
/// SINCE 2026-12-15 (one save path for both games, step S1) SaveTo is the SKELETON of a save and the game's part an
/// IUWSaveVariant: the first game's is UWSaveVariantUw1, the second game's UWSaveVariantUw2 (step S2; UWWorldViewUw2.Save
/// and SaveTo until then). Save and SaveTo pick the running game's (Variant).
/// </summary>
public static class UWSavegameWriter
{
    /// <summary>Returns null on success, otherwise an error message.</summary>
    public static string Save(int piSlot, string psDescription)
    {
        string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

        return SaveTo(UWSavegameSlots.GetWriteSlotPath(lsRoot, piSlot), psDescription);
    }

    /// <summary>The same save into any folder (UWSmokeRun's scratch slots, 2026-11-28; the slots of the save list go
    /// through Save). Returns null on success, otherwise an error message.</summary>
    public static string SaveTo(string psTarget, string psDescription)
    {
        return SaveTo(Variant, psTarget, psDescription);
    }

    /// <summary>The running game's part of a save: the second game's while its world runs (UWGameRun), else the first's.</summary>
    public static IUWSaveVariant Variant => UWGameRun.IsSecondGameWorld ? (IUWSaveVariant)UWSaveVariantUw2.Instance : UWSaveVariantUw1.Instance;

    /// <summary>
    /// THE SKELETON OF A SAVE (one save path for both games, step S1, 2026-12-15; D89 (a), D90 (a)): the level loader,
    /// the game's part asked whether it can save, the place, the world captured into the data, the game's part writing
    /// the slot, the help's notes beside it, the log line. Null, or what failed.
    /// </summary>
    public static string SaveTo(IUWSaveVariant pIVariant, string psTarget, string psDescription)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader == null)
            return "No level loaded.";

        string lsError = pIVariant.CannotSave(lOLoader);

        if (lsError != null)
            return lsError;

        lsError = fPlace(lOLoader, out UWSavePlace lOPlace);

        if (lsError != null)
            return lsError;

        // Creatures, doors, locks and switches live in their components at runtime -
        // put them into the data first, then write (UWWorldCapture.CaptureLevel).
        lOLoader.CaptureWorld();

        lsError = pIVariant.Write(lOLoader, psTarget, psDescription, lOPlace);

        if (lsError != null)
            return lsError;

        // Our own file beside the original's (the help's notes), see UWHelpNotes.
        UWHelpNotes.SaveTo(psTarget);

        Debug.Log(string.Format("[Savegame] {0} \"{1}\" written: level {2}, tile {3}/{4}.",
            System.IO.Path.GetFileName(psTarget), psDescription, lOPlace.Level + 1, lOPlace.TileX, lOPlace.TileY));

        return null;
    }

    /// <summary>What a save says when no game runs to be saved: no motion, or the body switched off (noclip, D91 (a)).</summary>
    public const string NoGameMessage = "No game to save.";

    /// <summary>
    /// Where the player is saved: the level, and the motion's params block as PLAYER.DAT's words (0x54, 0x56 and 0x58 are
    /// its fine x, y and z, the heading its camera yaw - no rounding through the world and back); modern's place as the
    /// original accepts it. The words as the motion gives them - each game's part masks them as its record wants (the
    /// first game's UWSaveVariantUw1; the second's record takes them as they are). Null, or what failed.
    ///
    /// NO CAMERA'S PLACE ANY MORE (step S3, D91 (a), per user 2026-12-15 'Ablehnen wie UW2'): the motion exists whenever a
    /// world runs (UWPlayerMovement.UsesMotionCore); the first game's camera fallback, from the save's beginnings as a
    /// debug tool, was only reached in noclip, where the body is switched off and the free camera's place was saved.
    /// There the save now refuses in both games, as the second game's did.
    /// </summary>
    private static string fPlace(UWLevelLoader pOLoader, out UWSavePlace pOPlace)
    {
        pOPlace = new UWSavePlace { Level = pOLoader.CurrentLevelIndex };

        UWPlayerMovement lOMovement = UWScene.PlayerMovement;

        if (lOMovement == null || !lOMovement.UsesMotionCore)
            return NoGameMessage;

        int liX = lOMovement.Motion.Params.X;
        int liY = lOMovement.Motion.Params.Y;
        int liZ = lOMovement.Motion.Params.Z;

        // MODERN'S PLACE AS THE ORIGINAL ACCEPTS IT (per user 2026-11-11): the round body may stand where the
        // original's square box reaches into rock, and the original would load the player stuck there
        // (UWPlayerMotion.OriginalSpot). Only the file gets the nearest such place; the player stays.
        if (lOMovement.Motion.Modern && lOMovement.Motion.OriginalSpot(out int liSpotX, out int liSpotY, out int liSpotZ)
            && (liSpotX != (liX & 0xFFFF) || liSpotY != (liY & 0xFFFF)))
        {
            Debug.Log("[Savegame] Modern's place moved to the nearest one the original accepts.");
            liX = liSpotX;
            liY = liSpotY;
            liZ = liSpotZ;
        }

        pOPlace.X = liX;
        pOPlace.Y = liY;
        pOPlace.Z = liZ;
        pOPlace.Heading = lOMovement.Motion.CameraYaw;

        return null;
    }
}

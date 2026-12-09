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
/// (see UWWorldSync.Capture).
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
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader == null || lOLoader.UWDataImporter == null)
            return "No level loaded.";

        DataImport lOData = lOLoader.UWDataImporter;
        string lsTarget = psTarget;

        Camera lOCamera = Camera.main;

        if (lOCamera == null)
            return "No camera found.";

        Vector3 lOAt = lOCamera.transform.position;
        UWTilePos lOTile = lOLoader.WorldPositionToTile(lOAt);

        int liFineX = Mathf.Clamp(Mathf.RoundToInt(
            ((lOAt.x - UWUnits.TileCentreToWorldAxis(lOTile.X)) + UWWorldScale.TileHalfSize)
                * 256f / UWWorldScale.TileSize), 0, 255);

        int liFineY = Mathf.Clamp(Mathf.RoundToInt(
            ((lOAt.z - UWUnits.TileCentreToWorldAxis(lOTile.Y)) + UWWorldScale.TileHalfSize)
                * 256f / UWWorldScale.TileSize), 0, 255);

        // Eighths of a zpos step - and from the FLOOR below the character, not from the camera.
        int liZ = Mathf.Clamp(UWUnits.WorldHeightToOriginal(lOLoader.GetFloorHeightAt(lOAt)), 0, 1023);

        int liHeading = UWHeadings.DegreesToAngleUnits(lOCamera.transform.eulerAngles.y);

        // ON THE MOTION CORE (stage 3) the params block IS the position: PLAYER.DAT 0x54, 0x56
        // and 0x58 are its fine x, y and z, the heading its camera yaw - no rounding through
        // the world and back.
        UWPlayerMovement lOMovement = UWScene.PlayerMovement;

        if (lOMovement != null && lOMovement.UsesMotionCore)
        {
            int liX = lOMovement.Motion.Params.X;
            int liY = lOMovement.Motion.Params.Y;
            int liMotionZ = lOMovement.Motion.Params.Z;

            // MODERN'S PLACE AS THE ORIGINAL ACCEPTS IT (per user 2026-11-11): the round body may stand where the
            // original's square box reaches into rock, and the original would load the player stuck there
            // (UWPlayerMotion.OriginalSpot). Only the file gets the nearest such place; the player stays.
            if (lOMovement.Motion.Modern && lOMovement.Motion.OriginalSpot(out int liSpotX, out int liSpotY, out int liSpotZ)
                && (liSpotX != (liX & 0xFFFF) || liSpotY != (liY & 0xFFFF)))
            {
                Debug.Log("[Savegame] Modern's place moved to the nearest one the original accepts.");
                liX = liSpotX;
                liY = liSpotY;
                liMotionZ = liSpotZ;
            }

            lOTile = new UWTilePos((liX >> 8) & 0x3F, (liY >> 8) & 0x3F);
            liFineX = liX & 0xFF;
            liFineY = liY & 0xFF;
            liZ = liMotionZ & 0x3FF;
            liHeading = lOMovement.Motion.CameraYaw & 0xFFFF;
        }

        // Creatures, doors, locks and switches live in their components at runtime -
        // put them into the data first, then write (see UWWorldSync).
        UWWorldSync.Capture(lOLoader);

        // The files themselves are written engine-free (UWSavegameStore, since 2026-09-17).
        string lsError = UWSavegameStore.Write(lOData, lsTarget, new UWSavegameStore.Snapshot
        {
            LevelIndex = lOLoader.CurrentLevelIndex,
            PositionX = (lOTile.X << 8) | liFineX,
            PositionY = (lOTile.Y << 8) | liFineY,
            PositionZ = liZ,
            Heading = liHeading,
            Moment = fGetMoment(lOData)
        }, psDescription);

        if (lsError != null)
            return lsError;

        // Our own file beside the original's (the help's notes), see UWHelpNotes.
        UWHelpNotes.SaveTo(lsTarget);

        Debug.Log(string.Format("[Savegame] {0} \"{1}\" written: level {2}, tile {3}/{4}.",
            System.IO.Path.GetFileName(lsTarget), psDescription, lOLoader.CurrentLevelIndex + 1, lOTile.X, lOTile.Y));

        return null;
    }

    /// <summary>Everything besides the position that belongs in PLAYER.DAT: the core's gather (UWSavedStateUw1, phase E
    /// step E11a-0, moved there word for word) over the session's objects and what the scene's components hold.</summary>
    /// <summary>The save's moment for the first game's record (phase E step E11a-5): the session's vitals and inventory and
    /// what the scene's components hold - the shelf, the swim counter, the sound options, the critter clock.</summary>
    private static UWSavedStateUw1.Moment fGetMoment(DataImport pOData)
    {
        UWCharacter lOCharacter = UWScene.Character;

        if (lOCharacter == null)
            return null;

        UWGameUI lOUi = UWScene.GameUi;
        UWInventory lOInventory = UWScene.Inventory;
        UWPlayerTerrain lOTerrain = UWScene.PlayerTerrain;

        return new UWSavedStateUw1.Moment
        {
            Vitals = lOCharacter.Vitals,
            Inventory = lOInventory != null ? lOInventory.Model : null,
            Properties = pOData.CommonObjectProperties,
            Scene = new UWSavedStateUw1.SceneParts
            {
                Shelf = lOUi != null ? lOUi.Runes.SelectedRunes : null,
                SwimCounter = lOTerrain != null ? lOTerrain.SwimCounter : -1,
                SoundEnabled = UWSoundOptions.SoundEnabled,
                MusicEnabled = UWSoundOptions.MusicEnabled,
                CritterClock = UWScene.CritterClock.Clock
            }
        };
    }
}

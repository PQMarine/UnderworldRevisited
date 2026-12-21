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
///
/// SINCE 2026-12-20 (cleanup plan 2 G-f4a) THE SAVE IS THE SESSION'S (UWSessionSave): the place, the capture and both
/// games' writers run on the session, the two variants are gone. This side refuses in noclip, hands the options' sound
/// switches in, writes the help's notes beside the save and logs it.
/// </summary>
public static class UWSavegameWriter
{
    public static string Save(int piSlot, string psDescription)
    {
        string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

        return SaveTo(UWSavegameSlots.GetWriteSlotPath(lsRoot, piSlot), psDescription);
    }

    /// <summary>
    /// THE SAVE IS THE SESSION'S (cleanup plan 2 G-f4a, 2026-12-20): UWSessionSave writes it from the session - the place
    /// from the player's motion, the world captured, the game's writer - with the options' sound and music switches (the
    /// original's save keeps them); this side adds our own file beside the original's (the help's notes) and the log. The
    /// two save variants (UWSaveVariantUw1 and Uw2) read the loader and the scene's components until then.
    /// </summary>
    public static string SaveTo(string psTarget, string psDescription)
    {
        if (UWScene.LevelLoader == null)
            return UWSessionSave.NoLevelMessage;

        // NOCLIP REFUSES (step S3, D91 (a)): the body is switched off there, and the free camera's place is no place to save.
        if (UWScene.PlayerMovement == null)
            return NoGameMessage;

        UWGameSession lOSession = UWGameSession.Current;
        string lsError = UWSessionSave.Write(lOSession, psTarget, psDescription, UWSoundOptions.SoundEnabled, UWSoundOptions.MusicEnabled);

        if (lsError != null)
            return lsError;

        if (UWSessionSave.MovedModernSpot)
            Debug.Log("[Savegame] Modern's place moved to the nearest one the original accepts.");

        // Our own file beside the original's (the help's notes), see UWHelpNotes.
        UWHelpNotes.SaveTo(psTarget);

        UWPlayerMotion lOMotion = lOSession.PlayerState.Motion;

        Debug.Log(string.Format("[Savegame] {0} \"{1}\" written: level {2}, tile {3}/{4}.",
            System.IO.Path.GetFileName(psTarget), psDescription, lOSession.World.LevelIndex + 1, (lOMotion.Params.X >> 8) & 0x3F,
            (lOMotion.Params.Y >> 8) & 0x3F));

        return null;
    }

    /// <summary>What a save says when no game runs to be saved: no motion, or the body switched off (noclip, D91 (a)).</summary>
    public const string NoGameMessage = UWSessionSave.NoGameMessage;
}

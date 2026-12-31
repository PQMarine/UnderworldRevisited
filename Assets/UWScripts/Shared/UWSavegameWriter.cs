using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Writes a savegame into one of the four slots - from the options panel (see
    /// UWGameUI, section "Options panel").
    ///
    /// WHAT GOES IN
    ///
    ///   DESC           the typed-in name, raw ASCII text
    ///   PLAYER.DAT     position, heading, level, hunger, fatigue, clock, vitality, mana,
    ///                  poison, intoxication, active spells, quest flags, game variables, rune shelf,
    ///                  attributes, skills, experience, rune bag, inventory including contents
    ///   LEV.ARK        the levels (tiles and objects), map notes and automap
    ///
    /// THE STATE OF THE WORLD goes in as well: UWSaveCodec.SaveWorld writes the tiles and
    /// objects of all nine levels back via UWLevelWriter. Creatures, door
    /// states, locks and switches are carried from their components into the data first
    /// (see UWWorldCapture.CaptureLevel).
    ///
    /// INTO AN EMPTY SLOT the loaded savegame is copied first and then
    /// overwritten - the same base as when saving into its own slot. Without a
    /// loaded savegame there is no base - EXCEPT for a newly created character
    /// (see UWSavegameStore): then LEV.ARK from the data folder and the
    /// PLAYER.DAT from character creation are the base, and the slot becomes the loaded state.
    ///
    /// BACKUPS: the first write into a slot creates PLAYER.DAT.bak and
    /// LEV.ARK.bak. The slots are the original game's savegames.
    ///
    /// THE SAVE IS THE SESSION'S (UWSessionSave): the place, the capture and both
    /// games' writers run on the session. This side refuses in noclip, hands the options' sound
    /// switches in, writes the help's notes beside the save and logs it. The files are written by
    /// UWSavegameStore.
    /// </summary>
    public static class UWSavegameWriter
    {
        public static string Save(UWSceneObjects scene, int slot, string description)
        {
            string root = scene.Installation.SavegameRoot;

            return SaveTo(scene, UWSavegameSlots.GetWriteSlotPath(root, slot), description);
        }

        /// <summary>
        /// THE SAVE IS THE SESSION'S: UWSessionSave writes it from the session - the place
        /// from the player's motion, the world captured, the game's writer - with the options' sound and music switches (the
        /// original's save keeps them); this side adds our own file beside the original's (the help's notes) and the log.
        /// </summary>
        public static string SaveTo(UWSceneObjects scene, string target, string description)
        {
            if (scene.Level == null)
                return UWSessionSave.NoLevelMessage;

            // NOCLIP REFUSES (D91 (a)): the body is switched off there, and the free camera's place is no place to save.
            if (scene.PlayerMovement == null)
                return UWSessionSave.NoGameMessage;

            UWGameSession session = scene.Session;

            if (session == null)
                return UWSessionSave.NoGameMessage;

            string error = session.Save.Write(target, description, scene.SoundOptions.SoundEnabled, scene.SoundOptions.MusicEnabled,
                out bool movedModernSpot);

            if (error != null)
                return error;

            if (movedModernSpot)
                Debug.Log("[Savegame] Modern's place moved to the nearest one the original accepts.");

            // Our own file beside the original's (the help's notes), see UWHelpNotes.
            scene.Modern.CaptureForSave();
            scene.Game.Notes.SaveTo(target, session);

            UWPlayerMotion motion = session.PlayerState.Motion;

            Debug.Log(string.Format("[Savegame] {0} \"{1}\" written: level {2}, tile {3}/{4}.",
                System.IO.Path.GetFileName(target), description, session.World.LevelIndex + 1, (motion.Params.X >> 8) & 0x3F,
                (motion.Params.Y >> 8) & 0x3F));

            return null;
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE DEBUG TOOLS THE PLAYER HAS: noclip, the jump by coordinates, and a flash seen through noclip.
    /// </summary>
    internal sealed class UWSmokeDebugTools : UWSmokeStep
    {
        public UWSmokeDebugTools(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// NOCLIP LEAVES THE BODY WHERE IT WAS FOR THE CREATURES AND THE SOUNDS: the camera three tiles east of the body, then
        /// for ten frames the creatures' snapshot of the player, their view tile, the defender and the place the sounds are
        /// measured from must be the session's player's, which does not move. Back to the body's place, out of noclip.
        /// </summary>
        internal IEnumerator Noclip()
        {
            DebugFunctions debug = UnityEngine.Object.FindAnyObjectByType<DebugFunctions>();
            GameObject body = Scene.Player;
            UWWorld world = Scene.World;
            UWPlayerMotion motion = Scene.Session.PlayerState.Motion;

            if (debug == null || body == null || world == null || motion == null || debug.IsSpectating)
            {
                Skip("noclip", "no debug functions, body, world or motion core");
                yield break;
            }

            Vector3 bodyAt = body.transform.position;
            int x = motion.Params.X;
            int y = motion.Params.Y;
            string off = "";
            int frames = 0;

            debug.EnterSpectator(bodyAt + new Vector3(3f * UWWorldScale.TileSize, 0f, 0f));

            for (; frames < 10; frames++)
            {
                yield return null;

                ICreatureWorld creatures = Scene.Session.World.Creatures;
                CritterTarget seen = creatures.SnapshotPlayer();
                int coreX = (motion.TileX << 3) | ((motion.Params.X >> 5) & 7);
                int coreY = (motion.TileY << 3) | ((motion.Params.Y >> 5) & 7);
                Vector3 feetPoint = UWPlayerMovement.FeetPointOf(motion);

                if (motion.Params.X != x || motion.Params.Y != y)
                    off += " the core moved (frame " + frames + ")";

                if (!seen.Exists || seen.X != coreX || seen.Y != coreY || seen.TileX != motion.TileX || seen.TileY != motion.TileY)
                    off += " seen at " + seen.X + "/" + seen.Y + " (core " + coreX + "/" + coreY + ", frame " + frames + ")";

                UWTilePos view = creatures.ViewTile;

                if (view.X != motion.TileX || view.Y != motion.TileY)
                    off += " view tile " + view.X + "/" + view.Y;

                if (!creatures.TryGetPlayerAsDefender(out IUWAttackDefender defender, out int feet, out int _) || defender == null
                    || feet != motion.FeetZPos)
                    off += " no defender";

                if (!Scene.Audio.TryGetListenerPosition(out Vector3 heard) || Mathf.Abs(heard.x - feetPoint.x) > 0.01f || Mathf.Abs(heard.z - feetPoint.z) > 0.01f)
                    off += " heard from " + heard.x.ToString("0.0") + "/" + heard.z.ToString("0.0");

                if (off.Length > 0)
                    break;
            }

            // NO SAVE IN NOCLIP: with the body switched off the save refuses with the game's message and writes nothing.
            string noclipSlot = Path.Combine(Root, "NOCLIP");
            string noclipSave = UWSavegameWriter.SaveTo(Scene, noclipSlot, "noclip");
            int noclipFiles = Directory.Exists(noclipSlot) ? Directory.GetFiles(noclipSlot).Length : 0;
            string noclipText = "the save said \"" + (noclipSave ?? "nothing") + "\", " + noclipFiles + " file(s) written";

            if (noclipSave == UWSessionSave.NoGameMessage && noclipFiles == 0)
                Ok("noclip save", noclipText);
            else
                Fail("noclip save", noclipText);

            debug.EnterSpectator(bodyAt);
            debug.LeaveSpectator();

            for (int wait = 0; wait < 5; wait++)
                yield return null;

            if (!body.activeInHierarchy)
                off += " the body not back";

            string text = frames + " frames with the camera three tiles away: the creatures saw the player, the defender and the"
                + " sounds' place at the core's tile " + motion.TileX + "/" + motion.TileY;

            if (off.Length > 0)
                Fail("noclip", text + "; WRONG:" + off);
            else
                Ok("noclip", text);
        }

        /// <summary>
        /// THE DEBUG JUMP HARMS NOBODY (UWDebugTools.Jump): to levels that are not there nothing happens; into a solid tile
        /// noclip goes on and the player lives on. With the debug keys on by the keys, as a player does it (JumpByKeys: the line,
        /// Enter): the keys must be the tab's while it stands and the noclip camera's after it, a second jump out of noclip
        /// takes the camera along, and N ends noclip there. Back to the body's place.
        /// </summary>
        internal IEnumerator DebugJump()
        {
            DebugFunctions debug = UnityEngine.Object.FindAnyObjectByType<DebugFunctions>();
            UWDebugTools tools = Scene.DebugTools;
            GameObject body = Scene.Player;
            UWPlayerMotion motion = Scene.Session.PlayerState.Motion;
            UWSessionWorld world = Scene.Session.World;

            if (debug == null || tools == null || body == null || motion == null || world.CurrentLevel == null || debug.IsSpectating)
            {
                Skip("debug jump", "no debug tools, body, motion core or level");
                yield break;
            }

            Vector3 bodyAt = body.transform.position;
            int levelBefore = world.CurrentLevel.LevelNumber;
            int xBefore = motion.TileX;
            int yBefore = motion.TileY;
            string off = "";

            List<int> absent = new List<int> { 0, world.Levels.Count + 1 };
            int gap = world.Levels.IndexOf(null);

            if (gap >= 0)
                absent.Add(gap + 1);

            foreach (int level in absent)
            {
                tools.Jump(level + ",1,1");
                yield return null;

                if (debug.IsSpectating || world.CurrentLevel.LevelNumber != levelBefore || motion.TileX != xBefore || motion.TileY != yBefore)
                    off += " level " + level + " did something";
            }

            int solidX = -1;
            int solidY = -1;

            for (int at = 0; at < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis && solidX < 0; at++)
            {
                UWTile tile = world.CurrentLevel.GetTile(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);

                if (tile != null && tile.TileType == UWTile.TileTypeEnum.solid)
                {
                    solidX = at % UWWorldScale.TilesPerAxis;
                    solidY = at / UWWorldScale.TilesPerAxis;
                }
            }

            if (solidX < 0)
            {
                Skip("debug jump", "no solid tile on this level");
                yield break;
            }

            int vitality = Scene.Session.PlayerState.Vitals.CurrentHP;

            bool byKeys = Scene.Settings.DebugKeys;
            List<string> wrong = new List<string>();

            if (byKeys)
                yield return JumpByKeys(debug, tools, solidX + "," + solidY, wrong);
            else
                tools.Jump(solidX + "," + solidY);

            for (int wait = 0; wait < 60; wait++)
                yield return null;

            if (!debug.IsSpectating)
                off += " no noclip";

            if (byKeys && debug.IsSpectating)
            {
                Transform camera = Scene.SpectatorCamera.transform;
                Vector3 cameraAt = camera.position;

                UnityEngine.InputSystem.InputSystem.QueueStateEvent(Keyboard.Device(), new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));

                for (int wait = 0; wait < 20; wait++)
                    yield return null;

                UnityEngine.InputSystem.InputSystem.QueueStateEvent(Keyboard.Device(), new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
                yield return null;

                if ((camera.position - cameraAt).magnitude < 1f)
                    wrong.Add("W does not move the noclip camera");

                // Out of noclip into a room: the camera goes along, and N puts the body there.
                yield return JumpByKeys(debug, tools, xBefore + "," + yBefore, wrong);

                if (UWUnits.WorldAxisToTile(camera.position.x) != xBefore || UWUnits.WorldAxisToTile(camera.position.z) != yBefore)
                    wrong.Add("the camera did not come along to " + xBefore + "/" + yBefore);

                yield return Keyboard.Press(UnityEngine.InputSystem.Key.N);

                if (debug.IsSpectating || !body.activeInHierarchy)
                    wrong.Add("N does not end noclip");
                else if (motion.TileX != xBefore || motion.TileY != yBefore)
                    wrong.Add("N put the body at " + motion.TileX + "/" + motion.TileY);
            }

            foreach (string line in wrong)
                off += " " + line + ";";

            if (Scene.Session.PlayerState.Vitals.CurrentHP < vitality)
                off += " the vitality went from " + vitality + " to " + Scene.Session.PlayerState.Vitals.CurrentHP;

            debug.EnterSpectator(bodyAt);
            debug.LeaveSpectator();

            for (int wait = 0; wait < 5; wait++)
                yield return null;

            if (!body.activeInHierarchy || motion.TileX != xBefore || motion.TileY != yBefore)
                off += " the body not back, at " + motion.TileX + "/" + motion.TileY;

            string text = "levels " + string.Join(", ", absent) + " did nothing, into the rock at " + solidX + "/" + solidY + " with noclip"
                + (byKeys ? " by the keys, W flew, a second jump and N out of it" : " (the debug keys are off)") + ", vitality "
                + vitality + ", back at " + xBefore + "/" + yBefore;

            if (off.Length > 0)
                Fail("debug jump", text + "; WRONG:" + off);
            else
                Ok("debug jump", text);
        }

        /// <summary>One debug jump by the keys: what Shift+F7 calls (UWHotkeyPort reads that key off the first keyboard, not off
        /// the run's own), the line typed, Enter. N on the way must not touch noclip.</summary>
        private IEnumerator JumpByKeys(DebugFunctions debug, UWDebugTools tools, string to, List<string> wrong)
        {
            bool spectating = debug.IsSpectating;

            // The line listens to the keyboard that is current when it opens (UWTextEntry.Begin).
            Keyboard.Device();
            tools.ToggleJump();

            for (int wait = 0; wait < 4; wait++)
                yield return null;

            if (!tools.IsOpen)
            {
                wrong.Add("the tools did not stay open for " + to);
                yield break;
            }

            if (!Scene.Input.IsTextEntryActive)
                wrong.Add("the keys are not the jump line's for " + to);

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.N);

            if (debug.IsSpectating != spectating)
                wrong.Add("N in the jump line switched noclip for " + to);

            // The run's N brings no text event, so the line reads the key itself (UWTypedKeys): away with it.
            yield return Keyboard.Press(UnityEngine.InputSystem.Key.Backspace);
            yield return Keyboard.Type(to);

            if (tools.JumpText != to)
                wrong.Add("the line holds \"" + tools.JumpText + "\" for " + to);

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.Enter);

            for (int wait = 0; wait < 4; wait++)
                yield return null;

            if (tools.IsOpen)
            {
                wrong.Add("Enter did not jump to " + to);
                tools.Close();
            }

            if (Scene.Input.IsTextEntryActive)
                wrong.Add("the keys stay locked after the jump to " + to);
        }

        /// <summary>
        /// A FLASH THROUGH NOCLIP: in the first game a hit's red flash caught by noclip must not stay on the screen after it
        /// (the UI's coroutine that steps the black must not die with the body's object): a flash of half a second, noclip for
        /// ten frames inside it, then the flash must end within three seconds.
        /// </summary>
        internal IEnumerator FlashThroughNoclip()
        {
            DebugFunctions debug = UnityEngine.Object.FindAnyObjectByType<DebugFunctions>();
            UWSessionBlack black = Scene.Session.Black;
            GameObject body = Scene.Player;

            // A black or flash left from the step before ends first.
            for (int wait = 0; wait < 180 && black != null && black.IsActive; wait++)
                yield return null;

            string missing = debug == null ? "no debug functions" : black == null ? "no view black" : body == null ? "no body"
                : debug.IsSpectating ? "noclip is on" : black.IsActive ? "a black still runs" : null;

            if (missing != null)
            {
                Skip("flash through noclip", missing);
                yield break;
            }

            black.Flash(0xA8, 0.5f);

            if (!black.IsActive)
            {
                Skip("flash through noclip", "the flash was refused");
                yield break;
            }

            yield return null;

            Vector3 bodyAt = body.transform.position;

            debug.EnterSpectator(bodyAt + new Vector3(3f * UWWorldScale.TileSize, 0f, 0f));

            for (int frame = 0; frame < 10; frame++)
                yield return null;

            debug.EnterSpectator(bodyAt);
            debug.LeaveSpectator();

            float from = Time.realtimeSinceStartup;
            float waited = 0f;

            while (black.IsActive && waited < 3f)
            {
                yield return null;

                waited = Time.realtimeSinceStartup - from;
            }

            if (black.IsActive)
                Fail("flash through noclip", "the flash still runs three seconds after noclip ended (alpha " + black.Alpha.ToString("0.00") + ")");
            else
                Ok("flash through noclip", "the flash ended " + waited.ToString("0.00") + " s after noclip ended");
        }
    }
}

using System.Collections;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// WHAT HOLDS IN EVERY FRAME: measured beside all the other steps and told at the end - what the rules see of the player against
    /// the motion core's own state, the pitch, the body, the first game's character, the player's record.
    /// </summary>
    internal sealed class UWSmokeFrames : UWSmokeStep
    {
        public UWSmokeFrames(UWSmokeRun run) : base(run)
        {
        }

        private bool _eyeStop;

        /// <summary>Index 0 the original's motion (Original and Smooth), 1 the modern motor.</summary>
        private readonly int[] _eyeFrames = new int[2];

        private readonly int[] _eyeTileDiffers = new int[2];

        private readonly int[] _eyeCellDiffers = new int[2];

        private readonly int[] _eyeCellMost = new int[2];

        private readonly int[] _eyeFeetDiffers = new int[2];

        private readonly int[] _eyeFeetMost = new int[2];

        private readonly int[] _eyeOctantDiffers = new int[2];

        private readonly int[] _eyeYawMost = new int[2];

        /// <summary>Frames in which the body's drawn yaw (its transform's) was not the core's, and the most it was off.</summary>
        private readonly int[] _eyeDrawnDiffers = new int[2];

        private readonly int[] _eyeDrawnMost = new int[2];

        private int _pitchFrames;

        private int _pitchMost;

        private int _pitchParts;

        private int _pitchKinds;

        private string _pitchFirst;

        private string _eyeFirst;

        /// <summary>The largest flat distance between the eye and the core's place, in fine units (256 a tile).</summary>
        private readonly float[] _eyeApartMost = new float[2];

        /// <summary>The most the avatar's place (GetEyePosition) was off the core's on an axis, in fine units.</summary>
        private readonly float[] _eyePlaceMost = new float[2];

        /// <summary>Frames in which the cell differed while the core's place was the last frame's.</summary>
        private readonly int[] _eyeCellDiffersStanding = new int[2];

        /// <summary>Frames in which the culling's centre (UWWorldEdit.PlayerTile) was not the core's tile.</summary>
        private readonly int[] _eyeCullDiffers = new int[2];

        /// <summary>Frames in which the vitals' host's tile column (IUWVitalsHost.PlayerTileX, the Academy's mana) was not the core's.</summary>
        private readonly int[] _eyeManaColumnDiffers = new int[2];

        /// <summary>A measure: frames in which the tile under the camera was not the core's.</summary>
        private readonly int[] _eyeCameraTileDiffers = new int[2];

        private float _eyeLastFineX = float.NaN;

        private float _eyeLastFineY = float.NaN;

        /// <summary>
        /// WHAT THE RULES SEE OF THE EYE: the rules ask IUWPlayerAvatar, which reads the camera - the view, which glides
        /// between the motion's steps and carries the bob, the swimming view and the shake. The core's own state is the
        /// motion's params (PLAYER.DAT's position) and its camera yaw. At the end of every frame with a body and a running
        /// game: the tile and the eighth cell under the eye against the params', the feet's zpos against the params', the
        /// view's yaw against the motion's.
        /// </summary>
        internal IEnumerator EyeMeasure()
        {
            WaitForEndOfFrame end = new WaitForEndOfFrame();

            while (!_eyeStop)
            {
                yield return end;

                IUWWorld world = Scene.World != null ? Scene.Session.World.OwnWorld : null;
                UWPlayerMovement movement = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;

                SessionPlayerFrame(movement);
                AvatarFrame(world);
                FirstGameCharacterFrame();

                if (world == null || movement == null || !movement.UsesMotionCore || Scene.Holds.IsHeld || !world.Player.HasBody)
                    continue;

                UWPlayerMotion motion = movement.Motion;
                UWSpot floor = world.Player.FloorSpot;
                UWSpot feetSpot = world.Player.FeetSpot;
                int kind = motion.Modern ? 1 : 0;
                int coreX = ((motion.TileX << 3) + ((motion.Params.X >> 5) & 7));
                int coreY = ((motion.TileY << 3) + ((motion.Params.Y >> 5) & 7));
                int cell = Mathf.Max(Mathf.Max(Mathf.Abs(floor.EighthsX - coreX), Mathf.Abs(floor.EighthsY - coreY)),
                    Mathf.Max(Mathf.Abs(feetSpot.EighthsX - coreX), Mathf.Abs(feetSpot.EighthsY - coreY)));
                int feet = Mathf.Abs(feetSpot.ZPos - motion.FeetZPos);
                int viewYaw = UWHeadings.DegreesToAngleUnits(world.Player.ViewYawDegrees);
                int yaw = Mathf.Abs((short)(viewYaw - motion.CameraYaw));
                bool tile = floor.Tile.X != motion.TileX || floor.Tile.Y != motion.TileY
                    || feetSpot.Tile.X != motion.TileX || feetSpot.Tile.Y != motion.TileY;

                // The place the summons measure from, in the core's fine units.
                world.Player.GetEyePosition(out float placeX, out float placeZ);

                float placeOff = Mathf.Max(
                    Mathf.Abs(((placeX + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit) - motion.FineX),
                    Mathf.Abs(((placeZ + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit) - motion.FineY));

                _eyePlaceMost[kind] = Mathf.Max(_eyePlaceMost[kind], placeOff);

                // The eye's place in the core's fine units (the inverse of UWPlayerMovement.FineToWorld).
                Vector3 eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
                float eyeFineX = (eye.x + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit;
                float eyeFineY = (eye.z + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit;
                float apart = Mathf.Sqrt(((eyeFineX - motion.FineX) * (eyeFineX - motion.FineX))
                    + ((eyeFineY - motion.FineY) * (eyeFineY - motion.FineY)));
                bool standing = motion.FineX == _eyeLastFineX && motion.FineY == _eyeLastFineY;

                _eyeLastFineX = motion.FineX;
                _eyeLastFineY = motion.FineY;
                _eyeApartMost[kind] = Mathf.Max(_eyeApartMost[kind], apart);

                if (cell != 0 && standing)
                    _eyeCellDiffersStanding[kind]++;

                _eyeFrames[kind]++;

                if (tile)
                    _eyeTileDiffers[kind]++;

                // The culling's centre is the core's tile; beside it what the camera's tile would have been.
                UWTilePos centre = Scene.Session.World.PlayerTile();
                UWTilePos cameraTile = TileOf(eye);

                if (centre.X != motion.TileX || centre.Y != motion.TileY)
                    _eyeCullDiffers[kind]++;

                if (cameraTile.X != motion.TileX || cameraTile.Y != motion.TileY)
                    _eyeCameraTileDiffers[kind]++;

                // The mana's column is the core's too: the host of the game's vitals.
                IUWVitalsHost vitalsHost = Scene.Session.PlayerState.Host;

                if (vitalsHost != null && vitalsHost.PlayerTileX != motion.TileX)
                    _eyeManaColumnDiffers[kind]++;

                if (cell != 0)
                    _eyeCellDiffers[kind]++;

                _eyeCellMost[kind] = Mathf.Max(_eyeCellMost[kind], cell);

                if (feet != 0)
                    _eyeFeetDiffers[kind]++;

                _eyeFeetMost[kind] = Mathf.Max(_eyeFeetMost[kind], feet);

                if (((viewYaw >> 13) & 7) != ((motion.CameraYaw >> 13) & 7))
                    _eyeOctantDiffers[kind]++;

                _eyeYawMost[kind] = Mathf.Max(_eyeYawMost[kind], yaw);

                // THE DRAWN HEADING: the body's transform is turned from the core's yaw and by nobody else.
                int drawn = Mathf.Abs((short)(UWHeadings.DegreesToAngleUnits(movement.transform.eulerAngles.y) - motion.CameraYaw));

                if (drawn != 0)
                    _eyeDrawnDiffers[kind]++;

                _eyeDrawnMost[kind] = Mathf.Max(_eyeDrawnMost[kind], drawn);
                PitchFrame();

                if (_eyeFirst == null && (tile || cell != 0 || feet != 0 || yaw != 0 || placeOff != 0f))
                    _eyeFirst = "the avatar over eighth " + floor.EighthsX + "/" + floor.EighthsY + " with the feet over " + feetSpot.EighthsX + "/"
                        + feetSpot.EighthsY + " at zpos " + feetSpot.ZPos + " and yaw " + viewYaw + " against " + motion.CameraYaw
                        + ", the core on " + coreX + "/" + coreY + " at " + motion.FeetZPos + (motion.Modern ? " (modern motor)" : "")
                        + ", fine " + eyeFineX.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "/"
                        + eyeFineY.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " against "
                        + motion.FineX.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "/"
                        + motion.FineY.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + (standing ? ", standing" : ", moving")
                        + EyeRig(movement);
            }
        }

        /// <summary>
        /// THE CAMERA'S PITCH AS THE RULES READ IT against the look's own (UWSessionPlayer.ViewPitch; a measure): the throw
        /// takes the camera's pitch in the original's units and of it the 0x300th part, the modern scheme's attack kind the
        /// camera's pitch against a threshold. The camera carries the shake and the swimmer's view on top of the look's pitch.
        /// </summary>
        private void PitchFrame()
        {
            Camera camera = Camera.main;

            if (camera == null)
                return;

            int look = Scene.Session.PlayerState.ViewPitch;
            int cameraPitch = CameraPitch(camera.transform);
            bool part = (look / 0x300) != (cameraPitch / 0x300);
            bool kind = UWPlayerAttackState.KindOfPitch(look * 360f / UWWorldScale.FullCircleUnits)
                != UWPlayerAttackState.KindOfPitch(-Mathf.DeltaAngle(0f, camera.transform.eulerAngles.x));

            _pitchFrames++;
            _pitchMost = Mathf.Max(_pitchMost, Mathf.Abs(look - cameraPitch));

            if (part)
                _pitchParts++;

            if (kind)
                _pitchKinds++;

            if (_pitchFirst == null && (part || kind))
                _pitchFirst = "frame " + _pitchFrames + ": the look's " + look + ", the camera's " + cameraPitch;
        }

        internal void PitchReport()
        {
            Ok("view pitch", "measure only: in " + _pitchFrames + " frames the camera's pitch as the throw reads it was at most " + _pitchMost
                + " units off the look's own; the throw's part differed in " + _pitchParts + ", the attack kind by the view in " + _pitchKinds
                + (_pitchFirst != null ? " (first: " + _pitchFirst + ")" : ""));
        }

        /// <summary>
        /// THE RULES' AVATAR IS THE SESSION'S: in every frame of a running world the world's Player is the core's avatar of the
        /// CURRENT session - the world lives as long as the scene, the session changes under it at a load - it has a body
        /// exactly when the session's player has a motion core, and its vitals and inventory are the session's player's. What
        /// the avatar answers of the place and the heading is checked against the core by 'eye and core'.
        /// </summary>
        private void AvatarFrame(IUWWorld world)
        {
            if (world == null || !Scene.Game.IsWorldRunning)
                return;

            IUWPlayerAvatar player = world.Player;
            UWSessionAvatar avatar = player as UWSessionAvatar;
            UWSessionPlayer state = Scene.Session.PlayerState;
            string off = "";

            if (avatar == null)
                off += " not the core's avatar";
            else if (!ReferenceEquals(avatar.Session, Scene.Session))
                off += " another session's";

            if (player.HasBody != (state.Motion != null))
                off += " body";

            if (!ReferenceEquals(player.Vitals, state.Vitals))
                off += " vitals";

            if (!ReferenceEquals(player.Inventory, state.Inventory))
                off += " inventory";

            _avatarFrames++;

            if (!player.HasBody)
                _avatarNoBody++;
            else
            {
                if (player.IsSwimming)
                    _avatarSwimming++;

                if (!player.IsOnGround)
                    _avatarOffGround++;
            }

            if (off.Length == 0)
                return;

            _avatarOff++;

            if (_avatarFirst == null)
                _avatarFirst = "frame " + _avatarFrames + ":" + off;
        }

        /// <summary>
        /// THE FIRST GAME'S CHARACTER IS NOT IN THE SECOND GAME'S WORLD: in every frame of a running world of the second game
        /// the scene holds no UWCharacter - but for the frame a scene starts in, at whose end the front end's Destroy takes effect
        /// (UWFrontEndUw2.RemoveFirstGameCharacter). In the first game it is there in every frame. AND THE MODERN WINDOWS'
        /// SESSION IS THE RUNNING GAME'S HOST: in the second game the first game's host is the session in no frame but the one
        /// a scene starts in, before the screen is there (UWGameScreenUw2.Init); in the first game in every frame.
        /// </summary>
        private void FirstGameCharacterFrame()
        {
            if (!Scene.Game.IsWorldRunning)
                return;

            GameObject level = Scene.LevelObject;

            if (!ReferenceEquals(level, _characterScene))
            {
                _characterScene = level;
                _characterScenes++;
            }

            _characterFrames++;

            if (UnityEngine.Object.FindAnyObjectByType<UWCharacter>(FindObjectsInactive.Include) != null)
                _characterThere++;

            if (Modern.Session is UWModernSession session && session.Game is UWModernGameUw1)
                _characterHost++;
        }

        internal void FirstGameCharacterReport()
        {
            string text = _characterFrames + " frames of a running world in " + _characterScenes + " scenes: the first game's character was in the scene in "
                + _characterThere + "; the modern windows' session was the first game's host in " + _characterHost;
            bool right = IsUw2 ? _characterThere <= _characterScenes && _characterHost <= _characterScenes
                : _characterThere == _characterFrames && _characterHost == _characterFrames;

            if (_characterFrames > 0 && right)
                Ok("first game's character", text);
            else
                Fail("first game's character", text + (IsUw2 ? " - more than the one frame a scene starts in" : " - not in every frame"));
        }

        private GameObject _characterScene;

        private int _characterScenes;

        private int _characterFrames;

        private int _characterThere;

        private int _characterHost;

        private int _avatarFrames;

        private int _avatarOff;

        private int _avatarNoBody;

        private int _avatarSwimming;

        private int _avatarOffGround;

        private string _avatarFirst;

        internal void AvatarReport()
        {
            string text = _avatarFrames + " frames of a running world: in " + _avatarOff + " the world's player was not the current session's core avatar"
                + (_avatarFirst != null ? " (first: " + _avatarFirst + ")" : "") + "; without a body in " + _avatarNoBody + ", swimming in "
                + _avatarSwimming + ", off the ground in " + _avatarOffGround;

            if (_avatarFrames > 0 && _avatarOff == 0 && _avatarNoBody < _avatarFrames)
                Ok("core avatar", text);
            else
                Fail("core avatar", text);
        }

        /// <summary>
        /// THE SESSION'S PLAYER: in every frame of a running world the session holds the very objects the scene's components
        /// run - the vitals with the worn status, the inventory, the motion core and the light - and its light's rule level is
        /// the lighting's. The second game's session controller reads the session's inventory itself; here it must listen to
        /// it once its screen has followed the record (the frame of a load, before the screen's update, is not counted: a
        /// reference kept there stands apart for that frame).
        /// </summary>
        private void SessionPlayerFrame(UWPlayerMovement movement)
        {
            if (!Scene.Game.IsWorldRunning)
                return;

            UWSessionPlayer state = Scene.Session.PlayerState;
            UWInventory inventory = Scene.Inventory;
            UWLighting lighting = Scene.Lighting;
            // The vitals and the status are the session's own: its policy's vitals and its host's status.
            UWPlayerVitals vitals = state.Policy != null ? state.Policy.Vitals : null;
            UWArmourProtection.Status status = state.Host != null && vitals != null ? state.Host.Status : null;
            UWSessionController controller = Scene.Controller;
            bool followed = !IsUw2 || controller.FollowedRecord == state.Record.FileUw2;
            UWInventoryModel carried = !IsUw2 ? (inventory != null ? inventory.Model : null)
                : followed ? controller.ListenedInventory : state.Inventory;
            string off = "";

            if (!ReferenceEquals(state.Vitals, vitals))
                off += " vitals";

            if (!ReferenceEquals(state.Status, status))
                off += " status";

            // The host the component runs is the session's player's, its status the one above.
            if (status != null && (state.Host == null || !ReferenceEquals(state.Host.Status, status)))
                off += " host";

            if (!ReferenceEquals(state.Inventory, carried))
                off += " inventory";

            // Without the player object (noclip) there is no movement to compare with.
            if (movement != null && !ReferenceEquals(state.Motion, movement.Motion))
                off += " motion";

            if (lighting != null && (!ReferenceEquals(state.Light, lighting.PlayerLight)))
                off += " light";

            // THE LIGHT AS THE PLAYER'S STATUS: the light holds the status's brightness and the active spells'
            // Roaming Sight in every frame, whoever made them anew.
            if (state.Light != null && status != null && state.Light.MagicBrightness != status.Brightness)
                off += " light-status";

            if (state.Light != null && vitals != null && state.Light.RoamingSight != vitals.Spells.HasRoamingSight)
                off += " light-roaming";

            // The view's pitch is the look's own.
            UWPlayerLook look = movement != null ? movement.GetComponent<UWPlayerLook>() : null;

            if (look != null && state.ViewPitch != UWPlayerLook.PitchToOriginal(look.Pitch))
                off += " pitch";

            _stateFrames++;

            if (state.Vitals != null && state.Inventory != null && state.Motion != null && state.Light != null)
                _stateWhole++;

            if (off.Length == 0)
                return;

            _stateOff++;

            if (_stateFirst == null)
                _stateFirst = "frame " + _stateFrames + ":" + off;
        }

        private int _stateFrames;

        private int _stateWhole;

        private int _stateOff;

        private string _stateFirst;

        internal void SessionPlayerReport()
        {
            UWSessionPlayer state = Scene.Session.PlayerState;
            string text = _stateFrames + " frames of a running world, in " + _stateWhole + " the session's player had vitals, inventory, motion and light; "
                + "in " + _stateOff + " one of them or the view's pitch was not the scene's" + (_stateFirst != null ? " (first: " + _stateFirst + ")" : "")
                + "; the light's rule level now " + (state.Light != null ? state.Light.RuleLevel.ToString() : "none");

            if (_stateFrames > 0 && _stateOff == 0 && _stateWhole > 0)
                Ok("session player", text);
            else
                Fail("session player", text);
        }

        /// <summary>Where the camera hangs, for the first differing frame's text: its parent, its local place and the body's
        /// transform in the core's fine units.</summary>
        private static string EyeRig(UWPlayerMovement movement)
        {
            Camera camera = Camera.main;

            if (camera == null)
                return "";

            Transform eye = camera.transform;
            Vector3 body = movement.transform.position;
            System.Globalization.CultureInfo plain = System.Globalization.CultureInfo.InvariantCulture;

            return "; the camera '" + camera.name + "' under '" + (eye.parent != null ? eye.parent.name : "nothing") + "' at local "
                + eye.localPosition.x.ToString("F3", plain) + "/" + eye.localPosition.y.ToString("F3", plain) + "/"
                + eye.localPosition.z.ToString("F3", plain) + ", the body's transform at fine "
                + ((body.x + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit).ToString("F3", plain) + "/"
                + ((body.z + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit).ToString("F3", plain);
        }

        /// <summary>
        /// A CHECK: the avatar's place and heading are the motion core's in every frame. The camera hangs 8 fine units beside
        /// the body, the view's offset (UWPlayerTerrain), so the eighth cell read from the camera can differ by one from the
        /// core's.
        /// </summary>
        internal void EyeReport()
        {
            _eyeStop = true;

            string text = "";
            bool same = true;
            int frames = 0;

            for (int kind = 0; kind < 2; kind++)
            {
                if (_eyeFrames[kind] == 0)
                    continue;

                frames += _eyeFrames[kind];
                same &= _eyeTileDiffers[kind] == 0 && _eyeCellDiffers[kind] == 0 && _eyeFeetDiffers[kind] == 0 && _eyeYawMost[kind] == 0
                    && _eyePlaceMost[kind] == 0f && _eyeCullDiffers[kind] == 0 && _eyeManaColumnDiffers[kind] == 0;

                // The drawn heading: a check on the modern motor; the original motion's even picture draws between two steps.
                same &= kind == 0 || _eyeDrawnDiffers[kind] == 0;

                text += (text.Length > 0 ? "; " : "") + (kind == 1 ? "modern motor" : "original motion") + ", " + _eyeFrames[kind]
                    + " frames: the avatar's tile is not the core's in " + _eyeTileDiffers[kind] + ", its eighth cell in " + _eyeCellDiffers[kind]
                    + " (at most " + _eyeCellMost[kind] + " eighths; " + _eyeCellDiffersStanding[kind] + " of them standing), the feet's zpos in "
                    + _eyeFeetDiffers[kind] + " (at most " + _eyeFeetMost[kind] + "), the yaw at most " + _eyeYawMost[kind]
                    + " units off, the place at most " + _eyePlaceMost[kind].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)
                    + " fine units; the camera hangs at most " + _eyeApartMost[kind].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)
                    + " fine units beside the core's place; the body's drawn yaw is not the core's in " + _eyeDrawnDiffers[kind] + " (at most "
                    + _eyeDrawnMost[kind] + " units); the culling's centre is not the core's tile in " + _eyeCullDiffers[kind]
                    + ", the mana's column not the core's in " + _eyeManaColumnDiffers[kind] + " (MEASURE: the tile under the camera in " + _eyeCameraTileDiffers[kind] + ")";
            }

            if (frames == 0)
                Fail("eye and core", "no frame with a body and a motion core was compared");
            else if (same)
                Ok("eye and core", text);
            else
                Fail("eye and core", text + (_eyeFirst != null ? "; first: " + _eyeFirst : ""));
        }
    }
}

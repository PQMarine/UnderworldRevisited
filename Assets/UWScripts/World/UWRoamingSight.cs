using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Roaming Sight (spell class 11, minor class 7 when cast, effect slot 1): the view
    /// detaches from the body and travels across the level while the figure stays put.
    ///
    /// BELONGS TO THE EFFECT, NOT TO THE CASTING. The view is set up and ended from
    /// the player's active-spell pass (ApplyActiveSpells), and ALL endings converge there: expiry,
    /// clicking the icon away, sleep and loading a saved game.
    ///
    /// ONE EXCEPTION, THE ORIGINAL'S BUG (xt_spells, UnderworldExhumed SPELLS.C): cast with all
    /// three slots taken, the view detaches all the same with no spell in the bar (Begin with
    /// withoutSpell). No expiry and no icon ends it then; the original's GameInputMode 8 locks the
    /// view window, the inventory, the runes, the options and saving, as ours does while the view
    /// roams. THE WAYS OUT, the original's: a death without a silver tree (real_death runs
    /// reset_game, which reattaches the eye, and the start menu follows) or quitting the program - in
    /// ours the death's main menu loads or starts anew, which rebuilds the scene. A resurrection at
    /// the silver tree clears the spells but not the view in the original; in ours a resurrection on
    /// another level ends it with the level change (one on the same level was not tried). OURS ADDS
    /// Escape in the modern scheme, as for the spell (below).
    ///
    /// THE FIGURE STANDS STILL, gravity included - that is how the original does it, suppressing its entire
    /// movement calculation meanwhile. Whoever casts the spell mid-jump hangs in
    /// the air and only continues falling at the end.
    ///
    /// BOTH GAMES: the second game's xt_spells case 7 is the first game's - home_cam(0)
    /// at 0x458 with the pitch -0x400, move_cam's same steps and clamp, attach_eye(-1), GameInputMode + 8, and
    /// dispel_spell reattaching the eye - so UWVitalsUw2 drives this component as UWCharacter does on the first game.
    /// Both games start it through Start with their pointer cell (PointerCell; null asks
    /// the first game's UWGameUI); the spell ends on the session's vitals.
    /// </summary>
    public sealed class UWRoamingSight : UWSceneBehaviour
    {
        /// <summary>How high the view rises. The reference sets 0x458 = 1112 original units,
        /// so 278 in our units.
        ///
        /// THAT IS ABOVE THE CEILING (256), and that is correct: the ceiling quad is built with
        /// a downward-pointing normal, and both dungeon shaders discard back faces. From
        /// above, the ceiling is therefore invisible and the view looks down into the rooms. The
        /// only condition: if someone switches the shaders to double-sided drawing, the
        /// view abruptly becomes one single ceiling surface.</summary>
        [SerializeField]
        [Tooltip("Height of the detached view in world units. Original 0x458 divided by four.")]
        private float _height = 278f;

        /// <summary>The view points slightly downwards. The reference sets -1024 in its
        /// angle measure, which is 5.625 degrees - negative there because its coordinate system pitches
        /// the other way round (see UWViewpoint.PitchToDegrees).</summary>
        [SerializeField]
        [Tooltip("Downward pitch angle in degrees. Original -1024, i.e. 5.625 degrees.")]
        private float _pitchDegrees = 5.625f;

        /// <summary>
        /// How fast the view turns and travels.
        ///
        /// CONVERTED, NOT GUESSED: the reference turns per tick by 0x400 = 1024 heading units
        /// (5.625 degrees) and travels about 128 original units (32 world units, half a
        /// tile). Its tick is 0.097659 seconds, i.e. 10.24 ticks per second - giving 57.6 degrees
        /// and 327.68 world units per second.
        ///
        /// FOR COMPARISON: the figure walks at about 200 and turns at 105 degrees per second. So the
        /// view glides one and a half times as fast and turns half as fast as the figure. That is
        /// not a calculation error, but it is noticeable when trying it out - and the reference's tick is
        /// itself marked there as an estimate from breakpoints. Hence adjustable.
        ///
        /// In the original (ovr134_AF7) the view steps once PER FRAME, steered only by the
        /// pointer's third of the view window, so its speed is its frame rate, which is not
        /// measured. So ours steps by the original's amounts - 0x400 of the
        /// heading (5.625 degrees) and the sine or cosine >> 8 (half a tile, 32 world units) - at
        /// _originalFramesPerSecond, which stays the reference's 10.24.
        /// </summary>
        [SerializeField]
        [Tooltip("How many frames a second the original draws while the view roams - each frame turns 5.625 degrees or travels half a tile. 10.24 is the reference's estimated tick; replace it by the measured value.")]
        private float _originalFramesPerSecond = 10.24f;

        /// <summary>One frame's turn: 0x400 of the 16-bit heading.</summary>
        private const float TurnDegreesPerFrame = 5.625f;

        /// <summary>One frame's travel: the sine or cosine (up to 0x7FFF) >> 8, of 0x100 a tile -
        /// half a tile.</summary>
        private const float MoveUnitsPerFrame = 32f;

        private float TurnDegreesPerSecond => TurnDegreesPerFrame * _originalFramesPerSecond;

        /// <summary>
        /// TRAVEL AT WALKING SPEED. The original has no speed of its own to copy - it steps
        /// once per drawn frame, unthrottled, far too fast in DOSBox - and half a tile per step at
        /// 10.24 steps a second glided one and a half times as fast as the figure walks. So the
        /// view travels as fast as the figure walks on normal ground in the current scheme; the
        /// turn stays 5.625 degrees per original step.
        /// </summary>
        private float MoveUnitsPerSecond
        {
            get
            {
                UWPlayerMovement movement = Scene.PlayerMovement;

                return movement != null ? movement.NormalForwardSpeed : MoveUnitsPerFrame * _originalFramesPerSecond;
            }
        }

        /// <summary>The reference clamps the view to 0x180 to 0x3D80, that is the centre of
        /// tile 1 to the centre of tile 61. No height change, no collision check.
        /// </summary>
        private const float MinAxis = 64f;

        private const float MaxAxis = 3904f;

        private int _claim;

        /// <summary>The view roams without a Roaming Sight spell (see the class comment) - the
        /// effect list's Stop does not end it.</summary>
        private bool _withoutSpell;

        private UWControlScheme _scheme;

        /// <summary>The pointer's third of the view window while the left button is held: the column 0 to 2 from the left
        /// and the row 0 to 2 from the top; false when the pointer is not in the view or the button is not held. Null asks
        /// the first game's classic screen. Each game's row, given to Start.</summary>
        public delegate bool PointerCellFunction(out int column, out int row);

        public PointerCellFunction PointerCell;

        public bool IsRunning
        {
            get
            {
                return _claim > 0 && Scene.RemoteCamera != null
                    && Scene.RemoteCamera.HasClaim(_claim);
            }
        }

        /// <summary>The frame Escape ended the view in (modern scheme).</summary>
        private int _escapeFrame = -1;

        /// <summary>Escape ended the view in this very frame - the game's key routing (UWGameUI) must
        /// not open the menu with the same press, as it does not for a cancelled dream.</summary>
        public bool EndedByEscapeThisFrame => _escapeFrame == Time.frameCount;

        /// <summary>
        /// WHERE THE VIEW LEAVES FROM: the motion core's place and the view's heading (the world's
        /// avatar, UWSessionAvatar), as home_cam takes the player object's. Before a core exists, the
        /// transform given.
        /// </summary>
        public static void StartPlace(UWSceneObjects scene, Transform fallback, out Vector3 at, out float yaw)
        {
            IUWWorld world = scene.Session.World.LevelWorld;
            IUWPlayerAvatar player = world != null ? world.Player : null;

            if (player != null && player.HasBody)
            {
                player.GetEyePosition(out float x, out float z);
                at = new Vector3(x, 0f, z);
                yaw = player.ViewYawDegrees;

                return;
            }

            at = fallback != null ? fallback.position : Vector3.zero;
            yaw = fallback != null ? fallback.eulerAngles.y : 0f;
        }

        /// <summary>Detaches the view. Can be called repeatedly - ApplyActiveSpells runs
        /// on every spell change and on every twenty-second tick. withoutSpell: cast with no free
        /// slot, nothing in the effect list ends it.</summary>
        public void Begin(Vector3 bodyPosition, float bodyYaw, bool withoutSpell = false)
        {
            if (IsRunning)
                return;

            _withoutSpell = withoutSpell;

            UWRemoteCamera camera = UWRemoteCamera.Ensure(Scene);

            _claim = camera.Begin(UWRemoteCamera.SpellPriority,
                new Vector3(bodyPosition.x, _height, bodyPosition.z),
                bodyYaw, _pitchDegrees, false, OnCameraEnded);
        }

        /// <summary>The session's vitals lose the effect (Escape, a level change) - both games' vitals
        /// are asked the same way.</summary>
        private void EndSpell()
        {
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;

            if (vitals != null)
                vitals.Spells.EndSpellEffect(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor);
        }

        /// <summary>
        /// THE VIEW LEAVES, ONE START FOR BOTH GAMES: the component on the owner (made the first
        /// time), the game's pointer cell, the place from the core (StartPlace; before a core the
        /// body, else the camera). The spell's effect calls it (the first game at once, the second at
        /// its next frame's ticks), and a cast with every slot taken with withoutSpell. Again while it
        /// runs: nothing (Begin).
        /// </summary>
        public static void Start(UWSceneObjects scene, GameObject owner, bool withoutSpell, PointerCellFunction pointerCell)
        {
            if (owner == null)
                return;

            UWRoamingSight sight = owner.GetComponent<UWRoamingSight>();

            if (sight == null)
                sight = scene.Add<UWRoamingSight>(owner);

            sight.PointerCell = pointerCell;

            UWPlayerMovement body = scene.PlayerMovement;
            Camera view = Camera.main;
            Transform fallback = body != null ? body.transform : view != null ? view.transform : owner.transform;

            StartPlace(scene, fallback, out Vector3 from, out float yaw);
            sight.Begin(from, yaw, withoutSpell);
        }

        /// <summary>Where the roaming view is now; false when none roams (the smoke's step 'roaming sight').</summary>
        internal bool TryGetViewPosition(out Vector3 at)
        {
            at = Vector3.zero;

            UWRemoteCamera camera = Scene.RemoteCamera;

            return _claim > 0 && camera != null && camera.GetPose(_claim, out at, out float _, out float _);
        }

        /// <summary>The effect list has no Roaming Sight (UWCharacter.ApplyRoamingSight): ends the
        /// view, unless it roams without the spell.</summary>
        public void Stop()
        {
            if (_withoutSpell)
                return;

            End();
        }

        private void End()
        {
            _withoutSpell = false;

            if (_claim <= 0)
                return;

            int claim = _claim;

            // Remember first, then clear: the callback should not try to end the spell a second
            // time.
            _claim = 0;

            if (Scene.RemoteCamera != null)
                Scene.RemoteCamera.End(claim);
        }

        /// <summary>The camera was dropped from outside - on a level change, for example. Then
        /// the spell must end as well, otherwise it would stay in the icon bar without a view.</summary>
        private void OnCameraEnded()
        {
            if (_claim <= 0)
                return;

            _claim = 0;
            _withoutSpell = false;

            EndSpell();
        }

        protected override void Entered()
        {
            JoinInput(UWInputLayer.RoamingSight, () => IsRunning && Scene.UiScheme.Policy.RoamingSightEndsOnEscape);
        }

        private void Update()
        {
            Scene.Program.MarkStage("UWRoamingSight.Update");

            if (_claim <= 0)
                return;

            UWRemoteCamera camera = Scene.RemoteCamera;

            if (camera == null || !camera.HasClaim(_claim))
            {
                _claim = 0;
                _withoutSpell = false;

                return;
            }

            // If the trap view is on top, nothing moves here - the view belongs to it
            // for that time, and the key press that ends it should not also move the view.
            if (!camera.IsClaimActive(_claim))
                return;

            if (_scheme == null)
                _scheme = Scene.ControlScheme;

            if (_scheme == null || _scheme.Controls == null)
                return;

            // IN THE MODERN SCHEME THERE IS NO WAY OUT VIA THE SPELL ICON: the classic
            // interface is switched off there, so the icon bar cannot be clicked. Without
            // this line one would be trapped in the view until expiry. DELIBERATE ADDITION - the
            // original has no modern scheme.
            // ESCAPE ENDS THE SPELL as the icon's click does, not the camera alone: End clears the
            // claim first, so OnCameraEnded never ends the spell, and the next spell change or
            // tick (ApplyActiveSpells) would begin the view again.
            if (Scene.UiScheme.Policy.RoamingSightEndsOnEscape
                && Input.HasKeyboard && Scene.InputLayers.Takes(UWInputLayer.RoamingSight))
            {
                bool withSpell = !_withoutSpell;

                _escapeFrame = Time.frameCount;
                End();

                if (withSpell)
                    EndSpell();

                return;
            }

            Vector3 position;
            float yaw;
            float pitch;

            if (!camera.GetPose(_claim, out position, out yaw, out pitch))
                return;

            float turn;
            float forward;

            // THE KEYS STEER IN BOTH SCHEMES: turning on Turn and the X axis of Move, travel on the
            // Y axis of Move. In the original scheme that is a DELIBERATE DEVIATION: the original
            // steers by the pointer alone, which is clumsy, so the keyboard is allowed anyway; the
            // pointer's thirds with the left button add to it.
            turn = _scheme.Controls.Player.Turn.ReadValue<float>()
                + _scheme.Controls.Player.Move.ReadValue<Vector2>().x;
            forward = _scheme.Controls.Player.Move.ReadValue<Vector2>().y + Input.Script.RoamingForward;

            if (Scene.UiScheme.Policy.PointerThirdsSteerSight)
            {
                ReadPointerThirds(out float pointerTurn, out float pointerForward);

                turn += pointerTurn;
                forward += pointerForward;
            }

            turn = Mathf.Clamp(turn, -1f, 1f);
            forward = Mathf.Clamp(forward, -1f, 1f);

            yaw += turn * TurnDegreesPerSecond * Time.deltaTime;

            position += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward
                * forward * MoveUnitsPerSecond * Time.deltaTime;

            position.x = Mathf.Clamp(position.x, MinAxis, MaxAxis);
            position.z = Mathf.Clamp(position.z, MinAxis, MaxAxis);
            position.y = _height;

            camera.SetPose(_claim, position, yaw, _pitchDegrees);
        }

        /// <summary>
        /// THE ORIGINAL SCHEME STEERS BY THE POINTER (ovr134_AF7): the view
        /// window is cut into thirds each way - the left third turns left, the right third right,
        /// the top third travels forward, the bottom third back, the middle does nothing - every
        /// frame WHILE THE LEFT BUTTON IS HELD (the routine itself asks no button, so its caller
        /// must, as the walking in the view does). Outside the view window
        /// nothing moves (what the original does with a pointer over the panels was not read).
        /// </summary>
        private void ReadPointerThirds(out float turn, out float forward)
        {
            turn = 0f;
            forward = 0f;

            if (PointerCell != null)
            {
                if (PointerCell(out int cellColumn, out int cellRow))
                {
                    turn = Mathf.Clamp(cellColumn, 0, 2) - 1;
                    forward = 1 - Mathf.Clamp(cellRow, 0, 2);
                }

                return;
            }

            UWGameUI gameUi = Scene.GameUi;

            if (gameUi == null || !Input.Pointer.HasMouse || !Input.Pointer.LeftHeld)
                return;

            Vector2 pointer = Input.Pointer.Position;

            if (!gameUi.ClassicScreen.IsScreenPositionInGameArea(pointer))
                return;

            UWPlayerThrow.GetPointerInView(gameUi, pointer, out int x, out int y);

            // x * 3 / width and y * 3 / height as the original divides; its y counts from the top,
            // GetPointerInView's from the bottom.
            int column = Mathf.Clamp((x * 3) / (ViewWidth + 1), 0, 2);
            int row = Mathf.Clamp(((ViewHeight - y) * 3) / (ViewHeight + 1), 0, 2);

            turn = column - 1;
            forward = 1 - row;
        }

        /// <summary>The view window in the original's pixels, 0 to 0xAC and 0 to 0x71
        /// (UWPlayerThrow.GetPointerInView).</summary>
        private const int ViewWidth = 0xAC;

        private const int ViewHeight = 0x71;
    }
}

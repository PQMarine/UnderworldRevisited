namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE FIXED UPDATE ORDER, in one place. Unity runs the Updates of
    /// scripts with the same execution order in an order it does not promise, so
    /// every player script has a slot: the movement reads the motion abilities the character wrote in
    /// its Update, the swim view reads the motion's height after the frame moved it, the head bob the
    /// speed of this frame. Each
    /// class names its slot with [DefaultExecutionOrder(UWUpdateOrder.X)]; LateUpdate follows the
    /// same order.
    ///
    /// First of all the session's clock, Clock -1000 (UWSessionClockFeed): the frame's real time becomes the frame's ticks
    /// before any rule runs.
    ///
    /// The player's frame, in this order:
    ///   Character -50   the status pass (armour, light, the motion abilities pushed into the
    ///                   movement), the game clock's tick with the vitals and the swim check, the
    ///                   noise, the weapon. Before the movement, so the frame moves with this frame's
    ///                   abilities.
    ///   Look      -10   the mouse look turns the body (modern scheme) and tilts the camera: the
    ///                   frame's turn goes into the frame's walk.
    ///   Movement    0   input, the motion core's steps (UWMotionStepper), the transform, the move
    ///                   triggers, the footsteps; in LateUpdate the measured speed.
    ///   Terrain   +10   the view of where the frame ended: the swim view and its sway over the
    ///                   moved feet (the camera cannot trail the body by a frame), the head bob,
    ///                   the water sound, the lava, the automap; in LateUpdate the roll on the camera
    ///                   the look has tilted. The head bob reads the speed the movement measured in
    ///                   the last LateUpdate - smoothed over a tenth of a second, so that frame is of
    ///                   no account.
    ///   Shake     +15   the screen shake (UWScreenShake), the LAST to turn the camera in LateUpdate:
    ///                   after the terrain has set its roll absolutely. At 0 it would run before the
    ///                   terrain, which overwrites every shake's roll in the same frame.
    ///
    /// The creature driver (UWCritterDriver: the creatures, the world scheduler, then the victory
    /// check) and the world input (UWWorldInputLoop) stay at 0, unordered against the movement; the easy
    /// movement's repeat tolerates that (UWPlayerInput.HoldEasyMovement).
    ///
    /// THE GAME TICK, Tick -5 (UWGameTickDriver): after the look, the
    /// session's tick runs the rule loops' stages in the recorded order (UWTickOrder) - their own slots below then order only
    /// what is left of them in their LateUpdates (the terrain's roll, the shake).
    ///
    /// The pointer first of all, Pointer -300 (UWPointerDriver): the
    /// frame's position, capture and clamp are there before anyone reads them; so are
    /// the pad pointer's decision (the PadPointer context), the typing lock and the takers of the
    /// frame's back press and pad press (UWInputFrame).
    ///
    /// The interface's slots: FitCanvas -200 (before the canvas scaler reads
    /// its settings), ModernMinimap +100 (after the panel it may lie in), GamepadPointer +1000 (late:
    /// what waits for a pad press acts on it first; the pointer asks UWInputLayers whether it may click).
    /// </summary>
    public static class UWUpdateOrder
    {
        public const int Clock = -1000;

        public const int Pointer = -300;

        public const int FitCanvas = -200;

        public const int Character = -50;

        public const int Look = -10;

        public const int Tick = -5;

        public const int Movement = 0;

        public const int Terrain = 10;

        public const int Shake = 15;

        public const int ModernMinimap = 100;

        public const int GamepadPointer = 1000;
    }
}

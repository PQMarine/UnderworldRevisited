#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE FLIGHT INTO THE MOONGATE: the view it takes over (the remote camera) and the time of a step. Without a
    /// port the flight takes its time without a picture.
    /// </summary>
    public interface IUWMoongatePort
    {
        /// <summary>The wait per step of the flight, the player's setting (0: one step a running frame).</summary>
        float StepSeconds { get; }

        /// <summary>Where the view is now and its heading; false without a camera (the flight
        /// then runs its time without a picture).</summary>
        bool TryGetCamera(out UWVector3 position, out float yaw);

        /// <summary>Takes the view over for the flight, at its start.</summary>
        void BeginCamera(UWMoongateFlight.Pose pose);

        void SetCameraPose(UWMoongateFlight.Pose pose);

        void EndCamera();
    }

    /// <summary>
    /// The last talisman is destroyed - sequence per UW.EXE:
    ///   on impact           "A rending sound fills the air.", the counter (quest 36) at 0
    ///                       (UWEndgameRules.DropTalismanInLava; the impact is not this class's)
    ///   EndGameFunctions    run every frame while the counter is 0 (check_victory,
    ///                       UWEndgameRules.AllTalismansGone): moongate in the centre of the level (link 0x2C0),
    ///                       "The Slasher of Veils is dragged from this world.",
    ///                       LaunchPlayerAtMoongate_ovr134_D52: 64 steps, ONE FRAME PER STEP
    ///                       (renderrelated_seg031_351, no delay - the speed depended on the
    ///                       machine speed), then remove the gate, teleport to level 9
    ///                       27/23, the counter to 0xFF, "You are sucked through the moongate . . . . ."
    /// Camera per step following PositionCameraAtObject_seg034_2F89_B99, see UWMoongateFlight.
    ///
    /// ENGINE-FREE ON THE GAME'S CLOCK: one sequence per session (UWGameSession.Endgame) steps on the session's
    /// scheduler: the messages, the gate and the start of the flight at once; then one pose per step length of
    /// game time (or per running frame with the step length 0); then the end of the camera, the
    /// journey and the last message.
    ///
    /// THE WORLD: the messages, the gate and the journey go to the
    /// world (IUWWorld: its presentation, Objects.SpawnNew, Travel); the view the flight takes over is the front end's
    /// (IUWMoongatePort), the black after it the session's.
    /// </summary>
    public sealed class UWEndgameSequence
    {
        /// <summary>String block 1, our export one higher than UW.EXE's numbers
        /// (UW.EXE calls 0x116, 0x117 and 0x118).</summary>
        public const int RendingSoundMessage = 0x116 + 1;      // A rending sound fills the air.

        private const int SlasherDraggedMessage = 0x117 + 1;   // The Slasher of Veils is dragged from this world.

        private const int SuckedThroughMessage = 0x118 + 1;    // You are sucked through the moongate . . . . .

        /// <summary>Link field of the moongate in the volcano: 0x2C0, colour 192.</summary>
        public const int MoongateLink = 0x2C0;

        /// <summary>Is the launch running? A second launch while one runs does nothing.</summary>
        public bool IsLaunching { get; private set; }

        /// <summary>The view while the flight holds it; null without a camera.</summary>
        private IUWMoongatePort? _camera;

        private IUWWorld? _world;

        private IUWWorld World => _world ?? throw new InvalidOperationException("Launch names the world.");

        private UWWorldScheduler? _schedule;

        private UWWorldScheduler Schedule => _schedule ?? throw new InvalidOperationException("Launch names the schedule.");

        private UWMoongateFlight _flight;

        private float _stepSeconds;

        private bool _started;

        private long _startTick;

        private int _frames;

        private int _shownStep;

        /// <summary>
        /// The journey, started by the victory check when the talisman counter is 0 (the impact of
        /// the last talisman only plays the rending sound): the message, the gate
        /// and the start of the flight at once; the steps follow on schedule, each the port's step time long. False when a
        /// launch is already running.
        /// </summary>
        public bool Launch(IUWWorld? world, IUWMoongatePort? port, UWWorldScheduler schedule)
        {
            if (IsLaunching || world == null || schedule == null)
                return false;

            IsLaunching = true;
            _world = world;
            _schedule = schedule;
            _stepSeconds = port != null ? port.StepSeconds : UWMoongateFlight.DefaultStepSeconds;
            _started = false;
            _frames = 0;

            // The gate stands at the volcano's centre (story.volcano.centre, the world's session's rules).
            int centre = _world.Session.Rules.Story.Volcano.Centre;

            // Link 0x2C0 as in UW.EXE (EndGameFunctions: word 3 = ... | 0xB000, quantity bit set) -
            // for the moongate that is the colour, see UWMoongateLook. Without it
            // the gate would be pink.
            // Obj_AddEnd (SKILLS.C): at the tail of the tile's list.
            _world.Objects.SpawnNew(UWObjectMechanics.MoongateObjectId, new UWTilePos(centre, centre), MoongateLink,
                UWWorldEdit.Arrival.PutDown);

            // The scroll is looked up at every message (the world's presentation): the journey
            // rebuilds the level before the last one.
            _world.Presentation.AddGeneralMessage(SlasherDraggedMessage);

            UWVector3 from = new UWVector3(0f, 0f, 0f);
            float yaw = 0f;

            _camera = port != null && port.TryGetCamera(out from, out yaw) ? port : null;
            _flight = UWMoongateFlight.From(_camera != null ? from : new UWVector3(0f, 0f, 0f), yaw, centre, centre);
            _camera?.BeginCamera(_flight.StartPose);
            _camera?.SetCameraPose(_flight.PoseAt(0));

            _shownStep = 0;
            _schedule.EveryAdvance(Step);

            return true;
        }

        /// <summary>
        /// One running frame. THE FIRST ADVANCE IS THE LAUNCH'S OWN FRAME: the impact runs inside the
        /// critter driver, before the scheduler advances in the same frame, so step 0 stays up for
        /// its full length and with the step length 0 every step gets one frame, as the coroutine
        /// had it.
        /// </summary>
        private bool Step()
        {
            if (!_started)
            {
                _started = true;
                _startTick = Schedule.Now;
            }
            else
                _frames++;

            int step = UWMoongateFlight.StepAt(_stepSeconds, Schedule.Now - _startTick, _frames);

            if (step >= UWMoongateFlight.Steps)
            {
                Finish();

                return false;
            }

            if (step != _shownStep)
                _camera?.SetCameraPose(_flight.PoseAt(step));

            _shownStep = step;

            return true;
        }

        /// <summary>The flight's end: fadeout3d(5), then the arrival at the full black (uw1 SKILLS.C:707-718). The launch runs
        /// until the arrival, so the victory check does not start another while the view fades.</summary>
        private void Finish()
        {
            if (!World.Session.Black.Blink(Arrive, null))
                Arrive();
        }

        /// <summary>The gate taken out again (Obj_Rem, Obj_Free), the counter, the journey with the fade-in, the last
        /// message.</summary>
        private void Arrive()
        {
            if (_world == null)
                return;

            _camera?.EndCamera();
            _camera = null;
            IsLaunching = false;
            RemoveGate();

            // check_victory: the teleport, then the counter to 0xFF, then the journey - a save
            // during the flight keeps the 0 and starts it again on loading.
            World.Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, UWEndgameRules.TalismansAfterVictory);
            UWRules rules = World.Session.Rules;

            // do_teleport, then new_player_pos called at once with the fade out cleared (SKILLS.C:713-718).
            World.Travel(UWTravelTarget.Now(rules.Levels.Void + 1, rules.Story.VoidLanding.TileX, rules.Story.VoidLanding.TileY));
            World.Presentation.AddGeneralMessage(SuckedThroughMessage);
            _world = null;
        }

        /// <summary>The launch's gate: the last moongate with the launch's link on the volcano's centre (Obj_AddEnd put it at
        /// the tail).</summary>
        private void RemoveGate()
        {
            int centre = World.Session.Rules.Story.Volcano.Centre;
            UWTile? tile = World.Level?.GetTile(centre, centre);

            if (tile == null)
                return;

            for (int at = tile.ObjectsInTile.Count - 1; at >= 0; at--)
            {
                UWObject gate = tile.ObjectsInTile[at];

                if (gate != null && gate.ID == UWObjectMechanics.MoongateObjectId)
                {
                    World.Objects.Remove(gate);

                    return;
                }
            }
        }
    }
}

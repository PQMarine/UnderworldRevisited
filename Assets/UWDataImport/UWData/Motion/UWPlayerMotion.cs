#nullable enable

using System;
namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER'S MOTION on the engine-free core: PlayerMotion_seg034_2F89_604 and what it calls -
    /// PlayerMotionInitialCalc_seg008_5E3 with CalculateMotionFromCommand_seg008_BEC, the shared CalculateMotion
    /// (UWMotionCore) with the player's handler 0x284E and his callback seg008_1B2A_BB3, ApplyPlayerMotion_seg008_90D,
    /// ProcessPlayerTileState_seg008_1B2A_3D with UpdateMotionStateAndSwimming_seg008_E0C and
    /// SetPlayerDataOxB9_seg008_B, PlacePlayerInTile_seg008_6D1, StopFalling_seg008_D5B and
    /// BouncePlayer_seg008_D9E. Instruction-faithful in the 16-bit arithmetic.
    ///
    /// The params block 0x2780 PERSISTS between frames - the player's position, velocity,
    /// gravity and speed live in it, nothing is read back from his object record. A frame is
    /// one call of Frame with the elapsed PIT ticks (capped at 0x40 by the caller, as the
    /// original's loop does) and the command the input produced; the host reads the position
    /// and the camera yaw from the params afterwards and acts on the FrameResult: the fall
    /// damage and its sound, the water entered, the state and its speeds.
    ///
    /// What stays with the host: the input mapping (the keyboard poll seg034_2F89_1DA and the
    /// pointer scheme, see seg034_2F89_4E in UWGameClock), WalkOnSurfaceTypes_seg034_93D (the head bob, the lava
    /// damage of one point on one frame in five, the shakes), the swim checks of the periodic
    /// update, and the easy step (see seg008_1B2A_216 in UWEasyMovement). Reading aid: the private notes motion-player.md.
    ///
    /// MODERN (the character motor): with Modern set, a frame
    /// keeps everything shared - the commands and their speeds by state, the ramp, the jump's and
    /// the fly commands' vertical speeds, the tile state machine, the fall's damage from the impact,
    /// the triggers and pushes through the world - and hands only the motion to UWCharacterMotor:
    /// the body slides along walls and objects, the view never follows a deflection, back and the
    /// sides run at three quarters of the forward speed. The params stay the one state
    /// the host and the save read; a change from outside (a placement, the easy step, a bounce)
    /// is taken over at the next frame.
    /// </summary>
    public sealed class UWPlayerMotion
    {
        /// <summary>MotionCommand_75A: the jump table of CalculateMotionFromCommand. 2-5 and 0xB do
        /// nothing. Free is the port's own entry for the modern scheme's diagonal walk (see
        /// FreeOffset) - the original knows only the four directions.</summary>
        public enum Command
        {
            None = 0,

            Walk = 1,

            StandingJump = 6,

            Jump = 7,

            Back = 8,

            SlideLeft = 9,

            SlideRight = 0xA,

            FlyUp = 0xC,

            FlyDown = 0xD,

            Free = 0x10
        }

        /// <summary>PD[0xB6] bits 0-2, the motion state UpdateMotionStateAndSwimming scales the
        /// speeds by. 3 is unused.</summary>
        public enum State
        {
            Normal = 0,

            Swimming = 1,

            Lava = 2,

            /// <summary>The second game's ice (contact 8, the floor's terrain class 3; UW2 plan phase 2
            /// step 4 part C). The first game's floors never give it.</summary>
            Ice = 3,

            Levitating = 4,

            Flying = 5,

            SlowFalling = 6
        }

        // ------------------------------------------------- The constants of the data segment

        /// <summary>dseg CE / CC / CA: the base speeds, in 1/65536 tile per PIT tick.</summary>
        public const int BaseForwardSpeed = 0x3AC;

        public const int BaseSlideSpeed = 0xEB;

        public const int BaseBackSpeed = 0xBC;

        /// <summary>MotionTurnStep_75C: the only turn step the commands read. (UpdateMotionStateAndSwimming
        /// writes a state-scaled copy to 2492, which nothing reads.)</summary>
        public const int TurnStep = 0xF;

        /// <summary>The frame's tick budget is capped here by the loop (motion-timing.md 2).</summary>
        public const int MaxFrameTicks = 0x40;

        /// <summary>PlayerMotionWalk_763 of the keyboard: W runs, S walks (seg034_2F89_1DA).</summary>
        public const int WalkRun = 0x70;

        public const int WalkSlow = 0x32;

        /// <summary>PlayerMotionTurnHeading_765 of the keyboard: A and D.</summary>
        public const int TurnInputStep = 0x5A;

        /// <summary>MagicMotionAbilities_D2 - the same bits as UWPlayerSpells.LeapBit and the rest.</summary>
        public const int AbilityLeap = 1;

        public const int AbilitySlowFall = 2;

        public const int AbilityLevitate = 4;

        public const int AbilityWaterWalk = 8;

        public const int AbilityFly = 0x10;

        /// <summary>The second game's Bouncing (motion minor 6): landings fully elastic (UWMotionParams.Elastic).</summary>
        public const int AbilityBounce = 0x20;

        /// <summary>The jump's vertical speed (0x263), the fly commands' (0x8D).</summary>
        public const int JumpSpeed = 0x263;

        public const int FlySpeed = 0x8D;

        /// <summary>The jump's gravity per tick: -4, -2 under Leap (TakeOff).</summary>
        public const int JumpGravity = -4;

        public const int LeapGravity = -2;

        /// <summary>MotionWeightRelated_C8 when carrying no more than half the capacity.</summary>
        public const int FullMotionWeight = 0x60;

        /// <summary>dseg_D4: the speed ratio in tenths per state.</summary>
        internal static readonly int[] s_speedRatio = { 10, 3, 5, 10, 1, 7, 2 };

        /// <summary>dseg_DB: the low bits of PD[0xB8] per state (swim 1, lava 2, levitate and fly
        /// 8, slow fall and normal 0).</summary>
        private static readonly int[] s_surfaceBitsByState = { 0, 1, 2, 4, 8, 8, 0 };

        /// <summary>dseg_1992: the fine z PlacePlayerInTile gives a floor height - h * 0x40 for h 0
        /// to 13 and 0 for 14 and 15.</summary>
        public static readonly int[] PlaceZByFloor =
        {
            0x000, 0x040, 0x080, 0x0C0, 0x100, 0x140, 0x180, 0x1C0,
            0x200, 0x240, 0x280, 0x2C0, 0x300, 0x340, 0x000, 0x000
        };

        // ------------------------------------------------- The state

        private readonly IUWMotionWorld _world;

        /// <summary>The world the motion runs on: a level build on another makes a new motion (UWSessionPlayer.MakeMotion).</summary>
        public IUWMotionWorld World => _world;

        /// <summary>The params block 0x2780.</summary>
        public readonly UWMotionParams Params;

        /// <summary>The core of the step (the static calc array 0x2768, shared with the creatures
        /// in the original; the port gives the player his own instance).</summary>
        public readonly UWMotionCore Core;

        /// <summary>The handler 0x284E: callback mask 0x1100, the ignore mask set per frame.</summary>
        private readonly UWMotionHandler _handler;

        /// <summary>The COMOBJ table, for the motor's objects.</summary>
        private readonly UWCommonObjectProperties _properties;

        /// <summary>The character motor of Modern, made at its first frame.</summary>
        private IUWModernMotor? _motor;

        /// <summary>The params as Modern's last frame wrote them: a difference at the next frame is a
        /// change from outside, which the motor takes over.</summary>
        private int _modernX = -1;

        private int _modernY;

        private int _modernZ;

        private int _modernXFrac;

        private int _modernYFrac;

        private int _modernZFrac;

        private int _modernVz;

        private int _modernGravity;

        /// <summary>The motion of the character motor in place of the core (Modern; the host sets it
        /// with the precision mode and fine ticks).</summary>
        public bool Modern;

        /// <summary>The motor of Modern (null before its first frame), for the host and the checks.</summary>
        public IUWModernMotor? Motor
        {
            get { return _motor; }
        }

        /// <summary>The modern motor, made by the motion world (IUWMotionWorld.CreateModernMotor; the motor is the engine's
        /// own, outside the rules' mirror set), at the player's height and pass test.</summary>
        private IUWModernMotor NewMotor()
        {
            IUWModernMotor motor = _world.CreateModernMotor(_properties);

            motor.Height = _height;
            motor.PassesThrough = _passesThrough;

            return motor;
        }

        /// <summary>The player's COMOBJ size (0x7F): radius byte 1 &amp; 7, height byte 0.</summary>
        private readonly int _radius;

        private readonly int _height;

        /// <summary>PlayerCameraYaw_727A and PlayerMotionYaw_727C, 16 bits, 0 = +y, 0x4000 = +x.
        /// The host writes CameraYaw when its own look turns the view.</summary>
        public int CameraYaw;

        public int MotionYaw;

        /// <summary>dseg_D0: the side of the last command (-2 back, -1 left, 1 right, 0 forward);
        /// the camera follows a deflection by heading - (Side &lt;&lt; 14).</summary>
        public int Side;

        /// <summary>MagicMotionAbilities_D2, set by the host from the active spells and rings.</summary>
        public int Abilities;

        /// <summary>In the water: the contact state says water (2), whatever the height on a water slope; the
        /// water-edge state 0x20 is not, and water walking stands on top (no water_set, issue 11: the state
        /// stayed normal, but the view, the sound and the weapon read the bare contact).</summary>
        public bool IsInWater => Params.Contact == UWMotionTables.ContactWater && (Abilities & AbilityWaterWalk) == 0;

        /// <summary>PD[0x32], for the fall's check.</summary>
        public int AcrobatSkill;

        /// <summary>The Swimming skill, for the second game's swimming speed (IUWMotionVariant.ScaleSpeed;
        /// UW2 plan phase 2 step 4). The first game's share does not read it.</summary>
        public int SwimmingSkill;

        /// <summary>The 1-based level the player is on, for the second game's falls without damage
        /// (IUWMotionVariant.FallHurts). Set by the host.</summary>
        public int LevelNumber = 1;

        /// <summary>The second game's floor terrain word at a tile (UWTerrainUw2.Word of the floor
        /// texture), for the ice's grip and the current's direction; null reads 0. Set by the host.</summary>
        public System.Func<int, int, int>? TerrainWordAt;

        /// <summary>The second game's ice under the feet with grip (frictionless; PHYSICS.C:56).</summary>
        public bool Frictionless { get; private set; }

        /// <summary>The second game's 'slide': the current's or the slope's direction, -1 none. Kept
        /// between frames - a water tile without a current lets the last one go on (PHYSICS.C:440).</summary>
        private int _slide = -1;

        /// <summary>The heading and speed of the player's own motion before a current was added
        /// (lasth, lasts; -1 none), given back after the step (phys_affect_player, PHYSICS.C:561).</summary>
        private int _ownHeading;

        private int _ownSpeed = -1;

        /// <summary>PD[0x4A] and PD[0x4C], for the motion weight.</summary>
        public int CarriedWeight;

        public int MaxWeight;

        /// <summary>PlayerActualForwardSpeed_2496, SlideSpeed_2498, BackwardsSpeed_249A: the base
        /// speeds scaled by the state; at first the rule set's (set in the constructor).</summary>
        public int ForwardSpeed;

        public int SlideSpeed;

        public int BackSpeed;

        /// <summary>MotionWeightRelated_C8: the speed change one frame may make.</summary>
        public int MotionWeight;

        /// <summary>PD[0xB6] bits 0-2.</summary>
        public State CurrentState { get; private set; }

        /// <summary>PD[0xB8] bits 0-4: what the player stands in or hovers by.</summary>
        public int SurfaceBits { get; private set; }

        /// <summary>PreviousTileState_24A0.</summary>
        public int PreviousTileState;

        /// <summary>CurrentTileOffset_2494 as a tile, -1 before the first placement.</summary>
        public int CurrentTileX = -1;

        public int CurrentTileY = -1;

        /// <summary>PlayerMotionUpdateNeeded_D3: a frame runs even without a command or motion.</summary>
        public bool UpdateNeeded;

        /// <summary>
        /// THE PRECISION MODE (UWMotionParams.Precise, the host's Smooth motion): the
        /// core carries the sub-fine fraction, and the rules the original applies PER CALL -
        /// the ramp of MotionWeight, the levitation decay of four fifths, the slow fall's halving,
        /// the camera follow of 0x400 at a wall - become rates per OriginalFrameTicks, so that
        /// small steps add up to the original's frame of 16 ticks. The jump's take-off loses the
        /// half frame of gravity the original's Euler step never integrates (JumpEulerOffset), so
        /// the continuous arc peaks where the 16-tick one does. Off: the original, call by call.
        /// </summary>
        public bool Precise
        {
            get { return Params.Precise; }
            set { Params.Precise = value; }
        }

        /// <summary>UW.EXE's frame at its usual pace, the unit of the per-call rules.</summary>
        public const int OriginalFrameTicks = 16;

        /// <summary>
        /// THE RAMP'S FRAME in the precision mode: the long start and stop can be shortened for a player who gets motion
        /// sick. The speed moves by MotionWeight per
        /// this many ticks - 16 is the original at 16 frames a second (0.56 s to the run), 8 the
        /// original on DOSBox at 32 (0.31 s), 4 a fast machine (0.16 s), 0 at once.
        /// Only the ramp; the camera follow, the levitation decay and the slow fall stay per
        /// OriginalFrameTicks. The host sets it from UWUserSettings.
        /// </summary>
        public int RampFrameTicks = OriginalFrameTicks;

        /// <summary>
        /// THE SHADOW RAMP. With Modern's ramp at once the full run is there at once, and a jump at a
        /// wall a step away would hurt as after a long run. So beside the speed the ramp gives, Modern keeps the speed the
        /// original's ramp would have reached OVER THE SAME DISTANCE - MotionWeight per this many ticks, the host's
        /// Original frame; at that rate a over a run d the speed is sqrt(2 a d), so the shadow's square grows by 2 a v dt
        /// with the speed v actually run - and a wall met in the air counts only that share of the speed
        /// (WallImpactShare). The feel and the jump stay as they are;
        /// after a long run the blow is the whole one, as in the original. The landing's impact is not touched.
        /// </summary>
        public int ImpactRampFrameTicks = OriginalFrameTicks;

        /// <summary>The shadow ramp's speed (ImpactRampFrameTicks), never above the speed itself.</summary>
        private double _shadowSpeed;

        /// <summary>The share of the speed the shadow ramp has reached, 0 to 1 (1 without Modern or without speed).</summary>
        public double WallImpactShare(int speed)
        {
            if (!Modern || speed <= 0)
                return 1.0;

            return System.Math.Min(1.0, _shadowSpeed / speed);
        }

        /// <summary>The shadow ramp's step on the ground towards the command's target (InitialCalc).</summary>
        private void ShadowRamp(int target)
        {
            UWMotionParams p = Params;

            if (!Modern || ImpactRampFrameTicks <= 0)
            {
                _shadowSpeed = p.Speed;

                return;
            }

            double rate = MotionWeight / (double)ImpactRampFrameTicks;
            double ticks = FrameTicks();
            double targetSpeed = System.Math.Max(0, System.Math.Min(target, ForwardSpeed));

            // Up by the distance run (the square by 2 a v dt), down as the ramp brakes (a dt).
            if (targetSpeed > _shadowSpeed)
                _shadowSpeed = System.Math.Min(targetSpeed, System.Math.Sqrt((_shadowSpeed * _shadowSpeed)
                    + (2.0 * rate * System.Math.Max(0, p.Speed) * ticks)));
            else
                _shadowSpeed = System.Math.Max(targetSpeed, _shadowSpeed - (rate * ticks));
            _shadowSpeed = System.Math.Min(_shadowSpeed, System.Math.Max(0, p.Speed));
        }

        /// <summary>What the take-off loses in the precision mode so that the continuous arc peaks
        /// where the original's 16-tick arc does. The Euler half step alone would be g * 16 / 2 =
        /// 32, but the original's arc also loses a fine z to the dropped fraction on every call,
        /// so 16 is what the self-check measured as the match (apex 290 fine z from floor 128).</summary>
        public const int JumpEulerOffset = 16;

        /// <summary>The frame's tick budget as given, before the core consumes Params.Dt (in 1/256
        /// tick with FineTicks).</summary>
        private int _frameDt = OriginalFrameTicks;

        /// <summary>
        /// FINE TICKS (UWMotionParams.FineTicks, the second stage of the precision mode): Frame
        /// takes its Dt in 1/256 tick, so the host calls it once per rendered frame with the time
        /// that frame took and draws the current state - no interpolation, no lag. The per-frame
        /// rules below scale by the frame's real tick count then; the ramp keeps its fraction
        /// between the frames.
        /// </summary>
        public bool FineTicks
        {
            get { return Params.FineTicks; }
            set { Params.FineTicks = value; }
        }

        /// <summary>The frame's ticks as a number, whole or fine.</summary>
        private double FrameTicks()
        {
            return Params.FineTicks ? _frameDt / (double)UWMotionParams.FineTicksPerTick : _frameDt;
        }

        /// <summary>The ramp's fraction below one unit carried between the frames (FineTicks).</summary>
        private double _rampCarry;

        /// <summary>The fine position with the carried fraction, for a view that is even to a
        /// 1/256 of a fine unit.</summary>
        public float FineX
        {
            get { return Params.X + (Params.XFrac / 256f); }
        }

        public float FineY
        {
            get { return Params.Y + (Params.YFrac / 256f); }
        }

        public float FineZ
        {
            get { return Params.Z + (Params.ZFrac / 256f); }
        }

        /// <summary>The speed change this call may make: MotionWeight per call in the original, per
        /// RampFrameTicks in the precision mode (0 = all of it at once).</summary>
        private int RampWeight()
        {
            if (!Params.Precise)
                return MotionWeight;

            if (RampFrameTicks <= 0)
                return 0x7FFF;

            if (Params.FineTicks)
            {
                double exact = (MotionWeight * FrameTicks() / RampFrameTicks) + _rampCarry;
                int whole = UWRounding.Floor(exact);

                _rampCarry = exact - whole;

                return whole < 1 ? 1 : whole;
            }

            int scaled = (MotionWeight * _frameDt) / RampFrameTicks;

            return scaled < 1 ? 1 : scaled;
        }

        /// <summary>A per-call amount of the original scaled to this frame's ticks (at least 1).</summary>
        private int PerFrame(int perOriginalFrame)
        {
            if (!Params.Precise)
                return perOriginalFrame;

            int scaled = UWRounding.Truncate(perOriginalFrame * FrameTicks() / OriginalFrameTicks);

            return scaled < 1 ? 1 : scaled;
        }

        /// <summary>A per-call factor of the original (four fifths, one half) raised to this
        /// frame's share of the original's frame.</summary>
        private int Decay(int value, double factorPerOriginalFrame)
        {
            if (!Params.Precise)
                return UWRounding.Truncate(value * factorPerOriginalFrame);

            double factor = System.Math.Pow(factorPerOriginalFrame, FrameTicks() / OriginalFrameTicks);

            return UWRounding.HalfToEven(value * factor);
        }

        // ------------------------------------------------- The input of the frame

        public Command MotionCommand;

        /// <summary>PlayerMotionWalk_763: 0..0x70; the target speed of Walk is (Walk &gt;&gt; 2) *
        /// ForwardSpeed / 32, so 0x70 gives 822 of the 940.</summary>
        public int Walk;

        /// <summary>PlayerMotionTurnHeading_765: +-0x5A from the keys; the camera turns by
        /// (dt * TurnStep) * (TurnInput / 4) / 4 per frame.</summary>
        public int TurnInput;

        /// <summary>The Free command's heading offset from the camera yaw (the port's diagonal walk
        /// of the modern scheme); the camera follows a deflection by heading - FreeOffset.</summary>
        public int FreeOffset;

        /// <summary>The offset of the running command, which the camera follow uses (Side &lt;&lt; 14
        /// for the original's commands, FreeOffset for Free).</summary>
        private int _commandOffset;

        /// <summary>What one frame did that the host has to act on.</summary>
        public struct FrameResult
        {
            /// <summary>The frame ran a step (something moved or a command stood).</summary>
            public bool Ran;

            public bool TileChanged;

            public int OldTileX;

            public int OldTileY;

            /// <summary>A head-on wall hit zeroed the speed.</summary>
            public bool HeadOnStop;

            /// <summary>The core deflected the heading and the camera followed.</summary>
            public bool Deflected;

            /// <summary>The impact value after the Acrobat check (impact &gt;&gt; 8, doubled while
            /// the vertical speed stands), 0 without an impact.</summary>
            public int ImpactValue;

            /// <summary>Above 3: DamageObject(player, value, type 0).</summary>
            public int FallDamage;

            /// <summary>The landing sound 0x0F plays: the value above 1, or still airborne after the
            /// impact (a wall touched in the air).</summary>
            public bool LandingSound;

            /// <summary>Its volume argument, value * 4 - 60.</summary>
            public int LandingVolume;

            /// <summary>The motion state changed this frame.</summary>
            public bool StateChanged;

            /// <summary>Water entered: the swim counter set to 0x60 and the weapon put away
            /// (PutAwayWeapon, see seg024_15C0 in UWMusicSelector).</summary>
            public bool EnteredWater;
        }

        public FrameResult Last;

        public UWPlayerMotion(IUWMotionWorld world, UWCommonObjectProperties properties)
        {
            // The speeds start at the rule set's of the world's session (motion.*).
            UWRulesMotion rules = world.Session.Rules.Motion;

            ForwardSpeed = rules.Speed.Forward;
            SlideSpeed = rules.Speed.Slide;
            BackSpeed = rules.Speed.Back;
            MotionWeight = rules.MotionWeight;

            _world = world;
            _properties = properties;
            Core = new UWMotionCore(world, properties);
            Params = new UWMotionParams { Index = 1, Step = 8, Elasticity = 5, Style = UWMotionParams.SlideStyle };
            _handler = new UWMotionHandler { CallbackMask = 0x1100, Callback = Callback };

            UWCommonObjectProperties.Entry entry;

            if (properties.TryGet(UWObjectMechanics.AdventurerObjectId, out entry))
            {
                _radius = entry.Radius & 7;
                _height = entry.Height;
            }
            else
            {
                _radius = 2;
                _height = 23;
            }

            Params.Radius = _radius;
            Params.Height = _height;
        }

        private static int I16(int value)
        {
            return (short)value;
        }

        /// <summary>The feet in zpos steps, the params' height over eight: what phys_affect_player
        /// writes into the player object (UnderworldExhumed PHYSICS.C:401, PN.z >> 3). The one
        /// home of the player's coarse height.</summary>
        public int FeetZPos
        {
            get { return (Params.Z >> 3) & 0x7F; }
        }

        /// <summary>The player as the collision scan sees him: index 1, item 0x7F, at the params'
        /// eighth and coarse height.</summary>
        private Func<int, UWMotionBody, bool>? _passesThrough;

        /// <summary>The pass test of the player's movement (UWCreaturePass, set by the host): on the core and on the
        /// modern motor, both of which move him. Null, every body is an obstacle as in the original.</summary>
        public Func<int, UWMotionBody, bool>? PassesThrough
        {
            get { return _passesThrough; }
            set
            {
                _passesThrough = value;
                Core.PassesThrough = value;

                if (_motor != null)
                    _motor.PassesThrough = value;
            }
        }

        public UWMotionBody Body
        {
            get
            {
                return new UWMotionBody
                {
                    Index = 1,
                    ItemId = UWObjectMechanics.AdventurerObjectId,
                    XPos = (Params.X >> 5) & 7,
                    YPos = (Params.Y >> 5) & 7,
                    ZPos = FeetZPos,
                    IsMobile = true,
                    IsCreature = true,
                    Direction = (CameraYaw >> 13) & 7
                };
            }
        }

        public int TileX
        {
            get { return (Params.X >> 8) & 0x3F; }
        }

        public int TileY
        {
            get { return (Params.Y >> 8) & 0x3F; }
        }

        /// <summary>Params +0x25 bit 0x10: off the ground.</summary>
        public bool IsAirborne
        {
            get { return (Params.Contact & UWMotionTables.ContactAirborne) != 0; }
        }

        // ------------------------------------------------- The frame

        /// <summary>
        /// One frame of PlayerMotion_seg034_2F89_604: nothing when no command stands and the
        /// player neither moves, falls nor needs an update (the gate in GameObjectLoop, 115030);
        /// otherwise the initial calc, the core's step and the write-back. dt is the frame's
        /// PIT ticks, which the caller caps at MaxFrameTicks.
        /// </summary>
        public bool Frame(int dt)
        {
            Last = default(FrameResult);

            UWMotionParams p = Params;

            if (MotionCommand == Command.None && p.Speed == 0 && p.Vz == 0 && p.Gravity == 0
                && p.Ax == 0 && p.Ay == 0 && !UpdateNeeded)
                return false;

            if (dt <= 0)
                return false;

            Last.Ran = true;
            p.Radius = _radius;
            p.Height = _height;
            _frameDt = dt;

            if (Modern)
            {
                ModernFrame(dt);

                return true;
            }

            InitialCalc(dt);

            Core.Mover = Body;
            Core.CalculateMotion(p, _handler);

            ApplyMotion();

            return true;
        }

        /// <summary>
        /// PlayerMotionInitialCalc_seg008_5E3 (55882). On the ground (gravity 0) the command gives
        /// a target speed and the speed moves towards it by at most MotionWeight PER CALL (not per
        /// tick - the acceleration is per frame), clamped to the forward speed and zero. In the air
        /// no command is read; only the camera turns with the turn input. Then the frame's budget,
        /// the elasticity 5, the slide style on the ground (0x80 when no acceleration and no
        /// gravity), the motion yaw snapped to the camera when standing, the handler's ignore mask
        /// (0x1000 with levitate or fly: he never falls, and slides), the impact cleared.
        /// </summary>
        private void InitialCalc(int dt)
        {
            UWMotionParams p = Params;
            int target = 0;

            // The second game's ice blends from the motion before the input (oldh, olds).
            int oldHeading = p.Heading & 0xFFFF;
            int oldSpeed = p.Speed;

            if (p.Gravity == 0)
            {
                target = MotionFromCommand(dt);

                if (p.Gravity == 0)
                {
                    int diff = I16(target - p.Speed);
                    int abs = diff < 0 ? -diff : diff;
                    int weight = RampWeight();

                    if (abs > weight)
                        diff = I16((diff > 0 ? 1 : -1) * weight);

                    p.Speed = I16(p.Speed + diff);

                    if (p.Speed > ForwardSpeed)
                        p.Speed = ForwardSpeed;
                    else if (p.Speed < 0)
                        p.Speed = 0;

                    ShadowRamp(target);
                }
            }
            else
                _shadowSpeed = System.Math.Min(_shadowSpeed, System.Math.Max(0, p.Speed));

            if (p.Gravity != 0)
                CameraYaw = (CameraYaw + Turn(dt)) & 0xFFFF;

            int iceElasticity = -1;

            if (_world.Session.Game.Facts.Motion.IceAndCurrents)
                iceElasticity = IceAndCurrents(oldHeading, oldSpeed);

            p.Dt = dt;
            p.Elasticity = 5;
            p.Elastic = (Abilities & AbilityBounce) != 0;
            p.Style = (p.Ax | p.Ay | p.Gravity) == 0 ? UWMotionParams.SlideStyle : UWMotionParams.BounceStyle;

            // The second game: on ice no slide along walls, and the ice's own bounce unless falling
            // (PN.flags 0x80 only without motion_state 0x84; PN.bounce 5 when falling there).
            if (CurrentState == State.Ice && !IceGripAsGround)
            {
                p.Style = UWMotionParams.BounceStyle;

                if (p.Gravity == 0 && iceElasticity >= 0)
                    p.Elasticity = iceElasticity;
            }

            if (p.Speed == 0)
                MotionYaw = CameraYaw;

            p.Heading = MotionYaw & 0xFFFF;
            _handler.IgnoreMask = 0;

            if ((Abilities & (AbilityLevitate | AbilityFly)) != 0)
            {
                _handler.IgnoreMask = 0x1000;

                // THE ORIGINAL'S BUG: standing on ice under Levitate or Fly the original slides
                // along walls instead of bouncing (PHYSICS.C:489, motionbits 0x14 -> PN.flags 0x80) and sticks at a
                // wall head-on. With the fix (deviations.GroundedFlightBouncesOnIce, Fix bugs of the original) the
                // flight has no effect on the ground: on ice the ice's bounce stays.
                if (!GroundedFlightBouncesOnIce())
                    p.Style = UWMotionParams.SlideStyle;
            }

            p.Impact = 0;
        }

        /// <summary>The switch of deviations.GroundedFlightBouncesOnIce: on by default (our fix).</summary>
        public const bool GroundedFlightBouncesOnIceApplied = true;

        /// <summary>On ice ground (the ice state, no gravity, no vertical speed) under the fix: the flight's slide
        /// style is not taken, the ice's bounce stays. Not under the ice grip Full (no bounce there anyway).</summary>
        private bool GroundedFlightBouncesOnIce()
        {
            UWMotionParams p = Params;
            UWRules rules = _world.Session.Rules;

            return CurrentState == State.Ice && !IceGripAsGround && p.Gravity == 0 && p.Vz == 0
                && rules != null && rules.Deviations.GroundedFlightBouncesOnIce;
        }

        /// <summary>The ice grip on the tile under the player this frame (set by IceAndCurrents): the setting's, Off on
        /// an ice slope.</summary>
        private UWIceGripEnum _iceGrip;

        /// <summary>The ice grip Full on this tile: the ice grips like ground.</summary>
        private bool IceGripAsGround => _iceGrip == UWIceGripEnum.Full;

        /// <summary>
        /// THE SECOND GAME'S GROUND (Underworld Exhumed uw2
        /// motion/PHYSICS.C:399-470, set_player_phys_params): ON ICE whose floor terrain bits 3-5 are not 7
        /// (7 has none of ice's effects) the motion after the input is blended from the one before by
        /// munge_vectors, the strength (bits &lt;&lt; 3) + 8 - (old speed / 0x2F &lt;&lt; 2), 0x10 more under the
        /// speed 0x2F, else 8 more when speeding up on the flat and 4 less on a slope; the bounce
        /// becomes 0xF - bits; an ice slope (tile types 6-9) pushes downhill with speed 0x2F. SWIMMING the
        /// same bits less one are a current's direction (a tile without one lets the last go on), added
        /// with speed 0x8D, the sum capped at the run, the player's own motion kept to be given back after
        /// the step. The directions 0..3 are south, north, west and east (0x8000, 0, 0xC000, 0x4000).
        /// Returns the ice's bounce, -1 for none.
        ///
        /// THE PRECISION MODE blends per call as well, so the ice's strength is a rate per original frame
        /// (IceStrength: 0 or less stays 0, the fraction carried). DEVIATIONS: the original's view jolt on a sharp change of speed (set_effect 0x80,
        /// 4: a few frames of shaken heading, PLAYMOVE.C) is not made; on flat ice the original's push angle is an uninitialised local - a slope's
        /// direction left from an earlier tile pushes there with what the stack holds; ours pushes with 0.
        /// </summary>
        private int IceAndCurrents(int oldHeading, int oldSpeed)
        {
            UWMotionParams p = Params;
            int tileX = (p.X >> 8) & 0x3F;
            int tileY = (p.Y >> 8) & 0x3F;
            int bits = ((TerrainWordAt != null ? TerrainWordAt(tileX, tileY) : 0) & 0x38) >> 3;
            int angle = 0;
            int elasticity = -1;

            _world.TryGetTile(tileX, tileY, out int type, out int floorNibble, out int terrain);

            // THE ICE GRIP NOT ON ICE SLOPES: the slopes' push may be needed for puzzles, as on level
            // 33, where an ice slope runs into a jump trap that must throw the player over a block; with the grip he
            // could come too slowly or stand still. On a slope tile the ice is the original's whatever the setting.
            _iceGrip = type >= SlopeFirstType && type <= SlopeLastType ? UWIceGripEnum.Off : _world.Session.Program.IceGrip;

            if (CurrentState == State.Ice)
            {
                // The ice grip Full (a gameplay aid, UWIceGrip): the tile counts as ice without its effects.
                if (bits != 7 && !IceGripAsGround)
                {
                    Frictionless = true;

                    if (type >= SlopeFirstType && type <= SlopeLastType)
                    {
                        _slide = type - SlopeFirstType;
                        angle = IceSlopePush;
                    }

                    elasticity = 0xF - bits;

                    int original = IceGrip(bits, oldSpeed, p.Speed, _slide != -1);
                    int strength = UWIceGrip.Strength(original, _iceGrip);
                    int heading;
                    int speed;

                    // The ice grip Half where it raised the strength: with the original's blend the
                    // run sank to a walk. munge_vectors loses about a sixteenth of the speed every call (the sine over
                    // 0x800 is at most 15, the sum over 16), which the original never meets at speed (strength 0 or
                    // less there); the aid blends without the loss. Where the original blends itself, its blend stays.
                    if (strength > original && _iceGrip == UWIceGripEnum.Half)
                        UWIceGrip.Blend(oldHeading, oldSpeed, MotionYaw & 0xFFFF, p.Speed, IceStrength(strength), out heading, out speed);
                    else
                        UWMotionVariantUw2.MungeVectors(UWMotionVariantUw2.MungeIce, oldHeading, oldSpeed, MotionYaw & 0xFFFF, p.Speed,
                            IceStrength(strength), out heading, out speed);

                    MotionYaw = heading;
                    p.Speed = speed;
                }
                else
                {
                    _slide = -1;
                    Frictionless = false;
                    _iceCarry = 0.0;
                }
            }
            else if (CurrentState == State.Swimming)
            {
                int previous = _slide;

                _slide = bits - 1;

                if (_slide == -1)
                    _slide = previous;

                angle = CurrentPush;
            }
            else
            {
                _slide = -1;
            }

            _ownSpeed = -1;

            // MODERN OFF AN ICE SLOPE (UW2 level 4, the ice slope 50-53/61): the original keeps slide after the slope (a global) and pushes with no angle on
            // the flat ice after it; munge_vectors then takes about a sixteenth of the speed a call. The core's frictionless
            // motion keeps its velocity whatever this says, so Original and Smooth slide on, as the original; Modern's motor
            // takes the speed as it is and would brake to a stop. Modern leaves the push out where no slope pushes this frame.
            bool modernIdlePush = Modern && CurrentState == State.Ice && angle == 0;

            if (_slide != -1 && !modernIdlePush)
            {
                int direction = 0;

                if (_slide <= 3)
                {
                    if (_slide > 1)
                        direction = 0x4000;

                    if ((_slide & 1) == 0)
                        direction += 0x8000;
                }

                UWMotionVariantUw2.MungeVectors(UWMotionVariantUw2.MungeAdd, MotionYaw & 0xFFFF, p.Speed, direction & 0xFFFF, angle, 0x20,
                    out int heading, out int speed);

                if (angle != IceSlopePush)
                {
                    _ownHeading = MotionYaw & 0xFFFF;
                    _ownSpeed = p.Speed;
                }

                if (speed > ForwardSpeed)
                    speed = ForwardSpeed;

                MotionYaw = heading;
                p.Speed = speed;
            }

            return elasticity;
        }

        /// <summary>
        /// THE ICE'S STRENGTH for this frame. Modern and Smooth must not steer on ice
        /// at full speed, the original cannot. The original's strength falls with the old speed and is 0 or
        /// less at a run (0x3AC: 20 steps of 0x2F take 80, the most grip gives 56), and munge_vectors then
        /// keeps the old motion whole: no steering, the slide goes on at full speed. PerFrame's floor of 1
        /// would turn that into a steer of 1/64 per frame, many frames a second. So 0 or less stays 0, and in the
        /// precision mode the strength is scaled to the frame's ticks with the fraction carried between the
        /// frames (as the ramp's), so a small grip is not raised to 1 at a high frame rate either.
        /// </summary>
        private int IceStrength(int perOriginalFrame)
        {
            return IceStrengthPerFrame(perOriginalFrame, Params.Precise, FrameTicks(), ref _iceCarry);
        }

        /// <summary>IceStrength's rule without the motion (for the checks): 0 or less is 0 and clears the
        /// carry; without the precision mode the original's per-call value; with it the value scaled to
        /// frameTicks of OriginalFrameTicks, the fraction carried in carry.</summary>
        public static int IceStrengthPerFrame(int perOriginalFrame, bool precise, double frameTicks, ref double carry)
        {
            if (perOriginalFrame <= 0)
            {
                carry = 0.0;

                return 0;
            }

            if (!precise)
                return perOriginalFrame;

            double exact = (perOriginalFrame * frameTicks / OriginalFrameTicks) + carry;
            int whole = UWRounding.Floor(exact);

            carry = exact - whole;

            return whole;
        }

        /// <summary>The ice's strength per original frame (PHYSICS.C:416-425): (bits &lt;&lt; 3) + 8 less
        /// (old speed / 0x2F) &lt;&lt; 2, 0x10 more under the speed 0x2F, else when speeding up 8 more on the
        /// flat and 4 less on a slope. bits is the floor terrain's bits 3-5 (7 has no ice effects).</summary>
        public static int IceGrip(int bits, int oldSpeed, int speed, bool onSlope)
        {
            int strength = (bits << 3) + 8 - ((oldSpeed / IceSlopePush) << 2);

            if (oldSpeed < IceSlopePush)
                strength += 0x10;
            else if (speed > oldSpeed)
                strength += onSlope ? -4 : 8;

            return strength;
        }

        /// <summary>The ice strength's fraction below one unit carried between the frames (Precise).</summary>
        private double _iceCarry;

        /// <summary>The slopes' tile types (rising north, south, east, west).</summary>
        private const int SlopeFirstType = 6;

        private const int SlopeLastType = 9;

        /// <summary>An ice slope pushes with this speed (and it marks the ice's speed steps).</summary>
        public const int IceSlopePush = 0x2F;

        /// <summary>A current pushes with this speed.</summary>
        public const int CurrentPush = 0x8D;

        /// <summary>(dt * TurnStep) * (TurnInput / 4) / 4, in 16 bits - with FineTicks in 32 bits
        /// and shifted back.</summary>
        private int Turn(int dt)
        {
            int turnStep = _world.Session.Game.Motion.ScaleTurn(_world.Session.Rules.Motion.TurnStep, (int)CurrentState);

            if (Params.FineTicks)
                return (int)((((long)dt * turnStep * (TurnInput / 4)) / 4) >> 8);

            return I16(I16(I16(dt * turnStep) * (TurnInput / 4)) / 4);
        }

        /// <summary>
        /// CalculateMotionFromCommand_seg008_BEC (56597): the target speed of the command, the
        /// motion yaw from the camera yaw with the command's offset (back 0x8000, the slides
        /// +-0x4000), the side. Walk turns the camera by the turn input first and targets
        /// (Walk &gt;&gt; 2) * ForwardSpeed / 32. The standing jump (6) needs a player at rest - no
        /// vertical speed, no gravity, no speed - and then runs forward at half speed into the
        /// jump (7): vertical speed 0x263, cut to 5/6 above a fine z of 0x280 and then to 2/3 of
        /// that above 0x2C0, gravity -2 under Leap, -4 otherwise; the jump and the stop leave the
        /// motion yaw untouched. Fly up and down (0xC, 0xD) set +-0x8D and no gravity.
        /// </summary>
        private int MotionFromCommand(int dt)
        {
            UWMotionParams p = Params;
            int yaw = CameraYaw;
            int target = 0;
            bool setYaw = true;

            _commandOffset = 0;

            switch (GatedCommand)
            {
                case Command.None:
                    target = 0;
                    setYaw = false;
                    break;

                case Command.Walk:
                    CameraYaw = (CameraYaw + Turn(dt)) & 0xFFFF;
                    yaw = CameraYaw;
                    MotionYaw = CameraYaw;
                    target = I16(I16((Walk >> 2) * ForwardSpeed) / 32);
                    Side = 0;
                    break;

                case Command.Free:
                    CameraYaw = (CameraYaw + Turn(dt)) & 0xFFFF;
                    yaw = (CameraYaw + FreeOffset) & 0xFFFF;
                    target = FreeTarget();
                    Side = 0;
                    _commandOffset = FreeOffset;
                    break;

                case Command.StandingJump:
                    if (p.Vz != 0 || p.Gravity != 0 || p.Speed != 0)
                        break;

                    MotionYaw = CameraYaw;
                    target = ForwardSpeed / 2;
                    p.Speed = target;
                    Side = 0;
                    TakeOff();
                    setYaw = false;
                    break;

                case Command.Jump:
                    TakeOff();
                    setYaw = false;
                    break;

                case Command.Back:
                    yaw = (CameraYaw - 0x8000) & 0xFFFF;
                    target = Modern ? ModernAside(ModernWalk()) : BackSpeed;
                    Side = -2;
                    _commandOffset = -0x8000;
                    break;

                case Command.SlideLeft:
                    yaw = (CameraYaw - 0x4000) & 0xFFFF;
                    target = Modern ? ModernAside(ModernWalk()) : SlideSpeed;
                    Side = -1;
                    _commandOffset = -0x4000;
                    break;

                case Command.SlideRight:
                    yaw = (CameraYaw + 0x4000) & 0xFFFF;
                    target = Modern ? ModernAside(ModernWalk()) : SlideSpeed;
                    Side = 1;
                    _commandOffset = 0x4000;
                    break;

                case Command.FlyUp:
                    Side = 0;
                    p.Vz = _world.Session.Rules.Motion.Speed.Fly;
                    p.Gravity = 0;
                    break;

                case Command.FlyDown:
                    Side = 0;
                    p.Vz = -_world.Session.Rules.Motion.Speed.Fly;
                    p.Gravity = 0;
                    break;
            }

            if (setYaw)
                MotionYaw = yaw & 0xFFFF;

            return target;
        }

        /// <summary>
        /// THE SPEED OF A FREE DIRECTION. With the gamepad a stick is never exactly sideways or back, so its direction is
        /// always Free (the keys' S+D too). The
        /// original knows only its four directions with their own speeds - forward the walk, sideways
        /// SlideSpeed, back BackSpeed -, so a free direction takes the speed between them by its
        /// angle: from the walk's straight ahead to SlideSpeed at the side, from there to BackSpeed
        /// straight back. Side and back scale with the walk like forward (a stick's deflection,
        /// UWPlayerMovement.StickWalk), so a full stick or the keys give the original's values.
        /// This keeps the original's speeds over the milder side and back speeds of today's shooters, which would make
        /// dodging easier.
        /// </summary>
        private int FreeTarget()
        {
            int forward = I16(I16((Walk >> 2) * ForwardSpeed) / 32);
            int side = Modern ? ModernAside(Walk) : (int)((long)SlideSpeed * Walk / WalkRun);
            int back = Modern ? ModernAside(Walk) : (int)((long)BackSpeed * Walk / WalkRun);
            int angle = System.Math.Abs((int)(short)(FreeOffset & 0xFFFF));

            if (angle <= 0x4000)
                return forward + (int)((long)(side - forward) * angle / 0x4000);

            return side + (int)((long)(back - side) * (angle - 0x4000) / 0x4000);
        }

        /// <summary>The walk value Modern's back and slides scale by: the input's (the modern scheme's
        /// keys and stick, the slow walk lowering it, for sideways and backwards too), else the run's (the classic
        /// scheme's keys and the pointer's
        /// bottom zone send no walk with them, as the original's fixed speeds need none).</summary>
        private int ModernWalk()
        {
            return Walk > 0 ? Walk : WalkRun;
        }

        /// <summary>Modern's speed to the side and back: three
        /// quarters of the walk's forward speed at the walk value walk.</summary>
        private int ModernAside(int walk)
        {
            return (I16(I16((walk >> 2) * ForwardSpeed) / 32) * 3) / 4;
        }

        /// <summary>Case 7 of the command: the take-off.</summary>
        private void TakeOff()
        {
            UWMotionParams p = Params;
            UWRulesMotion.JumpRules rules = _world.Session.Rules.Motion.Jump;

            p.Vz = rules.Speed;

            if (p.Z > 0x280)
            {
                p.Vz = I16(p.Vz * 5) / 6;

                if (p.Z > 0x2C0)
                    p.Vz = I16(p.Vz << 1) / 3;
            }

            p.Gravity = (Abilities & AbilityLeap) != 0 ? rules.LeapGravity : rules.Gravity;

            // The precision mode integrates the arc continuously; without the half frame of
            // gravity the original never adds at the take-off, the apex stays the original's.
            if (p.Precise)
                p.Vz -= JumpEulerOffset;
        }

        /// <summary>
        /// The player's callback seg008_1B2A_BB3 (56557): off the ground (0x1000) with no vertical
        /// speed and a speed below three tenths of the forward speed the velocity is zeroed and
        /// the sub-step undone - a slow player holds at a ledge; a fast one walks off it and the
        /// core sets his gravity.
        /// </summary>
        private bool Callback(ref int flags)
        {
            UWMotionParams p = Params;

            if ((flags & 0x1000) != 0 && p.Vz == 0 && I16(p.Speed * 10) < I16(ForwardSpeed * 3))
            {
                p.Vx = 0;
                p.Vy = 0;

                return true;
            }

            return false;
        }

        /// <summary>
        /// ApplyPlayerMotion_seg008_90D (56239): the tile relink when the tile changed (the host's,
        /// TileChanged), the head-on stop (an impact with the heading still the motion yaw zeroes
        /// the speed), the deflection (the heading changed: the motion yaw takes it, and while
        /// sliding the camera turns towards heading - the command's offset by at most 0x400 per
        /// frame), the impact block (impact &gt;&gt; 8, doubled while the vertical speed stands, an
        /// Acrobat check against twice the value cuts it by (30 - skill) / 30, above 3 it hurts,
        /// above 1 - or still airborne - it sounds at value * 4 - 60), then ProcessPlayerTileState
        /// with the new contact state and UpdateNeeded cleared.
        /// </summary>
        private void ApplyMotion()
        {
            UWMotionParams p = Params;

            ApplyTile();

            int heading = p.Heading & 0xFFFF;
            bool isUw2 = _world.Session.Game.Facts.Motion.IceAndCurrents;

            // The second game gives the player's own motion back after a current (lasth, lasts).
            if (isUw2 && _ownSpeed != -1)
            {
                MotionYaw = _ownHeading;
                p.Speed = _ownSpeed;
            }

            // The head-on stop; the second game's only on the ground, off the ice, without a current.
            bool stops = !isUw2 || (p.Gravity == 0 && (CurrentState != State.Ice || IceGripAsGround) && _ownSpeed == -1);

            if (p.Impact != 0 && heading == (MotionYaw & 0xFFFF) && stops)
            {
                p.Speed = 0;
                Last.HeadOnStop = true;
            }

            if (heading != (MotionYaw & 0xFFFF))
            {
                MotionYaw = heading;
                Last.Deflected = true;

                int target = (heading - _commandOffset) & 0xFFFF;

                // The second game's view follows only while no current or slope pushes (slide == -1).
                if ((p.Style & UWMotionParams.SlideStyle) != 0 && (!isUw2 || _slide == -1))
                {
                    int diff = I16(CameraYaw - target);
                    int abs = diff < 0 ? -diff : diff;
                    int follow = PerFrame(_world.Session.Game.Facts.Motion.FacingFollow);

                    if (abs < follow)
                        CameraYaw = target;
                    else if ((diff & 0xFFFF) < 0x7FFF)
                        CameraYaw = (CameraYaw - follow) & 0xFFFF;
                    else
                        CameraYaw = (CameraYaw + follow) & 0xFFFF;
                }
            }

            ApplyImpact(p.Vz != 0);
            ProcessTileState(p.Contact, false);
            UpdateNeeded = false;
        }

        /// <summary>The tile relink of ApplyPlayerMotion: the host's, when the tile changed.</summary>
        private void ApplyTile()
        {
            UWMotionParams p = Params;
            int tileX = (p.X >> 8) & 0x3F;
            int tileY = (p.Y >> 8) & 0x3F;

            if (tileX != CurrentTileX || tileY != CurrentTileY)
            {
                Last.TileChanged = true;
                Last.OldTileX = CurrentTileX;
                Last.OldTileY = CurrentTileY;
                CurrentTileX = tileX;
                CurrentTileY = tileY;
            }
        }

        /// <summary>The impact block of ApplyPlayerMotion: the value doubled while the vertical speed
        /// stands (doubled), the Acrobat check, the damage and the landing sound.</summary>
        private void ApplyImpact(bool doubled)
        {
            UWMotionParams p = Params;

            if (p.Impact != 0 && p.Elasticity > 0)
            {
                UWRulesMotion.ImpactRules rules = _world.Session.Rules.Motion.Impact;
                int value = (p.Impact & 0xFFFF) >> 8;

                // The second game's world of levels 65 to 72 hurts nobody falling (the value goes to 0
                // before the doubling, as there).
                if (!_world.Session.Game.Motion.FallHurts(LevelNumber))
                    value = 0;

                if (doubled)
                    value <<= 1;

                if (UWSkillCheck.IsSuccess(_world.Session.SkillCheck.Check(AcrobatSkill, value * rules.AcrobatCheckFactor)))
                    value = I16(value * (rules.AcrobatFull - AcrobatSkill)) / rules.AcrobatFull;

                Last.ImpactValue = value;

                if (value > rules.DamageThreshold)
                    Last.FallDamage = value;

                if (value > 1 || (p.Contact & UWMotionTables.ContactAirborne) != 0)
                {
                    Last.LandingSound = true;
                    Last.LandingVolume = (value * 4) - 60;
                }

                p.Impact = 0;
            }
        }

        // ------------------------------------------------- Modern: the character motor

        /// <summary>
        /// One frame of Modern. The shared part as the core's frame has it (InitialCalc: the command,
        /// the ramp, the jump, the fly commands, the ignore mask), then the motor: the velocity along
        /// the motion yaw at the params' speed - the original reads no command in the air, so in the
        /// air the speed stands as it took off -, the vertical speed and gravity, the ledge rule of
        /// the player's callback (below three tenths of the forward speed, not falling), no fall under
        /// levitation or flight. Back into the params: the position with its fractions, the vertical
        /// speed and gravity, the contact state; a landing makes the impact the core's bounce would
        /// (the vertical speed over 15, times 15 less the elasticity), doubled where the core bounces
        /// on (its vertical speed after the bounce at 0x8D or more). Then the tile, the impact, the
        /// tile state - the shared rest of ApplyPlayerMotion; no head-on stop, no deflection.
        /// </summary>
        private void ModernFrame(int dt)
        {
            UWMotionParams p = Params;

            if (_motor == null)
                _motor = NewMotor();

            InitialCalc(dt);

            // On the ground before the state machine's jump is taken over (ModernTakeOver starts it there).
            bool groundedBefore = _motor.Grounded;

            ModernTakeOver();

            IUWModernMotor m = _motor;
            double yaw = (p.Heading & 0xFFFF) * (System.Math.PI * 2.0 / 65536.0);
            double ticks = p.FineTicks ? dt / (double)UWMotionParams.FineTicksPerTick : dt;
            bool floats = (Abilities & (AbilityLevitate | AbilityFly)) != 0;

            m.Vx = System.Math.Sin(yaw) * p.Speed / 65536.0;
            m.Vy = System.Math.Cos(yaw) * p.Speed / 65536.0;
            m.NoFall = floats;

            // THE SECOND GAME'S ICE BOUNCES off walls as the core does there (in Modern only
            // on ice): InitialCalc gives the bounce style and the ice's elasticity (0xF - bits; 5 on ice without
            // its effects). Everywhere else the motor slides along walls.
            m.WallBounce = CurrentState == State.Ice && p.Gravity == 0 && (p.Style & UWMotionParams.SlideStyle) == 0 ? p.Elasticity : -1;
            m.HoldAtLedges = !floats && p.Vz == 0 && I16(p.Speed * 10) < I16(ForwardSpeed * 3);

            if (m.Grounded && (p.Vz > 0 || p.Gravity != 0))
                m.Jump(p.Vz, p.Gravity);

            // A JUMP FROM THE GROUND keeps no speed into a wall the body stands at (GitHub issue 33,
            // UWCharacterMotor.DropSpeedIntoContacts); the speed kept in the air is what is left (below). Asked
            // after the velocity is set: the take-off itself usually comes from ModernTakeOver, before it.
            if (groundedBefore && !m.Grounded && p.Vz > 0)
                m.DropSpeedIntoContacts();

            double fallGravity = m.Gravity != 0.0 ? m.Gravity : UWModernMotors.FallGravity;

            int speedBeforeWall = p.Speed;

            m.Advance(ticks);
            m.WallBounce = -1;

            // BOUNCING as the core's (UWMotionParams.Elastic): a landing turns the vertical speed round whole
            // and takes off again with the fall's gravity, without an impact, while it is at least the core's
            // settling speed 0x8D (do_zbounce: below it the mover rests).
            bool bounced = false;

            // A FALL INTO WATER STOPS DEAD, without an impact (UW2: a teleport's falling arrival over
            // water does not hurt, in Modern as in Classic and the original). do_zbounce, before any bounce: on the floor (no object
            // landed on) with the water's terrain bits (IUWMotionVariant.LandsInWater) stop_me, the splash by the mass, and
            // return - no impact for the damage (uw2 MOTION.C:514-528, uw1 MOTION.C:505-509; UWMotionCore's zbounce).
            bool intoWater = m.LandedVz < 0.0 && !m.OnObject && _world.Session.Game.Motion.LandsInWater(m.GroundTerrain);

            if (intoWater)
            {
                int mass = 0;

                if (_properties.TryGet(UWObjectMechanics.AdventurerObjectId, out UWCommonObjectProperties.Entry self))
                    mass = self.MassTenthStones & 0xFFF;

                int splash = _world.Session.Game.Motion.WaterLandingSound(mass, out int splashVolume);

                m.Vx = 0.0;
                m.Vy = 0.0;
                p.Speed = 0;
                _world.PlaySoundAt(splash, UWRounding.Floor(m.X * 8.0), UWRounding.Floor(m.Y * 8.0), splashVolume);
            }

            if (!intoWater && p.Elastic && m.LandedVz < 0.0 && -m.LandedVz >= FlySpeed)
            {
                m.Jump(-m.LandedVz, fallGravity);
                bounced = true;
            }

            // A wall met in the air took the motion into it: the speed and the motion yaw the
            // next frames keep in the air are what is left (the original reads no command there).
            if (System.Math.Abs(m.Vx - (System.Math.Sin(yaw) * p.Speed / 65536.0)) > 1.0e-12
                || System.Math.Abs(m.Vy - (System.Math.Cos(yaw) * p.Speed / 65536.0)) > 1.0e-12)
            {
                double speed = System.Math.Sqrt((m.Vx * m.Vx) + (m.Vy * m.Vy)) * 65536.0;

                p.Speed = UWRounding.Floor(speed + 0.5);

                if (p.Speed > 0)
                    MotionYaw = UWRounding.Floor((System.Math.Atan2(m.Vx, m.Vy) * 65536.0 / (System.Math.PI * 2.0)) + 0.5) & 0xFFFF;
            }

            ModernWriteBack();
            ApplyTile();

            // THE IMPACTS as the core's: a wall met in the air adds the speed it took into the wall times
            // (15 - elasticity) / 15 (TurnAlongWall's bounce, so a jump that
            // bounces off a ledge's face does damage), doubled while the body is still in the air;
            // a landing the core's bounce (the vertical speed over 15, times 15 less the elasticity),
            // doubled where the core bounces on (its vertical speed after the bounce at 0x8D or more).
            bool doubled = !m.Grounded;

            // The shadow ramp's share (WallImpactShare): with a quick ramp, a jump from a short run hurts as the
            // original's from the same run.
            if (m.WallImpact > 0.0)
                p.Impact = I16(p.Impact + (I16(UWRounding.Floor(m.WallImpact * WallImpactShare(speedBeforeWall)) * (15 - p.Elasticity)) / 15));

            if (m.LandedVz < 0.0 && !bounced && !p.Elastic && !intoWater)
            {
                int vz = (int)m.LandedVz;
                int bounce = -(vz / 15);

                p.Impact = I16(p.Impact + System.Math.Abs(I16(bounce * (15 - p.Elasticity))));
                doubled = I16(bounce * p.Elasticity) >= FlySpeed;
            }

            if (p.Impact != 0)
                ApplyImpact(doubled);

            // The snapshot before the state machine: what it does to the vertical speed and gravity
            // (the levitation's decay, the slow fall's cap, the fall's gravity) is taken over next frame.
            ModernSnapshot();
            ProcessTileState(p.Contact, false);
            UpdateNeeded = false;
        }

        /// <summary>The params' state into the motor where it changed from outside since Modern's
        /// last frame (the first frame, a placement, the easy step, a bounce, the state machine's
        /// gravity and vertical speed).</summary>
        private void ModernTakeOver()
        {
            UWMotionParams p = Params;
            IUWModernMotor? m = _motor;

            if (m == null)
                return;

            if (p.X != _modernX || p.Y != _modernY || p.Z != _modernZ
                || p.XFrac != _modernXFrac || p.YFrac != _modernYFrac || p.ZFrac != _modernZFrac)
            {
                m.Place((p.X + (p.XFrac / 256.0)) / 256.0, (p.Y + (p.YFrac / 256.0)) / 256.0, p.Z + (p.ZFrac / 256.0));

                if ((p.Contact & UWMotionTables.ContactAirborne) != 0 || p.Gravity != 0 || p.Vz != 0)
                    m.Jump(p.Vz, p.Gravity);
            }

            if (p.Vz != _modernVz || p.Gravity != _modernGravity)
            {
                if (m.Grounded && (p.Vz > 0 || p.Gravity != 0))
                    m.Jump(p.Vz, p.Gravity);
                else
                {
                    m.Vz = p.Vz;
                    m.Gravity = p.Gravity;
                }
            }
        }

        /// <summary>The motor's state into the params: the position in fine units and their
        /// fractions, the vertical speed and gravity (none on the ground), the contact state - in the
        /// air 0x10, on an object the ground, on a floor the core's own sample at the spot
        /// (ProcessMotionTileHeights, as PlacePlayerInTile takes it: the water edge too), unless that
        /// sample finds no support, then the terrain of the floor the motor stands on.</summary>
        private void ModernWriteBack()
        {
            UWMotionParams p = Params;
            IUWModernMotor? m = _motor;

            if (m == null)
                return;

            double x = m.X * 256.0;
            double y = m.Y * 256.0;
            double z = m.Zf;

            p.X = UWRounding.Floor(x) & 0xFFFF;
            p.Y = UWRounding.Floor(y) & 0xFFFF;
            p.Z = UWRounding.Floor(z) & 0xFFFF;
            p.XFrac = UWRounding.Floor((x - System.Math.Floor(x)) * 256.0) & 0xFF;
            p.YFrac = UWRounding.Floor((y - System.Math.Floor(y)) * 256.0) & 0xFF;
            p.ZFrac = UWRounding.Floor((z - System.Math.Floor(z)) * 256.0) & 0xFF;
            p.Heading = MotionYaw & 0xFFFF;

            if (m.Grounded)
            {
                p.Vz = 0;
                p.VzFrac = 0;
                p.Gravity = 0;

                if (m.OnObject)
                    p.Contact = UWMotionTables.ContactGround;
                else
                {
                    Core.SetCalc(p.X >> 5, p.Y >> 5, (p.Z >> 3) & 0x7F, _radius, _height, 1);
                    Core.ProcessMotionTileHeights(p.Step);

                    int contact = Core.ContactStateOf(Core.Flags | Core.AllFlags);

                    p.Contact = (contact & UWMotionTables.ContactAirborne) != 0 ? 1 << m.GroundTerrain : contact;
                }
            }
            else
            {
                p.Vz = I16((int)m.Vz);
                p.Gravity = (int)m.Gravity;
                p.Contact = UWMotionTables.ContactAirborne;
            }
        }

        /// <summary>The params as this frame leaves them, to tell an outside change at the next.</summary>
        private void ModernSnapshot()
        {
            UWMotionParams p = Params;

            _modernX = p.X;
            _modernY = p.Y;
            _modernZ = p.Z;
            _modernXFrac = p.XFrac;
            _modernYFrac = p.YFrac;
            _modernZFrac = p.ZFrac;
            _modernVz = p.Vz;
            _modernGravity = p.Gravity;
        }

        // ------------------------------------------------- The state machine

        /// <summary>
        /// ProcessPlayerTileState_seg008_1B2A_3D (55080). TWO PARTS: the state part runs on a changed
        /// contact state (or forced) - water or the player's water-edge state (0x22) make him swim
        /// unless he walks on water (SetPlayerDataOxB9: the counter 0x60 and the weapon put away
        /// when the water kind itself is under him, 0x10 at the edge, which the clearing below
        /// undoes), lava is state 2, and off the ground the abilities decide: levitate 4, fly 5,
        /// slow fall 6; then the speeds, and out of water the counter 0. THE AIRBORNE PART RUNS ON
        /// EVERY CALL - the early exit of an unchanged state jumps to it (label D8), not past it,
        /// so the player does not hover on after letting go of E, as in the original: off the ground with levitate or fly gravity is 0 and the vertical speed decays
        /// to four fifths a frame (zero at ten or below) - so a tap of E rises and stops; otherwise
        /// gravity -4 if none, and under slow fall a vertical speed at or below -0x5E is set to
        /// -0x5E and the speed halved (zero below 0x14), frame after frame - the fall is capped and
        /// the momentum gone within a few frames, as in the original.
        /// </summary>
        private void ProcessTileState(int state, bool force)
        {
            UWMotionParams p = Params;

            if (state != PreviousTileState || force)
                ProcessStateChange(state);

            // Label D8: every call.
            if ((state & UWMotionTables.ContactAirborne) != 0)
            {
                if ((Abilities & (AbilityLevitate | AbilityFly)) != 0)
                {
                    p.Gravity = 0;

                    int abs = p.Vz < 0 ? -p.Vz : p.Vz;

                    p.Vz = abs <= 10 ? 0 : p.Precise ? Decay(p.Vz, 0.8) : I16(p.Vz * 4) / 5;
                }
                else
                {
                    if (p.Gravity == 0)
                        p.Gravity = -4;

                    if ((Abilities & AbilitySlowFall) != 0 && p.Vz <= -0x5E)
                    {
                        p.Vz = -0x5E;
                        p.Speed = p.Speed > 0x14 ? (p.Precise ? Decay(p.Speed, 0.5) : p.Speed / 2) : 0;
                    }
                }
            }
        }

        /// <summary>The state part of ProcessPlayerTileState (labels 56 to D3). The swim counter
        /// PD[0xB9] it sets there - 0x60 entering water, 0x10 at the edge, 0 out of the water - is
        /// UWPlayerTerrainRules': the core keeps no copy, the host's is the one the view, the missiles and the save game use.</summary>
        private void ProcessStateChange(int state)
        {
            State newState = State.Normal;

            PreviousTileState = state;

            if ((state & 0x22) != 0)
            {
                if ((Abilities & AbilityWaterWalk) == 0)
                {
                    if ((state & UWMotionTables.ContactWater) != 0)
                        Last.EnteredWater = true;

                    newState = State.Swimming;
                }
            }
            else if ((state & UWMotionTables.ContactLava) != 0)
                newState = State.Lava;
            else if ((state & UWMotionTables.ContactIce) != 0)
                newState = State.Ice;
            else if ((state & UWMotionTables.ContactAirborne) != 0)
            {
                if ((Abilities & AbilityLevitate) != 0)
                    newState = State.Levitating;
                else if ((Abilities & AbilityFly) != 0)
                    newState = State.Flying;
                else if ((Abilities & AbilitySlowFall) != 0)
                    newState = State.SlowFalling;
            }

            UpdateMotionState(newState);
        }

        /// <summary>
        /// UpdateMotionStateAndSwimming_seg008_E0C (56930): PD[0xB8]'s low bits and PD[0xB6]'s state,
        /// the three speeds as base * ratio / 10, and the motion weight: 0x60, or less when the
        /// carried load exceeds half the capacity - 0x60 - carried * 0x60 / (capacity * 2).
        /// </summary>
        private void UpdateMotionState(State state)
        {
            int stateIndex = (int)state;

            if (CurrentState != state)
                Last.StateChanged = true;

            SurfaceBits = s_surfaceBitsByState[stateIndex];
            CurrentState = state;

            // The speeds and the ramp are the rule set's (motion.*); the state's
            // share of them is the game's (IUWMotionVariant; the first game: tenths).
            UWRulesMotion rules = _world.Session.Rules.Motion;
            IUWMotionVariant motion = _world.Session.Game.Motion;

            ForwardSpeed = motion.ScaleSpeed(rules.Speed, rules.Speed.Forward, stateIndex, SwimmingSkill);
            SlideSpeed = motion.ScaleSpeed(rules.Speed, rules.Speed.Slide, stateIndex, SwimmingSkill);
            BackSpeed = motion.ScaleSpeed(rules.Speed, rules.Speed.Back, stateIndex, SwimmingSkill);

            if (MaxWeight != 0 && CarriedWeight * 2 > MaxWeight)
                MotionWeight = rules.MotionWeight - ((CarriedWeight * rules.MotionWeight) / (MaxWeight * 2));
            else
                MotionWeight = rules.MotionWeight;
        }

        /// <summary>seg008_1B2A_D85: the state re-applied (an ability spell ended or began) and the
        /// next frame forced.</summary>
        public void ReapplyState()
        {
            Last = default(FrameResult);
            ProcessTileState(Params.Contact, true);
            UpdateNeeded = true;
        }

        // ------------------------------------------------- Placement

        /// <summary>
        /// PlacePlayerInTile_seg008_6D1 (55985): the handler, everything zeroed, the tile's centre
        /// (tile * 256 + 0x80), the fine z from the table by the floor height plus 0x20 on a slope,
        /// the terrain sampled at the centre eighth (tile * 8 + 3) with step 8 for the contact state,
        /// the state applied, the next frame forced. The host links his object into the tile.
        /// </summary>
        public void PlaceInTile(int tileX, int tileY)
        {
            int type;
            int floor;
            int terrain;

            if (!_world.TryGetTile(tileX, tileY, out type, out floor, out terrain))
            {
                type = 1;
                floor = 0;
            }

            int z = PlaceZByFloor[floor & 0xF];

            if (type >= 0 && type < UWMotionTables.TileTraverseFlags.Length
                && (UWMotionTables.TileTraverseFlags[type] & 0x20) != 0)
                z += 0x20;

            Place((tileX << 8) + 0x80, (tileY << 8) + 0x80, z);
        }

        /// <summary>The loaded save's position (PLAYER.DAT 0x54, 0x56, 0x58 as fine x, y and z) and
        /// heading (0x5A): the same reset as PlaceInTile, at the exact spot.</summary>
        public void PlaceAt(int fineX, int fineY, int fineZ, int heading)
        {
            CameraYaw = heading & 0xFFFF;
            MotionYaw = CameraYaw;
            Place(fineX, fineY, fineZ);
        }

        /// <summary>
        /// THE FLOOR UNDER THE PLAYER MOVED - raise_up and put_down for ThePlayer (uw2 event/WORLDEV.C, the first game's
        /// the same): on a rising square feet below the new floor are set onto it (PN.z = height &lt;&lt; 6); on a sinking one
        /// feet on the old floor go down with it when the change was a step of one (adjust 1 or 3, setHeight), else the
        /// player is put in the air (parse_player_terr(0x10, 1)) and falls. Either way the next frame runs.
        ///
        /// WHY (UW2 level 3's oscillators): the frame's gate lets a player who neither moves nor
        /// falls stand, so a floor rising under a still player would leave his feet inside it until he moved, and he would fall
        /// through the level; a sinking one would leave him hanging. The terrain change tells the creatures and the things on the
        /// square, so it must tell the player too.
        /// </summary>
        public void FollowFloor(int oldZPos, int newZPos, bool setHeight)
        {
            UWMotionParams p = Params;
            int feet = FeetZPos;

            if (newZPos > oldZPos)
            {
                if (feet >= newZPos)
                    return;

                p.Z = (newZPos << 3) & 0xFFFF;
                p.ZFrac = 0;
            }
            else
            {
                if (feet != oldZPos)
                    return;

                if (setHeight)
                {
                    p.Z = (newZPos << 3) & 0xFFFF;
                    p.ZFrac = 0;
                }
                else
                    ProcessTileState(UWMotionTables.ContactAirborne, true);
            }

            UpdateNeeded = true;
        }

        /// <summary>player_setup with how 0 (uw2 motion/PHYSICS.C): placed near the ceiling, the fall starts at
        /// once with PN.acc[2] = -4. PlaceAt zeroes the gravity, and the frame's gate lets a player stand who
        /// neither moves nor falls, so without this they hung there until the next jump.</summary>
        public void StartFall()
        {
            Params.Gravity = JumpGravity;
            UpdateNeeded = true;
        }

        private void Place(int x, int y, int z)
        {
            UWMotionParams p = Params;

            Last = default(FrameResult);
            _handler.IgnoreMask = 0;
            p.Speed = 0;
            _shadowSpeed = 0.0;
            p.Gravity = 0;
            p.Ax = 0;
            p.Ay = 0;
            p.Vx = 0;
            p.Vy = 0;
            p.Vz = 0;
            p.Impact = 0;
            p.X = x & 0xFFFF;
            p.Y = y & 0xFFFF;
            p.Z = z & 0xFFFF;
            p.XFrac = 0;
            p.YFrac = 0;
            p.ZFrac = 0;
            p.VzFrac = 0;
            _rampCarry = 0;
            p.Step = 8;
            p.Index = 1;
            p.Heading = MotionYaw & 0xFFFF;
            CurrentTileX = (x >> 8) & 0x3F;
            CurrentTileY = (y >> 8) & 0x3F;
            MotionCommand = Command.None;

            Core.SetCalc(p.X >> 5, p.Y >> 5, p.Z >> 3, _radius, _height, 1);
            Core.ProcessMotionTileHeights(8);
            p.Contact = Core.ContactStateOf(Core.Flags | Core.AllFlags);

            ProcessTileState(p.Contact, false);
            UpdateNeeded = true;
        }

        // ------------------------------------------------- The pointer scheme

        /// <summary>The view's movement area in the original's pixels: dseg_7364 wide, dseg_7280
        /// high (the rectangle seg034_2F89_0 hands on, 172 by 113).</summary>
        public const int PointerAreaWidth = 172;

        public const int PointerAreaHeight = 113;

        /// <summary>The turn input at the far side edge is this times a third of the width over
        /// the width - 0x80 at most, about 127 at the area's real edge.</summary>
        public const int PointerTurnRange = 0x180;

        /// <summary>The walk value at the top edge is this times three fifths of the height over
        /// the height - about 115, a little above the W key's 0x70.</summary>
        public const int PointerWalkRange = 0xC0;

        /// <summary>dseg_768: the commands of the bottom fifth, by thirds of the width - slide
        /// left, back, slide right.</summary>
        public static readonly Command[] PointerBottomCommands = { Command.SlideLeft, Command.Back, Command.SlideRight };

        /// <summary>
        /// Whether the buttons drive the motion (seg034_2F89_4E labels 78 to 98): the left one
        /// alone, or the left one with the right while the fight mode is on (PD[0x5F] bit 1, set
        /// by SetInteractionMode for mode 2). Bit 0 is the left button, bit 1 the right.
        /// </summary>
        public static bool PointerDrives(int buttons, bool fightMode)
        {
            return buttons == 1 || ((buttons & 1) != 0 && fightMode);
        }

        /// <summary>
        /// THE POINTER SCHEME'S VALUES, seg034_2F89_4E (line 114173) labels 9B to 16A. The W key's walk and the A/D keys' turn
        /// are not scaled by the
        /// zone distance. x from the area's left, y from its BOTTOM, in the
        /// original's pixels; all divisions are the original's truncating idiv:
        /// <list type="bullet">
        /// <item>the bottom fifth (y &lt; h/5): the command of PointerBottomCommands by x * 3 / w,
        /// no walk, no turn;</item>
        /// <item>else the walk command (1), with a turn left of the first third
        /// -((w/3 - x) * 0x180) / w, right of the second (x - 2w/3) * 0x180 / w, and a walk above
        /// two fifths (y - 2h/5) * 0xC0 / h. The band between a fifth and two fifths turns
        /// without walking; its middle third stands still.</item>
        /// </list>
        /// </summary>
        public static void PointerCommand(int x, int y, int width, int height, out Command command, out int walk, out int turn)
        {
            walk = 0;
            turn = 0;

            if (width <= 0 || height <= 0)
            {
                command = Command.None;

                return;
            }

            if (height / 5 > y)
            {
                int third = (x * 3) / width;

                command = PointerBottomCommands[third < 0 ? 0 : third > 2 ? 2 : third];

                return;
            }

            if (width / 3 > x)
                turn = -((width / 3 - x) * PointerTurnRange) / width;

            if ((width * 2) / 3 < x)
                turn = ((x - ((width * 2) / 3)) * PointerTurnRange) / width;

            if ((height * 2) / 5 < y)
                walk = ((y - ((height * 2) / 5)) * PointerWalkRange) / height;

            command = Command.Walk;
        }

        /// <summary>
        /// Both buttons without the fight mode (labels 172 to 198): the jump, unless the player
        /// is in the air (params +0x25 bit 0x10) or swims (PD[0xB8] = 1), then the walk command.
        /// The walk and turn values are NOT cleared there, so the last frame's carry on - a run
        /// with the left button and the right added jumps on the run, and held, jumps again on
        /// every landing.
        /// </summary>
        public Command PointerJumpCommand
        {
            get { return MayJump ? Command.Jump : Command.Walk; }
        }

        /// <summary>parse_playin's test (motion/PLAYMOVE.C:172, 183): in the air or swimming a jump is the walk.</summary>
        private bool MayJump => !IsAirborne && SurfaceBits != 1;

        /// <summary>The same test for a jump from any input, here where they all arrive: the jump key, the right
        /// button with the pointer free and the pad reach the core as a pressed jump, past PointerJumpCommand,
        /// so one cannot jump while swimming, by key or by mouse.</summary>
        private Command GatedCommand
        {
            get
            {
                bool jump = MotionCommand == Command.Jump || MotionCommand == Command.StandingJump;

                return jump && !MayJump ? Command.Walk : MotionCommand;
            }
        }

        // ------------------------------------------------- The easy movement

        /// <summary>The gate of the easy movement (labels 21D and 228, see seg008_1B2A_216 in UWEasyMovement): nothing,
        /// not even a turn, while gravity acts or the speed has reached the motion weight. A
        /// rising or sinking levitation (gravity 0) may step.</summary>
        public bool MayEasyMove
        {
            get { return Params.Gravity == 0 && Params.Speed < MotionWeight; }
        }

        /// <summary>After a turn of the easy movement: the caller of the step (seg034_2F89_334)
        /// clears the speed, as after a step.</summary>
        public void EndEasyTurn()
        {
            Params.Speed = 0;
        }

        /// <summary>
        /// THE EASY STEP of the original, seg008_1B2A_216 (line 55427) from label 253 on.
        /// <list type="number">
        /// <item>The target: half a tile (0x80 fine) along the camera's yaw, the yaw as a signed
        /// byte heading (idiv by 0x100); backwards a quarter tile (0x40) along the yaw plus half a
        /// circle (shr 8). The offset is GetCoordinateInDirection's, coarse table and all.</item>
        /// <item>The test: CheckIfItemFitsInTile for the adventurer (0x7F, index 1) at the
        /// target's eighth and the player's coarse z, with the step allowance 8; the may-drop flag
        /// is the W command's (the original's +2) or Levitate/Fly (abilities 0x14). No fit, no
        /// step.</item>
        /// <item>Without the W command the floor kind must not change: a target that is neither
        /// ground (1) nor the previous tile state is refused - so a plain step does not go from
        /// the shore into water, but goes from water onto the shore and on in water - unless it
        /// is the air (0x10) and the player floats.</item>
        /// <item>The move: the new fine position (fractions dropped), the tile; the height of
        /// the fit when the player neither runs nor floats or the new height lies at most 8 below
        /// him, else he keeps his height and, unless he floats, gravity -4 starts the fall.</item>
        /// <item>ProcessPlayerTileState with the fit's state; the caller clears the speed.</item>
        /// </list>
        /// ALSO HERE: the step's own trigger loop (labels 4FB to 5C0),
        /// ScanForCollisions around the new spot and every a_move trigger in reach to the world
        /// (IUWMotionWorld.TriggerMove) - after every step.
        /// The PIT bits written into the player object's frame word are the host's animation
        /// business.
        /// </summary>
        public bool EasyStep(int command, int cameraYaw)
        {
            UWMotionParams p = Params;

            if (!MayEasyMove)
                return false;

            int distance;
            int heading;
            bool run = false;

            if (command == UWEasyMovement.CommandStepBack)
            {
                distance = UWEasyMovement.BackwardDistance;
                heading = ((cameraYaw + 0x8000) & 0xFFFF) >> 8;
            }
            else if (command == UWEasyMovement.CommandStepForward || command == UWEasyMovement.CommandRunForward)
            {
                run = UWEasyMovement.AllowsDrop(command);
                distance = UWEasyMovement.ForwardDistance;
                heading = I16(cameraYaw) / 0x100;
            }
            else
                return false;

            bool floating = (Abilities & UWEasyMovement.FloatingAbilities) != 0;
            int x = p.X;
            int y = p.Y;

            UWMobileObjectMotion.StepInDirection(heading, distance, ref x, ref y);

            int standZ;
            int state;

            Core.Mover = Body;

            if (Modern)
            {
                // Decision 3 of the motor plan: the easy step asks the motor whether the body can
                // stand at the target; the state there is the motor's ground, or the core's sample.
                if (!ModernFits(x, y, run || floating, out standZ, out state))
                    return false;
            }
            else if (!Core.CheckIfItemFitsInTile(UWObjectMechanics.AdventurerObjectId, 1, I16(x) / 0x20, I16(y) / 0x20,
                (p.Z >> 3) & 0x7F, run || floating, UWEasyMovement.DropAllowanceZPos, out standZ, out state))
                return false;

            // Labels 34F to 376.
            if (!run && state != UWMotionTables.ContactGround && state != PreviousTileState
                && !(state == UWMotionTables.ContactAirborne && floating))
                return false;

            p.X = x & 0xFFFF;
            p.Y = y & 0xFFFF;
            p.XFrac = 0;
            p.YFrac = 0;
            CurrentTileX = (p.X >> 8) & 0x3F;
            CurrentTileY = (p.Y >> 8) & 0x3F;

            // Labels 471 to 4C7: the drop allowance is a literal 8 here as well.
            if ((!run && !floating) || (I16(p.Z) >> 3) - UWEasyMovement.DropAllowanceZPos <= standZ)
            {
                p.Z = standZ << 3;
                p.ZFrac = 0;
            }
            else
            {
                if (p.Gravity == 0 && !floating)
                    p.Gravity = -4;

                // STAYING UP IS BEING IN THE AIR (easy steps must not make footsteps while flying
                // high in Modern). simple_fizix's state comes from can_place at the player's own height, so one who stays
                // above the floor is airborne there (0x10); Modern's stand state is the floor's at the target. The
                // classic path samples at the player's height already.
                if (Modern)
                    state = UWMotionTables.ContactAirborne;
            }

            // The port's host reads the floor kind from the contact (swimming, lava); the original
            // leaves it to the next frame.
            p.Contact = state;

            ProcessTileState(state, false);
            p.Speed = 0;

            // Labels 4FB to 5C0: a scan at the new spot, and every a_move trigger in reach is told -
            // after every step, inside reach or not before. The world fires it (TriggerMove).
            Core.Mover = Body;
            Core.SetCalc(I16(p.X) / 0x20, I16(p.Y) / 0x20, (p.Z >> 3) & 0x7F, _radius, _height, 1);
            Core.ScanForCollisions(false, false);
            Core.SortCollisions();

            for (int at = (sbyte)Core.First; at < (sbyte)Core.First + (Core.Overlap & 0xFF) && at < Core.Count; at++)
            {
                UWMotionCore.Record record = Core.Records[at];

                if (record.Body.ItemId == UWObjectMechanics.MoveTriggerId)
                    _world.TriggerMove(1, record.Body.Index, (CurrentTileX + record.Dx) & 0x3F, (CurrentTileY + record.Dy) & 0x3F);
            }

            return true;
        }

        /// <summary>Modern's answer to the easy step: the motor at the player's spot and height asked
        /// whether it can stand at the target (fine x, y); the stand height in coarse z and the
        /// contact state there (an object carries as ground; a floor by the core's sample, or its
        /// terrain where the sample finds no support).</summary>
        private bool ModernFits(int x, int y, bool mayDrop, out int standZ, out int state)
        {
            UWMotionParams p = Params;

            standZ = 0;
            state = UWMotionTables.ContactGround;

            if (_motor == null)
                _motor = NewMotor();

            _motor.Place((p.X + (p.XFrac / 256.0)) / 256.0, (p.Y + (p.YFrac / 256.0)) / 256.0, p.Z + (p.ZFrac / 256.0));

            double ground;
            bool onObject;
            int terrain;

            if (!_motor.TryStand((x & 0xFFFF) / 256.0, (y & 0xFFFF) / 256.0, mayDrop, out ground, out onObject, out terrain))
                return false;

            standZ = UWRounding.Floor(ground) >> 3;

            if (onObject)
                return true;

            Core.SetCalc(I16(x) / 0x20, I16(y) / 0x20, standZ & 0x7F, _radius, _height, 1);
            Core.ProcessMotionTileHeights(p.Step);

            int contact = Core.ContactStateOf(Core.Flags | Core.AllFlags);

            state = (contact & UWMotionTables.ContactAirborne) != 0 ? 1 << terrain : contact;

            return true;
        }

        // ------------------------------------------------- The original's place for Modern's position

        /// <summary>How far, in eighths of a tile, OriginalSpot looks around the position (the
        /// difference is one or two eighths; nothing found within a tile keeps the position).</summary>
        public const int OriginalSpotReach = 8;

        /// <summary>
        /// THE NEAREST PLACE THE ORIGINAL ACCEPTS (a save from Modern can stick the player in the original):
        /// Modern's motor is a round body, the original's a square box
        /// of the COMOBJ radius (COLLIDE.C). The circle comes closer to a diagonal wall, to the outer corner of a
        /// rock tile and to a solid thing than the square's corner may, so a place Modern stands on can lie inside
        /// rock for the original - the original loads PLAYER.DAT's position as it is (read_player_data) and the
        /// player cannot move, and our own Original and Smooth stick there the same.
        ///
        /// The test is the original's can_place (CheckIfItemFitsInTile with the step allowance, a drop allowed:
        /// only rock and solid things count). The params' place when it passes; otherwise the nearest eighth
        /// around it that passes, by distance, the fraction within the eighth kept - so the shift is whole eighths,
        /// usually one or two. The height: where the floor at the new place lies above the feet, the floor.
        /// False and the params' place when nothing within OriginalSpotReach passes. The params stay as they are.
        /// </summary>
        public bool OriginalSpot(out int x, out int y, out int z)
        {
            UWMotionParams p = Params;

            x = p.X & 0xFFFF;
            y = p.Y & 0xFFFF;
            z = p.Z;

            int x8 = I16(p.X) / 0x20;
            int y8 = I16(p.Y) / 0x20;
            int feet = FeetZPos;

            Core.Mover = Body;

            if (OriginalFits(x8, y8, feet, out int stand))
                return true;

            int bestDistance = int.MaxValue;
            int bestDx = 0;
            int bestDy = 0;
            int bestStand = 0;

            for (int dy = -OriginalSpotReach; dy <= OriginalSpotReach; dy++)
            {
                for (int dx = -OriginalSpotReach; dx <= OriginalSpotReach; dx++)
                {
                    int distance = (dx * dx) + (dy * dy);

                    if (distance == 0 || distance >= bestDistance)
                        continue;

                    if (!OriginalFits(x8 + dx, y8 + dy, feet, out stand))
                        continue;

                    bestDistance = distance;
                    bestDx = dx;
                    bestDy = dy;
                    bestStand = stand;
                }
            }

            if (bestDistance == int.MaxValue)
                return false;

            x = (p.X + (bestDx * 0x20)) & 0xFFFF;
            y = (p.Y + (bestDy * 0x20)) & 0xFFFF;

            if (bestStand > feet)
                z = bestStand << 3;

            return true;
        }

        /// <summary>OriginalSpot's place taken into the params: what leaving Modern for Original or Smooth does.
        /// True when the player was moved.</summary>
        public bool MoveToOriginalSpot()
        {
            UWMotionParams p = Params;

            if (!OriginalSpot(out int x, out int y, out int z) || (x == (p.X & 0xFFFF) && y == (p.Y & 0xFFFF) && z == p.Z))
                return false;

            // The tile is left to the next frame, which notices a change and enters the new tile as any step does.
            p.X = x;
            p.Y = y;
            p.Z = z;

            return true;
        }

        private bool OriginalFits(int x8, int y8, int feet, out int stand)
        {
            return Core.CheckIfItemFitsInTile(UWObjectMechanics.AdventurerObjectId, 1, x8, y8, feet, true, Params.Step,
                out stand, out int _);
        }

        // ------------------------------------------------- Interventions

        /// <summary>StopFalling_seg008_D5B for the player's object: on the ground the vertical speed
        /// is 0x8D (a small hop), gravity off.</summary>
        public void StopFalling()
        {
            if (!IsAirborne)
                Params.Vz = FlySpeed;

            Params.Gravity = 0;
        }

        /// <summary>BouncePlayer_seg008_D9E (the quake trap): gravity -2 unless already -4, the
        /// vertical speed intensity * 0x2F / 4, the velocity of the frame halved.</summary>
        public void Bounce(int intensity)
        {
            UWMotionParams p = Params;

            if (p.Gravity != -4)
                p.Gravity = -2;

            p.Vz = I16(intensity * 0x2F) / 4;
            p.Vx /= 2;
            p.Vy /= 2;
        }

        /// <summary>set_jmp (uw2 motion/MOTION.C:843) for the player: when |vx| + |vy| is at least minimum * 0x2F, gravity
        /// -2 unless already -4, the vertical speed force * 0x2F / 2, the horizontal speed halved or, with stop, zero.
        /// False when the player was too slow.
        ///
        /// THE SPEED STAYS (level 33's ice slope): the original halves only the velocity of the move it is
        /// called in (set_jmp from the trigger in the middle of the move); the next move's space_to_motion takes the
        /// velocity from the full speed again (uw2 MOTION.C:213). Halving the speed as well would throw
        /// the player far too short. MODERN keeps no velocity in Vx/Vy (its motor has it), so there
        /// |vx| + |vy| comes from the speed along the motion yaw.</summary>
        public bool Jump(int force, bool stop, int minimum)
        {
            UWMotionParams p = Params;
            int vxy = System.Math.Abs(p.Vx) + System.Math.Abs(p.Vy);

            if (Modern)
            {
                double yaw = (MotionYaw & 0xFFFF) * (System.Math.PI * 2.0 / 65536.0);

                vxy = UWRounding.Floor(((System.Math.Abs(System.Math.Sin(yaw)) + System.Math.Abs(System.Math.Cos(yaw))) * p.Speed) + 0.5);
            }

            if (vxy < minimum * 0x2F)
                return false;

            if (p.Gravity != -4)
                p.Gravity = -2;

            p.Vz = I16(force * 0x2F) / 2;

            if (stop)
            {
                p.Vx = 0;
                p.Vy = 0;
            }
            else
            {
                p.Vx /= 2;
                p.Vy /= 2;
            }

            return true;
        }
    }
}

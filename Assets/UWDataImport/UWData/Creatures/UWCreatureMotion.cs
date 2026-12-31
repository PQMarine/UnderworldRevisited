#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MOTION OF A CREATURE on the engine-free core: the motion part of one creature update -
    /// NPCInitialProcessing_seg007_2488 from the handler choice (52747) to the heading comparison (52990) - with the three
    /// motion callbacks of UW.EXE: the land creature's seg006_1477_431, the flier's seg006_1477_5FE and the swimmer's
    /// seg006_1477_65E.
    /// The params come from the record as for a thrown object (see InitMotionParams_seg029_29EE_3CC in
    /// UWMobileObjectMotion), except that a creature starts at a random spot inside its eighth and gets the step height 8;
    /// the write-back is the creature's tail of ApplyProjectileMotion (see UWMobileObjectMotion.ApplyProjectileMotion):
    /// the eighth and the height, the heading byte, the gravity bit, the vertical speed field, the speed byte and the
    /// contact state - never a fine position.
    ///
    /// What the callbacks decide reaches the brain as the StepResult (ICritterHost): stuck (airborne), drowned, blocked at
    /// a water, lava or drop edge, a closed door or another object hit, the heading the wall turned, the ceiling a flier
    /// touched. The brain's own writes on those (the death animation, the interval) stay with it.
    ///
    /// Reading aid: the private notes motion-npc.md.
    /// </summary>
    public sealed class UWCreatureMotion
    {
        /// <summary>The three movers of the critter table (byte 0x0A bit 7 flier, bit 6 swimmer)
        /// with their own params block and handler: land 0x27A8 / 0x285C, flier 0x27D0 / 0x2868,
        /// swimmer 0x2820 / 0x2880.</summary>
        public enum Kind
        {
            Land = 0,

            Flier = 1,

            Swimmer = 2
        }

        /// <summary>The handler blocks (InitVariablesAndDelegates_seg006_1477_28E, 41231): the
        /// result flags ignored, the flags that call the callback, the terrain mask of
        /// GetCollisionHeightState - land {0, 0x1F30, 0x1010}, flier {0x1000, 0x700, 0x80}, swimmer
        /// {0x10, 0x1728, 0x10A8}.</summary>
        private static readonly int[] s_ignoreMaskByKind = { 0, 0x1000, 0x10 };

        private static readonly int[] s_callbackMaskByKind = { 0x1F30, 0x700, 0x1728 };

        private static readonly int[] s_terrainMaskByKind = { 0x1010, 0x80, 0x10A8 };

        /// <summary>COMOBJ byte 8 bit 3: the kind is lava-proof - in UW1 the fire elemental 0x78
        /// (levels 6 to 8), 0x7B, the kind of Tyball alone (level 7, 54/10, a flier), and the
        /// unnamed 0x7C (levels 8 and 9).</summary>
        public const int LavaProofResistanceBit = 8;

        /// <summary>The lava flag of the result.</summary>
        private const int LavaFlag = 0x20;

        /// <summary>The original's lava-proof quirk, kept by default (the rule set's
        /// quirks.lavaProofSpreadsToKind).</summary>
        public const bool LavaProofSpreadsToKind = true;

        /// <summary>The number of handler blocks, one per Kind.</summary>
        public const int KindCount = 3;

        /// <summary>The momentum a push hands the struck creature (seg029_29EE_3, loc.speed =
        /// 0xEB): the speed byte 5, one update of 1.8 eighths in the pusher's heading.</summary>
        public const int PushSpeed = 0xEB;

        private readonly IUWMotionWorld _world;

        private readonly UWCommonObjectProperties _properties;

        /// <summary>The core of the step (the static calc array 0x2768).</summary>
        public readonly UWMotionCore Core;

        /// <summary>The pre-state's own calc array (seg006_1477_367 works on a stack copy).</summary>
        public readonly UWMotionCore PreState;

        /// <summary>The three params blocks: slide style (+0x17 = 0x80), as InitVariablesAndDelegates
        /// sets them.</summary>
        private readonly UWMotionParams[] _paramsByKind =
        {
            new UWMotionParams { Style = UWMotionParams.SlideStyle },
            new UWMotionParams { Style = UWMotionParams.SlideStyle },
            new UWMotionParams { Style = UWMotionParams.SlideStyle }
        };

        private readonly UWMotionHandler[] _handlersByKind = new UWMotionHandler[3];

        // ------------------------------------------------- per-step scratch (the original's globals)

        private UWNpc? _npc;

        private UWNpc Npc => _npc ?? throw new InvalidOperationException("Step names the creature.");

        private UWMotionParams? _params;

        private UWMotionParams Params => _params ?? throw new InvalidOperationException("Step fills the parameters.");

        private StepResult _result;

        /// <summary>IsNPCActive_2440.</summary>
        private bool _active;

        /// <summary>LikelyNPCTileStates_2438: the terrain flags around the creature BEFORE the
        /// step (seg006_1477_367).</summary>
        private int _preState;

        /// <summary>XHome/YHome_247A/E: the creature's tile while it is written back.</summary>
        private int _homeX;

        private int _homeY;

        public UWCreatureMotion(IUWMotionWorld world, UWCommonObjectProperties properties)
        {
            _world = world;
            _properties = properties;
            Core = new UWMotionCore(world, properties);
            PreState = new UWMotionCore(world, properties);

            _handlersByKind[(int)Kind.Land] = new UWMotionHandler { Callback = LandCallback };
            _handlersByKind[(int)Kind.Flier] = new UWMotionHandler { Callback = FlierCallback };
            _handlersByKind[(int)Kind.Swimmer] = new UWMotionHandler { Callback = SwimmerCallback };
        }

        private UWCommonObjectProperties.Entry EntryOf(int itemId)
        {
            UWCommonObjectProperties.Entry entry;

            if (_properties.TryGet(itemId, out entry))
                return entry;

            return default;
        }

        private static int I16(int value)
        {
            return (short)value;
        }

        /// <summary>The mover of a table row (NPCInitialProcessing 52747-52775): bit 7 before bit 6.</summary>
        public static Kind KindOf(UWObjectClassProperties.Critter row)
        {
            if (row.IsFlier)
                return Kind.Flier;

            return row.IsSwimmer ? Kind.Swimmer : Kind.Land;
        }

        // ------------------------------------------------- One step

        /// <summary>
        /// The physics of one creature update: nothing when the creature stands with speed 0 and
        /// level pitch (the brain's Motion.Moves, see NeedsToMove_seg007_1798_26D4 there), otherwise
        /// one step of dt = interval * 16
        /// ticks on the core with the kind's handler, and the write-back into the record. The
        /// record's tile fields are written; the host relinks the tile list when TileChanged says
        /// so. index is the creature's object index for the collision scans.
        /// </summary>
        public StepResult Step(UWNpc npc, int index, Kind kind)
        {
            _npc = npc;
            _result = default(StepResult);
            _active = true;

            UWCommonObjectProperties.Entry entry = EntryOf(npc.ItemId);
            int kindIndex = (int)kind;

            UWGameSession session = _world.Session;
            bool[] lavaFlagKept = session.Quirks.LavaFlagKept;
            bool lavaProof = (entry.Resistances & LavaProofResistanceBit) != 0;
            bool kept = lavaFlagKept[kindIndex];

            // The original sets the flag in the block after the step whether the creature moved
            // or not (critter_ai sets it outside the physics branch); the creature's own step
            // below drops it all the same, so it is marked here, before the early return.
            if (lavaProof && session.Rules.Quirks.LavaProofSpreadsToKind)
                lavaFlagKept[kindIndex] = true;

            if (npc.IsStanding && npc.Speed == 0 && npc.Pitch == UWCritterRules.FlierPitchLevel)
                return _result;

            UWMotionHandler handler = _handlersByKind[kindIndex];

            handler.IgnoreMask = s_ignoreMaskByKind[kindIndex] | (lavaProof ? LavaFlag : 0);
            handler.CallbackMask = (s_callbackMaskByKind[kindIndex] | (kept ? LavaFlag : 0)) & (lavaProof ? ~LavaFlag : ~0);
            handler.TerrainMask = s_terrainMaskByKind[kindIndex];

            UWMotionParams parameters = _paramsByKind[kindIndex];
            _params = parameters;
            InitMotionParams(npc, index, entry, parameters);
            parameters.Dt = (npc.Interval & 7) << 4;

            int headingBefore = npc.FineHeading;

            _preState = ComputePreState(npc, index, entry);

            Core.Mover = new UWMotionBody
            {
                Index = index,
                ItemId = npc.ItemId,
                XPos = npc.FineX,
                YPos = npc.FineY,
                ZPos = npc.ZPos,
                IsMobile = true,
                IsCreature = true,
                CollidedWithMobile = npc.HasPath
            };

            Core.CalculateMotion(parameters, handler);

            // ONE BIT, TWO MEANINGS: the "collided with a mobile" flag that
            // CollideObjects sets on every mobile mover (byte 0x15 bit 7, seg029_29EE_173 line 99938)
            // is the same bit NPC_Goto stores its path in and the land callback tests as "has a
            // path". A creature that touched the player or another creature therefore walks over
            // the next water, drop or lava edge as if it followed a path - and drowns in the water
            // (in the original, goblins follow the player into the water, SAVE4's pool).
            // The bit lives only while the animation stays walk or stand: the update's path
            // bookkeeping clears it for the combat stance and the back-off (UWCritterBrain, step 5),
            // which is why a creature follows the player into the water exactly when it walks at
            // him from melee contact.
            if (Core.Mover.CollidedWithMobile)
                npc.HasPath = true;

            _homeX = npc.RecordTileX;
            _homeY = npc.RecordTileY;
            ApplyMotion(npc, parameters);

            // HasCurrObjHeadingChanged_2449 (52980-52990): byte 9 after the step against before.
            if (npc.FineHeading != headingBefore)
                _result.HeadingDeflected = true;

            _result.Stuck = !_active;

            return _result;
        }

        /// <summary>The creature's params (InitMotionParams, the class-1 branches, see
        /// UWMobileObjectMotion.InitMotionParams): the position is the record's eighth and coarse
        /// height with a random spot inside - x, y then z from the RNG - the speed times 0x2F, the
        /// step height 8, no ground friction.</summary>
        private void InitMotionParams(UWNpc npc, int index, UWCommonObjectProperties.Entry entry, UWMotionParams p)
        {
            p.Index = index;
            p.Mass = entry.MassTenthStones & 0xFFF;
            p.LowFriction = entry.SlidesFurther ? 1 : 0;
            p.Elasticity = entry.Elasticity & 0xF;
            p.Resistances = entry.Resistances;
            p.Step = 8;
            p.Radius = entry.Radius & 7;
            p.Height = entry.Height;
            p.Heading = (npc.FineHeading << 8) & 0xFFFF;
            p.Contact = (1 << (npc.TileState & 7)) & 0xFF;
            p.Vz = ((npc.Pitch & 0x1F) - 16) << 6;
            p.Gravity = npc.Gravity ? -4 : 0;
            p.Hp = npc.HitPoints;
            p.X = (npc.EighthsX << 5) + (_world.Random() & 0x1F);
            p.Y = (npc.EighthsY << 5) + (_world.Random() & 0x1F);
            p.Z = (npc.ZPos << 3) + (_world.Random() & 7);
            p.Speed = I16(npc.Speed * UWCritterRules.MomentumPerSpeedPoint);
            p.Impact = 0;
        }

        /// <summary>seg006_1477_367 (41296): the terrain flags of the 3x3 tiles around the creature
        /// at its record position, step 8, on a calc array of its own - the centre's and the
        /// corners' together. The land callback holds the drop and lava flags of the step
        /// against them: an edge the creature already stands on does not stop it.</summary>
        private int ComputePreState(UWNpc npc, int index, UWCommonObjectProperties.Entry entry)
        {
            PreState.SetCalc(npc.EighthsX, npc.EighthsY, npc.ZPos, entry.Radius & 7, entry.Height, index);
            PreState.ProcessMotionTileHeights(8);

            return PreState.Flags | PreState.AllFlags;
        }

        /// <summary>
        /// The write-back of a creature (the mobile class-1 path of ApplyProjectileMotion, see
        /// UWMobileObjectMotion.ApplyProjectileMotion): the tile when it changed (TileChanged for
        /// the host's relink), the eighth and the coarse height; the impact above 0x100 is
        /// DamageObject with type 0 - for a creature its hit points are overwritten with the
        /// params' value right after, so nothing of it lasts (reported, not applied); lava burns
        /// 1 point of plain fire on one update in five; then the heading byte, the gravity bit,
        /// the vertical speed field (16 + vz / 64, clamped 0..31), the speed byte (speed / 0x2F)
        /// and the contact state. No fine position for a creature.
        /// </summary>
        private void ApplyMotion(UWNpc npc, UWMotionParams p)
        {
            int tileX = p.X >> 8;
            int tileY = p.Y >> 8;

            if (tileX != _homeX || tileY != _homeY)
            {
                _result.TileChanged = true;
                _result.OldTileX = _homeX;
                _result.OldTileY = _homeY;
                _homeX = tileX;
                _homeY = tileY;
            }

            npc.ZPos = (p.Z >> 3) & 0x7F;
            npc.FineX = (p.X >> 5) & 7;
            npc.FineY = (p.Y >> 5) & 7;

            // How much an impact hurts is the game's (IUWMotionVariant; the first game: above 0x100).
            int impactDamage = _world.Session.Game.Motion.ImpactDamage(p.Impact, true, p.Hp);

            if (impactDamage > 0)
                _result.ImpactDamage = impactDamage;

            if ((p.Contact & UWMotionTables.ContactLava) != 0 && _world.Random() % 5 == 0)
                _result.LavaBurn = true;

            npc.FineHeading = (p.Heading >> 8) & 0xFF;
            npc.RecordTileX = _homeX & 0x3F;
            npc.RecordTileY = _homeY & 0x3F;
            npc.Gravity = p.Gravity == -4;

            int field = (p.Vz / 64) + 16;

            if (field < 0)
                field = 0;
            else if (field > 31)
                field = 31;

            npc.Pitch = field;
            npc.Speed = (p.Speed / UWCritterRules.MomentumPerSpeedPoint) & 0x7F;
            npc.TileState = ContactIndex(p.Contact);
        }

        private static int ContactIndex(int contact)
        {
            int at = contact & 0xFF;

            return at < UWMotionTables.ContactStateIndex.Length ? UWMotionTables.ContactStateIndex[at] & 7 : 0;
        }

        // ------------------------------------------------- The callbacks

        /// <summary>
        /// The land creature's callback seg006_1477_431 (41379-41611). Airborne (0x1000): gravity
        /// on if it was off, interval 1, a collision, inactive - and the step goes on, so the
        /// creature falls. Water (0x10): water alone under the feet drowns it at once (the splash
        /// and the death animation are the brain's and the host's on Drowned); water with
        /// something else (an object carrying it) stops a creature without a path. A drop (0x800)
        /// or lava (0x20) that the pre-state did not already show stops a creature without a path
        /// and is nothing to one with a path. A wall or step (0x300) is noted and left to the
        /// core's deflection. An object (0x400): a closed door among the overlapping records is
        /// reported as such (seg030_2B26_170C), else the first overlapping record (seg030_2B26_17F5);
        /// either ends the step. True ends the step with the sub-step undone.
        /// </summary>
        private bool LandCallback(ref int flags)
        {
            if ((flags & 0x1000) != 0)
            {
                if (Params.Gravity == 0)
                    Params.Gravity = -4;

                Npc.Interval = UWCritterRules.IntervalStuck;
                _result.Collided = true;
                _active = false;

                return false;
            }

            if ((flags & 0x10) != 0)
            {
                if (UWCritterRules.Drowns(flags, false, false))
                {
                    _result.Collided = true;
                    _result.Drowned = true;
                    _active = false;

                    return true;
                }

                if (!Npc.HasPath)
                    return StopHere();
            }

            if ((flags & 0x800) != 0 && (_preState & 0x800) == 0)
                return !Npc.HasPath && StopHere();

            if ((flags & LavaFlag) != 0 && (_preState & LavaFlag) == 0)
                return !Npc.HasPath && StopHere();

            if ((flags & 0x300) != 0)
            {
                _result.Collided = true;

                return false;
            }

            if ((flags & 0x400) != 0)
            {
                _result.Collided = true;

                if (!ReportClosedDoor())
                    ReportFirstOverlap();
            }

            return _result.Collided && _active;
        }

        /// <summary>The flier's callback seg006_1477_5FE (41598-41643): active again, solid or
        /// ceiling (0x200) noted for the core's deflection, the step flag (0x100) sets the
        /// ceiling mark and a vertical speed of 0x80, an object (0x400) is the first overlapping
        /// record. No water, no doors, no interval.</summary>
        private bool FlierCallback(ref int flags)
        {
            _active = true;

            if ((flags & 0x200) != 0)
            {
                _result.Collided = true;

                return false;
            }

            if ((flags & 0x100) != 0)
            {
                Params.Vz = 0x80;
                _result.TouchedCeiling = true;
            }

            if ((flags & 0x400) != 0)
            {
                _result.Collided = true;
                ReportFirstOverlap();
            }

            return _result.Collided && _active;
        }

        /// <summary>The swimmer's callback seg006_1477_65E (41644-41671): a wall or step (0x300)
        /// zeroes the velocity and is left to the deflection, an object (0x400) zeroes it and is
        /// the first overlapping record, plain floor (0x8) - the bank - zeroes it and collides.
        /// The water flag never reaches it (the handler ignores 0x10).</summary>
        private bool SwimmerCallback(ref int flags)
        {
            if ((flags & 0x300) != 0)
            {
                Params.Vx = 0;
                Params.Vy = 0;
                _result.Collided = true;

                return false;
            }

            if ((flags & 0x400) != 0)
            {
                Params.Vx = 0;
                Params.Vy = 0;
                _result.Collided = true;
                ReportFirstOverlap();
            }

            if ((flags & 8) != 0)
            {
                Params.Vx = 0;
                Params.Vy = 0;
                _result.Collided = true;
            }

            return _result.Collided && _active;
        }

        /// <summary>A collision that stops the step where it is: the velocity of this call
        /// zeroed (params +6/+8), RelatedToMotorCollision set, the sub-step undone.</summary>
        private bool StopHere()
        {
            Params.Vx = 0;
            Params.Vy = 0;
            _result.Collided = true;

            return true;
        }

        /// <summary>seg030_2B26_170C (106351): the first closed door - class 0x14, index below 8 -
        /// among the records that overlap the creature's height, from First on. Reported with
        /// RelatedToColliding_2473.</summary>
        private bool ReportClosedDoor()
        {
            int first = (sbyte)Core.First;
            int overlap = Core.Overlap & 0xFF;

            for (int at = 0; at < overlap; at++)
            {
                int index = first + at;

                if (index < 0 || index >= Core.Records.Length)
                    break;

                UWMotionBody body = Core.Records[index].Body;
                int itemId = body.ItemId & 0x1FF;

                if ((itemId >> 4) == 0x14 && (itemId & 0xF) < 8)
                {
                    ReportHit(body, true);

                    return true;
                }
            }

            return false;
        }

        /// <summary>seg030_2B26_17F5 (106531): the first overlapping record, if any, as the
        /// collision object (CollisionObject_2442 with dseg_246D).</summary>
        private void ReportFirstOverlap()
        {
            int first = (sbyte)Core.First;

            if ((Core.Overlap & 0xFF) == 0 || first < 0 || first >= Core.Records.Length)
                return;

            ReportHit(Core.Records[first].Body, false);
        }

        private void ReportHit(UWMotionBody body, bool closedDoor)
        {
            _result.HitObject = true;
            _result.HitObjectIndex = body.Index;
            _result.HitObjectItemId = body.ItemId & 0x1FF;
            _result.HitObjectIsCreature = body.IsCreature;
            _result.HitClosedDoor = closedDoor;
        }

        // ------------------------------------------------- The push

        /// <summary>
        /// A creature struck by a mover - the player walking into it, a missile, a thrown thing
        /// (seg029_29EE_3 -> ApplyProjectileMotion on the struck record): the write-back of the
        /// transferred params stores the pusher's heading in byte 9, the speed byte of the push
        /// momentum (0xEB / 0x2F = 5) and the transferred vertical speed; the position stays in
        /// its eighth, the gravity bit as it was. The creature's next update moves it that way
        /// before its mind decides anew. The player's own record is written the same way in the
        /// original, but his motion never reads it: creatures cannot shove the player.
        /// </summary>
        public static void Push(UWNpc npc, int heading, int speed, int vz)
        {
            npc.FineHeading = (heading >> 8) & 0xFF;

            int field = (vz / 64) + 16;

            if (field < 0)
                field = 0;
            else if (field > 31)
                field = 31;

            npc.Pitch = field;
            npc.Speed = (speed / UWCritterRules.MomentumPerSpeedPoint) & 0x7F;
        }
    }
}

#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MOTION OF A THROWN OBJECT OR MISSILE, engine-free: one step of seg006_1477_164 - the params filled from the
    /// record (InitMotionParams_seg029_29EE_3CC, with the ground friction of a sliding object), the shared core
    /// (UWMotionCore), and the write-back (ApplyProjectileMotion_seg029_29EE_61A) with the impact's self-damage, the lava
    /// burn and, once the object has stopped, the SETTLING: the landing's culling (water takes what is not valuable, a
    /// resting arrow breaks with its chance, a fireball detonates, the talismans burn in the lava of level 8), then the check
    /// where it lies (in a wall or under a ledge it is removed, on water or lava mostly, above the floor without support it
    /// falls again with a nudge, hanging over an edge it slides off). Also the launch (PrepareProjectileObject_seg025_791's
    /// motion part) and the schedule.
    /// </summary>
    public sealed class UWMobileObjectMotion
    {
        private readonly IUWMotionWorld _world;

        private readonly IUWMobileObjectHost _host;

        private readonly UWCommonObjectProperties _properties;

        private readonly UWHomingDartRules _homingDart;

        private readonly UWSatelliteRulesUw2 _satellite;

        /// <summary>The core of the step (the static calc array 0x2768).</summary>
        public readonly UWMotionCore Core;

        /// <summary>A second one for the settling and the launch, which run on a calc array of
        /// their own on the stack.</summary>
        public readonly UWMotionCore Scratch;

        /// <summary>The one params block of objects and missiles (0x27F8): bounce style.</summary>
        private readonly UWMotionParams _params = new UWMotionParams { Style = UWMotionParams.BounceStyle };

        /// <summary>XHome/YHome_247A/E: the object's tile while it is written back.</summary>
        private int _homeX;

        private int _homeY;

        /// <summary>dseg_2765/2766 of the settling: resting on a stand-on-able object with the
        /// centre outside its footprint (hangs over its edge), or inside it.</summary>
        private bool _hangs;

        private bool _onObject;

        public UWMobileObjectMotion(IUWMotionWorld world, IUWMobileObjectHost host, UWCommonObjectProperties properties)
        {
            _world = world;
            _host = host;
            _properties = properties;
            _homingDart = new UWHomingDartRules(world, host);
            _satellite = new UWSatelliteRulesUw2(world, host);
            Core = new UWMotionCore(world, properties);
            Scratch = new UWMotionCore(world, properties);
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

        // ------------------------------------------------- The schedule

        /// <summary>Runs the steps the object is due (ProcessMobileObjects' loop) at this clock;
        /// false when the object left the world.</summary>
        public bool RunDueSteps(UWMobileRecord record, UWCritterClock clock)
        {
            for (int guard = 0; guard < 16 && clock.IsDue(record.Phase); guard++)
            {
                if (!Step(record))
                    return false;
            }

            return true;
        }

        // ------------------------------------------------- seg006_1477_164 (line 41077)

        /// <summary>One motion step with dt = period * 16 ticks. False when the object left the
        /// world: removed, or come to rest as a lying object.</summary>
        public bool Step(UWMobileRecord record)
        {
            UWCommonObjectProperties.Entry entry = EntryOf(record.ItemId);

            // Its life used up: removed, unless it is valuable - then it lives on with 1.
            if (record.Hp == 0 && entry.QualityClass < 3)
            {
                if (ObjectCulling(record.Object))
                {
                    _host.Remove(record);

                    return false;
                }

                record.Hp = 1;
            }

            UWMotionHandler handler = UWMotionHandler.ForObject(entry.IsWeightless);

            InitMotionParams(record, _params);
            _params.Dt = (record.Period & 7) << 4;

            Core.Mover = record.ToBody();
            Core.CalculateMotion(_params, handler);
            record.CollidedWithMobile = Core.Mover.CollidedWithMobile;

            _homeX = record.TileX;
            _homeY = record.TileY;

            bool mobile = ApplyProjectileMotion(record, _params);

            if (mobile)
            {
                record.Phase = (record.Phase + (record.Period & 7)) & 0xF;

                // move_me_joe: the homing dart steers after a step that kept it in flight (uw2 PATHFIND.C).
                if (record.ItemId == UWHomingDartRules.ItemId)
                    _homingDart.Steer(record);
                else if (record.ItemId == UWSatelliteRulesUw2.ItemId && _world.Session != null
                    && _world.Session.Game.Facts.Combat.HasSatellites)
                    _satellite.Steer(record);
            }

            return mobile;
        }

        // ------------------------------------------------- InitMotionParams_seg029_29EE_3CC (line 100109)

        /// <summary>The params from the record (a mobile non-creature: the fine position as stored).
        /// A sliding object - no vertical speed, no gravity, not weightless - gets the ground
        /// friction: its stored speed times 41 (45 with the low-friction bit) instead of 47, and
        /// stops at a stored speed of 2 (4).</summary>
        public void InitMotionParams(UWMobileRecord record, UWMotionParams p)
        {
            UWCommonObjectProperties.Entry entry = EntryOf(record.ItemId);

            p.Index = record.Index;
            p.Mass = entry.MassTenthStones & 0xFFF;
            p.LowFriction = entry.SlidesFurther ? 1 : 0;
            p.Elasticity = entry.Elasticity & 0xF;
            p.Resistances = entry.Resistances;
            p.Step = 0;
            p.Radius = entry.Radius & 7;
            p.Height = entry.Height;
            p.Heading = (record.HeadingByte << 8) & 0xFFFF;
            p.Contact = (1 << (record.ContactIndex & 7)) & 0xFF;
            p.Vz = ((record.VzField & 0x1F) - 16) << 6;
            p.Gravity = record.GravityBit ? -4 : 0;
            p.Hp = record.Hp;
            p.X = record.FineX;
            p.Y = record.FineY;
            p.Z = record.FineZ;
            p.Speed = record.SpeedByte & 0x7F;

            if (!record.IsCreature && (p.Gravity | p.Vz) == 0 && !entry.IsWeightless)
            {
                if ((p.LowFriction * 2) + 2 >= p.Speed)
                    p.Speed = 0;
                else
                    p.Speed = (record.SpeedByte & 0x7F) * ((p.LowFriction * 4) + 0x29);
            }
            else
            {
                p.Speed = I16(p.Speed * 0x2F);

                if (record.IsCreature)
                    p.Step = 8;
            }

            p.Impact = 0;
        }

        // ------------------------------------------------- ApplyProjectileMotion_seg029_29EE_61A (line 100436)

        /// <summary>The write-back after the step. True while the object stays mobile.</summary>
        public bool ApplyProjectileMotion(UWMobileRecord record, UWMotionParams p)
        {
            int tileX = p.X >> 8;
            int tileY = p.Y >> 8;

            if (tileX != _homeX || tileY != _homeY)
            {
                _host.MoveToTile(record, _homeX, _homeY, tileX, tileY);
                _homeX = tileX;
                _homeY = tileY;
                record.TileX = tileX;
                record.TileY = tileY;

                // Obj_Add: at the head of the new tile's list (set_phys_data, OBJPHYS.C:298).
                record.ChainPosition = 0;
            }

            record.ZPos = (p.Z >> 3) & 0x7F;
            record.XPos = (p.X >> 5) & 7;
            record.YPos = (p.Y >> 5) & 7;
            record.Hp = p.Hp;

            // The impact of this call hurts the object itself. In the first game the hp DamageObject sets is then overwritten with
            // the params' again, so only its other effects remain (a destroyed thing stays debris); in the second the wear stays
            // (UWMotionFacts.ImpactWearUndone). How much an impact hurts is the game's too (the first game: above 0x100).
            IUWMotionVariant motion = _world.Session.Game.Motion;
            UWMotionFacts motionFacts = _world.Session.Game.Facts.Motion;
            int damage = motion.ImpactDamage(p.Impact, record.IsCreature, p.Hp);

            if (damage > 0)
            {
                if (!record.IsCreature)
                    _host.PlaySoundAtObject(0x0F, record, I16(p.Mass - 600) / 50);

                if (_host.DamageSelf(record, damage, 0))
                    return false;

                if (motionFacts.ImpactWearUndone)
                    record.Hp = p.Hp;
            }

            // On lava: 1 fire damage on one update in five.
            if ((p.Contact & UWMotionTables.ContactLava) != 0 && _world.Random() % 5 == 0
                && _host.DamageSelf(record, 1, 8))
                return false;

            if (!record.IsCreature && (p.Speed | p.Vz | p.Gravity) == 0)
            {
                // Come to rest.
                record.ContactIndex = ContactIndex(p.Contact);

                if (!ObjectHitsFloorTile(record))
                    return false;

                SettleResult result = PlacedObjectCollision(record, _homeX, _homeY, false);

                if (result == SettleResult.Removed)
                {
                    _host.Remove(record);

                    return false;
                }

                if (result == SettleResult.Rests)
                {
                    _host.PlaceAtRest(record, record.Octant & 7, record.Hp & 0x3F);

                    return false;
                }

                Nudge(p);
            }

            record.HeadingByte = (p.Heading >> 8) & 0xFF;
            record.TileX = _homeX & 0x3F;
            record.TileY = _homeY & 0x3F;
            record.GravityBit = p.Gravity == -4;

            int field = (p.Vz / 64) + 16;

            if (field < 0)
                field = 0;
            else if (field > 31)
                field = 31;

            record.VzField = field;
            record.SpeedByte = (p.Speed / 0x2F) & 0x7F;
            record.ContactIndex = ContactIndex(p.Contact);
            record.FineX = p.X;
            record.FineY = p.Y;
            record.FineZ = p.Z;

            if (record.Object != null)
            {
                record.Object.TileX = record.TileX;
                record.Object.TileY = record.TileY;
                record.Object.XPos = (ushort)record.XPos;
                record.Object.YPos = (ushort)record.YPos;
                record.Object.ZPos = record.ZPos;
            }

            return true;
        }

        private static int ContactIndex(int contact)
        {
            int at = contact & 0xFF;

            return at < UWMotionTables.ContactStateIndex.Length ? UWMotionTables.ContactStateIndex[at] & 7 : 0;
        }

        // ------------------------------------------------- ObjectHitsFloorTileDestroyTalismans_seg029_C6F (line 101422)

        /// <summary>
        /// The landing: the object becomes a static one (its quality the hp, its heading the saved
        /// static heading), unless the landing culls it - in water with the chance 8 of 8 (the
        /// splash first), on lava a talisman at the spot of level 8, otherwise with the object's
        /// own chance (an arrow 3 of 8, a bolt 4 of 8), each time against the culling test that
        /// spares what is valuable; on level 9 everything. A fireball or lightning bolt (cull 9)
        /// detonates. False when the object is gone.
        /// </summary>
        private bool ObjectHitsFloorTile(UWMobileRecord record)
        {
            UWCommonObjectProperties.Entry entry = EntryOf(record.ItemId);
            bool keep = true;
            int cull = entry.ProjectileCulling & 0xF;
            int state = record.ContactIndex;

            if (state == 1)
            {
                cull = 8;
                _host.Splash(record);
            }
            else if (state == 2 && cull == 10 && _host.TalismanBurns(record, _homeX, _homeY))
            {
                cull = 8;
                keep = false;
            }

            if (cull > 0 && cull <= 8 && (_world.Random() & 7) < cull && ObjectCulling(record.Object))
                keep = false;

            // Nothing comes to rest in the Void (the host's level is one-based) - the first game's rule alone
            // (UWMotionFacts.NothingRestsInVoid; GitHub issue 41).
            if (_world.Session.Game.Facts.Motion.NothingRestsInVoid
                && _host.DungeonLevel == UWLevelIds.Number(_world.Session.Rules.Levels.Void))
                keep = false;

            if (keep)
            {
                // The static copy's heading: the saved one for most, the octant bits for classes 5
                // and 6 and the objects with COMOBJ byte 9 bits 0-1 == 2.
                int majorClass = (record.ItemId >> 6) & 7;

                if (majorClass != 5 && majorClass != 6 && (entry.Byte9 & 3) != 2)
                    record.Octant = record.StaticHeading & 7;

                _host.OnDemoted(record);
            }

            int owner = cull == 9 ? (record.IsCreature ? 0 : record.Owner) : 0;

            if (cull == 9 && _host.Detonate(record, _homeX, _homeY, owner) == 0 && keep && ObjectCulling(record.Object))
                keep = false;

            if (!keep)
            {
                _host.Remove(record);

                return false;
            }

            return true;
        }

        // ------------------------------------------------- ObjectCulling_seg027_2861_226 (line 95189)

        /// <summary>
        /// The culling test with the range 10: true when the object is to be removed - it is not protected (word 0 bit 13), not
        /// valuable (COMOBJ byte 9 bits 2-5 plus half the extra count of a stack greater than a range of 10..12), and holds
        /// nothing protected. The second roll of the routine can never save anything at this range, but it is rolled. The test
        /// itself is UWObjectLimitRules.CullingTest; it draws from this world's Random over the resolved Contents alone (no
        /// master list here).
        /// </summary>
        private bool ObjectCulling(UWObject? obj)
        {
            return UWObjectLimitRules.CullingTest(obj, UWLiquidCulling.RangeBase, _properties, null, _world.Random);
        }

        // ------------------------------------------------- PlacedObjectCollison_seg029_104D (line 102049)

        public enum SettleResult
        {
            /// <summary>Removed - after the culling test, which spares a valuable object (Rests).</summary>
            Removed,

            /// <summary>Stays as a static object.</summary>
            Rests,

            /// <summary>Made mobile again: it falls or slides on.</summary>
            MovesOn
        }

        /// <summary>
        /// Where a resting object lies: in a wall, under a ledge or inside a solid object it is
        /// removed (the culling test may still spare it); on a water floor the same; on a lava
        /// floor unless it is indestructible or fire-proof; on a ground floor, or on an object it
        /// may rest on, it stays; above the floor without support it is made mobile again. A
        /// weightless object stays where it is without any test.
        /// </summary>
        public SettleResult PlacedObjectCollision(UWMobileRecord record, int tileX, int tileY, bool scatter)
        {
            UWCommonObjectProperties.Entry entry = EntryOf(record.ItemId);
            bool remove = false;
            bool retried = false;
            bool mobile = false;

            _hangs = false;
            _onObject = false;

            if (entry.IsWeightless)
                return SettleResult.Rests;

            while (true)
            {
                UWMotionCore c = Scratch;

                c.Mover = record.ToBody();
                c.SetCalc((tileX * 8) + record.XPos, (tileY * 8) + record.YPos, record.ZPos,
                    entry.Radius & 7, entry.Height, record.Index);

                // The step height is the RADIUS here, not the mover's 0.
                c.ProcessMotionTileHeights(entry.Radius & 7);

                bool tight = (c.CentreFloor & 0xFF) + (entry.Radius & 7) >= record.ZPos && !retried;

                c.ScanForCollisions(tight, true);
                c.SortCollisions();

                if (c.Overlap == 0 && (sbyte)c.First > 0 && (c.First & 0xFF) <= c.Count)
                {
                    // The records just below the feet, highest top first: does it rest on one?
                    for (int j = c.First - 1; j >= 0; j--)
                    {
                        if (c.Records[j].Top != record.ZPos)
                            break;

                        if (!EntryOf(c.Records[j].Body.ItemId).Is3DModel)
                            continue;

                        if ((c.Records[j].Flags & 0x10) != 0)
                        {
                            _onObject = true;

                            break;
                        }

                        _hangs = true;
                    }
                }

                if (((c.Flags | c.AllFlags) & 0x300) != 0 || c.Overlap != 0)
                    remove = true;
                else if ((c.Flags & 7) == 7 && _world.Session.Game.Facts.Motion.IceHoldsPlacedObjects)
                {
                    // On the second game's ice (terrain 3 plus the floor bit 4): nothing more happens, it lies there
                    // (UWMotionFacts.IceHoldsPlacedObjects).
                }
                else
                {
                    switch (c.Flags & 7)
                    {
                        case 5:
                            remove = true;
                            break;
                        case 6:
                            remove = !UWLiquidCulling.SparedByLava(entry.QualityClass, entry.Resistances);
                            break;
                        default:
                            if ((c.Flags & 8) != 0 || _onObject)
                                break;

                            if (tight)
                            {
                                retried = true;

                                continue;
                            }

                            MakeMobile(record, tileX, tileY);
                            mobile = true;

                            if (_hangs)
                            {
                                record.SpeedByte = 3;
                                record.HeadingByte = (record.HeadingByte + ((_world.Random() % 9) << 4) + 0xC0) & 0xFF;
                            }

                            if (scatter)
                            {
                                record.SpeedByte = (_world.Random() & 3) + 1;
                                record.VzField = ((_world.Random() & 3) + 0xE) & 0x1F;
                            }

                            break;
                    }
                }

                break;
            }

            if (remove)
                return ObjectCulling(record.Object) ? SettleResult.Removed : SettleResult.Rests;

            return mobile ? SettleResult.MovesOn : SettleResult.Rests;
        }

        /// <summary>MakeMobile_seg029_29EE_A1F with InitMobileRecord_seg029_29EE_B3A: the object
        /// becomes a mobile record again - due one unit after the clock, period 2, no speed, the
        /// position in the middle of its eighth, hp from the quality (the record's Hp on entry).
        /// Also the host's way to knock a lying object loose (UWSessionMotion.PushObject).</summary>
        public void MakeMobile(UWMobileRecord record, int tileX, int tileY)
        {
            UWCommonObjectProperties.Entry entry = EntryOf(record.ItemId);
            int majorClass = (record.ItemId >> 6) & 7;
            int quality = record.Hp & 0x3F;

            InitMobileRecord(record, tileX, tileY);

            // MakeMobile: the hp from the static copy's quality.
            record.Hp = quality;

            if (majorClass != 5 && (entry.Byte9 & 3) != 2)
                record.StaticHeading = record.Octant & 7;
        }

        /// <summary>
        /// A MOBILE THING PUSHED ON: bounce_obj hands the struck object the mover's heading, the speed 0xEB and the vertical
        /// speed scaled by the masses (the core's TransferMomentum, which leaves out an object of no mass), and set_phys_data
        /// writes them into the mobile record - byte 9 the heading, the speed byte 0xEB / 0x2F = 5, the pitch field 16 + vz / 64
        /// clamped to 0..31; the gravity bit and the position stay (UnderworldExhumed motion/OBJPHYS.C:69-95, 336-350). So a
        /// hanging or slow arrow a creature or the player walks into flies on ahead of him. Also the write-back of a lying object
        /// knocked loose (UWSessionMotion.PushObject).
        /// </summary>
        public static void Push(UWMobileRecord record, int heading, int speed, int vz)
        {
            record.HeadingByte = (heading >> 8) & 0xFF;
            record.SpeedByte = (speed / 0x2F) & 0x7F;

            int field = (vz / 64) + 16;

            if (field < 0)
                field = 0;
            else if (field > 31)
                field = 31;

            record.VzField = field;
        }

        /// <summary>InitMobileRecord_seg029_29EE_B3A (line 101261).</summary>
        public void InitMobileRecord(UWMobileRecord record, int tileX, int tileY)
        {
            record.HeadingByte = ((record.Octant & 7) << 5) & 0xFF;
            record.FineHeadingBits = 0;
            record.VzField = 16;
            record.GravityBit = !EntryOf(record.ItemId).IsWeightless;
            record.TileX = tileX & 0x3F;
            record.TileY = tileY & 0x3F;
            record.Phase = (_host.ClockPhase + 1) & 0xF;
            record.Period = 2;
            record.SpeedByte = 0;

            if (record.Object != null)
                record.Object.IsHidden = false;

            record.Hp = 0x3F;
            record.ContactIndex = 0;

            if (!record.IsCreature)
            {
                record.FineX = (tileX << 8) + (record.XPos << 5) + 0xF;
                record.FineY = (tileY << 8) + (record.YPos << 5) + 0xF;
                record.FineZ = record.ZPos << 3;
                record.Owner = 0;
            }
        }

        /// <summary>seg029_29EE_100B: a re-promoted object gets a push - hanging over an edge it
        /// slides off, turned up to 45 degrees either way at speed 0xBC; otherwise it drops with
        /// gravity and a random small speed.</summary>
        private void Nudge(UWMotionParams p)
        {
            if (_hangs)
            {
                p.Heading = (p.Heading + (_world.Random() & 0x3FFF) + 0xE000) & 0xFFFF;
                p.Speed = 0xBC;
            }
            else
            {
                p.Speed = ((_world.Random() + 1) & 3) * 0x2F;
                p.Gravity = -4;
            }
        }

        // ------------------------------------------------- The launch (motion-core.md 16)

        /// <summary>What PrepareProjectileObject_seg025_791 needs of the launcher.</summary>
        public struct Launcher
        {
            /// <summary>The launcher's index (1 the player), item id and whether it is a creature.</summary>
            public int Index;

            public bool IsCreature;

            public bool IsPlayer;

            /// <summary>Its tile, eighth and coarse z.</summary>
            public int TileX;

            public int TileY;

            public int XPos;

            public int YPos;

            public int ZPos;

            /// <summary>Word 2 bits 7-9 and byte +0x18 bits 0-4: the octant and the fine heading.</summary>
            public int Octant;

            public int FineHeadingBits;

            /// <summary>COMOBJ: the height (0 for a trap: no height offset, no placement test) and
            /// the radius.</summary>
            public int Height;

            public int Radius;

            /// <summary>PLAYER.DAT 0xB9, the swim counter; above 0x50 the player's missile starts at
            /// the full height less the counter / 8.</summary>
            public int SwimCounter;
        }

        /// <summary>
        /// The motion part of PrepareProjectileObject: the heading from the launcher's facing plus
        /// the aim, the start a few eighths ahead of the launcher and five sixths of its height
        /// up plus two per pitch step, tested for room (seg025_B51) when the launcher has a
        /// height; the vertical speed from the pitch, period 1, the speed byte. The record must
        /// carry its Object and Index; false when there is no room - the record is then unused.
        /// headingFromLauncher is MissileLauncherHeadingBase's flag (1 for every launcher but a
        /// spell trap and the arrow trap). The hp is left at 0x3F: the caller sets it from the
        /// item's quality for the player's arrows and thrown things (MissileRelease, DropOrThrow).
        /// </summary>
        public bool TryLaunch(UWMobileRecord record, Launcher launcher, bool headingFromLauncher,
            int missileHeading, int pitch, int speedByte)
        {
            UWCommonObjectProperties.Entry entry = EntryOf(record.ItemId);
            int headingBase = headingFromLauncher ? launcher.FineHeadingBits & 0x1F : 0;

            headingBase += (launcher.Octant & 7) << 5;
            headingBase = (headingBase + missileHeading + 0x100) & 0xFF;

            record.XPos = launcher.XPos;
            record.YPos = launcher.YPos;
            record.ZPos = launcher.ZPos;

            InitMobileRecord(record, launcher.TileX, launcher.TileY);

            record.Octant = (headingBase >> 5) & 7;
            record.FineHeadingBits = headingBase & 0x1F;
            record.HeadingByte = headingBase;

            int height = launcher.Height & 0xFF;

            if (height != 0)
            {
                record.ZPos = (launcher.ZPos + ((height * 5) / 6) + (2 * pitch)) & 0x7F;

                if (launcher.IsPlayer && launcher.SwimCounter > 0x50)
                    record.ZPos = (launcher.ZPos + (2 * pitch) + height - (launcher.SwimCounter >> 3)) & 0x7F;

                if (!TestPlacement(record, launcher, headingBase))
                    return false;
            }

            if (!record.IsCreature)
            {
                record.FineX = (record.TileX << 8) + (record.XPos << 5) + 0xF;
                record.FineY = (record.TileY << 8) + (record.YPos << 5) + 0xF;
                record.FineZ = record.ZPos << 3;

                int owner = 0;

                if (launcher.IsCreature)
                    owner = launcher.Index < 0x100 ? launcher.Index : 0;

                record.Owner = owner;
                record.CollidedWithMobile = false;
            }

            record.VzField = (pitch + 16) & 0x1F;
            record.Period = 1;
            record.SpeedByte = speedByte & 0x7F;

            if (entry.CanHaveOwner && record.Object != null)
                record.Object.Owner = 0;

            if (record.Object != null)
            {
                record.Object.TileX = record.TileX;
                record.Object.TileY = record.TileY;
                record.Object.XPos = (ushort)record.XPos;
                record.Object.YPos = (ushort)record.YPos;
                record.Object.ZPos = record.ZPos;
            }

            return true;
        }

        /// <summary>seg025_B51: the start, radii + 4 eighths ahead of the launcher, must have no
        /// corner floor above the missile and no solid object in its z range.</summary>
        private bool TestPlacement(UWMobileRecord record, Launcher launcher, int headingBase)
        {
            UWCommonObjectProperties.Entry entry = EntryOf(record.ItemId);
            UWMotionCore c = Scratch;
            int x = (launcher.TileX * 8) + launcher.XPos;
            int y = (launcher.TileY * 8) + launcher.YPos;

            StepInDirection(headingBase, (launcher.Radius & 7) + (entry.Radius & 7) + 4, ref x, ref y);

            c.Mover = record.ToBody();
            c.SetCalc(x, y, record.ZPos, entry.Radius & 7, entry.Height, record.Index);
            c.ScanForCollisions(false, true);
            c.ProcessMotionTileHeights(0);

            if (((c.Flags | c.AllFlags) & 0x300) != 0)
                return false;

            if (c.Count != 0)
            {
                c.SortCollisions();

                if (c.Overlap != 0)
                    return false;
            }

            record.TileX = (x >> 3) & 0x3F;
            record.TileY = (y >> 3) & 0x3F;
            record.XPos = x & 7;
            record.YPos = y & 7;

            return true;
        }

        /// <summary>GetCoordinateInDirection_seg041_4D: an eighth-tile position moved a distance
        /// in a heading (1/256 of a turn, 0 = +y): the table entry of the heading's high byte alone
        /// over 0x80, times the distance, over 0x100, truncating, then each axis pushed one further
        /// AWAY from zero.</summary>
        public static void StepInDirection(int heading8, int distance, ref int x, ref int y)
        {
            int angle = ((0x140 - heading8) & 0xFF) << 8;
            int sin;
            int cos;

            UWMotionTables.SinCosCoarse(angle, out sin, out cos);

            int oy = I16((sin / 0x80) * distance) / 0x100;
            int ox = I16((cos / 0x80) * distance) / 0x100;

            if (oy > 0)
                oy++;
            else if (oy < 0)
                oy--;

            if (ox > 0)
                ox++;
            else if (ox < 0)
                ox--;

            y += oy;
            x += ox;
        }
    }
}

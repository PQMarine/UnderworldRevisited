#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SHARED MOTION CORE OF UW.EXE - CalculateMotion_seg030_B and everything under it. It serves
    /// objects, missiles, creatures and the player. Instruction-faithful: the 16-bit arithmetic, the
    /// truncating divisions and the rounding quirks are kept where the original has them, because
    /// they shape how a thrown object flies, bounces and comes to rest.
    ///
    /// One motion step: the heading and speed give a velocity, the time budget (dt in PIT ticks)
    /// is walked in SUB-STEPS of one eighth of a tile along the dominant axis (a DDA, the minor
    /// axis and the height carried as fractions). Before the step and whenever a sub-step enters a
    /// new eighth cell, the terrain is sampled at the mover's centre and the four corners of its
    /// box (ProcessMotionTileHeights) and the objects around it are collected into up to nine
    /// collision records (ScanForCollisions, SortCollisions). The vertical motion stops at a
    /// target (SetCollisionTarget: the floor, an object top, the ceiling, a head target) with a
    /// bounce (DoCollision); a wall or an object in the way undoes the sub-step and deflects
    /// (Deflect, TurnAlongWall: slide for the player and NPCs, bounce for objects); after every
    /// deflection or bounce the remaining time is re-integrated with the new velocity (Retime).
    /// The step rule (GetCollisionHeightState) lets a mover with a step height climb a floor or an
    /// object top within reach at once. Sixteen collisions freeze the mover.
    ///
    /// The state the original keeps in its data segment (the calc array 0x2768, the stepper
    /// globals 0x410.., the terrain scratch, the collision table) lives in this instance; the
    /// world (tiles, the objects of a tile, the RNG, the side effects of a hit) is the host's,
    /// through IUWMotionWorld. Reading aid: the private notes, motion-core.md sections 7-9.
    /// </summary>
    public sealed class UWMotionCore
    {
        /// <summary>One collision record (6 bytes at CollisionRecords_dseg_26C6).</summary>
        public struct Record
        {
            /// <summary>+0: zpos + COMOBJ height as a byte (+1 for a height of 0).</summary>
            public int Top;

            /// <summary>+1: zpos.</summary>
            public int Bottom;

            /// <summary>+2 bits 0-5: 9 at creation, 0x10 the mover's centre lies inside the
            /// footprint, 0x20 the pair was handled by CollideObjects.</summary>
            public int Flags;

            /// <summary>+4: the object's tile relative to the mover's.</summary>
            public int Dx;

            public int Dy;

            /// <summary>The object itself (the original looks it up by the index in +2).</summary>
            public UWMotionBody Body;
        }

        private struct Corner
        {
            /// <summary>t = 4 + dx + 3 * dy into the 3x3 around the mover's tile.</summary>
            public int T;

            /// <summary>The eighth inside that tile, 0..7.</summary>
            public int X;

            public int Y;

            public int Flags;
        }

        private const int MaxRecords = 9;

        private const int NotLoaded = 0x1111;

        private readonly IUWMotionWorld _world;

        private readonly UWCommonObjectProperties _properties;

        private UWMotionParams _params = new UWMotionParams();

        private UWMotionHandler _handler = UWMotionHandler.ForObject(false);

        public UWMotionCore(IUWMotionWorld world, UWCommonObjectProperties properties)
        {
            _world = world;
            _properties = properties;
        }

        // ------------------------------------------------- The mover

        /// <summary>The mover as the collision scan and CollideObjects need it; the caller sets it
        /// before a step and reads CollidedWithMobile back after it (byte +0x15 bit 7).</summary>
        public UWMotionBody Mover;

        // ------------------------------------------------- The calc array (0x2768)

        /// <summary>+0, +2: the position in eighths (tile * 8 + eighth); +4: the coarse z.</summary>
        public int CalcX;

        public int CalcY;

        public int CalcZ;

        /// <summary>+6 (276E): the heading during the step; deflections change it.</summary>
        public int CalcHeading;

        public int CalcRadius;

        public int CalcHeight;

        public int CalcIndex;

        /// <summary>
        /// THE PORT'S PASS TEST (UWCreaturePass): a body this answers true for (the mover's index,
        /// the body) is left out of the collision scan as if it were not there. Null - the original - on every core but
        /// the ones that move the player or a creature, and there whenever the aid does not apply; never on the blow's,
        /// the doors' or the fit tests' cores.
        /// </summary>
        public Func<int, UWMotionBody, bool>? PassesThrough;

        /// <summary>+0xC (2774): the terrain flags of the centre; +0xE (2776): OR of the centre and
        /// the four corners.</summary>
        public int Flags;

        public int AllFlags;

        /// <summary>CheckIfItemFitsInTile: the record (in Records) whose top became the height to stand at, or -1 when it
        /// is the floor - a bridge's planks, a table.</summary>
        public int StoodOnRecord = -1;

        /// <summary>+0x10 (2778): the centre floor in coarse z, 0x80 solid; +0x11 (2779): the
        /// highest corner floor, 0x80 when a corner is blocked.</summary>
        public int CentreFloor;

        public int MaxFloor;

        /// <summary>+0x12 (277A): the wall normal octant 0..7, 9 none; +0x13 (277B): the second
        /// octant, which nothing reads.</summary>
        public int WallOctant;

        public int SecondOctant;

        /// <summary>+0x14 (277C): the records; +0x15 (277D): how many of them, from First on, overlap
        /// the mover's z range; +0x16 (277E): the first record whose top is above the feet.</summary>
        public int Count;

        public int Overlap;

        public int First;

        /// <summary>+0x17 (277F): the deflection cooldown.</summary>
        public int Cooldown;

        public readonly Record[] Records = new Record[MaxRecords];

        // ------------------------------------------------- The terrain scratch (seg026)

        /// <summary>26F6: the attr words of the 3x3 tiles, NotLoaded until read.</summary>
        private readonly int[] _attr = new int[9];

        /// <summary>270A + 5 * i: the four corners, 271E: the centre.</summary>
        private readonly Corner[] _corners = new Corner[5];

        /// <summary>2724: the mover's tile.</summary>
        private int _tileX;

        private int _tileY;

        /// <summary>272A low byte: no corner reached the diagonal edge test.</summary>
        private bool _noDiagonalEdge;

        /// <summary>272B, 26C2: the mover's eighth inside its tile; 26C0/26C1/26C3/26C4: the scan box.</summary>
        private int _cx;

        private int _cy;

        private int _xMin;

        private int _xMax;

        private int _yMin;

        private int _yMax;

        private readonly List<UWMotionBody> _bodies = new List<UWMotionBody>();

        /// <summary>The x/y pairs of the translation, indexed by axis (0 x, 1 y).</summary>
        private readonly int[] _frac = new int[2];

        private readonly int[] _cell = new int[2];

        // ------------------------------------------------- The stepper globals (0x410..)

        /// <summary>410/412/414: the fractions of x, y (0..0x1FFF, 0x2000 = one eighth) and z
        /// (0..0x7FF, 0x800 = one coarse z).</summary>
        private int _fracX;

        private int _fracY;

        private int _zFrac;

        /// <summary>416/418: the per-step increments of x and y.</summary>
        private readonly int[] _step = new int[2];

        /// <summary>41A: the z direction, +-0x800 or 0.</summary>
        private int _zDir;

        /// <summary>41C/41E: the dominant and the minor axis, 0 = x, 1 = y.</summary>
        private int _dominant;

        private int _minor;

        /// <summary>420: whole eighth-steps in this call; 422: the remainder; 424: ticks per
        /// eighth-step; 426: steps done.</summary>
        private int _whole;

        private int _remainder;

        private int _perStep;

        private int _done;

        /// <summary>428: the record the vertical motion will meet, -1 floor or ceiling; 429: its
        /// item id; 42B: the coarse z where the vertical motion stops; 42F: the lowest bottom - 1 of
        /// the solid records above the feet, 0x7F none; 431: the vertical rate per eighth-step.</summary>
        private int _collisionIndex;

        private int _collisionItemId;

        private int _collisionZ;

        private int _lowestAbove;

        private int _rate;

        /// <summary>2848: GetCollisionHeightState changed or tried to change z; 284C low: the
        /// collision z came from the floor rule; 284D: the previous contact state.</summary>
        private bool _landed;

        private bool _targetFromFloor;

        private int _previousContact;

        /// <summary>2761/2762: the tile of the last hit (CollideObjects).</summary>
        public int HitTileX;

        public int HitTileY;

        // ------------------------------------------------- Helpers

        private static int I16(int value)
        {
            return (short)value;
        }

        /// <summary>The original's 16-bit abs: neg if negative, so -0x8000 stays -0x8000.</summary>
        private static int Abs16(int value)
        {
            short signed = (short)value;

            return signed < 0 ? (short)(-signed) : signed;
        }

        private UWCommonObjectProperties.Entry EntryOf(int itemId)
        {
            UWCommonObjectProperties.Entry entry;

            if (_properties.TryGet(itemId, out entry))
                return entry;

            return default;
        }

        /// <summary>The original's bit test, kept as the instruction mirror; it is
        /// UWObjectIds.IsCreature (major class 1, the objects 64 to 127).</summary>
        private static bool IsCreatureClass(int itemId)
        {
            return ((itemId >> 6) & 7) == 1;
        }

        // ------------------------------------------------- CalculateMotion_seg030_B (line 102606)

        /// <summary>
        /// One motion step of the mover: the params go in with the position, heading, speed,
        /// vertical speed, gravity and the time budget Dt, and come out with the new position,
        /// heading, speeds, contact state and impact. Mover must be set before.
        /// </summary>
        public void CalculateMotion(UWMotionParams motionParams, UWMotionHandler handler)
        {
            _params = motionParams;
            _handler = handler;
            _previousContact = motionParams.Contact;
            Cooldown = 0;

            if (!InitialMotionCalc(true, true))
                return;

            for (int iteration = 0; _done < _whole + 1;)
            {
                // Sixteen collisions: the mover freezes, and the position of this call is not stored.
                if (iteration++ == 16)
                {
                    motionParams.Gravity = 0;
                    motionParams.Vz = 0;
                    motionParams.Speed = 0;

                    return;
                }

                if (ProcessCollisions(1) != 0)
                    DoTileCollisionMaybe();
            }

            StoreNewXYZH();
        }

        // ------------------------------------------------- InitalMotionCalc_seg030_410 (line 103373)

        private bool InitialMotionCalc(bool resetPosition, bool scan)
        {
            UWMotionParams p = _params;
            int sin;
            int cos;

            UWMotionTables.SinCos(p.Heading, out sin, out cos);

            // LXMUL and a 32-bit sar: the product's floor, then the low word.
            p.Vx = I16((sin * p.Speed) >> 15);
            p.Vy = I16((cos * p.Speed) >> 15);

            if (p.FineTicks)
            {
                // Dt in 1/256 tick: the products shifted back, the gravity's fraction carried.
                p.Vx = I16(p.Vx + (int)(((long)p.Ax * p.Dt) >> 8));
                p.Vy = I16(p.Vy + (int)(((long)p.Ay * p.Dt) >> 8));

                long gravity = ((long)p.Gravity * p.Dt) + p.VzFrac;
                long whole = gravity >> 8;

                p.Vz = I16(p.Vz + (int)whole);
                p.VzFrac = (int)(gravity - (whole << 8));
            }
            else
            {
                p.Vx = I16(p.Vx + I16(p.Ax * p.Dt));
                p.Vy = I16(p.Vy + I16(p.Ay * p.Dt));
                p.Vz = I16(p.Vz + I16(p.Gravity * p.Dt));
            }

            if ((p.Vx | p.Vy | p.Vz) == 0)
                return false;

            if (resetPosition)
                LoadCalc();

            _dominant = Abs16(p.Vx) > Abs16(p.Vy) ? 0 : 1;
            _minor = (_dominant + 1) % 2;

            int vDominant = _dominant == 0 ? p.Vx : p.Vy;
            int vMinor = _dominant == 0 ? p.Vy : p.Vx;

            _step[_dominant] = vDominant > 0 ? 0x2000 : -0x2000;

            if (vDominant != 0)
            {
                // The product is CUT to 16 bits (cwd), the quotient shifted in 16 bits.
                _step[_minor] = I16((I16((_step[_dominant] / 0x100) * vMinor) / vDominant) << 8);

                if (p.FineTicks)
                {
                    // The fine budget: |v| * dt / 256 in 32 bits, the ticks per eighth-step in 1/256.
                    long fine = ((long)Abs16(vDominant) * p.Dt) >> 8;

                    _whole = (int)(fine >> 13);
                    _remainder = (int)(fine & 0x1FFF);
                    _perStep = (int)(0x200000L / Abs16(vDominant));
                }
                else
                {
                    // v * dt in 16 bits, LOW WORD ONLY: the wrap of the fast movers (motion-core.md 9).
                    int t = I16(vDominant * p.Dt);

                    _whole = Abs16(t) >> 13;
                    _remainder = Abs16(t) & 0x1FFF;
                    _perStep = Abs16(0x2000 / vDominant);
                }
            }
            else
            {
                _step[_minor] = 1;
                _step[_dominant] = 1;
                _whole = 0;
                _remainder = 0;
                _perStep = p.Dt;
            }

            _done = 0;

            if ((CalcIndex == 1 || p.Vz != 0) && scan)
            {
                ProcessMotionTileHeights(p.Step);
                ScanForCollisions(false, false);
            }

            if (p.Vz == 0)
            {
                _zDir = 0;

                return true;
            }

            _zDir = p.Vz > 0 ? 0x800 : -0x800;

            SetCollisionTarget();

            if (vDominant != 0)
            {
                // |vz| * 256 / |v_dom|, all 32-bit, truncating.
                long quotient = ((long)p.Vz * (_step[_dominant] / 0x2000) * 0x100)
                    / ((long)vDominant * (_zDir / 0x800));

                if (quotient >= -0x8000 && quotient <= 0x7FFF)
                {
                    _rate = (int)quotient;

                    return true;
                }

                // Steep (|vz| > 128 |v_dom|): the remainder is dropped.
                _remainder = 0;
            }

            if (p.FineTicks)
            {
                long steep = (((long)(p.Vz >> 1) * p.Dt) >> 8) >> 5;

                _rate = (int)System.Math.Min(0x7FFF, System.Math.Abs(steep));
            }
            else
                _rate = Abs16(I16(I16((p.Vz >> 1) * p.Dt) >> 5));

            return true;
        }

        // ------------------------------------------------- seg030_2B26_91 and StoreNewXYZH_seg030_2B26_7FE

        private void LoadCalc()
        {
            UWMotionParams p = _params;

            CalcHeading = p.Heading & 0xFFFF;
            CalcRadius = p.Radius;
            CalcHeight = p.Height;
            CalcIndex = p.Index;
            CalcX = p.X >> 5;
            CalcY = p.Y >> 5;
            CalcZ = p.Z >> 3;
            _fracX = (p.X & 0x1F) << 8;
            _fracY = (p.Y & 0x1F) << 8;
            _zFrac = (p.Z & 7) << 8;

            // The precision mode (UWMotionParams.Precise): the sub-fine fraction carried from the
            // last call comes back in.
            if (p.Precise)
            {
                _fracX |= p.XFrac & 0xFF;
                _fracY |= p.YFrac & 0xFF;
                _zFrac |= p.ZFrac & 0xFF;
            }
        }

        /// <summary>The calc array from a position in eighths and a coarse z, for the callers that
        /// run the terrain sampling and the scan on their own (the settling, the launch).</summary>
        public void SetCalc(int x8, int y8, int z, int radius, int height, int index)
        {
            CalcX = x8;
            CalcY = y8;
            CalcZ = z;
            CalcRadius = radius;
            CalcHeight = height;
            CalcIndex = index;
        }

        private void StoreNewXYZH()
        {
            UWMotionParams p = _params;

            p.X = I16(CalcX << 5) + (_fracX >> 8);
            p.Y = I16(CalcY << 5) + (_fracY >> 8);
            p.Z = I16(CalcZ << 3) + (_zFrac >> 8);

            // The precision mode keeps what the original drops here: the fraction below one fine
            // unit, for the next call.
            p.XFrac = p.Precise ? _fracX & 0xFF : 0;
            p.YFrac = p.Precise ? _fracY & 0xFF : 0;
            p.ZFrac = p.Precise ? _zFrac & 0xFF : 0;

            // The player on a slope snaps to its surface (seg026_1A5).
            if ((Flags & 0x2000) != 0 && Abs16(CalcZ - (CentreFloor & 0xFF)) <= (p.Radius & 0xFF)
                && CalcIndex == 1 && p.Vz == 0)
            {
                p.Z = SlopeZ(p.X, p.Y);
                p.ZFrac = 0;
            }

            p.Heading = CalcHeading & 0xFFFF;
        }

        /// <summary>seg026_1A5: the fine z on a slope - the fine position across the slope (0..255,
        /// mirrored as 0xFF - v for types 7 and 9) &gt;&gt; 2 plus the floor height * 64. The player alone uses it.</summary>
        private int SlopeZ(int x, int y)
        {
            int type = _attr[4] & 0xF;
            int height = (_attr[4] & 0xF0) >> 4;
            int across;

            switch (type)
            {
                case 6: across = y & 0xFF; break;
                case 7: across = 0xFF - (y & 0xFF); break;
                case 8: across = x & 0xFF; break;
                case 9: across = 0xFF - (x & 0xFF); break;
                default: across = 0; break;
            }

            return (across >> 2) + (height * 64);
        }

        // ------------------------------------------------- Retime, Stop, State

        private void Retime(bool scan)
        {
            UWMotionParams p = _params;

            if (p.FineTicks)
                p.Dt = (int)System.Math.Max(0L, p.Dt - ((long)_perStep * _done));
            else
                p.Dt = I16(p.Dt - I16(_perStep * _done));

            if (p.Dt > 0 && InitialMotionCalc(false, scan))
                return;

            _done = _whole + 1;
        }

        private void Stop()
        {
            UWMotionParams p = _params;

            p.Vy = 0;
            p.Ay = 0;
            p.Vx = 0;
            p.Ax = 0;
            p.Vz = 0;
            p.Gravity = 0;
            p.Speed = 0;
            _done = _whole + 1;
        }

        /// <summary>seg030_2B26_11F2: the contact state from the result flags - for the callers
        /// that place a mover and need its state (PlacePlayerInTile, UWPlayerMotion).</summary>
        public int ContactStateOf(int flags)
        {
            return State(flags);
        }

        /// <summary>seg030_2B26_11F2: the contact state from the result flags.</summary>
        private int State(int flags)
        {
            if ((flags & 0x1000) != 0)
                return UWMotionTables.ContactAirborne;

            if ((flags & 4) != 0)
            {
                // The player at a water edge: on the floor with the water bit but not the water kind.
                if (CalcIndex == 1 && (flags & 3) == 1 && (flags & 0xF8) != (flags & 0x90))
                    return 0x20;

                return 1 << (flags & 3);
            }

            if ((flags & 0x88) != 0)
                return UWMotionTables.ContactGround;

            if ((flags & 0x10) != 0)
                return UWMotionTables.ContactWater;

            if ((flags & 0x20) != 0)
                return UWMotionTables.ContactLava;

            return UWMotionTables.ContactTerrain3;
        }

        // ------------------------------------------------- ProcessCollisions_seg030_115F (line 105453)

        private int ProcessCollisions(int direction)
        {
            bool rerun = false;

            if (direction == -1)
            {
                // Undo the last sub-step: rescan and retarget at the CURRENT cell.
                ScanForCollisions(false, false);
                SetCollisionTarget();
                _params.Contact = _previousContact;

                if (_landed)
                    rerun = true;
            }
            else
                Cooldown--;

            int result = _params.Vz != 0 ? MaybeGravityZ(0, direction) : TranslateXY(0, direction);

            if (rerun)
            {
                int flags = GetCollisionHeightState();

                _previousContact = _params.Contact;
                _params.Contact = State(flags);
            }

            return result;
        }

        // ------------------------------------------------- LikelyTranslateXY_seg030_8A4 (line 104045)

        private int TranslateXY(int result, int direction)
        {
            int[] frac = _frac;
            int[] calc = _cell;

            frac[0] = _fracX;
            frac[1] = _fracY;
            calc[0] = CalcX;
            calc[1] = CalcY;

            if (_whole + (direction == -1 ? 1 : 0) > _done)
            {
                // A FULL eighth-step: the dominant axis moves a cell, the minor carries its fraction.
                frac[_minor] = I16(direction == 1 ? frac[_minor] + _step[_minor] : frac[_minor] - _step[_minor]);

                if (I16(_step[_dominant] * direction) > 0)
                    calc[_dominant]++;
                else
                    calc[_dominant]--;

                if ((frac[_minor] & 0xE000) != 0)
                {
                    if (frac[_minor] > 0)
                        calc[_minor]++;
                    else
                        calc[_minor]--;

                    frac[_minor] &= 0x1FFF;
                }

                _done += direction;
                result = 1;
            }
            else
            {
                // The PARTIAL step at the end: the remainder along the dominant axis, its share on the minor.
                // The original's product in whole fine units; the precision mode takes the full
                // remainder (the same quotient without the two truncations).
                int d = _params.Precise
                    ? (int)(((long)_step[_minor] * _remainder) >> 13)
                    : I16((_step[_minor] >> 5) * (_remainder >> 8));

                frac[_minor] = I16(direction == 1 ? frac[_minor] + d : frac[_minor] - d);

                if (I16(_step[_dominant] * direction) > 0)
                    frac[_dominant] = I16(frac[_dominant] + _remainder);
                else
                    frac[_dominant] = I16(frac[_dominant] - _remainder);

                for (int axis = 0; axis < 2; axis++)
                {
                    if ((frac[axis] & 0xE000) == 0)
                        continue;

                    result = 1;

                    if (frac[axis] > 0)
                        calc[axis]++;
                    else
                        calc[axis]--;

                    frac[axis] &= 0x1FFF;
                }

                _done += direction;
            }

            _fracX = frac[0];
            _fracY = frac[1];
            CalcX = calc[0];
            CalcY = calc[1];

            return result;
        }

        // ------------------------------------------------- MAYBEGRAVITYZ_seg030_FDF (line 105192)

        private int MaybeGravityZ(int result, int direction)
        {
            UWMotionParams p = _params;
            long dz;

            if (_whole + (direction == -1 ? 1 : 0) > _done)
            {
                // A full step: rate << 5 in 16 bits - it WRAPS for a rate of 0x400 and up.
                int r = I16(_rate << 5);

                dz = I16(direction * _zDir) > 0 ? r : I16(-r);
            }
            else
            {
                int t = I16(I16(direction * (_zDir / 0x800)) * _rate);

                if (_remainder != 0)
                    dz = ((long)_remainder * t) / 0x100;
                else
                    dz = 0x40 * (long)t;
            }

            dz += I16(_zFrac);

            // The rounding of a negative dz: an exact multiple of 0x800 goes one coarse z too far.
            int n = dz >= 0
                ? I16((int)(dz / 0x800))
                : -I16((int)(System.Math.Abs(dz) / 0x800) + 1);

            _zFrac = I16((int)dz) & 0x7FF;

            if (direction == -1)
                CalcZ += n;
            else if (n > 0)
            {
                p.Contact = UWMotionTables.ContactAirborne;

                if (CalcZ + n > _collisionZ)
                {
                    DoCollision();

                    return 0;
                }

                CalcZ += n;
            }
            else if (n < 0)
            {
                p.Contact = UWMotionTables.ContactAirborne;

                if (CalcZ + n < _collisionZ)
                {
                    DoCollision();

                    return 0;
                }

                CalcZ += n;
            }

            return TranslateXY(result, direction);
        }

        // ------------------------------------------------- DoTileCollisionMaybe_seg030_2B26_1640 (line 106199)

        private void DoTileCollisionMaybe()
        {
            UWMotionHandler h = _handler;
            bool hit = false;
            int flags = GetCollisionHeightState();

            _previousContact = _params.Contact;
            _params.Contact = State(flags);

            if ((flags & 0xC000) != 0)
            {
                ProcessCollisions(-1);

                if ((flags & 0x4000) != 0)
                    Stop();
                else
                    _done = _whole + 1;

                return;
            }

            flags &= ~h.IgnoreMask;

            if (flags == 0)
                return;

            if ((flags & h.CallbackMask) != 0 && h.Callback != null && h.Callback(ref flags))
            {
                ProcessCollisions(-1);
                _done = _whole + 1;

                return;
            }

            if ((flags & 0x700) != 0)
            {
                Deflect((flags & 0x400) == 0);
                hit = true;
            }

            // Start falling - outside the wall test, so it also runs after a deflection.
            if ((flags & 0x1000) != 0 && _params.Gravity == 0)
            {
                _params.Gravity = -4;
                Retime(hit);
            }
        }

        // ------------------------------------------------- Deflect seg030_2B26_BDF, TurnAlongWall seg030_2B26_A47

        private void Deflect(bool terrain)
        {
            if ((sbyte)Cooldown > 0)
            {
                ProcessCollisions(-1);
                _done = _whole + 1;

                return;
            }

            int octant = 9;

            if (terrain)
            {
                ComputeWallOctant();
                octant = WallOctant & 0xFF;
            }

            // An object hit, or no normal: a wall along the dominant axis.
            if (octant == 9)
                octant = _dominant * 2;

            ProcessCollisions(-1);

            if (TurnAlongWall(UWMotionTables.WallHeading[octant]))
            {
                Retime(true);
                Cooldown = 2;
            }
            else
                _done = _whole + 1;
        }

        private bool TurnAlongWall(int wall)
        {
            UWMotionParams p = _params;
            int e = p.Elasticity;

            if ((p.Style & UWMotionParams.NoDeflectStyle) != 0)
                return false;

            if (p.Vz != 0)
                p.Vz = I16((p.Vz / 16) * (e + 1));

            int wallAngle = wall;
            int d = I16(wallAngle - CalcHeading);

            // The nearer of the two directions along the wall.
            if (d > 0x4000 || d < -0x4000)
            {
                wallAngle = (wallAngle + 0x8000) & 0xFFFF;
                d = I16(d + 0x8000);
            }

            if ((p.Style & UWMotionParams.SlideStyle) != 0)
            {
                // SLIDE: head-on within 22.5 degrees of the normal stops the mover.
                if (Abs16(d) > 0x3000 && Abs16(d) < 0x5000)
                {
                    p.Impact = I16(p.Impact + p.Speed);

                    return false;
                }

                if (CalcHeading != wallAngle)
                    CalcHeading = wallAngle;
                else
                {
                    // Already parallel: a jump to an eighth corner, the side by chance.
                    int a = (wallAngle & 0x4000) != 0 ? 1 : 0;
                    int b = 1;

                    if (_world.Random() % 2 != 0)
                    {
                        a = 1 - a;
                        b = 1 - b;
                    }

                    _fracX = a * 0x1F00;
                    _fracY = b * 0x1F00;
                }
            }
            else
            {
                // BOUNCE: head-on it mirrors, glancing it turns mostly along the wall.
                if (Abs16(d) > 0x3000 && Abs16(d) < 0x5000)
                    CalcHeading = (wallAngle + d) & 0xFFFF;
                else
                    CalcHeading = (wallAngle + I16((d / 15) * e)) & 0xFFFF;

                p.Impact = I16(p.Impact + (I16(p.Speed * (15 - e)) / 15));
                p.Speed = I16(p.Speed * e) / 15;
            }

            p.Heading = CalcHeading & 0xFFFF;

            return true;
        }

        // ------------------------------------------------- Hop seg030_2B26_C49 (line 104639)

        /// <summary>An object landing on a ledge corner or on something it cannot rest on hops off,
        /// up to 67.5 degrees either way. It writes the params heading only: the calc heading is
        /// copied back at the end of the call, so the stored heading is the pre-hop one.</summary>
        private void Hop()
        {
            UWMotionParams p = _params;

            p.Vz = 0xEB;
            p.Gravity = -4;

            if (p.Speed < 0xEB)
                p.Speed = 0xEB;

            p.Contact = UWMotionTables.ContactAirborne;
            p.Heading = (p.Heading - 0x3000 + (_world.Random() % 0x6000)) & 0xFFFF;
        }

        // ------------------------------------------------- DoCollision_seg030_2B26_C93 (line 104680)

        private void DoCollision()
        {
            UWMotionParams p = _params;
            int mass = EntryOf(Mover.ItemId).MassTenthStones & 0xFFF;
            int e = p.Elasticity;

            if (_rate > 4)
            {
                if (p.FineTicks)
                {
                    // The same time in fine ticks, in 32 bits.
                    long used = ((long)System.Math.Abs(CalcZ - _collisionZ) * _perStep) << 4;

                    p.Dt = (int)System.Math.Max(0L, p.Dt - (used / (_rate / 4)));
                }
                else
                {
                    // The time used up to the impact, in 16 bits - it can wrap (motion-core.md 9, item 6).
                    int t = I16(Abs16(CalcZ - _collisionZ) * _perStep);

                    t = I16(t << 4);
                    p.Dt = I16(p.Dt - (t / (_rate / 4)));
                }
            }
            else
                p.Dt = 0;

            CalcZ = _collisionZ;
            _zFrac = 0;

            // Falling into water stops the mover dead (which terrain is water: the game's, IUWMotionVariant.LandsInWater).
            if (_collisionIndex == -1 && _world.Session.Game.Motion.LandsInWater(Flags)
                && (CentreFloor & 0xFF) + (CalcRadius & 0xFF) >= CalcZ && p.Vz < 0)
            {
                Stop();
                p.Contact = UWMotionTables.ContactWater;
                int splash = _world.Session.Game.Motion.WaterLandingSound(mass, out int splashVolume);

                _world.PlaySoundAt(splash, p.X >> 5, p.Y >> 5, splashVolume);

                return;
            }

            int volume = (Abs16(p.Vz) / 10) + (I16(mass - 600) / 50) - 40;

            _world.PlaySoundAt(0x0F, p.X >> 5, p.Y >> 5, volume);

            int result = CollideObjects(_collisionIndex, CalcIndex);

            if ((result & 0x18) != 0)
            {
                if ((result & 0x10) != 0)
                    Stop();
                else
                    _done = _whole + 1;

                return;
            }

            if ((result & 4) != 0)
            {
                // BOUNCE: the vertical speed turns round at e / 15, the horizontal loses (15 - e) / 30.
                bool falling = p.Vz <= 0;

                // The player under Bouncing turns round whole (UWMotionParams.Elastic).
                if (p.Index == 1 && p.Elastic)
                    p.Vz = I16(-p.Vz);
                else
                {
                    p.Vz = -(p.Vz / 15);
                    p.Impact = Abs16(I16(p.Vz * (15 - e)));
                    p.Vz = I16(p.Vz * e);

                    if (e != 0)
                        p.Speed = I16(p.Speed - (I16((15 - e) * p.Speed) / 30));
                    else
                        p.Speed = 0;
                }

                if (falling && p.Vz < 0x8D)
                {
                    // LANDED: the reversal stop.
                    p.Vz = 0;
                    p.Gravity = 0;

                    if (_collisionIndex != -1)
                    {
                        if (EntryOf(Records[_collisionIndex].Body.ItemId).Is3DModel)
                            p.Contact = UWMotionTables.ContactGround;
                        else if (Mover.IsCreature)
                            p.Contact = UWMotionTables.ContactGround;
                        else
                            Hop();
                    }
                    else if ((CentreFloor & 0xFF) + (CalcRadius & 0xFF) >= CalcZ)
                        p.Contact = 1 << (Flags & 3);
                    else if (!Mover.IsCreature)
                        Hop();
                    else
                        p.Contact = (AllFlags & 0x10) != 0 ? UWMotionTables.ContactWater
                            : (AllFlags & 0x20) != 0 ? UWMotionTables.ContactLava : UWMotionTables.ContactGround;
                }
            }
            else if (_collisionIndex != -1)
            {
                // Not solid, or a trigger's result: the record goes, the last one takes its place.
                Count--;
                Records[_collisionIndex] = Records[Count];
            }

            Retime(false);
        }

        // ------------------------------------------------- CollideObjects_seg029_29EE_173 (line 99682)

        /// <summary>
        /// The mover meets a record (or the floor and ceiling, entry -1): the pair is handled once
        /// per scan, the struck object may use itself on the mover or fire as a trigger, a missile
        /// uses itself on what it struck, and a solid object takes the mover's momentum. Returns 2
        /// nothing, 4 an obstacle, 8 end the step, 0x10 stop the mover.
        /// </summary>
        public int CollideObjects(int entry, int moverIndex)
        {
            if (entry != -1)
            {
                if ((Records[entry].Flags & 0x20) != 0)
                    return 2;

                Records[entry].Flags |= 0x20;
            }

            int moverTileX = CalcX >> 3;
            int moverTileY = CalcY >> 3;
            bool hasOther = entry != -1;
            UWMotionBody other = hasOther ? Records[entry].Body : default;
            bool otherSolid = true;

            if (hasOther)
            {
                HitTileX = (moverTileX + Records[entry].Dx) & 0x3F;
                HitTileY = (moverTileY + Records[entry].Dy) & 0x3F;
                otherSolid = EntryOf(other.ItemId).IsSolid;

                // Mobile against mobile: a non-creature mover collides with a mobile only once.
                if (Mover.IsMobile && other.IsMobile)
                {
                    if (!Mover.IsCreature && Mover.CollidedWithMobile && !StrikesAgain(Mover.ItemId))
                        return 2;

                    Mover.CollidedWithMobile = true;
                }

                if (EntryOf(other.ItemId).UsedWhenThrown)
                    _world.UseOnMover(other.Index, moverIndex, HitTileX, HitTileY);
                else if (((other.ItemId >> 6) & 7) == 6)
                    return _world.TriggerMove(moverIndex, other.Index, HitTileX, HitTileY);
            }

            if (!otherSolid)
                return 2;

            if (EntryOf(Mover.ItemId).UsedWhenThrown && hasOther
                && _world.MissileHits(moverIndex, other.Index, moverTileX, moverTileY))
                return 0x10;

            // THE MAGIC SATELLITE MEETING ITS SOURCE (missile_newhit, uw2 obj/OBJPHYS.C: SET_B15_7(proj, 0) when the struck
            // object is its last_hit): the collided bit set above comes off again, so the next mobile it meets - a creature
            // - is struck. The bit is cleared here, in the step, because the step overwrites the record's bit with this
            // mover's: a bit cleared by the host would be lost, and the satellite would pass through every creature after
            // brushing the player once.
            if (hasOther && Mover.ItemId == UWSatelliteRulesUw2.ItemId && other.IsMobile && other.Index == Mover.Owner)
                Mover.CollidedWithMobile = false;

            return TransferMomentum(hasOther, other);
        }

        /// <summary>Whether the mover strikes a mobile again after it struck one (IUWMotionVariant.StrikesMobilesAgain).</summary>
        private bool StrikesAgain(int itemId)
        {
            UWGameSession? session = _world.Session;

            return session != null && session.Game.Motion.StrikesMobilesAgain(itemId & 0x1FF);
        }

        /// <summary>seg029_29EE_3: the struck object gets the mover's heading, speed 0xEB and a
        /// share of its vertical speed by the masses - in 16 bits, so a heavy mover falling fast
        /// onto a light object can send it UP (motion-core.md 9, item 8). Always 4: an obstacle.</summary>
        private int TransferMomentum(bool hasOther, UWMotionBody other)
        {
            if (!hasOther)
                return 4;

            int otherMass = EntryOf(other.ItemId).MassTenthStones & 0xFFF;

            if (otherMass != 0)
            {
                int k = I16(_params.Mass << 6) / otherMass;

                if (k > 0x80)
                    k = 0x80;

                int vz = I16(_params.Vz * k) / 64;

                _world.PushObject(other.Index, _params.Heading & 0xFFFF, 0xEB, vz, HitTileX, HitTileY);
            }

            return 4;
        }

        // ------------------------------------------------- SetCollisionTarget_seg030_2B26_10C (line 102861)

        /// <summary>Where the vertical motion stops: rising, the first record above the head or the
        /// ceiling (a corner floor above z + radius instead); at rest, the floor within step or
        /// the highest solid record top in reach; falling, the highest floor sample or the highest
        /// record top below the feet.</summary>
        public void SetCollisionTarget()
        {
            UWMotionParams p = _params;

            _targetFromFloor = true;
            SortCollisions();
            _collisionIndex = -1;
            _lowestAbove = 0x7F;

            if (p.Vz > 0)
            {
                int k = (sbyte)First + Overlap;

                if (Count != 0 && k < Count && (sbyte)First >= 0)
                {
                    _collisionZ = I16(Records[k].Bottom - p.Height);
                    _collisionIndex = k;
                }
                else
                    _collisionZ = 0x80 - p.Height;

                _targetFromFloor = false;

                if (CalcZ + p.Radius < MaxFloor)
                {
                    _collisionZ = MaxFloor;
                    _targetFromFloor = true;
                }
            }
            else if (p.Vz == 0)
            {
                _collisionZ = CalcZ + p.Step >= MaxFloor ? MaxFloor : CentreFloor;

                bool belowOnly = Overlap == 0 && (sbyte)First > 0 && (First & 0xFF) <= Count;

                for (int at = 0; at < Count; at++)
                {
                    if (!EntryOf(Records[at].Body.ItemId).IsSolid)
                        continue;

                    if (at >= (sbyte)First)
                    {
                        if (Records[at].Bottom - 1 < _lowestAbove)
                            _lowestAbove = Records[at].Bottom - 1;

                        if (at < First + Overlap && Records[at].Top > _collisionZ
                            && Records[at].Top < 0x80 - p.Height)
                        {
                            _collisionIndex = at;
                            _collisionZ = Records[at].Top;
                        }
                    }
                    else if (belowOnly && Records[at].Top >= _collisionZ)
                    {
                        // The original's three tests here all end up taking the record.
                        _collisionZ = Records[at].Top;
                        _collisionIndex = at;
                    }
                }
            }
            else
            {
                _collisionZ = MaxFloor;

                if ((sbyte)First > 0 && (First & 0xFF) <= Count && Records[First - 1].Top > _collisionZ)
                {
                    _collisionZ = Records[First - 1].Top;
                    _collisionIndex = First - 1;
                }

                _targetFromFloor = false;
            }

            if (_collisionIndex != -1)
                _collisionItemId = Records[_collisionIndex].Body.ItemId;
        }

        // ------------------------------------------------- GetCollisionHeightState_seg030_2B26_1259 (line 105641)

        /// <summary>The record's top for the step rule; with index -1 the original reads the scan
        /// box bytes before the records (the stale path of a land NPC over water).</summary>
        private int RecordTop(int index)
        {
            return index == -1 ? _xMin & 0xFF : Records[index].Top;
        }

        private int RecordFlags(int index)
        {
            return index == -1 ? _cy & 0xFF : Records[index].Flags;
        }

        /// <summary>
        /// The terrain and the objects at the current cell as result flags: 0x3 terrain, 4 on the
        /// floor, 8/0x10/0x20/0x40 the floor kind, 0x80 standing on an object, 0x100 a wall (a floor
        /// too high to step onto), 0x200 solid, 0x400 an object in the way, 0x800 a drop-off, 0x1000
        /// no support, 0x2000 a slope, 0x4000 stop, 0x8000 end the step. A mover whose step height
        /// reaches the target takes that height at once.
        /// </summary>
        public int GetCollisionHeightState()
        {
            UWMotionParams p = _params;
            UWMotionHandler h = _handler;
            bool ok = false;
            bool mayStandOnObject = (h.TerrainMask & 0x80) == 0;

            _landed = false;
            ProcessMotionTileHeights(p.Step);
            ScanForCollisions(false, false);
            SetCollisionTarget();

            int flags = Flags | AllFlags;
            bool mayFollowFloor = (flags & h.TerrainMask) == 0;

            if ((Count & 0xFF) != 0)
            {
                for (int at = (sbyte)First; at < (sbyte)First + (Overlap & 0xFF); at++)
                {
                    int result = CollideObjects(at, CalcIndex);

                    if ((result & 4) != 0)
                        flags |= 0x400;

                    if ((result & 0x18) != 0)
                        return flags | ((result & 0x10) != 0 ? 0x4000 : 0x8000);
                }
            }

            if (CalcZ == _collisionZ)
            {
                // Already at the target.
                if (_collisionIndex != -1 && EntryOf(_collisionItemId).Is3DModel && mayStandOnObject)
                    flags = (flags | 0x80) & ~4;
            }
            else
            {
                if (_collisionIndex == -1 && mayFollowFloor)
                {
                    ok = Abs16(CalcZ - _collisionZ) <= p.Step
                        || (p.Vz == 0 && (AllFlags & 0x800) == 0 && (Flags & 4) != 0);
                }
                else if (mayStandOnObject)
                {
                    ok = EntryOf(_collisionItemId).Is3DModel;

                    if (ok)
                    {
                        ok = Abs16(CalcZ - RecordTop(_collisionIndex)) <= p.Step;

                        if (ok)
                            flags |= 0x80;
                    }
                }

                ok = ok && _targetFromFloor;

                if (ok && _collisionZ >= _lowestAbove)
                    flags &= ~0x100;
                else if (!ok && MaxFloor > CalcZ)
                    flags |= 0x100;

                if (ok && _collisionZ + p.Height > 0x7F)
                {
                    // The head through the ceiling.
                    ok = false;
                    _landed = true;
                    flags |= 0x200;
                }
                else if (ok && _collisionIndex == -1 && _collisionZ + p.Height > _lowestAbove)
                {
                    // No headroom under a solid object: reported as an object hit.
                    ok = false;
                    _landed = true;
                    flags |= 0x400;
                }

                if (ok && (flags & 0x400) == 0 && _collisionIndex != -1
                    && (!EntryOf(_collisionItemId).Is3DModel || !mayStandOnObject))
                    ok = false;

                if (ok)
                {
                    // The step: take the target height now, up or down.
                    _landed = true;
                    CalcZ = _collisionZ;

                    if (Abs16(_collisionZ - CentreFloor) <= p.Radius)
                        flags |= 4;
                    else
                        flags &= ~4;
                }
            }

            if (_landed && ok)
            {
                // The second pass after a snap - over the records from 0, not from First (the
                // original's bug, motion-core.md 9 question 12; never reached by objects).
                SortCollisions();
                flags &= ~0x400;

                for (int at = 0; at < (Overlap & 0xFF); at++)
                {
                    if ((CollideObjects(at, CalcIndex) & 4) != 0)
                        flags |= 0x400;
                }
            }

            if ((flags & 0x80) != 0 && mayStandOnObject
                && ((RecordFlags(_collisionIndex) & 0x3F & 0x10) != 0 || (Flags & 4) != 0))
                flags &= ~0x800;

            if ((AllFlags & 0x100) != 0 && mayFollowFloor && p.Vz == 0 && CalcZ + p.Step >= MaxFloor)
            {
                // The second step: the highest corner is in reach from the new height.
                flags &= ~0x100;
                CalcZ = MaxFloor;

                if (CalcZ == CentreFloor)
                    flags |= 4;
                else
                    flags &= ~4;
            }

            if ((flags & 0xFC) == 0)
                flags |= 0x1000;

            if ((flags & 0x80) == 0 && CalcZ - p.Radius > MaxFloor)
                flags |= 0x1000;

            return flags;
        }

        // ------------------------------------------------- CheckIfItemFitsInTile_seg026_1008 (line 93903)

        /// <summary>
        /// Whether an object of the given kind fits at a spot. Used for the
        /// player's easy step; the summoning, the dropping and the putting down call it too.
        /// The object's box (COMOBJ radius and height) at the eighth position and coarse z:
        /// <list type="number">
        /// <item>a top above 127 does not fit, unless the height is 0x80;</item>
        /// <item>the terrain (ProcessMotionTileHeights with step as the step allowance): a wall
        /// or a floor more than step above (0x300) does not fit;</item>
        /// <item>the height to stand at: the highest corner floor if z plus step reaches it,
        /// else the centre floor; the state: the centre's floor kind (1 &lt;&lt; terrain) if z
        /// lies at most max(radius, step) above the centre floor, else airborne (0x10);</item>
        /// <item>the solid objects around (ScanForCollisions, SortCollisions): any that reaches
        /// into the box's z range does not fit; of those below, the highest top above the floor
        /// becomes the height to stand at - and that object must be one to stand on (COMOBJ byte
        /// 3 bit 1, decoded as Is3DModel: tables, chests, barrels), else no fit; standing on it
        /// is ground (1);</item>
        /// <item>without mayDrop, a drop-off (0x800) whose ground lies more than step below z
        /// does not fit - the ledge rule of the easy step.</item>
        /// </list>
        /// Mover must be set before (the scan asks whether the mover is a creature). The calc
        /// array is this core's own, so the caller's step must be finished. StoodOnRecord tells
        /// which record the height to stand at came from, -1 for the floor.
        /// </summary>
        public bool CheckIfItemFitsInTile(int itemId, int index, int x8, int y8, int z, bool mayDrop, int step,
            out int standZ, out int state)
        {
            UWCommonObjectProperties.Entry entry = EntryOf(itemId);

            standZ = 0;
            state = 0;
            StoodOnRecord = -1;

            SetCalc(x8, y8, z, entry.Radius & 7, entry.Height, index);

            // Labels 1077 to 108A: the top under the ceiling of the world.
            if (entry.Height != 0x80 && entry.Height + z > 0x7F)
                return false;

            ProcessMotionTileHeights(step);

            if (((Flags | AllFlags) & 0x300) != 0)
                return false;

            // Labels 10B1 to 10D4: the highest corner if it can be stepped onto, else the centre.
            int centre = CentreFloor & 0xFF;
            int highest = MaxFloor & 0xFF;

            standZ = z + step >= highest ? highest : centre;

            // Labels 10D9 to 1122: on the ground within the larger of radius and allowance.
            int reach = System.Math.Max(CalcRadius & 0xFF, step & 0xFF);

            state = z <= centre + reach ? 1 << (Flags & 3) : UWMotionTables.ContactAirborne;

            // Labels 1122 to 1139: the tight scan only for a static object on the ground.
            ScanForCollisions(state != UWMotionTables.ContactAirborne && index >= 0x100, true);

            if ((Count & 0xFF) != 0)
            {
                SortCollisions();

                if ((Overlap & 0xFF) != 0)
                    return false;

                int stoodOn = -1;

                for (int at = 0; at < (sbyte)First; at++)
                {
                    if ((Records[at].Top & 0xFF) > standZ)
                    {
                        stoodOn = at;
                        standZ = Records[at].Top & 0xFF;
                    }
                }

                if (stoodOn > -1)
                {
                    if (!EntryOf(Records[stoodOn].Body.ItemId).Is3DModel)
                        return false;

                    StoodOnRecord = stoodOn;
                    state = UWMotionTables.ContactGround;
                }
            }

            // Labels 11ED to 121A: the ledge.
            if (!mayDrop && ((Flags | AllFlags) & 0x800) != 0 && z - step > standZ)
                return false;

            return true;
        }

        // ------------------------------------------------- ProcessMotionTileHeights_seg026_379 (line 91828)

        /// <summary>The attr word of a tile: type, floor height and terrain as the original packs
        /// them (tile byte 0 plus the TERRAIN.DAT floor value shifted); off the map solid.</summary>
        private int Attr(int tileX, int tileY)
        {
            int type;
            int floor;
            int terrain;

            if (!_world.TryGetTile(tileX, tileY, out type, out floor, out terrain))
                return 0;

            return (type & 0xF) | ((floor & 0xF) << 4) | ((terrain & 3) << 8);
        }

        private int CornerAttr(int t)
        {
            if (_attr[t] == NotLoaded)
                _attr[t] = Attr(_tileX + ((t % 3) - 1), _tileY + ((t / 3) - 1));

            return _attr[t];
        }

        /// <summary>
        /// Samples the terrain at the mover's centre and at the four corners of its box (radius
        /// in eighths) into Flags, AllFlags, CentreFloor and MaxFloor: per sample the floor height
        /// of its tile type (solid 0x80, the diagonals' line itself solid, the slopes rising per
        /// eighth), then a wall when it lies more than step above the mover, a drop-off when more
        /// than step below, the floor kind otherwise. A corner inside a diagonal tile whose box
        /// edge leaves through the closed side counts as solid.
        /// </summary>
        public void ProcessMotionTileHeights(int step)
        {
            for (int at = 0; at < 9; at++)
                _attr[at] = NotLoaded;

            _tileX = CalcX >> 3;
            _tileY = CalcY >> 3;

            int fx = CalcX & 7;
            int fy = CalcY & 7;
            int t = 4;

            _corners[4] = new Corner { T = 4, X = fx, Y = fy };
            _attr[4] = Attr(_tileX, _tileY);

            SampleCentre(step);

            AllFlags = Flags;
            MaxFloor = CentreFloor;

            if (CalcRadius == 0)
                return;

            int r = CalcRadius;

            fy -= r;
            while (fy < 0) { t -= 3; fy += 8; }
            fx -= r;
            while (fx < 0) { t -= 1; fx += 8; }
            _corners[0] = new Corner { T = t, X = fx, Y = fy };
            fx += 2 * r;
            while (fx > 7) { t += 1; fx -= 8; }
            _corners[1] = new Corner { T = t, X = fx, Y = fy };
            fy += 2 * r;
            while (fy > 7) { t += 3; fy -= 8; }
            _corners[2] = new Corner { T = t, X = fx, Y = fy };
            fx -= 2 * r;
            while (fx < 0) { t -= 1; fx += 8; }
            _corners[3] = new Corner { T = t, X = fx, Y = fy };

            for (int at = 0; at < 4; at++)
                CornerAttr(_corners[at].T);

            _noDiagonalEdge = true;

            for (int at = 0; at < 4; at++)
            {
                if (SampleCorner(at, step))
                    continue;

                if ((_corners[at].Flags & 0x300) != 0)
                    continue;

                int type = _attr[_corners[at].T] & 0xF;
                int traverse = type < UWMotionTables.TileTraverseFlags.Length ? UWMotionTables.TileTraverseFlags[type] : 0;

                for (int k = 0; k < 2; k++)
                {
                    int j = (at + (2 * k) + 1) & 3;

                    if (_corners[j].T != _corners[at].T && (traverse & UWMotionTables.EdgeBits[at + k]) != 0)
                    {
                        _corners[at].Flags = 0x200;
                        MaxFloor = 0x80;

                        break;
                    }
                }

                _noDiagonalEdge = false;
            }

            AllFlags |= _corners[0].Flags | _corners[1].Flags | _corners[2].Flags | _corners[3].Flags;
        }

        /// <summary>seg026_2C4: the centre sample into Flags and CentreFloor.</summary>
        private void SampleCentre(int step)
        {
            bool diagonal;
            int terrain = (_attr[4] & 0x300) >> 8;

            Flags = terrain;
            CentreFloor = FloorAt(4, out diagonal);

            if (CentreFloor == 0x80)
                Flags |= 0x200;
            else if (CalcZ + step < CentreFloor)
                Flags |= 0x100;
            else if (CalcZ - step > CentreFloor)
                Flags |= 0x800;
            else
                Flags |= 4 | (8 << terrain);

            if ((_attr[4] & 0xF) >= 6)
                Flags |= 0x2000;
        }

        /// <summary>seg026_20D: a corner sample; true when the corner is NOT in a diagonal tile.</summary>
        private bool SampleCorner(int corner, int step)
        {
            bool diagonal;
            int h = FloorAt(corner, out diagonal);
            int flags;

            if (h == 0x80)
                flags = 0x200;
            else if (CalcZ + step < h)
                flags = 0x100;
            else if (CalcZ - step > h)
                flags = 0x800;
            else
                flags = 8 << ((_attr[_corners[corner].T] & 0x300) >> 8);

            _corners[corner].Flags = flags;

            if ((MaxFloor & 0xFF) < (h & 0xFF))
                MaxFloor = h;

            return !diagonal;
        }

        /// <summary>seg026_4: the floor in coarse z at a sample, by the tile type; 0x80 solid.</summary>
        private int FloorAt(int sample, out bool diagonal)
        {
            int attr = _attr[_corners[sample].T];
            int h = (attr & 0xF0) >> 1;
            int x = _corners[sample].X;
            int y = _corners[sample].Y;

            diagonal = false;

            switch (attr & 0xF)
            {
                case 0: h = 0x80; break;
                case 1: break;
                case 2: if (y >= x) h = 0x80; diagonal = true; break;
                case 3: if (x + y >= 7) h = 0x80; diagonal = true; break;
                case 4: if (x + y <= 7) h = 0x80; diagonal = true; break;
                case 5: if (y <= x) h = 0x80; diagonal = true; break;
                case 6: h += y & 7; break;
                case 7: h += 7 - (y & 7); break;
                case 8: h += x & 7; break;
                case 9: h += 7 - (x & 7); break;
                default: break;
            }

            return h & 0xFF;
        }

        // ------------------------------------------------- seg026_7F6: the wall octant (line 92461)

        private void ComputeWallOctant()
        {
            int nb = 0;
            int no = 0;
            int bx = 0;
            int by = 0;
            int ox = 0;
            int oy = 0;

            for (int at = 0; at < 4; at++)
            {
                if ((_corners[at].Flags & 0xF8) == 0)
                {
                    ox += UWMotionTables.CornerSign[at];
                    oy += UWMotionTables.CornerSign[(at + 3) & 3];
                    no++;
                }

                if ((_corners[at].Flags & 0x300) != 0)
                {
                    bx += UWMotionTables.CornerSign[at];
                    by += UWMotionTables.CornerSign[(at + 3) & 3];
                    nb++;
                }
            }

            if (nb == 0)
                WallOctant = 9;
            else
            {
                WallOctant = UWMotionTables.OctantBySum[((bx / nb) * 3) + (by / nb) + 4];

                if (nb == 1 && (WallOctant % 2) != 0 && _noDiagonalEdge)
                {
                    // One blocked corner, a diagonal octant: refined by the heading and the corner.
                    int rel = (9 - WallOctant) & 7;
                    int hq = (CalcHeading & 0xFFFF) >> 13;

                    switch ((hq - rel) & 7)
                    {
                        case 0:
                        case 1:
                            WallOctant = 9;
                            break;
                        case 2:
                        case 3:
                            WallOctant = (WallOctant + 1) & 7;
                            break;
                        case 4:
                        case 5:
                        {
                            int k = (WallOctant - 1) >> 1;
                            int a;
                            int b;

                            WallOctant--;

                            switch (k)
                            {
                                case 0: a = _corners[k].X; b = _corners[k].Y; break;
                                case 1: a = _corners[k].X; b = 8 - _corners[k].Y; break;
                                case 2: a = _corners[k].Y; b = _corners[k].X; break;
                                default: a = 8 - _corners[k].X; b = _corners[k].Y; break;
                            }

                            if ((a & 0xFF) < (b & 0xFF))
                                WallOctant = (WallOctant + 2) & 7;

                            if (a == b)
                                WallOctant++;

                            break;
                        }
                        default:
                            WallOctant = (WallOctant + 7) & 7;
                            break;
                    }
                }
            }

            if (no == 1 || no == 2)
                SecondOctant = UWMotionTables.OctantBySum[((ox / -no) * 3) + (oy / -no) + 4];
            else
                SecondOctant = 9;
        }

        // ------------------------------------------------- ScanForCollisions_seg026_BF6 (line 93164)

        /// <summary>
        /// Collects the objects whose box touches the mover's into the records: the tiles the
        /// mover's box reaches into, their object lists in order, up to nine records (later objects
        /// are dropped), 64 objects in one tile end the whole scan. Skipped: the mover itself,
        /// switches for a creature mover, static objects of height 0, mobile non-creatures that
        /// have collided with a mobile already; with solidOnly everything that is not solid.
        /// </summary>
        public void ScanForCollisions(bool tight, bool solidOnly)
        {
            bool moverIsCreature = CalcIndex != 0 && Mover.IsCreature;

            _tileX = CalcX >> 3;
            _tileY = CalcY >> 3;
            Count = 0;
            _cx = CalcX & 7;
            _cy = CalcY & 7;

            int r;

            if (tight && CalcHeight == 0)
                r = 0;
            else
            {
                r = CalcRadius;

                if (moverIsCreature && r > 0)
                    r--;
            }

            _xMax = _cx + r;
            _yMax = _cy + r;
            _xMin = _cx - r;
            _yMin = _cy - r;

            int tx0 = (_xMin - 11) / 8;
            int ty0 = (_yMin - 11) / 8;
            int tx1 = (_xMax + 4) / 8;
            int ty1 = (_yMax + 4) / 8;

            for (int dx = tx0; dx <= tx1; dx++)
            {
                for (int dy = ty0; dy <= ty1; dy++)
                {
                    _bodies.Clear();
                    _world.GetBodiesInTile(_tileX + dx, _tileY + dy, _bodies);

                    int n = 0;

                    for (; n < _bodies.Count && n < 0x40; n++)
                    {
                        UWMotionBody body = _bodies[n];

                        if (body.Index == CalcIndex)
                            continue;

                        if (PassesThrough != null && PassesThrough(CalcIndex, body))
                            continue;

                        UWCommonObjectProperties.Entry entry = EntryOf(body.ItemId);

                        if (moverIsCreature && entry.IsSwitch)
                            continue;

                        if (entry.Height == 0 && !body.IsMobile)
                            continue;

                        if (body.IsMobile && !body.IsCreature && body.CollidedWithMobile)
                            continue;

                        if (solidOnly && !entry.IsSolid)
                            continue;

                        CreateRecord(body, entry, dx, dy, moverIsCreature);
                    }

                    if (n == 0x40)
                        return;
                }
            }
        }

        /// <summary>CreateColllisionRecord_seg026_A60 (line 92924).</summary>
        private void CreateRecord(UWMotionBody body, UWCommonObjectProperties.Entry entry, int dx, int dy, bool shrinkNpc)
        {
            if ((Count & 0xFF) > 8)
                return;

            int x0;
            int y0;
            int x1;
            int y1;

            if ((entry.Radius & 7) == 4)
            {
                // Radius 4: the whole tile.
                x0 = dx << 3;
                x1 = x0 + 7;
                y0 = dy << 3;
                y1 = y0 + 7;
            }
            else
            {
                x0 = (dx << 3) + body.XPos;
                y0 = (dy << 3) + body.YPos;

                int r = entry.Radius & 7;

                if (body.IsCreature && r > 0 && shrinkNpc)
                    r--;

                x1 = x0 + r;
                y1 = y0 + r;
                x0 -= r;
                y0 -= r;
            }

            if (x1 < _xMin || x0 > _xMax || y1 < _yMin || y0 > _yMax)
                return;

            Record record = new Record
            {
                Bottom = body.ZPos & 0x7F,
                Flags = 9,
                Dx = dx,
                Dy = dy,
                Body = body
            };

            record.Top = (record.Bottom + entry.Height) & 0xFF;

            if (entry.Height == 0)
                record.Top = (record.Top + 1) & 0xFF;

            if (_cx >= x0 && _cx <= x1 && _cy >= y0 && _cy <= y1)
                record.Flags |= 0x10;

            Records[Count++] = record;
        }

        // ------------------------------------------------- SortCollisions_seg026_EBF (line 93651)

        /// <summary>The records below the feet by top, lowest first (First = the first one whose top
        /// is above the feet), the rest by bottom; Overlap = how many from First on reach into the
        /// mover's z range.</summary>
        public void SortCollisions()
        {
            int flat = CalcHeight == 0 ? 1 : 0;
            int first = 0;

            while ((Count & 0xFF) > (first & 0xFF))
            {
                for (int j = Count - 2; j >= first; j--)
                {
                    if ((Records[j].Top & 0xFF) > (Records[j + 1].Top & 0xFF))
                        Swap(j);
                }

                if (I16(Records[first].Top) > CalcZ)
                    break;

                first++;
            }

            for (int at = first; (Count & 0xFF) > (at & 0xFF); at++)
            {
                for (int j = Count - 2; j >= at; j--)
                {
                    if ((Records[j].Bottom & 0xFF) > (Records[j + 1].Bottom & 0xFF))
                        Swap(j);
                }
            }

            First = first;
            Overlap = 0;

            while (first + Overlap < Count && CalcZ + CalcHeight + flat > Records[first + Overlap].Bottom)
                Overlap++;
        }

        private void Swap(int j)
        {
            Record temp = Records[j];

            Records[j] = Records[j + 1];
            Records[j + 1] = temp;
        }
    }
}

#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CHARACTER MOTOR (Docs/MOTOR-PLAN.md): the player's modern motion, of its
    /// own and engine-free. It does not patch the original core's slide and does not steer in front of the core with
    /// walls as half-planes. This motor shares nothing with the core's eighth cells: the player
    /// is a ROUND body (a circle in plan), the walls are exact segments, and a step is a
    /// collide and slide.
    ///
    /// THE GEOMETRY (Build): only the edges between rock and free ground are walls - the sides
    /// of solid tiles and of floors too high to step onto that face free ground, the diagonals, and
    /// the closed sides of diagonal tiles that face free ground. Walls on one line with one facing
    /// are merged into one segment, so sliding along a wall of many tiles meets no seam (a seam's
    /// corner would deflect the slide by a hair, the "ghost collision"). A segment's ends are
    /// corners the circle can meet, so it rounds them.
    ///
    /// THE STEP (Stretch): the circle travels the step's displacement; at the first contact - the
    /// exact time of impact against a segment, offset by the radius, or against a corner, a circle
    /// of the radius - it stops there, keeps the part of the rest along the wall and travels on, up
    /// to MaxPasses times; a part that runs into the wall met before is a corner and stops. A body
    /// found too close to a wall (a start, rounding) is pushed out first.
    ///
    /// HEIGHTS: a frame (Advance) moves the body by its velocity in sub-steps; off
    /// the ground the feet follow the arc exactly - the core's vertical speed is Vz / 256 fine z a
    /// tick and its gravity is per tick (the original's constants: a jump takes off with JumpSpeed
    /// less the precision mode's JumpEulerOffset, a fall has gravity -4), so a jump's height and
    /// reach are the precision mode's within a percent. The GROUND is the highest floor the body
    /// stands over within the step height - on a slope the slope's height at the centre, unless
    /// another floor stands more than the radius (two coarse z) above it, as the core snaps a player on a slope (UWMotionCore.SlopeZ).
    /// On the ground the feet follow it up and down by up to a level; a deeper drop makes the body
    /// fall, unless HoldAtLedges (the caller's rule: below three tenths of the forward speed) turns
    /// the edge into a wall for the CENTRE, so a slow player stands at the edge half over it. In the
    /// air a floor reached by the feet is landed on (LandedVz keeps the speed for the fall's damage),
    /// rising as falling - one within the step height above the feet too, as the core rises to it -,
    /// and the head stops at the ceiling (coarse 0x80 less the height). Heights are compared in fine z:
    /// a floor more than the step height above the feet is a wall.
    ///
    /// OBJECTS: the bodies of the tiles around, as the core's scan takes them
    /// (ScanForCollisions, CreateRecord): a box of the COMOBJ radius in eighths around the object's
    /// eighth (radius 4 the whole tile, a creature's one eighth smaller), from its z up by its
    /// height; switches and things of height 0 are passed. The player meets them with a radius of
    /// one eighth (the core shrinks a creature mover's box for objects), so ObjectPad keeps the
    /// centre that far from a box. A SOLID box is a wall where its height range overlaps the body's,
    /// unless its top is at or below the feet, or it is a 3D model (a barrel, a bridge) whose top
    /// is within the step height - those carry the body like a floor. A solid object met is pushed
    /// (PushObject, as TransferMomentum); the head stops under a solid object above. A body that
    /// overlaps a move trigger (or another object of class 6) fires it, one that overlaps an object
    /// used when struck has it used on the body - looked at when the centre enters a new eighth
    /// cell, as the core scans, once a frame, after the frame. Doors need no rule of their own: a closed door's box stands on the floor, an open
    /// one is raised by 0x18 (UWDoorRecord.OpenRaise) above the head.
    ///
    /// Units: tiles (x east, y north), z in the params' fine z (a floor nibble is 0x40), the step
    /// height and the body's height in coarse z (8 is one floor level, the core's p.Step), time in
    /// PIT ticks, the vertical speed and gravity in the core's units.
    /// </summary>
    public sealed class UWCharacterMotor : IUWModernMotor
    {
        /// <summary>The body's radius in tiles: the core's box reaches two eighths from the centre,
        /// so doorways and corridors fit as before.</summary>
        public const double DefaultRadius = 0.25;

        /// <summary>The gap kept to every wall beyond the radius, in tiles.</summary>
        public const double Skin = 1.0 / 512.0;

        /// <summary>How many contacts one step resolves.</summary>
        public const int MaxPasses = 4;

        /// <summary>The longest stretch moved in one go, in tiles; a longer step is cut.</summary>
        public const double MaxStretch = 0.25;

        /// <summary>A motion whose part into a wall is under this share of its length grazes the
        /// wall and passes: a body sliding along a wall or round a corner would else meet it again
        /// by a rounding error, and the corner rule would stop it.</summary>
        public const double Grazing = 1.0e-6;

        /// <summary>The player's step height in coarse z (the core's p.Step).</summary>
        public const int DefaultStep = 8;

        /// <summary>The player's height in coarse z (the core's default for the adventurer).</summary>
        public const int DefaultHeight = 23;

        /// <summary>The ceiling of the world in coarse z (SetCollisionTarget: 0x80 less the height).</summary>
        public const int CeilingZ = 0x80;

        /// <summary>The gravity of a fall, per tick (the core's -4 when the ground drops away); the rules know it as
        /// UWModernMotors.FallGravity.</summary>
        public const int FallGravity = UWModernMotors.FallGravity;

        // THE RULES' VIEW (IUWModernMotor): the fields as properties; the methods and the
        // read-only properties answer as they are.
        double IUWModernMotor.X => X;

        double IUWModernMotor.Y => Y;

        double IUWModernMotor.Zf => Zf;

        double IUWModernMotor.Vx { get => Vx; set => Vx = value; }

        double IUWModernMotor.Vy { get => Vy; set => Vy = value; }

        double IUWModernMotor.Vz { get => Vz; set => Vz = value; }

        double IUWModernMotor.Gravity { get => Gravity; set => Gravity = value; }

        bool IUWModernMotor.Grounded => Grounded;

        int IUWModernMotor.WallBounce { get => WallBounce; set => WallBounce = value; }

        bool IUWModernMotor.HoldAtLedges { get => HoldAtLedges; set => HoldAtLedges = value; }

        bool IUWModernMotor.NoFall { get => NoFall; set => NoFall = value; }

        int IUWModernMotor.Height { get => Height; set => Height = value; }

        Func<int, UWMotionBody, bool>? IUWModernMotor.PassesThrough { get => PassesThrough; set => PassesThrough = value; }

        /// <summary>The fine z a sub-step moves up or down at most, so a landing is met within it.</summary>
        public const double MaxRise = 8.0;

        /// <summary>Rising, a floor less than this many fine z above the feet is a wall (the core's
        /// radius of two coarse z: its rising target takes a floor only beyond it).</summary>
        public const int RisingBand = 16;

        /// <summary>On a slope the slope's height at the centre holds unless another floor stands more
        /// than this many fine z above it (the core's radius of two coarse z).</summary>
        public const int SlopeHold = 16;

        /// <summary>How far the centre keeps from an object's box, in tiles: the core's mover box for
        /// objects reaches one eighth from a creature's centre (ScanForCollisions shrinks it by one).</summary>
        public const double ObjectPad = 1.0 / 8.0;

        /// <summary>The class of the triggers in the item id (bits 6-8): a body meeting one fires it.</summary>
        public const int TriggerClass = 6;

        /// <summary>
        /// A TRIGGER THE BODY ONLY TOUCHES FIRES, as the core's scan counts boxes that meet: the body rests ObjectPad
        /// plus the Skin from a solid box, and a trigger whose box ends where that solid box ends is touched at exactly
        /// that distance (the large blackrock gem's north facets on UW2 level 5 lie three eighths
        /// from its centre and their boxes end with the gem's).
        /// </summary>
        public const double TouchSlack = 2.0 * Skin;

        /// <summary>The speed a solid object met is pushed with (TransferMomentum).</summary>
        public const int PushSpeed = 0xEB;

        private struct Segment
        {
            public double Ax;

            public double Ay;

            public double Bx;

            public double By;

            /// <summary>The unit normal towards the free side.</summary>
            public double Nx;

            public double Ny;

            /// <summary>How far the centre keeps from it: the radius for rock, nothing for a ledge
            /// (the centre stops at the edge), ObjectPad for an object.</summary>
            public double Pad;

            /// <summary>The object whose box side it is (-1: rock or a ledge).</summary>
            public int Owner;
        }

        /// <summary>An object as the motor meets it: its box in tiles, its height range in coarse z.</summary>
        private struct Box
        {
            public double X0;

            public double Y0;

            public double X1;

            public double Y1;

            public int Bottom;

            public int Top;

            public bool Solid;

            public bool Model;

            public bool Trigger;

            public bool UsedOnMover;

            public int Index;

            public int TileX;

            public int TileY;

            public int Mass;
        }

        private readonly IUWMotionWorld _world;

        private readonly UWCommonObjectProperties? _properties;

        private readonly List<Segment> _segments = new List<Segment>(64);

        private readonly List<Segment> _merged = new List<Segment>(64);

        private readonly List<Box> _boxes = new List<Box>(32);

        private readonly List<UWMotionBody> _bodies = new List<UWMotionBody>(16);

        /// <summary>The objects met this frame: pushed (solid, met as a wall) and touched (triggers,
        /// objects used on the body), by index, in order, with their tiles.</summary>
        private readonly List<Box> _pushed = new List<Box>(4);

        private readonly List<Box> _touched = new List<Box>(4);

        /// <summary>A motor for the tiles alone (no objects).</summary>
        public UWCharacterMotor(IUWMotionWorld world) : this(world, null)
        {
        }

        /// <summary>A motor for the tiles and the objects of the world, by their COMOBJ entries.</summary>
        public UWCharacterMotor(IUWMotionWorld world, UWCommonObjectProperties? properties)
        {
            _world = world;
            _properties = properties;
        }

        /// <summary>The body's own object index, skipped among the objects (the player is 1).</summary>
        public int SelfIndex = 1;

        /// <summary>The port's pass test as on UWMotionCore.PassesThrough (UWCreaturePass): a body it answers true for is
        /// no obstacle. Null, every body counts.</summary>
        public Func<int, UWMotionBody, bool>? PassesThrough;

        /// <summary>The centre in tiles.</summary>
        public double X;

        public double Y;

        /// <summary>The feet in the params' fine z, exact; Z is its whole part.</summary>
        public double Zf;

        public int Z
        {
            get { return (int)Math.Floor(Zf + 1.0e-9); }
        }

        /// <summary>The velocity in tiles a tick; the caller sets it on the ground, in the air it is
        /// kept (the original reads no command in the air) - less what a wall met in the air took.</summary>
        public double Vx;

        public double Vy;

        /// <summary>The vertical speed and the gravity in the core's units (Vz / 256 fine z a tick).</summary>
        public double Vz;

        public double Gravity;

        /// <summary>On the ground (no vertical motion).</summary>
        public bool Grounded = true;

        /// <summary>
        /// THE BOUNCE OFF WALLS ON THE GROUND: Modern bounces on the second game's ice, as
        /// the original does, and nowhere else. The core's elasticity 0-15, or -1 to slide along the wall as
        /// usual. Set by the caller for the frame. A wall met on the ground then turns the velocity as the core's
        /// TurnAlongWall in its bounce style: head-on (more than HeadOnBounceDegrees off the wall) it mirrors,
        /// glancing the angle off the wall becomes angle * e / 15; the speed becomes speed * e / 15 and the
        /// whole speed at the hit goes into WallImpact.
        /// </summary>
        public int WallBounce = -1;

        /// <summary>The core's head-on bounce: |wall - heading| above 0x3000 (67.5 degrees).</summary>
        public const double HeadOnBounceDegrees = 67.5;

        /// <summary>The edges of drops deeper than the step height are walls for the centre.</summary>
        public bool HoldAtLedges;

        /// <summary>Leaving the ground does not start a fall (levitation and flight: the core's
        /// ignore mask 0x1000); the body hovers, gravity 0.</summary>
        public bool NoFall;

        /// <summary>What the body stands on, as of the last settle on the ground: an object (a bridge,
        /// a barrel), or a floor and its terrain class (0 ground, 1 water, 2 lava, 3 the fourth).</summary>
        public bool OnObject { get; private set; }

        public int GroundTerrain { get; private set; }

        /// <summary>The vertical speed of a landing in the last frame (0: none).</summary>
        public double LandedVz { get; private set; }

        /// <summary>The head met the ceiling in the last frame.</summary>
        public bool HitCeiling { get; private set; }

        /// <summary>The speed of each wall met in the air (or bounced off on the ground, WallBounce) in the last frame, summed, in the core's speed units
        /// (1/65536 tile a tick). The caller makes the impact of it the core makes of a wall in the air
        /// (TurnAlongWall's bounce). The whole speed as the core's, but for a graze only the part into the wall
        /// (GrazeFromHeadOnDegrees, GitHub issue 33).</summary>
        public double WallImpact { get; private set; }

        /// <summary>
        /// A GRAZE (GitHub issue 33): a wall met in the air more than this
        /// many degrees off head-on counts only the speed into it. Up to it the whole speed counts, as the core's
        /// bounce does at any angle (a jump into a wall hurts as the original's; the checks hold
        /// head-on, 30 and 60 degrees to it). The core does not slide along walls; ours does, and a jump that only
        /// brushed a wall at a shallow angle would else take the whole speed, doubled in the air, and could kill.
        /// </summary>
        public const double GrazeFromHeadOnDegrees = 60.0;

        private static readonly double s_grazeCos = Math.Cos(GrazeFromHeadOnDegrees * Math.PI / 180.0);

        /// <summary>A step of the last frame was undone: it took a body holding at ledges off the
        /// ground (one already past an edge, after a landing, where no ledge wall stands), or it
        /// stepped up into a solid object above the head (the core: no headroom).</summary>
        public bool StepHeld { get; private set; }

        public double Radius = DefaultRadius;

        public int Step = DefaultStep;

        public int Height = DefaultHeight;

        /// <summary>The last step met a wall.</summary>
        public bool Touched { get; private set; }

        /// <summary>The normals of the walls and corners the last step met, as x, y pairs.</summary>
        public readonly List<double> Contacts = new List<double>(16);

        /// <summary>Placed standing at a height, at rest.</summary>
        public void Place(double x, double y, double z)
        {
            X = x;
            Y = y;
            Zf = z;
            Rest();
            MarkCell();
        }

        /// <summary>Placed on the floor of the tile under the centre, then on the highest floor the
        /// body stands over.</summary>
        public void PlaceOnFloor(double x, double y)
        {
            int type;
            int floor;
            int terrain;

            X = x;
            Y = y;

            if (_world.TryGetTile((int)Math.Floor(x), (int)Math.Floor(y), out type, out floor, out terrain))
                Zf = (floor & 0xF) * 0x40;

            Rest();
            Settle();
            MarkCell();
        }

        /// <summary>The eighth cell of the centre now, so a trigger it stands in is not met before it
        /// moves on (a placement, a teleport).</summary>
        private void MarkCell()
        {
            _cellX = (int)Math.Floor(X * 8.0);
            _cellY = (int)Math.Floor(Y * 8.0);
        }

        private void Rest()
        {
            Grounded = true;
            Vz = 0.0;
            Gravity = 0.0;
        }

        /// <summary>
        /// A TAKE-OFF AT A WALL KEEPS NO SPEED INTO IT (GitHub issue 33): running against a wall, the body
        /// stands still but its velocity stays the run's, and a jump would carry that into the wall as a full blow, doubled
        /// in the air. The part of the velocity into each wall or corner the last
        /// step met is dropped, so a jump there goes up; the part along the wall stays. The core stops at a wall head-on
        /// and jumps from there without forward speed. The caller asks before a jump from the ground.
        /// </summary>
        public void DropSpeedIntoContacts()
        {
            for (int at = 0; at + 1 < Contacts.Count; at += 2)
            {
                double nx = Contacts[at];
                double ny = Contacts[at + 1];
                double vn = (Vx * nx) + (Vy * ny);

                if (vn < 0.0)
                {
                    Vx -= nx * vn;
                    Vy -= ny * vn;
                }
            }

            if ((Vx * Vx) + (Vy * Vy) < 1.0e-18)
            {
                Vx = 0.0;
                Vy = 0.0;
            }
        }

        /// <summary>The take-off: the vertical speed and the gravity (the caller's jump rules).</summary>
        public void Jump(double vz, double gravity)
        {
            Grounded = false;
            Vz = vz;
            Gravity = gravity;
        }

        /// <summary>One step of (dx, dy) tiles on the ground: collide and slide; true when a wall
        /// was met.</summary>
        public bool Move(double dx, double dy)
        {
            Begin();

            double length = Math.Sqrt((dx * dx) + (dy * dy));
            int stretches = Math.Max(1, (int)Math.Ceiling(length / MaxStretch));

            for (int at = 0; at < stretches; at++)
            {
                StretchHeld(dx / stretches, dy / stretches);
                Settle();
                Touch();
            }

            End(dx, dy);

            return Touched;
        }

        /// <summary>One frame of ticks: the velocity and, off the ground, the arc, in sub-steps short
        /// enough that no wall is passed and no landing missed; true when a wall was met.</summary>
        public bool Advance(double ticks)
        {
            Begin();

            if (ticks <= 0.0)
                return false;

            double length = Math.Sqrt((Vx * Vx) + (Vy * Vy)) * ticks;
            double rise = Grounded ? 0.0 : ((Math.Abs(Vz) * ticks) + (0.5 * Math.Abs(Gravity) * ticks * ticks)) / 256.0;
            int steps = Math.Max(1, Math.Max((int)Math.Ceiling(length / MaxStretch), (int)Math.Ceiling(rise / MaxRise)));
            double dt = ticks / steps;

            for (int at = 0; at < steps; at++)
            {
                if (!Grounded)
                {
                    double z = Zf + (((Vz * dt) + (0.5 * Gravity * dt * dt)) / 256.0);
                    double top = Math.Min((CeilingZ - Height) * 8.0, Headroom());

                    Vz += Gravity * dt;

                    // The head stops rising at the ceiling; a body already above it (on a high floor)
                    // is not pulled down.
                    if (z > top && z > Zf)
                    {
                        z = Math.Max(top, Zf);
                        HitCeiling = true;

                        if (Vz > 0.0)
                            Vz = 0.0;
                    }

                    _feetBefore = Zf;
                    Zf = z;
                    Settle();

                    // The feet came down: the triggers whose top they passed are met (Touch), as the original's fall
                    // aims at the top of the record below the feet (set_targz, uw2 MOTION.C:187-193) and hands it to
                    // do_objhit on reaching it.
                    if (Zf < _feetBefore)
                    {
                        _fallFrom = _feetBefore;
                        _fallTo = Zf;
                    }

                    _feetBefore = double.NegativeInfinity;
                }

                StretchHeld(Vx * dt, Vy * dt);
                Settle();
                Touch();
            }

            End(Vx, Vy);

            return Touched;
        }

        private void Begin()
        {
            Touched = false;
            Contacts.Clear();
            LandedVz = 0.0;
            HitCeiling = false;
            WallImpact = 0.0;
            StepHeld = false;
            _pushed.Clear();
            _touched.Clear();
        }

        /// <summary>After the frame: the solid objects met are pushed along the motion (the
        /// heading of (dx, dy), 0 north clockwise in 1/65536 of a turn), the triggers touched fire
        /// and the objects used when struck are used on the body.</summary>
        private void End(double dx, double dy)
        {
            int heading = UWRounding.HalfToEven(Math.Atan2(dx, dy) * 65536.0 / (Math.PI * 2.0)) & 0xFFFF;

            foreach (Box box in _pushed)
            {
                if (box.Mass != 0)
                    _world.PushObject(box.Index, heading, PushSpeed, 0, box.TileX, box.TileY);
            }

            foreach (Box box in _touched)
            {
                if (box.UsedOnMover)
                    _world.UseOnMover(box.Index, SelfIndex, box.TileX, box.TileY);
                else
                    _world.TriggerMove(SelfIndex, box.Index, box.TileX, box.TileY);
            }
        }

        /// <summary>The triggers and objects used when struck that the body overlaps, each once a
        /// frame - looked at only when the centre has entered a new eighth cell, as the core scans
        /// on a cell change (DoTileCollisionMaybe): a trigger the body stands in, after a teleport,
        /// fires once it moves on within it, not as it steps out.</summary>
        private void Touch()
        {
            int cellX = (int)Math.Floor(X * 8.0);
            int cellY = (int)Math.Floor(Y * 8.0);
            // A LANDING LOOKS AGAIN AS A NEW CELL DOES (UW2 level 3: falling from 51/27 into the pit 50/27
            // onto its teleport trigger; the original lands briefly and teleports).
            // The original's fall aims at the top of the object below the feet (set_targz, uw2 MOTION.C:187-193) and
            // do_zbounce hands it to do_objhit on reaching it (MOTION.C:535) - the trigger fires on touching down. Ours
            // enters the cell still in the air, above the trigger's height, so the landing in the same cell looks again.
            bool newCell = cellX != _cellX || cellY != _cellY || _landedTouch;

            _landedTouch = false;

            // FALLING PAST A TRIGGER'S TOP fires it, wherever the centre is (the trap
            // floors of UW2 level 3, 60/58 and 45/58, open under the player and their teleport triggers hang above the pit's
            // floor; the original aims the fall at the trigger's top - set_targz, uw2 MOTION.C:187-193).
            if (!double.IsNaN(_fallFrom) && _properties != null)
            {
                double from = _fallFrom;
                double to = _fallTo;

                _fallFrom = double.NaN;
                _fallTo = double.NaN;

                Collect(X - 1.0, Y - 1.0, X + 1.0, Y + 1.0);

                foreach (Box box in _boxes)
                {
                    double top = box.Top * 8.0;

                    if (!box.Trigger || top > from + 1.0e-9 || top < to - 1.0e-9 || !OnGrid(box))
                        continue;

                    AddTouched(box);
                }
            }

            // LEANING ON A SOLID OBJECT looks again without a new cell (the large blackrock gem's
            // north facets: the body enters its cell short of them and comes to rest against the gem within it, where the
            // core's scan of the blocked move meets them) - each trigger once until the centre enters another cell.
            // LEANING ON A WALL too, and then the touch reaches as far as the body's wall radius (on
            // UW2 level 5 the trigger down to level 4 lies two eighths inside the wall at the dead end 44/33; the core's
            // blocked step reaches it, and the body stops a radius short of the wall).
            bool onWall = Touched;

            if (_properties == null || (!newCell && _pushed.Count == 0 && !onWall))
                return;

            // Leaning on a solid object looks ahead (below) with the objects' reach; on a wall alone the wall's.
            bool leaning = !newCell && _pushed.Count > 0;
            double reach = (onWall && !leaning ? Math.Max(Radius, ObjectPad) : ObjectPad) + TouchSlack;

            if (newCell)
            {
                _cellX = cellX;
                _cellY = cellY;
                _leaning.Clear();
            }

            Collect(X - 1.0, Y - 1.0, X + 1.0, Y + 1.0);

            // LEANING ON A SOLID OBJECT LOOKS WHERE THE STEP WANTED TO GO, one eighth ahead, as the core's blocked step
            // scans at the position it tried (UW2 level 16, the fraznium force field: the
            // body rests a little further from the field than the core does, so it would touch both the trigger that raises it and the one
            // at the centre of the square behind that lowers it, every frame, the lowering last, and the field would never rise).
            double fromX = leaning ? X + (_tryX * ObjectPad) : X;
            double fromY = leaning ? Y + (_tryY * ObjectPad) : Y;

            // ENTERING A NEW CELL, neither leaning nor on a wall, meets what the core's scan meets: the boxes on the eighth
            // grid (ScanForCollisions, ObjectCheck), the mover's box its cell and a radius less one each way (the ice level's
            // stairs L25 3/1 lead to L26 6/32, where the return trigger lies one
            // eighth into the player's box; the original and the core fire it on the first step but a step south, and a larger
            // distance would fire it on any first move, so the player would go back at once). Leaning and walls keep their reach.
            bool onGrid = newCell && !onWall && _pushed.Count == 0;

            foreach (Box box in _boxes)
            {
                if ((!box.Trigger && !box.UsedOnMover) || !InHeight(box)
                    || (onGrid ? !OnGrid(box) : BoxDistance(box, fromX, fromY) > reach))
                    continue;

                // LEANING ON A SOLID OBJECT REPORTS EVERY FRAME, as the core's blocked step scans on every step and the
                // host's pacer (UWTriggerPacer) lets each trigger fire once a clock unit (UW2 level 16, the fraznium force field:
                // walking in from the east, the cell before it fires both the
                // trigger that lowers the field and the one that raises it, the next cell's raise comes in the same clock
                // unit and the pacer drops it - and marked as met in this cell it would never be reported again, so the
                // field would stay down). Leaning on a wall alone still reports once.
                if (!_leaning.Add(box.Index) && !newCell && _pushed.Count == 0)
                    continue;

                AddTouched(box);
            }
        }

        /// <summary>A box met this frame, once.</summary>
        private void AddTouched(Box box)
        {
            foreach (Box met in _touched)
            {
                if (met.Index == box.Index)
                    return;
            }

            _touched.Add(box);
        }

        /// <summary>Whether a box meets the body on the eighth grid, as the core's records do (CreateColllisionRecord): the
        /// body's cell and its radius less one each way (a creature mover), the box's own cells.</summary>
        private bool OnGrid(Box box)
        {
            int cellX = (int)Math.Floor(X * 8.0);
            int cellY = (int)Math.Floor(Y * 8.0);
            // The boxes' edges and the radius are whole eighths (Collect); the half only guards the doubles.
            int r = Math.Max(0, (int)Math.Floor((Radius * 8.0) + 0.5) - 1);
            int x0 = (int)Math.Floor((box.X0 * 8.0) + 0.5);
            int y0 = (int)Math.Floor((box.Y0 * 8.0) + 0.5);
            int x1 = (int)Math.Floor((box.X1 * 8.0) + 0.5) - 1;
            int y1 = (int)Math.Floor((box.Y1 * 8.0) + 0.5) - 1;

            return x1 >= cellX - r && x0 <= cellX + r && y1 >= cellY - r && y0 <= cellY + r;
        }

        /// <summary>The highest the feet may rise under the solid objects above the head the body
        /// stands under (their bottom less the height), in fine z.</summary>
        private double Headroom()
        {
            double top = double.MaxValue;

            if (_properties == null)
                return top;

            Collect(X - 1.0, Y - 1.0, X + 1.0, Y + 1.0);

            foreach (Box box in _boxes)
            {
                if (box.Solid && box.Bottom * 8.0 >= Zf + (Height * 8) - 1.0e-9 && BoxDistance(box) < ObjectPad)
                    top = Math.Min(top, (box.Bottom - Height) * 8.0);
            }

            return top;
        }

        /// <summary>A stretch on the ground or in the air; on the ground the body stays where it was
        /// when the stretch would take a body holding at ledges off the ground (the player's
        /// callback undoes such a sub-step) or step it up with its head into a solid object above
        /// (GetCollisionHeightState: no headroom under a solid object).</summary>
        private void StretchHeld(double dx, double dy)
        {
            double x = X;
            double y = Y;
            double length = Math.Sqrt((dx * dx) + (dy * dy));

            if (length > 1.0e-12)
            {
                _tryX = dx / length;
                _tryY = dy / length;
            }

            Stretch(dx, dy);

            if (!Grounded)
                return;

            double ground = Ground();

            if ((HoldAtLedges && ground < Zf - (Step * 8) - 1.0e-9) || (ground > Zf + 1.0e-9 && NoHeadroom(ground)))
            {
                X = x;
                Y = y;
                StepHeld = true;
            }
        }

        /// <summary>Whether feet at fine z feet would put the head into a solid object now above
        /// the head (Ground has just collected the objects around).</summary>
        private bool NoHeadroom(double feet)
        {
            foreach (Box box in _boxes)
            {
                double bottom = box.Bottom * 8.0;

                if (box.Solid && bottom >= Zf + (Height * 8) - 1.0e-9 && bottom < feet + (Height * 8) - 1.0e-9
                    && BoxDistance(box) < ObjectPad)
                    return true;
            }

            return false;
        }

        /// <summary>The feet against the ground under the body: on the ground they follow it up and
        /// down by up to a level, a deeper drop starts a fall; in the air a floor reached is landed on.</summary>
        private void Settle()
        {
            double ground = Ground();

            if (Grounded)
            {
                if (ground >= Zf - (Step * 8) - 1.0e-9)
                {
                    Zf = ground;
                    OnObject = _groundObject;
                    GroundTerrain = _groundTerrain;
                }
                else
                {
                    Grounded = false;
                    Vz = 0.0;
                    Gravity = NoFall ? 0.0 : FallGravity;
                }

                return;
            }

            if (ground < Zf)
                return;

            // Rising onto a floor ends the jump there as falling onto one does (the core's target
            // when rising under a higher floor); lifting the feet and rising on gained a step a time.
            Zf = ground;
            LandedVz = Math.Min(0.0, Vz);
            _landedTouch = true;
            OnObject = _groundObject;
            GroundTerrain = _groundTerrain;
            Rest();
        }

        /// <summary>The body's distance to the nearest wall or corner beyond its radius, in tiles
        /// (negative: it overlaps one); the checks' measure of "inside".</summary>
        public double Clearance()
        {
            Build(X - Radius - 1.0, Y - Radius - 1.0, X + Radius + 1.0, Y + Radius + 1.0);

            double best = double.MaxValue;

            foreach (Segment seg in _merged)
            {
                double tx = seg.Bx - seg.Ax;
                double ty = seg.By - seg.Ay;
                double len2 = (tx * tx) + (ty * ty);
                double along = Math.Max(0.0, Math.Min(1.0, (((X - seg.Ax) * tx) + ((Y - seg.Ay) * ty)) / len2));
                double dx = X - (seg.Ax + (tx * along));
                double dy = Y - (seg.Ay + (ty * along));
                double dist = Math.Sqrt((dx * dx) + (dy * dy));

                if (seg.Pad == 0.0 || seg.Owner >= 0)
                    continue;

                // On the wall's back side within the pad the body reaches into the rock or the box;
                // farther behind it the wall is another room's side.
                double side = (seg.Nx * (X - seg.Ax)) + (seg.Ny * (Y - seg.Ay));

                if (side < 0.0 && along > 0.0 && along < 1.0)
                {
                    if (side < -seg.Pad)
                        continue;

                    dist = side;
                }

                best = Math.Min(best, dist - seg.Pad);
            }

            // The objects by their boxes: inside one counts by how deep.
            foreach (Box box in _boxes)
            {
                if (!Blocks(box))
                    continue;

                double dist = BoxDistance(box);

                if (dist == 0.0)
                    dist = -Math.Min(Math.Min(X - box.X0, box.X1 - X), Math.Min(Y - box.Y0, box.Y1 - Y));

                best = Math.Min(best, dist - ObjectPad);
            }

            return best;
        }

        // ------------------------------------------------- One stretch

        private void Stretch(double dx, double dy)
        {
            double reach = Math.Sqrt((dx * dx) + (dy * dy)) + Radius + 1.0;

            Build(X - reach, Y - reach, X + reach, Y + reach);
            PushOut();

            double mx = dx;
            double my = dy;
            double prevNx = 0.0;
            double prevNy = 0.0;
            bool hadPrev = false;

            for (int pass = 0; pass < MaxPasses; pass++)
            {
                if ((mx * mx) + (my * my) < 1.0e-14)
                    break;

                double t;
                double nx;
                double ny;

                if (!FirstContact(mx, my, out t, out nx, out ny))
                {
                    X += mx;
                    Y += my;

                    break;
                }

                Touched = true;
                Contacts.Add(nx);
                Contacts.Add(ny);

                // IN THE AIR a wall takes the velocity into it for good (a jump
                // that meets a ledge's face too low would be set onto the ledge as it rises, where the
                // original bounces off; kept, the motion into the face would mantle the body up). The
                // body slides down along the face instead.
                //
                // A SOLID OBJECT DOES NOT (UW2 level 4, the bench in front: the core could jump onto it): the core's blocked step keeps the motion and tries again every step,
                // so a body that meets an object's side below its top goes on onto it once its feet are above. Only the
                // position stops here; the velocity stays, and no impact is counted (it would add up step by step).
                if (!Grounded && _contactOwner < 0)
                {
                    double vn = (Vx * nx) + (Vy * ny);

                    if (vn < 0.0)
                    {
                        // The impact is the whole speed at the hit, as the core's bounce counts it
                        // (TurnAlongWall: Impact += Speed * (15 - e) / 15) - but a graze, more than
                        // GrazeFromHeadOnDegrees off head-on, only the speed into the wall (GitHub issue 33).
                        double speed = Math.Sqrt((Vx * Vx) + (Vy * Vy));

                        WallImpact += (-vn >= speed * s_grazeCos ? speed : -vn) * 65536.0;
                        Vx -= nx * vn;
                        Vy -= ny * vn;

                        // What two walls leave of it in a corner is a rounding residue, no motion.
                        if ((Vx * Vx) + (Vy * Vy) < 1.0e-18)
                        {
                            Vx = 0.0;
                            Vy = 0.0;
                        }
                    }
                }

                if (_contactOwner >= 0)
                    Pushed(_contactOwner);
                X += mx * t;
                Y += my * t;
                mx *= 1.0 - t;
                my *= 1.0 - t;

                // ON THE GROUND WITH A BOUNCE (WallBounce, the ice): the velocity turns off the wall and the rest of
                // the stretch goes on in the new direction at the new speed, not along the wall.
                if (Grounded && WallBounce >= 0)
                {
                    double vn = (Vx * nx) + (Vy * ny);

                    if (vn < 0.0)
                    {
                        double old = Math.Sqrt((Vx * Vx) + (Vy * Vy));
                        double rest = Math.Sqrt((mx * mx) + (my * my));

                        Bounce(nx, ny, vn);

                        if (old > 1.0e-12)
                        {
                            mx = Vx * rest / old;
                            my = Vy * rest / old;
                        }
                        else
                        {
                            mx = 0.0;
                            my = 0.0;
                        }

                        prevNx = nx;
                        prevNy = ny;
                        hadPrev = true;

                        continue;
                    }
                }

                // The rest along the wall; a part running into the wall met before is a corner.
                double into = (mx * nx) + (my * ny);

                if (into < 0.0)
                {
                    mx -= nx * into;
                    my -= ny * into;
                }

                if (hadPrev && (mx * prevNx) + (my * prevNy) < -Grazing * Math.Sqrt((mx * mx) + (my * my)))
                {
                    mx = 0.0;
                    my = 0.0;
                }

                prevNx = nx;
                prevNy = ny;
                hadPrev = true;
            }
        }

        /// <summary>The core's bounce (TurnAlongWall, bounce style) on the motor's wall normal (nx, ny) with
        /// the velocity's part into it vn (below 0): the nearer direction along the wall, the angle off it,
        /// mirrored head-on, else scaled by e / 15; the speed scaled by e / 15; the whole speed into WallImpact.</summary>
        private void Bounce(double nx, double ny, double vn)
        {
            double speed = Math.Sqrt((Vx * Vx) + (Vy * Vy));
            double tx = Vx - (nx * vn);
            double ty = Vy - (ny * vn);
            double tLen = Math.Sqrt((tx * tx) + (ty * ty));

            if (tLen > 1.0e-12)
            {
                tx /= tLen;
                ty /= tLen;
            }
            else
            {
                tx = -ny;
                ty = nx;
            }

            double angle = Math.Atan2(-vn, tLen);
            double outAngle = angle > HeadOnBounceDegrees * Math.PI / 180.0 ? angle : angle * WallBounce / 15.0;
            double newSpeed = speed * WallBounce / 15.0;

            WallImpact += speed * 65536.0;
            Vx = ((tx * Math.Cos(outAngle)) + (nx * Math.Sin(outAngle))) * newSpeed;
            Vy = ((ty * Math.Cos(outAngle)) + (ny * Math.Sin(outAngle))) * newSpeed;
        }

        /// <summary>The earliest contact of the centre's path (mx, my) with a wall or a corner:
        /// the fraction of the path and the contact normal. Only contacts the path runs into count.</summary>
        private bool FirstContact(double mx, double my, out double t, out double nx, out double ny)
        {
            double best = double.MaxValue;
            double length = Math.Sqrt((mx * mx) + (my * my));

            t = 0.0;
            nx = 0.0;
            ny = 0.0;
            _contactOwner = -1;

            foreach (Segment seg in _merged)
            {
                double r = seg.Pad + Skin;

                // The face: the line moved out by the radius, within the segment's length.
                double into = (seg.Nx * mx) + (seg.Ny * my);

                if (into < -Grazing * length)
                {
                    double dist = (seg.Nx * (X - seg.Ax)) + (seg.Ny * (Y - seg.Ay));
                    double fraction = (dist - r) / -into;

                    if (fraction < 0.0)
                        fraction = 0.0;

                    if (fraction <= 1.0 && fraction < best && dist > -r)
                    {
                        double hx = X + (mx * fraction);
                        double hy = Y + (my * fraction);
                        double tx = seg.Bx - seg.Ax;
                        double ty = seg.By - seg.Ay;
                        double along = ((hx - seg.Ax) * tx) + ((hy - seg.Ay) * ty);
                        double len2 = (tx * tx) + (ty * ty);

                        if (along >= 0.0 && along <= len2)
                        {
                            best = fraction;
                            nx = seg.Nx;
                            ny = seg.Ny;
                            _contactOwner = seg.Owner;
                        }
                    }
                }

                double before = best;

                Corner(seg.Ax, seg.Ay, mx, my, r, ref best, ref nx, ref ny);
                Corner(seg.Bx, seg.By, mx, my, r, ref best, ref nx, ref ny);

                if (best != before)
                    _contactOwner = seg.Owner;
            }

            if (best == double.MaxValue)
                return false;

            t = best;

            return true;
        }

        /// <summary>The triggers met in the current eighth cell (Touch): leaning on a wall reports each once (leaning on a
        /// solid object every frame, paced by the host).</summary>
        private readonly HashSet<int> _leaning = new HashSet<int>();

        /// <summary>The eighth cell the centre was in at the last look for triggers.</summary>
        private int _cellX = int.MinValue;

        /// <summary>The feet touched down in this sub-step (Settle): Touch looks again as on a new cell.</summary>
        private bool _landedTouch;

        /// <summary>The feet's span of the last fall step, fine z (Touch's falling look); NaN for none.</summary>
        private double _fallFrom = double.NaN;

        private double _fallTo = double.NaN;

        private int _cellY = int.MinValue;

        /// <summary>The object of the contact FirstContact found (-1: rock).</summary>
        private int _contactOwner = -1;

        /// <summary>A solid object met as a wall, once a frame.</summary>
        private void Pushed(int index)
        {
            foreach (Box met in _pushed)
            {
                if (met.Index == index)
                    return;
            }

            foreach (Box box in _boxes)
            {
                if (box.Index == index)
                {
                    _pushed.Add(box);

                    return;
                }
            }
        }

        /// <summary>A corner as a circle of the radius around it: the path's entry, or at once when the
        /// centre is inside it and moving further in.</summary>
        private void Corner(double cx, double cy, double mx, double my, double r,
            ref double best, ref double nx, ref double ny)
        {
            double fx = X - cx;
            double fy = Y - cy;
            double a = (mx * mx) + (my * my);
            double b = (fx * mx) + (fy * my);

            double c = (fx * fx) + (fy * fy) - (r * r);

            // Moving away from the corner, along it, or not at all.
            if (a < 1.0e-18 || b >= -Grazing * Math.Sqrt(a * (c + (r * r))))
                return;

            double t;

            if (c <= 0.0)
                t = 0.0;
            else
            {
                double disc = (b * b) - (a * c);

                if (disc < 0.0)
                    return;

                t = (-b - Math.Sqrt(disc)) / a;

                if (t < 0.0)
                    t = 0.0;
            }

            if (t > 1.0 || t >= best)
                return;

            double hx = X + (mx * t) - cx;
            double hy = Y + (my * t) - cy;
            double len = Math.Sqrt((hx * hx) + (hy * hy));

            if (len < 1.0e-12)
                return;

            best = t;
            nx = hx / len;
            ny = hy / len;
        }

        /// <summary>A body closer to a wall or a corner than the radius is pushed out along its normal;
        /// one inside an object's box (an object come to lie on it, a start in it) the shortest way out.</summary>
        private void PushOut()
        {
            for (int round = 0; round < 3; round++)
            {
                bool moved = PushOutOfBoxes();

                foreach (Segment seg in _merged)
                {
                    double r = seg.Pad + Skin;
                    double tx = seg.Bx - seg.Ax;
                    double ty = seg.By - seg.Ay;
                    double len2 = (tx * tx) + (ty * ty);
                    double along = ((X - seg.Ax) * tx) + ((Y - seg.Ay) * ty);

                    if (along < 0.0 || along > len2)
                        continue;

                    double dist = (seg.Nx * (X - seg.Ax)) + (seg.Ny * (Y - seg.Ay));

                    // Behind the wall by more than the radius: another room's side, not this one's.
                    if (dist < r - 1.0e-12 && dist > -r)
                    {
                        X += seg.Nx * (r - dist);
                        Y += seg.Ny * (r - dist);
                        moved = true;
                    }
                }

                if (!moved)
                    break;
            }
        }

        /// <summary>Out of every blocking box the centre is nearer than ObjectPad: from inside by the
        /// shortest side, from outside along the line from the nearest point; true when it moved.</summary>
        private bool PushOutOfBoxes()
        {
            bool moved = false;
            double r = ObjectPad + Skin;

            foreach (Box box in _boxes)
            {
                if (!Blocks(box))
                    continue;

                double dist = BoxDistance(box);

                if (dist >= r - 1.0e-12)
                    continue;

                if (dist > 1.0e-12)
                {
                    double px = Math.Max(box.X0, Math.Min(box.X1, X));
                    double py = Math.Max(box.Y0, Math.Min(box.Y1, Y));

                    X = px + ((X - px) * r / dist);
                    Y = py + ((Y - py) * r / dist);
                }
                else
                {
                    double west = X - box.X0;
                    double east = box.X1 - X;
                    double south = Y - box.Y0;
                    double north = box.Y1 - Y;
                    double least = Math.Min(Math.Min(west, east), Math.Min(south, north));

                    if (least == west)
                        X = box.X0 - r;
                    else if (least == east)
                        X = box.X1 + r;
                    else if (least == south)
                        Y = box.Y0 - r;
                    else
                        Y = box.Y1 + r;
                }

                moved = true;
            }

            return moved;
        }

        /// <summary>The ground under the body in fine z: the highest floor it stands over among those
        /// within the step height (not the floor under the centre: a body half over a ledge still
        /// stands on it, else stepping down would turn the ledge into a wall the body is in); on a
        /// slope the slope's height at the centre unless another floor is more than SlopeHold above.
        /// Minus infinity over nothing.</summary>
        private double Ground()
        {
            double best = double.NegativeInfinity;
            double slope = double.NegativeInfinity;
            int slopeTerrain = 0;

            _groundObject = false;
            _groundTerrain = 0;
            int x0 = (int)Math.Floor(X - Radius);
            int y0 = (int)Math.Floor(Y - Radius);
            int x1 = (int)Math.Floor(X + Radius);
            int y1 = (int)Math.Floor(Y + Radius);
            int cx = (int)Math.Floor(X);
            int cy = (int)Math.Floor(Y);

            for (int ty = y0; ty <= y1; ty++)
            {
                for (int tx = x0; tx <= x1; tx++)
                {
                    // The ground the body is over catches it: the air's wall rule is for walls only (a
                    // slope rising under a falling body must not let it fall through).
                    int kind = Kind(tx, ty, false, false);

                    if (kind == Blocked || OpenDistance(tx, ty, kind) >= Radius - 1.0e-9)
                        continue;

                    // The floor at the tile's point nearest the centre.
                    double u = Math.Max(0.0, Math.Min(0.999999, X - tx));
                    double v = Math.Max(0.0, Math.Min(0.999999, Y - ty));
                    double floor = FloorAt(tx, ty, kind, u, v);
                    int terrain = Terrain(tx, ty);

                    if (tx == cx && ty == cy && kind >= 6)
                    {
                        slope = floor;
                        slopeTerrain = terrain;
                    }

                    if (floor > best)
                    {
                        best = floor;
                        _groundTerrain = terrain;
                    }
                }
            }

            // The objects that carry the body: solid tops at or below the feet, 3D models within the
            // step height above them. An object's top as high as the best floor wins the tie, as the
            // core's target takes a record at the floor's height: a bridge level with the floor before
            // it carries the body from its first step on (on a bridge over water
            // the body would swim where its edge still touches the floor, the centre over the water).
            if (_properties != null)
            {
                Collect(X - 1.0, Y - 1.0, X + 1.0, Y + 1.0);

                foreach (Box box in _boxes)
                {
                    if (Carries(box) && BoxDistance(box) < ObjectPad && box.Top * 8.0 >= best - 1.0e-9)
                    {
                        best = box.Top * 8.0;
                        _groundObject = true;
                    }
                }
            }

            if (slope != double.NegativeInfinity && best <= slope + SlopeHold)
            {
                _groundObject = false;
                _groundTerrain = slopeTerrain;

                return slope;
            }

            return best;
        }

        /// <summary>What the last Ground found the ground to be.</summary>
        private bool _groundObject;

        private int _groundTerrain;

        /// <summary>A tile's terrain class (the world's: 0 ground, 1 water, 2 lava, 3 the fourth).</summary>
        private int Terrain(int tx, int ty)
        {
            int type;
            int floor;
            int terrain;

            return _world.TryGetTile(tx, ty, out type, out floor, out terrain) ? terrain & 3 : 0;
        }

        /// <summary>
        /// Whether the body could stand at (x, y) from its height now (the easy step's question:
        /// the classic scheme's step asks the motor): no wall or object
        /// within its reach there, ground within the step height above and - unless mayDrop - at
        /// most the step height below. The ground's height, and whether an object carries it there.
        /// The body itself does not move.
        /// </summary>
        public bool TryStand(double x, double y, bool mayDrop, out double ground, out bool onObject, out int terrain)
        {
            double savedX = X;
            double savedY = Y;

            X = x;
            Y = y;
            ground = Ground();
            onObject = _groundObject;
            terrain = _groundTerrain;

            bool fits = Clearance() >= 0.0 && ground != double.NegativeInfinity && ground <= Zf + (Step * 8) + 1.0e-9
                && (mayDrop || ground >= Zf - (Step * 8) - 1.0e-9);

            X = savedX;
            Y = savedY;

            return fits;
        }

        // ------------------------------------------------- The objects

        /// <summary>The objects of the tiles around a region as boxes (ScanForCollisions and
        /// CreateRecord): not the body itself, no switch (the player is a creature mover), no
        /// lying thing of height 0; a creature's box one eighth smaller.</summary>
        private void Collect(double x0, double y0, double x1, double y1)
        {
            _boxes.Clear();

            if (_properties == null)
                return;

            int tileX0 = (int)Math.Floor(x0) - 1;
            int tileY0 = (int)Math.Floor(y0) - 1;
            int tileX1 = (int)Math.Floor(x1) + 1;
            int tileY1 = (int)Math.Floor(y1) + 1;

            for (int ty = tileY0; ty <= tileY1; ty++)
            {
                for (int tx = tileX0; tx <= tileX1; tx++)
                {
                    _bodies.Clear();
                    _world.GetBodiesInTile(tx, ty, _bodies);

                    foreach (UWMotionBody body in _bodies)
                    {
                        UWCommonObjectProperties.Entry entry;

                        if (body.Index == SelfIndex || !_properties.TryGet(body.ItemId, out entry))
                            continue;

                        if (PassesThrough != null && PassesThrough(SelfIndex, body))
                            continue;

                        // A THING IN FLIGHT THAT HAS STRUCK A MOBILE is passed by every scan (ObjectCheck, uw2 COLLIDE.C:505;
                        // the core's ScanForCollisions): it no longer blocks, pushes or hits the body. Otherwise a yeti's snowball
                        // resting inside the player would strike every 1/32 s - sudden death on the ice level.
                        if (body.IsMobile && !body.IsCreature && body.CollidedWithMobile)
                            continue;

                        if (entry.IsSwitch || (entry.Height == 0 && !body.IsMobile))
                            continue;

                        int r = entry.Radius & 7;
                        Box box = new Box
                        {
                            Bottom = body.ZPos & 0x7F,
                            Solid = entry.IsSolid,
                            Model = entry.Is3DModel,
                            Trigger = ((body.ItemId >> 6) & 7) == TriggerClass,
                            UsedOnMover = entry.UsedWhenThrown,
                            Index = body.Index,
                            TileX = tx & 0x3F,
                            TileY = ty & 0x3F,
                            Mass = entry.MassTenthStones & 0xFFF
                        };

                        box.Top = box.Bottom + entry.Height + (entry.Height == 0 ? 1 : 0);

                        if (r == 4)
                        {
                            box.X0 = tx;
                            box.Y0 = ty;
                            box.X1 = tx + 1;
                            box.Y1 = ty + 1;
                        }
                        else
                        {
                            if (body.IsCreature && r > 0)
                                r--;

                            double cx = tx + ((body.XPos + 0.5) / 8.0);
                            double cy = ty + ((body.YPos + 0.5) / 8.0);
                            double half = (r + 0.5) / 8.0;

                            box.X0 = cx - half;
                            box.Y0 = cy - half;
                            box.X1 = cx + half;
                            box.Y1 = cy + half;
                        }

                        _boxes.Add(box);
                    }
                }
            }
        }

        /// <summary>Whether a box's height range overlaps the body's.</summary>
        private bool InHeight(Box box)
        {
            return (box.Top * 8.0) > Zf + 1.0e-9 && (box.Bottom * 8.0) < Zf + (Height * 8) - 1.0e-9;
        }

        /// <summary>Whether a solid box carries the body: its top at or below the feet (or below where
        /// they were before this sub-step's fall, so a top fallen past is landed on), or a 3D model's
        /// within the step height above them - unless the head would go through the ceiling there.</summary>
        private bool Carries(Box box)
        {
            if (!box.Solid)
                return false;

            double top = box.Top * 8.0;

            if (top <= Math.Max(Zf, _feetBefore) + 1.0e-9)
                return true;

            // A 3D model's top is stepped onto from the ground (or hovering), not in a jump or a fall:
            // the core's target in the air is the record's for its head or its top below.
            return box.Model && (Grounded || Vz == 0.0) && top <= Zf + (Step * 8) + 1.0e-9 && !HeadThrough(top);
        }

        /// <summary>Whether standing at fine z feet would put the head through the ceiling, for a
        /// step up from the feet (the core refuses such a step: the head through the ceiling).</summary>
        private bool HeadThrough(double feet)
        {
            return feet > Zf + 1.0e-9 && feet + (Height * 8) > (CeilingZ * 8) + 1.0e-9;
        }

        /// <summary>The feet before the sub-step's fall (minus infinity outside a fall).</summary>
        private double _feetBefore = double.NegativeInfinity;

        /// <summary>Whether a box is a wall for the body now: solid, in its height range, not carrying it.</summary>
        private bool Blocks(Box box)
        {
            return box.Solid && InHeight(box) && !Carries(box);
        }

        /// <summary>The centre's distance to a box (0 inside).</summary>
        private double BoxDistance(Box box)
        {
            return BoxDistance(box, X, Y);
        }

        /// <summary>A point's distance to a box (0 inside).</summary>
        private static double BoxDistance(Box box, double x, double y)
        {
            double dx = Math.Max(0.0, Math.Max(box.X0 - x, x - box.X1));
            double dy = Math.Max(0.0, Math.Max(box.Y0 - y, y - box.Y1));

            return Math.Sqrt((dx * dx) + (dy * dy));
        }

        /// <summary>The direction of the last stretch asked for (a unit vector): where a body leaning on an object wanted
        /// to go (Touch).</summary>
        private double _tryX;

        private double _tryY;

        /// <summary>The sides of the boxes that are walls now, facing out, each its own segment.</summary>
        private void AddBoxWalls()
        {
            foreach (Box box in _boxes)
            {
                if (!Blocks(box))
                    continue;

                _merged.Add(new Segment { Ax = box.X0, Ay = box.Y1, Bx = box.X1, By = box.Y1, Ny = 1.0, Pad = ObjectPad, Owner = box.Index });
                _merged.Add(new Segment { Ax = box.X1, Ay = box.Y0, Bx = box.X1, By = box.Y1, Nx = 1.0, Pad = ObjectPad, Owner = box.Index });
                _merged.Add(new Segment { Ax = box.X0, Ay = box.Y0, Bx = box.X1, By = box.Y0, Ny = -1.0, Pad = ObjectPad, Owner = box.Index });
                _merged.Add(new Segment { Ax = box.X0, Ay = box.Y0, Bx = box.X0, By = box.Y1, Nx = -1.0, Pad = ObjectPad, Owner = box.Index });
            }
        }

        /// <summary>A tile's floor in fine z at (u, v) inside it: the floor nibble * 0x40, on a slope
        /// plus the fine position across it &gt;&gt; 2 (as UWMotionCore.SlopeZ; 6 rises to the north, 7 to the
        /// south, 8 to the east, 9 to the west).</summary>
        private double FloorAt(int tx, int ty, int kind, double u, double v)
        {
            int type;
            int floor;
            int terrain;

            _world.TryGetTile(tx, ty, out type, out floor, out terrain);

            int across;

            switch (kind)
            {
                case 6: across = (int)(v * 256.0); break;
                case 7: across = 0xFF - (int)(v * 256.0); break;
                case 8: across = (int)(u * 256.0); break;
                case 9: across = 0xFF - (int)(u * 256.0); break;
                default: across = 0; break;
            }

            return ((floor & 0xF) * 0x40) + (across >> 2);
        }

        /// <summary>The centre's distance to a tile's open ground: the square, or a diagonal's open
        /// triangle.</summary>
        private double OpenDistance(int tx, int ty, int type)
        {
            double u = X - tx;
            double v = Y - ty;

            if (type < 2 || type > 5)
            {
                double du = Math.Max(0.0, Math.Max(-u, u - 1.0));
                double dv = Math.Max(0.0, Math.Max(-v, v - 1.0));

                return Math.Sqrt((du * du) + (dv * dv));
            }

            double[] corners = s_openTriangles[type - 2];

            bool inside = true;
            double best = double.MaxValue;
            double turn = 0.0;

            for (int at = 0; at < 3; at++)
            {
                double ax = corners[at * 2];
                double ay = corners[(at * 2) + 1];
                double bx = corners[((at + 1) % 3) * 2];
                double by = corners[(((at + 1) % 3) * 2) + 1];
                double cross = ((bx - ax) * (v - ay)) - ((by - ay) * (u - ax));

                if (at == 0)
                    turn = cross;
                else if ((cross < 0.0) != (turn < 0.0) && Math.Abs(cross) > 1.0e-12)
                    inside = false;

                double edgeX = bx - ax;
                double edgeY = by - ay;
                double along = Math.Max(0.0, Math.Min(1.0, (((u - ax) * edgeX) + ((v - ay) * edgeY)) / ((edgeX * edgeX) + (edgeY * edgeY))));
                double dx = u - (ax + (edgeX * along));
                double dy = v - (ay + (edgeY * along));

                best = Math.Min(best, Math.Sqrt((dx * dx) + (dy * dy)));
            }

            return inside ? 0.0 : best;
        }

        // ------------------------------------------------- The geometry

        /// <summary>The open triangle's corners of the diagonal types 2 to 5 (2 south-east, 3 south-west,
        /// 4 north-east, 5 north-west), as x, y pairs inside the tile.</summary>
        private static readonly double[][] s_openTriangles =
        {
            new[] { 0.0, 0.0, 1.0, 0.0, 1.0, 1.0 },
            new[] { 0.0, 0.0, 1.0, 0.0, 0.0, 1.0 },
            new[] { 1.0, 0.0, 1.0, 1.0, 0.0, 1.0 },
            new[] { 0.0, 0.0, 1.0, 1.0, 0.0, 1.0 }
        };

        /// <summary>The merge's marks, kept between the frames (no allocation per step).</summary>
        private bool[] _used = new bool[64];

        /// <summary>The sides by number: 0 north (+y), 1 east (+x), 2 south, 3 west.</summary>
        private static readonly int[] s_sideDx = { 0, 1, 0, -1 };

        private static readonly int[] s_sideDy = { 1, 0, -1, 0 };

        private const int Blocked = 0;

        /// <summary>Ground too low to stand on while the body holds at ledges.</summary>
        private const int Ledge = -1;

        /// <summary>A tile for the walls: Blocked for rock and for a floor above the feet's reach; with
        /// ledges, Ledge for one more than the step height below the feet of a body on the ground
        /// that holds at ledges; else its type (1 open, 2-5 diagonals, 6-9 slopes). A slope's height
        /// is taken at its point nearest the centre, as the core samples the floor near the body - by
        /// its high end, a staircase of slopes made the slope above a wall the body stood in.</summary>
        private int Kind(int tx, int ty, bool ledges, bool air = true)
        {
            int type;
            int floor;
            int terrain;

            if (!_world.TryGetTile(tx, ty, out type, out floor, out terrain))
                return Blocked;

            type &= 0xF;

            double top = (floor & 0xF) * 0x40;

            if (type >= 6)
                top = FloorAt(tx, ty, type, Math.Max(0.0, Math.Min(0.999999, X - tx)), Math.Max(0.0, Math.Min(0.999999, Y - ty)));

            if (type == Blocked || top > Zf + (Step * 8) + 1.0e-9 || HeadThrough(top))
                return Blocked;

            // IN THE AIR a floor above the feet is stepped onto only RISING and more than the core's
            // radius of two coarse z below its top (SetCollisionTarget: rising, the floor is the
            // target only beyond the radius; falling, the target is no floor's to step onto, so
            // GetCollisionHeightState makes it a wall). A jump that meets a ledge falling, or rising
            // with the feet just under the top, bounces off its face instead of being set onto it,
            // as the original does.
            // A floor the feet fell past in this sub-step is the one they land on, not a wall.
            if (air && !Grounded && top > Math.Max(Zf, _feetBefore) + 1.0e-9 && (Vz < 0.0 || (Vz > 0.0 && top < Zf + RisingBand)))
                return Blocked;

            if (ledges && HoldAtLedges && Grounded && top < Zf - (Step * 8) - 1.0e-9)
                return Ledge;

            return type;
        }

        private int Kind(int tx, int ty)
        {
            return Kind(tx, ty, true);
        }

        /// <summary>Whether a diagonal's side lies on its open half: 2 open to the south-east, 3
        /// south-west, 4 north-east, 5 north-west.</summary>
        private static bool SideOpen(int type, int side)
        {
            switch (type)
            {
                case 2: return side == 2 || side == 1;
                case 3: return side == 2 || side == 3;
                case 4: return side == 0 || side == 1;
                default: return side == 0 || side == 3;
            }
        }

        /// <summary>Whether this side of a tile borders free ground (a ledge's low ground too: rock
        /// beside it is still rock).</summary>
        private bool SideFree(int tx, int ty, int side)
        {
            int kind = Kind(tx, ty, false);

            if (kind == Blocked)
                return false;

            return kind < 2 || kind > 5 || SideOpen(kind, side);
        }

        /// <summary>Whether this side of a tile is open ground of its kind (not a diagonal's closed side).</summary>
        private static bool OpenSide(int kind, int side)
        {
            return kind < 2 || kind > 5 || SideOpen(kind, side);
        }

        private void Build(double x0, double y0, double x1, double y1)
        {
            _segments.Clear();

            int tileX0 = (int)Math.Floor(x0);
            int tileY0 = (int)Math.Floor(y0);
            int tileX1 = (int)Math.Floor(x1);
            int tileY1 = (int)Math.Floor(y1);

            for (int ty = tileY0; ty <= tileY1; ty++)
            {
                for (int tx = tileX0; tx <= tileX1; tx++)
                {
                    // The rock by the tile's own type; whether it is a ledge only adds the ledge's walls.
                    int kind = Kind(tx, ty, false);

                    if (kind == Blocked)
                    {
                        for (int side = 0; side < 4; side++)
                        {
                            if (SideFree(tx + s_sideDx[side], ty + s_sideDy[side], (side + 2) & 3))
                                AddSide(tx, ty, side, false);
                        }

                        continue;
                    }

                    // A ledge: the open sides of standing ground that face low ground's open sides,
                    // walls for the centre facing back into the standing ground.
                    if (Kind(tx, ty) != Ledge)
                    {
                        for (int side = 0; side < 4; side++)
                        {
                            int nx = tx + s_sideDx[side];
                            int ny = ty + s_sideDy[side];

                            if (Kind(nx, ny) == Ledge && OpenSide(kind, side) && OpenSide(Kind(nx, ny, false), (side + 2) & 3))
                                AddSide(tx, ty, side, true);
                        }
                    }

                    if (kind < 2 || kind > 5)
                        continue;

                    AddDiagonal(tx, ty, kind);

                    for (int side = 0; side < 4; side++)
                    {
                        if (!SideOpen(kind, side) && SideFree(tx + s_sideDx[side], ty + s_sideDy[side], (side + 2) & 3))
                            AddSide(tx, ty, side, false);
                    }
                }
            }

            Merge();
            Collect(x0, y0, x1, y1);
            AddBoxWalls();
        }

        /// <summary>A tile's side as a wall facing out of the tile (rock), or into it for the centre
        /// (a ledge).</summary>
        private void AddSide(int tx, int ty, int side, bool ledge)
        {
            Segment seg = new Segment { Pad = ledge ? 0.0 : Radius, Owner = -1 };

            switch (side)
            {
                case 0: seg.Ax = tx; seg.Ay = ty + 1; seg.Bx = tx + 1; seg.By = ty + 1; seg.Ny = 1.0; break;
                case 1: seg.Ax = tx + 1; seg.Ay = ty; seg.Bx = tx + 1; seg.By = ty + 1; seg.Nx = 1.0; break;
                case 2: seg.Ax = tx; seg.Ay = ty; seg.Bx = tx + 1; seg.By = ty; seg.Ny = -1.0; break;
                default: seg.Ax = tx; seg.Ay = ty; seg.Bx = tx; seg.By = ty + 1; seg.Nx = -1.0; break;
            }

            if (ledge)
            {
                seg.Nx = -seg.Nx;
                seg.Ny = -seg.Ny;
            }

            _segments.Add(seg);
        }

        /// <summary>A diagonal facing its open half.</summary>
        private void AddDiagonal(int tx, int ty, int type)
        {
            const double Root = 0.70710678118654752;
            Segment seg = new Segment { Pad = Radius, Owner = -1 };

            if (type == 2 || type == 5)
            {
                seg.Ax = tx;
                seg.Ay = ty;
                seg.Bx = tx + 1;
                seg.By = ty + 1;
                seg.Nx = type == 2 ? Root : -Root;
                seg.Ny = type == 2 ? -Root : Root;
            }
            else
            {
                seg.Ax = tx + 1;
                seg.Ay = ty;
                seg.Bx = tx;
                seg.By = ty + 1;
                seg.Nx = type == 4 ? Root : -Root;
                seg.Ny = type == 4 ? Root : -Root;
            }

            _segments.Add(seg);
        }

        /// <summary>Walls on one line facing one way, touching or overlapping, become one segment.</summary>
        private void Merge()
        {
            _merged.Clear();

            if (_used.Length < _segments.Count)
                _used = new bool[_segments.Count * 2];

            bool[] used = _used;

            Array.Clear(used, 0, _segments.Count);

            for (int at = 0; at < _segments.Count; at++)
            {
                if (used[at])
                    continue;

                Segment seg = _segments[at];
                double tx = -seg.Ny;
                double ty = seg.Nx;
                double line = (seg.Nx * seg.Ax) + (seg.Ny * seg.Ay);
                double from = Math.Min((tx * seg.Ax) + (ty * seg.Ay), (tx * seg.Bx) + (ty * seg.By));
                double to = Math.Max((tx * seg.Ax) + (ty * seg.Ay), (tx * seg.Bx) + (ty * seg.By));

                used[at] = true;

                bool grew = true;

                while (grew)
                {
                    grew = false;

                    for (int otherIndex = 0; otherIndex < _segments.Count; otherIndex++)
                    {
                        if (used[otherIndex])
                            continue;

                        Segment other = _segments[otherIndex];

                        if (Math.Abs(other.Nx - seg.Nx) > 1.0e-9 || Math.Abs(other.Ny - seg.Ny) > 1.0e-9 || other.Pad != seg.Pad)
                            continue;

                        if (Math.Abs((other.Nx * other.Ax) + (other.Ny * other.Ay) - line) > 1.0e-9)
                            continue;

                        double a = (tx * other.Ax) + (ty * other.Ay);
                        double b = (tx * other.Bx) + (ty * other.By);
                        double otherFrom = Math.Min(a, b);
                        double otherTo = Math.Max(a, b);

                        if (otherFrom > to + 1.0e-9 || otherTo < from - 1.0e-9)
                            continue;

                        from = Math.Min(from, otherFrom);
                        to = Math.Max(to, otherTo);
                        used[otherIndex] = true;
                        grew = true;
                    }
                }

                // Back from the line and the tangent extent to the two ends.
                double px = seg.Nx * line;
                double py = seg.Ny * line;

                _merged.Add(new Segment
                {
                    Ax = px + (tx * from),
                    Ay = py + (ty * from),
                    Bx = px + (tx * to),
                    By = py + (ty * to),
                    Nx = seg.Nx,
                    Ny = seg.Ny,
                    Pad = seg.Pad,
                    Owner = -1
                });
            }
        }
    }
}

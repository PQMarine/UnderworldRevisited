using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WALKING INTO A MISSILE (as in the original): a creature's or
    /// the player's own motion step meets a hanging or slow missile, and do_objhit uses the usable
    /// missile on the mover (UseOnMover: missile_newhit with the mover as what it hit), then
    /// bounce_obj pushes the missile on in the mover's heading at the speed 0xEB with the vertical
    /// speed scaled by the masses - a missile of no mass is not pushed (UnderworldExhumed
    /// motion/OBJPHYS.C:69-95, 141-200). Real steps on the small map of the motion checks, the push's
    /// write-back into the flight's record, and the reach that ends the player's touch.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int ArrowKind = 0x12;

        private const int MagicMissileKind = 0x17;

        private const int HangingMissileIndex = 1030;

        private void CheckMissileWalkIn(DataImport data)
        {
            Check.Group("Missile walk-in (do_objhit with the missile as the struck object, bounce_obj)");

            CheckFlightPush();
            CheckTouchReach();

            // EVERY MEETING STRIKES, at a fixed rate (in the original, pressing
            // against a frozen arrow hurts again and again).
            Check.Bool("walk-in: the first meeting strikes", UWMissileHitRules.WalkInHitDue(1000, -1), true);
            Check.Bool("walk-in: ... not again within 1/32 s", UWMissileHitRules.WalkInHitDue(1007, 1000), false);
            Check.Bool("walk-in: ... again after 8 PIT ticks", UWMissileHitRules.WalkInHitDue(1008, 1000), true);

            if (data == null || data.GameData.CommonObjectProperties == null || data.GameData.ObjectClassProperties == null)
            {
                Fail("missile walk-in", "no COMOBJ.DAT or OBJECTS.DAT");

                return;
            }

            UWCommonObjectProperties.Entry arrow;
            UWCommonObjectProperties.Entry magic;

            data.GameData.CommonObjectProperties.TryGet(ArrowKind, out arrow);
            data.GameData.CommonObjectProperties.TryGet(MagicMissileKind, out magic);
            ExpectBool("walk-in: the arrow is usable and has mass, the magic missile is usable without",
                arrow.UsedWhenThrown && arrow.MassTenthStones > 0 && magic.UsedWhenThrown && magic.MassTenthStones == 0, true);

            CheckCreatureWalksIntoMissile(data);
            CheckPlayerWalksIntoMissile(data);
        }

        /// <summary>set_phys_data on a mobile: byte 9 the heading, the speed byte 0xEB / 0x2F, the
        /// pitch field 16 + vz / 64 clamped; the gravity bit and the position stay.</summary>
        private static void CheckFlightPush()
        {
            UWMobileRecord record = new UWMobileRecord
            {
                HeadingByte = 0x80, SpeedByte = 0x14, VzField = 10, GravityBit = true, TileX = 8, TileY = 9, XPos = 3, YPos = 2, ZPos = 26
            };

            UWMobileObjectMotion.Push(record, 0x4000, UWCreatureMotion.PushSpeed, 0x80);
            ExpectInt("push: the flight takes the pusher's heading byte", record.HeadingByte, 0x40);
            ExpectInt("push: ... the speed byte 0xEB / 0x2F = 5", record.SpeedByte, 5);
            ExpectInt("push: ... the pitch field 16 + 0x80 / 64", record.VzField, 18);
            ExpectBool("push: ... keeps its gravity bit and its place",
                record.GravityBit && record.TileY == 9 && record.XPos == 3 && record.YPos == 2 && record.ZPos == 26, true);

            UWMobileObjectMotion.Push(record, 0, UWCreatureMotion.PushSpeed, -5000);
            ExpectInt("push: a steep fall clamps the pitch field at 0", record.VzField, 0);
            UWMobileObjectMotion.Push(record, 0, UWCreatureMotion.PushSpeed, 5000);
            ExpectInt("push: ... a steep climb at 31", record.VzField, 31);
        }

        /// <summary>The player (radius 2, 23 high, feet 16) and a missile of radius 1 and height 0:
        /// the reach is 2 + 1 + 1 eighths across, the heights must overlap.</summary>
        private static void CheckTouchReach()
        {
            ExpectBool("touch: four eighths off is still the touch",
                UWMissileHitRules.InTouchReach(68, 68, 16, 2, 23, 72, 68, 26, 1, 0), true);
            ExpectBool("touch: ... five eighths off ends it",
                UWMissileHitRules.InTouchReach(68, 68, 16, 2, 23, 73, 68, 26, 1, 0), false);
            ExpectBool("touch: ... diagonally four and four still touches",
                UWMissileHitRules.InTouchReach(68, 68, 16, 2, 23, 64, 64, 26, 1, 0), true);
            ExpectBool("touch: a missile above the head is out of reach",
                UWMissileHitRules.InTouchReach(68, 68, 16, 2, 23, 69, 68, 40, 1, 0), false);
            ExpectBool("touch: ... one at the feet is in it (a point one unit high)",
                UWMissileHitRules.InTouchReach(68, 68, 16, 2, 23, 69, 68, 15, 1, 0), true);
            ExpectBool("touch: ... one below the feet is not",
                UWMissileHitRules.InTouchReach(68, 68, 16, 2, 23, 69, 68, 14, 1, 0), false);
        }

        private static int Count(FakeMotionWorld world, string line)
        {
            return world.Log.Count(entry => entry == line);
        }

        private static bool AnyPush(FakeMotionWorld world, int index)
        {
            return world.Log.Any(line => line.StartsWith("push " + index + " "));
        }

        /// <summary>A goblin (index 5) walking north into a hanging arrow two eighths ahead of its
        /// reach: the arrow is used on it and pushed north with no vertical speed; the creature is
        /// not stopped by its mobile mark, so the next step meets it again (the fake world moves
        /// nothing). A magic missile is used on it but not pushed.</summary>
        private void CheckCreatureWalksIntoMissile(DataImport data)
        {
            foreach (int kind in new[] { ArrowKind, MagicMissileKind })
            {
                FakeMotionWorld world;
                UWCreatureMotion motion = NewCreatureMotion(data, out world);
                string name = kind == ArrowKind ? "an arrow" : "a magic missile";

                world.AddBody(8, 10, new UWMotionBody
                {
                    Index = HangingMissileIndex, ItemId = kind, XPos = 4, YPos = 0, ZPos = 20, IsMobile = true
                });

                UWNpc npc = MakeCreature(GoblinKind, 8, 9, 4, 4, 16, 0, 8);
                StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

                ExpectBool("walk-in: a goblin walking into " + name + " meets it", step.Collided, true);
                ExpectInt("walk-in: ... the missile is used on the goblin", Count(world, "use " + HangingMissileIndex + " on 5"), 1);

                if (kind == ArrowKind)
                    ExpectInt("walk-in: ... the arrow is pushed on north, no vertical speed",
                        Count(world, "push " + HangingMissileIndex + " heading 0 vz 0"), 1);
                else
                    ExpectBool("walk-in: ... the magic missile (no mass) is not pushed", AnyPush(world, HangingMissileIndex), false);

                motion.Step(npc, 5, UWCreatureMotion.Kind.Land);
                ExpectBool("walk-in: ... a creature is not stopped by the mobile mark: the next step strikes again",
                    Count(world, "use " + HangingMissileIndex + " on 5") >= 2, true);
            }
        }

        /// <summary>The player running north from the tile centre into a hanging arrow: used on him
        /// (index 1) and pushed on north with no vertical speed - his record's mass is 0 (PN.mass is
        /// never set). Where the core meets it, he is in the touch reach that ends his touch.</summary>
        private void CheckPlayerWalksIntoMissile(DataImport data)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWPlayerMotion player = MakePlayer(world, data, 8, 8);
            UWCommonObjectProperties.Entry man;
            UWCommonObjectProperties.Entry arrow;

            data.GameData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out man);
            data.GameData.CommonObjectProperties.TryGet(ArrowKind, out arrow);

            int arrowZ = player.FeetZPos + 10;

            world.AddBody(8, 9, new UWMotionBody
            {
                Index = HangingMissileIndex, ItemId = ArrowKind, XPos = 4, YPos = 2, ZPos = arrowZ, IsMobile = true
            });

            string use = "use " + HangingMissileIndex + " on 1";
            bool inReach = false;

            for (int frame = 0; frame < 12 && Count(world, use) == 0; frame++)
            {
                player.MotionCommand = UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                player.Frame(16);

                if (Count(world, use) > 0)
                    inReach = UWMissileHitRules.InTouchReach(player.Params.X >> 5, player.Params.Y >> 5, player.FeetZPos,
                        man.Radius & 7, man.Height, (8 << 3) + 4, (9 << 3) + 2, arrowZ, arrow.Radius & 7, arrow.Height);
            }

            ExpectBool("walk-in: the player running into a hanging arrow meets it, used on him", Count(world, use) >= 1, true);
            ExpectBool("walk-in: ... the arrow is pushed on north with no vertical speed (his mass 0)",
                Count(world, "push " + HangingMissileIndex + " heading 0 vz 0") >= 1, true);
            ExpectBool("walk-in: ... where the core meets it he is in the touch reach", inReach, true);
        }
    }
}

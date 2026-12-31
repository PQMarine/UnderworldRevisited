using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// TRAPS AS THEY WERE SHIPPED, set off through the game itself: a pull chain's door, a text trap walked onto, a disarming that
    /// fails; in the second game a pressure plate, a vending machine and two trapped chests.
    /// </summary>
    internal sealed class UWSmokeTraps : UWSmokeStep
    {
        public UWSmokeTraps(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// SHIPPED TRAPS SET OFF THROUGH THE GAME, with the session's own host of a firing: the self-check runs the trap rules
        /// over a host of its own. What each did shows in the level's data and in the trap log. Then back to where the step
        /// began, the hit points and the poison as they were.
        /// </summary>
        internal IEnumerator Traps(int startLevel, UWTilePos start)
        {
            UWPlayerVitals vitals = VitalsOfPlayer();

            if (!WorldReady() || vitals == null)
            {
                Fail("traps", "no world with a player");
                yield break;
            }

            int hitPoints = vitals.CurrentHP;
            int poison = vitals.Poison;

            if (IsUw2)
            {
                yield return TrapPlate();
                yield return TrapVending();
                yield return TrapChests();
            }
            else
            {
                yield return TrapChain();
                yield return TrapText();
                yield return TrapPotion();
            }

            SetHitPoints(hitPoints, poison);

            yield return GoTo(startLevel, start);
        }

        /// <summary>Level 1's pull chain at 32/7: used, it stands pulled and its door trap opens the portcullis at 33/8.</summary>
        private IEnumerator TrapChain()
        {
            yield return GoTo(0, new UWTilePos(32, 7));

            UWObject chain = InTile(32, 7, o => o.ID == 0x177);
            UWObject gate = UWTrapRules.FindDoorInTile(33, 8, Scene.Level);
            UWLevelDoor door = gate != null ? Scene.Session.World.LevelWorld.Doors.Find(gate) : null;

            if (chain == null || door == null || !(Scene.PictureOf(chain) is UWEntityInfo entity))
            {
                Skip("trap chain", "the pull chain at 32/7 is pulled already or its gate is not there");
                yield break;
            }

            bool closed = door.IsClosed;

            Scene.Session.TrapLog.Clear();
            Scene.WorldInput.Use.TalkOrUse(entity);
            yield return Until("the gate moved", () => door.IsClosed != closed && !door.IsMoving);

            TrapResult("trap chain", chain.ID == 0x17F && door.IsClosed != closed,
                "level 1's pull chain is 0x" + chain.ID.ToString("X") + ", the gate at 33/8 closed " + closed + " to " + door.IsClosed);
        }

        /// <summary>Level 3's text trap at 32/14: walked onto, it says its line, and its one-shot trigger leaves the tile.</summary>
        private IEnumerator TrapText()
        {
            UWTilePos target = new UWTilePos(32, 14);

            yield return GoTo(2, new UWTilePos(32, 15));

            if (InTile(target.X, target.Y, o => o.ID == UWObjectMechanics.MoveTriggerId) == null)
            {
                Skip("trap text", "level 3's trigger at 32/14 is used up");
                yield break;
            }

            long said = SaidCount();

            Scene.Session.TrapLog.Clear();
            yield return StepOnto(target);
            yield return Until("the text said", () => SaidCount() > said, 2f);

            bool gone = InTile(target.X, target.Y, o => o.ID == UWObjectMechanics.MoveTriggerId) == null;

            TrapResult("trap text", SaidCount() > said && gone,
                "level 3, stepped onto " + PlayerTile().X + "/" + PlayerTile().Y + ", " + (SaidCount() - said) + " line(s) said, the trigger "
                + (gone ? "used up" : "still there"));
        }

        /// <summary>Level 2's poisoned potion at 14/51, disarmed with no skill at all: the trap goes off without a trigger of
        /// its own, poisons the player and leaves the potion.</summary>
        private IEnumerator TrapPotion()
        {
            yield return GoTo(1, new UWTilePos(15, 51));

            UWGameSession session = Scene.Session;
            UWObject potion = InTile(14, 51, o => o.Contents.Exists(held => held != null && held.ID == UWObjectMechanics.DamageTrapId));

            if (potion == null)
            {
                Skip("trap disarming", "no poisoned potion on level 2 at 14/51");
                yield break;
            }

            SetHitPoints(VitalsOfPlayer().MaxHP, 0);
            session.TrapLog.Clear();

            bool found = session.Game.Traps.DetectsTrap(session, potion, SureSkill);

            session.Game.Traps.DisarmTrap(session, potion, NoSkill);

            bool left = !session.Game.Traps.DetectsTrap(session, potion, SureSkill);
            int poison = VitalsOfPlayer().Poison;

            TrapResult("trap disarming", found && left && poison > 0,
                "level 2's potion 0x" + potion.ID.ToString("X") + ": the trap found " + found + ", set off by the failure, poison " + poison
                + ", gone from the potion " + left);
        }

        /// <summary>Level 41's pressure plate at 14/31: walked onto it goes down and its door trap moves the portcullis at
        /// 18/35, walked off it comes up and the trap goes off again.</summary>
        private IEnumerator TrapPlate()
        {
            UWTilePos plateTile = new UWTilePos(14, 31);

            yield return GoTo(40, new UWTilePos(13, 31));

            UWObject plate = InTile(plateTile.X, plateTile.Y, o => o.ID == 0x1B4);
            UWObject gate = UWTrapRules.FindDoorInTile(18, 35, Scene.Level);
            UWLevelDoor door = gate != null ? Scene.Session.World.LevelWorld.Doors.Find(gate) : null;

            if (plate == null || door == null || (plate.YPos & 1) != 0)
            {
                Skip("trap plate", "level 41's plate at 14/31 is not up or its gate is not there");
                yield break;
            }

            bool closed = door.IsClosed;

            Scene.Session.TrapLog.Clear();
            yield return StepOnto(plateTile);
            yield return Until("the plate down and the gate moved", () => (plate.YPos & 1) != 0 && door.IsClosed != closed && !door.IsMoving);

            bool down = (plate.YPos & 1) != 0;
            bool moved = door.IsClosed != closed;
            int fired = Scene.Session.TrapLog.Entries.Count;

            yield return StepOnto(new UWTilePos(15, 31));
            yield return Until("the plate up and the trap set off", () => (plate.YPos & 1) == 0 && Scene.Session.TrapLog.Entries.Count > fired);

            bool up = (plate.YPos & 1) == 0;
            bool again = Scene.Session.TrapLog.Entries.Count > fired;

            TrapResult("trap plate", down && moved && up && again,
                "level 41's plate at 14/31 down " + down + ", the gate at 18/35 moved " + moved + "; stepped off to " + PlayerTile().X + "/"
                + PlayerTile().Y + ", up " + up + ", set off again " + again);
        }

        /// <summary>Level 41's vending machine at 8/28: the eight-position button chooses the next thing, the display says it,
        /// and with coins on the tray at 7/27 the switch sells it there for its price.</summary>
        private IEnumerator TrapVending()
        {
            const int Machine = 32;
            const int CoinsPut = 50;
            UWTilePos tray = new UWTilePos(7, 27);

            yield return GoTo(40, new UWTilePos(8, 28));

            UWWorld world = Scene.World;
            UWObject button = InTile(8, 28, o => o.ID == 0x161);
            UWObject display = InTile(8, 28, o => o.ID == 0x166);
            UWObject buy = InTile(8, 28, o => (o.ID & ~8) == 0x175);
            UWTile trayTile = Scene.Level.GetTile(tray.X, tray.Y);
            UWObject coins = Scene.Data.GameData.ObjectFactory.CreatePictured(UWTrapRulesUw2.CoinId, CoinsPut);

            if (world == null || button == null || display == null || buy == null || trayTile == null || coins == null)
            {
                Skip("trap vending", "level 41's machine at 8/28 is not there");
                yield break;
            }

            coins.XPos = 3;
            coins.YPos = 3;
            coins.ZPos = trayTile.FloorHeight >> 1;
            Scene.Session.World.LevelWorld.Objects.Spawn(coins, tray);

            int before = Coins(trayTile);

            Scene.Session.TrapLog.Clear();
            UseControl(button);
            yield return Until("the machine's choice", () => Scene.Session.PlayerState.Record.FileUw2.GetNumbered(Machine) == (button.Flags & 7), 2f);

            int choice = Scene.Session.PlayerState.Record.FileUw2.GetNumbered(Machine);
            int wanted = UWTrapRulesUw2.VendItems[choice & 7];
            long said = SaidCount();

            UseControl(display);
            yield return Until("the choice shown", () => SaidCount() > said, 2f);

            bool shown = SaidCount() > said;
            int there = trayTile.ObjectsInTile.Count(o => o != null && o.ID == wanted);

            UseControl(buy);
            yield return Until("the thing sold", () => trayTile.ObjectsInTile.Count(o => o != null && o.ID == wanted) > there);

            int sold = trayTile.ObjectsInTile.Count(o => o != null && o.ID == wanted) - there;
            int paid = before - Coins(trayTile);

            TrapResult("trap vending", choice == (button.Flags & 7) && shown && sold == 1 && paid > 0,
                "level 41's machine chose " + choice + " (the button stands at " + (button.Flags & 7) + "), shown " + shown + ", 0x"
                + wanted.ToString("X") + " sold: " + sold + ", " + paid + " of " + before + " coins paid");
        }

        /// <summary>Level 13's trapped chests: at 33/37 disarmed with no skill at all, the trap hurts the player; at 34/37
        /// with a sure skill the trap is gone and nobody hurt.</summary>
        private IEnumerator TrapChests()
        {
            yield return GoTo(12, new UWTilePos(33, 36));

            UWGameSession session = Scene.Session;
            UWObject first = InTile(33, 37, o => session.Game.Traps.DetectsTrap(session, o, SureSkill));
            UWObject second = InTile(34, 37, o => session.Game.Traps.DetectsTrap(session, o, SureSkill));

            if (first == null || second == null)
            {
                Skip("trap disarming", "level 13's chests at 33/37 and 34/37 hold no traps");
                yield break;
            }

            SetHitPoints(VitalsOfPlayer().MaxHP, 0);
            session.TrapLog.Clear();

            int whole = VitalsOfPlayer().CurrentHP;

            session.Game.Traps.DisarmTrap(session, first, NoSkill);

            int hurt = VitalsOfPlayer().CurrentHP;

            session.Game.Traps.DisarmTrap(session, second, SureSkill);

            bool cleared = !session.Game.Traps.DetectsTrap(session, second, SureSkill);
            int after = VitalsOfPlayer().CurrentHP;

            TrapResult("trap disarming", hurt < whole && cleared && after == hurt,
                "level 13's 0x" + first.ID.ToString("X") + " at 33/37 set off by the failure, hit points " + whole + " to " + hurt
                + "; the one at 34/37 disarmed " + cleared + ", hit points " + after);
        }

        /// <summary>A Search or Traps skill no roll fails with, and one that always ends in the critical failure.</summary>
        private const int SureSkill = 100;

        private const int NoSkill = -100;

        /// <summary>The step's line with the trap log's: failed as well when nothing went off or a kind is not built.</summary>
        private void TrapResult(string step, bool passed, string text)
        {
            IReadOnlyList<UWTrapLog.Entry> entries = Scene.Session.TrapLog.Entries;

            text += "; the trap log: " + (entries.Count > 0 ? string.Join(" | ", entries.Select(e => e.Text)) : "nothing");

            if (!passed || entries.Count == 0 || entries.Any(e => e.NotBuilt))
                Fail(step, text);
            else if (ClockFree(step))
                Ok(step, text);
        }

        private static int Coins(UWTile tile)
        {
            return tile.ObjectsInTile.Where(o => o != null && o.ID == UWTrapRulesUw2.CoinId).Sum(o => o.HasQuantity ? o.Quantity : 1);
        }

        /// <summary>A wall control of the second game used as from the player's hand.</summary>
        private void UseControl(UWObject control)
        {
            Scene.Session.Use.Use(control, false);
        }

        private void SetHitPoints(int hitPoints, int poison)
        {
            UWPlayerVitals vitals = VitalsOfPlayer();

            vitals.ApplyConversationValues(vitals.Needs.Hunger, hitPoints, vitals.CurrentMana, poison);
        }

        /// <summary>Easy steps towards the square until the player stands on it, at most four seconds.</summary>
        private IEnumerator StepOnto(UWTilePos target)
        {
            UWPlayerMovement movement = Scene.Player.GetComponent<UWPlayerMovement>();
            UWTilePos from = PlayerTile();
            double angle = Math.Atan2(target.X - from.X, target.Y - from.Y);
            float until = Time.realtimeSinceStartup + 4f;

            movement.SetHeading((int)Math.Round(angle * 65536.0 / (2.0 * Math.PI)) & 0xFFFF);

            while (Time.realtimeSinceStartup < until && (PlayerTile().X != target.X || PlayerTile().Y != target.Y))
            {
                movement.TryEasyMovement(UWEasyMovement.CommandStepForward);
                yield return null;
            }
        }
    }
}

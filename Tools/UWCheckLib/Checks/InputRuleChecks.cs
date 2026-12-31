using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The click rules against the user's measurements on the original and the easy movement's
    /// arrows (UWClickRules, UWEasyMovement).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// The click rules against measurements on the original, one check per measurement - so a change
        /// in UWClickRules that contradicts a measurement fails here instead of in the next play. Needs no data.
        /// </summary>
        private static void CheckClickRules()
        {
            Console.WriteLine("Click rules");

            const bool Inside = true;
            const bool Outside = false;

            // The default state: look on the press, drag of a pickable at the threshold, use on
            // the release after a drag, nothing on a plain release.
            ExpectClick("default press on a thing looks", UWClickRules.OnPress(UWCommandMode.None, UWClickRules.TargetKind.Thing, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.Look, UWClickRules.GestureKind.Default);
            ExpectClick("default press on nothing looks (You see nothing.)", UWClickRules.OnPress(UWCommandMode.None, UWClickRules.TargetKind.Nothing, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.Look, UWClickRules.GestureKind.Default);
            ExpectClick("press over the UI does nothing", UWClickRules.OnPress(UWCommandMode.None, UWClickRules.TargetKind.Nothing, Outside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.Default);
            ExpectClick("default threshold on a pickable drags", UWClickRules.OnDragThreshold(UWClickRules.GestureKind.Default, UWClickRules.TargetKind.Pickable),
                UWClickRules.ActionKind.BeginDrag, UWClickRules.GestureKind.Default);
            ExpectClick("default threshold on a door waits", UWClickRules.OnDragThreshold(UWClickRules.GestureKind.Default, UWClickRules.TargetKind.Thing),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.Default);
            ExpectClick("default release after a drag uses", UWClickRules.OnRelease(UWClickRules.GestureKind.Default, true, false),
                UWClickRules.ActionKind.TalkOrUse, UWClickRules.GestureKind.None);
            ExpectClick("default release after a consumed drag does nothing", UWClickRules.OnRelease(UWClickRules.GestureKind.Default, true, true),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.None);
            ExpectClick("default release as a click does nothing", UWClickRules.OnRelease(UWClickRules.GestureKind.Default, false, false),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.None);

            // Talk: the creature is remembered, the release talks; anything else is refused on
            // the press - "You cannot talk to that." for geometry, "...that!" for a thing.
            ExpectClick("talk press on a creature remembers", UWClickRules.OnPress(UWCommandMode.Talk, UWClickRules.TargetKind.Creature, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.Talk);
            ExpectClick("talk release talks", UWClickRules.OnRelease(UWClickRules.GestureKind.Talk, true, false),
                UWClickRules.ActionKind.Talk, UWClickRules.GestureKind.None);
            ExpectClick("talk press on a wall: You cannot talk to that.", UWClickRules.OnPress(UWCommandMode.Talk, UWClickRules.TargetKind.Geometry, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.Message, UWClickRules.GestureKind.None, 157);
            ExpectClick("talk press on a door asks the thing", UWClickRules.OnPress(UWCommandMode.Talk, UWClickRules.TargetKind.Thing, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.TalkToThing, UWClickRules.GestureKind.None);
            ExpectClick("talk press on a pickable asks the thing", UWClickRules.OnPress(UWCommandMode.Talk, UWClickRules.TargetKind.Pickable, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.TalkToThing, UWClickRules.GestureKind.None);

            // What the thing answers (TalkTo_ovr100_0): the shrine chants, Arial does not react,
            // any other special decoration says nothing, the rest refuses.
            ExpectBool("talk to a door: You cannot talk to that!",
                UWClickRules.TalkToThing(UWObjectIds.FirstClosedDoor, false) == UWClickRules.ThingTalkAnswer.CannotTalk, true);
            ExpectBool("talk to the shrine chants",
                UWClickRules.TalkToThing(UWShrineRules.ShrineObjectId, false) == UWClickRules.ThingTalkAnswer.ChantMantra, true);
            ExpectBool("talk to Arial: no reaction from the princess",
                UWClickRules.TalkToThing(UWClickRules.SpecialDecorationObjectId, true) == UWClickRules.ThingTalkAnswer.NoReactionFromPrincess, true);
            ExpectBool("talk to another special decoration says nothing",
                UWClickRules.TalkToThing(UWClickRules.SpecialDecorationObjectId, false) == UWClickRules.ThingTalkAnswer.Silent, true);
            ExpectBool("talk to the plain decoration (367) refuses",
                UWClickRules.TalkToThing(UWClickRules.SpecialDecorationObjectId + 1, true) == UWClickRules.ThingTalkAnswer.CannotTalk, true);

            // The modern E and the pad's A talk only to a thing that answers; a silent one is used
            // (the double-door decoration showed "Talk" and nothing happened).
            ExpectBool("modern E: the shrine answers, so it is talked to", UWClickRules.ThingAnswers(UWClickRules.ThingTalkAnswer.ChantMantra), true);
            ExpectBool("modern E: Arial answers", UWClickRules.ThingAnswers(UWClickRules.ThingTalkAnswer.NoReactionFromPrincess), true);
            ExpectBool("modern E: a silent decoration is used, not talked to", UWClickRules.ThingAnswers(UWClickRules.ThingTalkAnswer.Silent), false);
            ExpectBool("modern E: a thing that cannot talk is used", UWClickRules.ThingAnswers(UWClickRules.ThingTalkAnswer.CannotTalk), false);

            // Get: the press decides at once.
            ExpectClick("get press on a pickable takes it to the pointer", UWClickRules.OnPress(UWCommandMode.Get, UWClickRules.TargetKind.Pickable, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.TakeToPointer, UWClickRules.GestureKind.None);
            ExpectClick("get press on a wall: Nothing to get.", UWClickRules.OnPress(UWCommandMode.Get, UWClickRules.TargetKind.Geometry, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.Message, UWClickRules.GestureKind.None, 156);
            ExpectClick("get press on a creature: You cannot pick that up.", UWClickRules.OnPress(UWCommandMode.Get, UWClickRules.TargetKind.Creature, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.Message, UWClickRules.GestureKind.None, 97);
            ExpectClick("get press on a door: You cannot pick that up.", UWClickRules.OnPress(UWCommandMode.Get, UWClickRules.TargetKind.Thing, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.Message, UWClickRules.GestureKind.None, 97);

            ExpectClick("get press on the silver tree uses it in reach", UWClickRules.OnPress(UWCommandMode.Get, UWClickRules.TargetKind.UsedByGet, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.UseInReach, UWClickRules.GestureKind.None);

            // Look: the look on the press, and that is all.
            ExpectClick("look press looks and ends the gesture", UWClickRules.OnPress(UWCommandMode.Look, UWClickRules.TargetKind.Pickable, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.Look, UWClickRules.GestureKind.None);

            // Use: geometry is refused, a creature or a thing remembered and used on the release.
            ExpectClick("use press on a wall: You cannot use that.", UWClickRules.OnPress(UWCommandMode.Use, UWClickRules.TargetKind.Geometry, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.Message, UWClickRules.GestureKind.None, 153);
            ExpectClick("use press on a creature remembers", UWClickRules.OnPress(UWCommandMode.Use, UWClickRules.TargetKind.Creature, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.Use);
            ExpectClick("use press on a door remembers", UWClickRules.OnPress(UWCommandMode.Use, UWClickRules.TargetKind.Thing, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.Use);
            ExpectClick("use threshold does not drag", UWClickRules.OnDragThreshold(UWClickRules.GestureKind.Use, UWClickRules.TargetKind.Pickable),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.Use);
            ExpectClick("use release uses, wherever the pointer is", UWClickRules.OnRelease(UWClickRules.GestureKind.Use, false, false),
                UWClickRules.ActionKind.Use, UWClickRules.GestureKind.None);
            ExpectClick("a mode changes nothing over the UI", UWClickRules.OnPress(UWCommandMode.Use, UWClickRules.TargetKind.Nothing, Outside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.Default);

            ExpectClick("the silver tree is a thing to every other command", UWClickRules.OnPress(UWCommandMode.Use, UWClickRules.TargetKind.UsedByGet, Inside, UWGameProfiles.Uw1.Facts),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.Use);

            // The second game: its own numbers, and a use on a creature goes the way of every use.
            ExpectClick("UW2 use press on a creature remembers", UWClickRules.OnPress(UWCommandMode.Use, UWClickRules.TargetKind.Creature, Inside, UWGameProfiles.Uw2.Facts),
                UWClickRules.ActionKind.None, UWClickRules.GestureKind.Use);
            ExpectClick("UW2 use press on a wall", UWClickRules.OnPress(UWCommandMode.Use, UWClickRules.TargetKind.Geometry, Inside, UWGameProfiles.Uw2.Facts),
                UWClickRules.ActionKind.Message, UWClickRules.GestureKind.None, 0xA6 + 1);
            ExpectClick("UW2 get press on a wall", UWClickRules.OnPress(UWCommandMode.Get, UWClickRules.TargetKind.Geometry, Inside, UWGameProfiles.Uw2.Facts),
                UWClickRules.ActionKind.Message, UWClickRules.GestureKind.None, 0xA6 + 3 + 1);
            ExpectClick("UW2 talk press on a wall", UWClickRules.OnPress(UWCommandMode.Talk, UWClickRules.TargetKind.Geometry, Inside, UWGameProfiles.Uw2.Facts),
                UWClickRules.ActionKind.Message, UWClickRules.GestureKind.None, 0xA6 + 4 + 1);
            ExpectClick("UW2 get press on a door", UWClickRules.OnPress(UWCommandMode.Get, UWClickRules.TargetKind.Thing, Inside, UWGameProfiles.Uw2.Facts),
                UWClickRules.ActionKind.Message, UWClickRules.GestureKind.None, 0x6D + 1);

            // The search round the pointer (check_around): the first legs, its length and its last place.
            List<(int X, int Y)> places = new List<(int X, int Y)>(UWPointerSearch.Places(UWGameProfiles.Uw2.Facts.Objects.PointerSearchLegs));

            Check.Str("pointer search: the walk's first places, their number and the last, none in the first game",
                string.Join(" ", places.GetRange(0, 6)) + " " + places.Count + " " + places[places.Count - 1] + " "
                + new List<(int X, int Y)>(UWPointerSearch.Places(UWGameProfiles.Uw1.Facts.Objects.PointerSearchLegs)).Count,
                "(0, 1) (1, 1) (2, 1) (2, 0) (2, -1) (2, -2) 45 (-4, 5) 0");

            // Which button carries the use over the UI.
            ExpectBool("left click over the UI uses", UWClickRules.IsUseClick(false, UWCommandMode.None, false), true);
            ExpectBool("right click over the UI looks", UWClickRules.IsUseClick(true, UWCommandMode.None, false), false);
            ExpectBool("right click over the UI uses in use mode", UWClickRules.IsUseClick(true, UWCommandMode.Use, false), true);
            ExpectBool("right click in a conversation looks even in use mode", UWClickRules.IsUseClick(true, UWCommandMode.Use, true), false);

            // The icons' click is the session's (UWSessionCommand.Choose, checked in UWSessionUse).

            // The panel's areas (seg024_24DC_26F and the handlers).
            ExpectBool("command column: the bottom 16 rows are use", UWClickRules.CommandIconAt(15) == UWCommandMode.Use, true);
            ExpectBool("command column: from 16 up fight", UWClickRules.CommandIconAt(16) == UWCommandMode.Fight, true);
            ExpectBool("command column: talk at 70 to 87", UWClickRules.CommandIconAt(70) == UWCommandMode.Talk && UWClickRules.CommandIconAt(87) == UWCommandMode.Talk, true);
            ExpectBool("command column: 88 to 105 the options", UWClickRules.CommandIconAt(105) == UWCommandMode.Options, true);
            ExpectBool("command column: above that nothing", UWClickRules.CommandIconAt(106) == UWCommandMode.None, true);
            ExpectBool("active spells: the first slot on the right", UWClickRules.ActiveSpellSlotAt(47) == 0 && UWClickRules.ActiveSpellSlotAt(32) == 0, true);
            ExpectBool("active spells: the third on the left", UWClickRules.ActiveSpellSlotAt(0) == 2, true);
            ExpectBool("active spells: the last three columns answer nothing", UWClickRules.ActiveSpellSlotAt(48) < 0, true);
            ExpectBool("flasks: vitality left, mana right", UWClickRules.FlaskAt(25, 0) == UWClickRules.FlaskPart.Vitality && UWClickRules.FlaskAt(40, 30) == UWClickRules.FlaskPart.Mana, true);
            ExpectBool("flasks: above row 30 nothing", UWClickRules.FlaskAt(10, 31) == UWClickRules.FlaskPart.None, true);
            ExpectBool("flasks: the chain above row 13 turns the panel", UWClickRules.FlaskAt(26, 14) == UWClickRules.FlaskPart.Chain && UWClickRules.FlaskAt(39, 36) == UWClickRules.FlaskPart.Chain, true);
            ExpectBool("flasks: the chain's foot does nothing", UWClickRules.FlaskAt(30, 13) == UWClickRules.FlaskPart.None, true);
            ExpectBool("poison degree: none, barely, egregiously", UWClickRules.PoisonDegree(0) == -1 && UWClickRules.PoisonDegree(3) == 0 && UWClickRules.PoisonDegree(15) == 4, true);
            ExpectBool("drag distance: more than 6 original pixels, |dx| + |dy| (mouse_dragged): 6 and 3+3 click, 7 and 3+4 drag",
                !UWClickRules.IsDrag(6f, 0f) && !UWClickRules.IsDrag(3f, -3f) && UWClickRules.IsDrag(7f, 0f) && UWClickRules.IsDrag(-3f, 4f), true);
            ExpectBool("weapon hand toggles the fight: sword, sling, bow, crossbow, jeweled bow, not arrow, dart, torch",
                UWClickRules.WeaponHandTogglesFight(0x04) && UWClickRules.WeaponHandTogglesFight(0x18) && UWClickRules.WeaponHandTogglesFight(0x19)
                && UWClickRules.WeaponHandTogglesFight(0x1A) && UWClickRules.WeaponHandTogglesFight(0x1F) && !UWClickRules.WeaponHandTogglesFight(0x12)
                && !UWClickRules.WeaponHandTogglesFight(0x1B) && !UWClickRules.WeaponHandTogglesFight(0x95), true);
            ExpectBool("areas include both ends", UWClickRules.RuneShelf.Contains(176, 45) && UWClickRules.RuneShelf.Contains(222, 61) && !UWClickRules.RuneShelf.Contains(223, 61), true);
            ExpectBool("inventory: the helmet at the top middle", UWClickRules.InventorySpotAt(277, 199 - 15) == UWClickRules.InventorySpot.Helmet, true);
            ExpectBool("inventory: row 55 is the legs, not the gloves (first record wins)", UWClickRules.InventorySpotAt(275, 199 - 55) == UWClickRules.InventorySpot.Legs, true);
            ExpectBool("inventory: rows 52-53 on the left are the hand, not the ring", UWClickRules.InventorySpotAt(250, 199 - 53) == UWClickRules.InventorySpot.HandLeft, true);
            ExpectBool("inventory: backpack top left and bottom right", UWClickRules.BackpackSlotOf(UWClickRules.InventorySpotAt(240, 199 - 81)) == 0 && UWClickRules.BackpackSlotOf(UWClickRules.InventorySpotAt(314, 199 - 116)) == 7, true);
            ExpectBool("inventory: the gap between two backpack slots answers nothing", UWClickRules.InventorySpotAt(258, 199 - 90) == UWClickRules.InventorySpot.None, true);
            ExpectBool("inventory: container icon and the two arrows", UWClickRules.InventorySpotAt(248, 199 - 70) == UWClickRules.InventorySpot.ContainerIcon && UWClickRules.InventorySpotAt(300, 199 - 75) == UWClickRules.InventorySpot.ScrollLeft && UWClickRules.InventorySpotAt(310, 199 - 75) == UWClickRules.InventorySpot.ScrollRight, true);

            Console.WriteLine();
        }

        private static void ExpectClick(string name, UWClickRules.Decision decision,
            UWClickRules.ActionKind action, UWClickRules.GestureKind gesture, int message = 0)
        {
            bool ok = decision.Action == action && decision.Gesture == gesture
                && (message == 0 || decision.MessageIndex == message);

            if (ok)
                Pass(name, decision.ToString());
            else
                Fail(name, "got " + decision + ", expected " + action + (message != 0 ? " " + message : "") + ", gesture " + gesture);
        }

        /// <summary>
        /// The easy movement: seg008_1B2A_216 (55427-55876) behind the three arrows under the compass
        /// and, in the original, the uppercase codes of A, D, S, W and X.
        /// </summary>
        private static void CheckEasyMovement()
        {
            Check.Group("Easy movement");

            ExpectInt("easy: an eighth of the circle is 0x2000", UWEasyMovement.EighthStep, 0x2000);
            ExpectInt("easy: a tile is 0x100 of PLAYER.DAT 0x54", UWEasyMovement.UnitsPerTile, 0x100);
            ExpectBool("easy: the step forward is half a tile",
                UWEasyMovement.ForwardDistance * 2 == UWEasyMovement.UnitsPerTile, true);
            ExpectBool("easy: the step back is a quarter",
                UWEasyMovement.BackwardDistance * 4 == UWEasyMovement.UnitsPerTile, true);

            // From a 45 degree line it simply turns by an eighth, both ways and around zero.
            ExpectInt("easy: north turns right to the next eighth",
                UWEasyMovement.Turn(0, UWEasyMovement.CommandTurnRight), 0x2000);
            ExpectInt("easy: north turns left over zero",
                UWEasyMovement.Turn(0, UWEasyMovement.CommandTurnLeft), 0xE000);
            ExpectInt("easy: and back again",
                UWEasyMovement.Turn(0xE000, UWEasyMovement.CommandTurnRight), 0);

            // Off a line the first click SNAPS - forward onto the next, back onto the last.
            ExpectInt("easy: off the line the right turn snaps to the next",
                UWEasyMovement.Turn(0x2500, UWEasyMovement.CommandTurnRight), 0x4000);
            ExpectInt("easy: and the left turn back to the last",
                UWEasyMovement.Turn(0x2500, UWEasyMovement.CommandTurnLeft), 0x2000);
            ExpectInt("easy: one unit short of a line still snaps up",
                UWEasyMovement.Turn(0x1FFF, UWEasyMovement.CommandTurnRight), 0x2000);
            ExpectInt("easy: and down to zero",
                UWEasyMovement.Turn(0x1FFF, UWEasyMovement.CommandTurnLeft), 0);

            // Which command carries how far.
            ExpectInt("easy: the middle arrow steps forward",
                UWEasyMovement.GetStepDistance(UWEasyMovement.CommandStepForward), 0x80);
            ExpectInt("easy: the W command goes the same distance",
                UWEasyMovement.GetStepDistance(UWEasyMovement.CommandRunForward), 0x80);
            ExpectInt("easy: backward is half of that",
                UWEasyMovement.GetStepDistance(UWEasyMovement.CommandStepBack), 0x40);
            ExpectInt("easy: a turn carries nothing",
                UWEasyMovement.GetStepDistance(UWEasyMovement.CommandTurnLeft), 0);

            // Backwards is the yaw turned by half a circle.
            ExpectInt("easy: the step back goes the other way",
                UWEasyMovement.GetStepYaw(0x2000, UWEasyMovement.CommandStepBack), 0xA000);
            ExpectInt("easy: forward keeps the yaw",
                UWEasyMovement.GetStepYaw(0x2000, UWEasyMovement.CommandStepForward), 0x2000);

            ExpectInt("easy: the flag of the tile check is Levitate and Fly",
                UWEasyMovement.FloatingAbilities,
                UWPlayerSpells.LevitateBit | UWPlayerSpells.FlyBit);

            // What the flag does: step off a ledge. In the original Shift W falls, Shift S does not.
            ExpectBool("easy: the W command may step off a ledge",
                UWEasyMovement.AllowsDrop(UWEasyMovement.CommandRunForward), true);
            ExpectBool("easy: the careful step may not",
                UWEasyMovement.AllowsDrop(UWEasyMovement.CommandStepForward), false);
            ExpectBool("easy: going backwards may not either",
                UWEasyMovement.AllowsDrop(UWEasyMovement.CommandStepBack), false);
            ExpectInt("easy: without it the ground may be one floor step lower",
                UWEasyMovement.DropAllowanceZPos, 8);

            ExpectInt("easy: one step is as loud as the base plus four",
                UWCritterRules.PlayerNoiseEasyMove, 4);

            // Holding repeats. The pace is ours, not the original's.
            ExpectBool("easy: the held key repeats every 250 ms by default",
                Math.Abs(UWEasyMovement.DefaultRepeatSeconds - 0.25f) < 0.0001f, true);
            ExpectBool("easy: and the default sits on the arrows' grid",
                Math.Abs(Math.Round(UWEasyMovement.DefaultRepeatSeconds / UWEasyMovement.RepeatStepSeconds)
                    * UWEasyMovement.RepeatStepSeconds - UWEasyMovement.DefaultRepeatSeconds) < 0.0001f, true);
            ExpectBool("easy: and the slider stays inside its ends",
                UWEasyMovement.MinRepeatSeconds < UWEasyMovement.DefaultRepeatSeconds
                    && UWEasyMovement.DefaultRepeatSeconds < UWEasyMovement.MaxRepeatSeconds, true);
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// CLICKS ON THE CLASSIC SCREEN: into the view and on the panel, with the button held and let go as a hand does.
    /// </summary>
    internal sealed class UWSmokeClassicClicks : UWSmokeStep
    {
        public UWSmokeClassicClicks(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// THE CLASSIC RIGHT BUTTON IN THE VIEW (UWClassicWorldGesture), pressed as the pad's pointer presses it: on a wall or the
        /// floor the use, get and talk commands say their line and no command looks; and a thing to take within reach, if the
        /// view shows one, comes onto the pointer by a drag and goes into the pack.
        /// </summary>
        internal IEnumerator ClassicClicks()
        {
            if (Scene.UiScheme.Policy.WorldInput != UWWorldInputKind.RightButtonGesture)
            {
                Skip("classic clicks", "not the classic scheme");
                yield break;
            }

            UWSessionCommand command = Scene.Session.Command;
            UWObjectFacts objects = Scene.Session.Game.Facts.Objects;

            if (command.Mode != UWCommandMode.None)
                command.Choose(command.Mode);

            if (!FindInView(measured => measured.HasFrontmost && measured.Frontmost == null && measured.Pickable == null
                && Scene.Sight.Sees(measured.FrontmostHit), out Vector2 surface))
            {
                Skip("classic clicks", "no wall or floor in the view");
                yield break;
            }

            List<string> problems = new List<string>();
            (UWCommandMode Mode, int Line)[] clicks =
            {
                (UWCommandMode.Use, objects.NothingToUseString),
                (UWCommandMode.Get, objects.NothingToGetString),
                (UWCommandMode.Talk, Scene.Session.Game.Facts.Conversation.NothingToTalkString),
                (UWCommandMode.None, 0)
            };

            foreach ((UWCommandMode mode, int line) in clicks)
            {
                // The icon that is lit goes out with its second click.
                command.Choose(mode == UWCommandMode.None ? command.Mode : mode);

                long saidBefore = SaidCount();

                yield return RightClick(surface, surface);

                string expected = line > 0 ? Scene.Session.Texts.General(line).Trim() : "";
                string said = SaidCount() > saidBefore ? LastSaid().Trim() : "nothing said";

                if (SaidCount() == saidBefore || !said.EndsWith(expected, StringComparison.Ordinal))
                    problems.Add(mode + " said '" + said + "', not '" + (expected.Length > 0 ? expected : "a look") + "'");
            }

            string creature = "no creature out of reach in the view";

            if (FindInView(measured => measured.Frontmost != null && measured.Frontmost.IsCreature && Scene.Sight.Sees(measured.FrontmostHit)
                && Scene.Session.PlayerReach.ForUse(measured.Frontmost.ObjectData, false) != UWPlayerReach.Result.Reached, out Vector2 far))
            {
                command.Choose(UWCommandMode.Use);

                long saidBefore = SaidCount();

                yield return RightClick(far, far);

                string expected = Scene.Session.Texts.General(Scene.Session.Game.Facts.Use.UnableToUseString).Trim();
                string said = SaidCount() > saidBefore ? LastSaid().Trim() : "nothing said";

                creature = "use on a creature out of reach refused";

                if (!said.EndsWith(expected, StringComparison.Ordinal))
                    problems.Add("use on a creature out of reach said '" + said + "', not '" + expected + "'");

                command.Choose(command.Mode);
            }

            string drag = "no single thing to take in the view";

            if (FindInView(measured => measured.Pickable != null && measured.Pickable.ObjectData != null && !measured.Pickable.ObjectData.IsStack
                && Scene.Sight.Sees(measured.FrontmostHit) && UWReachMeasure.TakeRefusal(Scene.Session, measured.Pickable) < 0, out Vector2 at))
            {
                UWObject thing = Scene.Sight.MeasureAt(at).Pickable.ObjectData;

                yield return RightClick(at, at + new Vector2(0f, Screen.height * 0.1f));

                UWInventoryModel inventory = Scene.Session.PlayerState.Inventory;

                drag = "0x" + thing.ID.ToString("X") + " dragged onto the pointer";

                if (inventory.CursorItem == null)
                    problems.Add("the drag took nothing (0x" + thing.ID.ToString("X") + "; " + LastSaid() + ")");
                else
                {
                    string store = Plan.ModernScreen.WorldMenuStore();

                    if (store != null)
                        problems.Add(store);
                }
            }

            if (problems.Count > 0)
                Fail("classic clicks", string.Join("; ", problems));
            else if (ClockFree("classic clicks"))
                Ok("classic clicks", "use, get, talk and look on a surface; " + creature + "; " + drag);
        }

        /// <summary>The first point of the classic view, on a grid from its middle rows down, whose measurement fits.</summary>
        private bool FindInView(Func<UWWorldPicker.Measurement, bool> fits, out Vector2 point)
        {
            const int Steps = 24;

            Rect view = Scene.ActiveCamera.pixelRect;

            for (int row = Steps - 1; row > 0; row--)
            {
                for (int column = 1; column < Steps; column++)
                {
                    point = new Vector2(view.x + (view.width * column / Steps), view.y + (view.height * row / Steps));

                    if (!Scene.UiScheme.IsPointerOutsideView(point) && fits(Scene.Sight.MeasureAt(point)))
                        return true;
                }
            }

            point = default;

            return false;
        }

        /// <summary>
        /// THE CLASSIC PANEL'S CLICKS, pressed as the pad's pointer presses them: the right button lights and puts out a command
        /// icon; a waiting target spell and a lockpick in use stay through a click on a flask and on the compass, which says the
        /// status, and end by one on an empty place of the inventory page;
        /// a thing dragged from one place of the pack to an empty one lies there when the button comes up, and goes back.
        /// </summary>
        internal IEnumerator PanelClicks()
        {
            UWInventoryModel inventory = Scene.Session.PlayerState.Inventory;
            UWPanelTurn turn = IsUw2 ? Uw2.Screen.Hud.Panel.Turn : Scene.GameUi.Panel.Turn;
            UWPlayerCaster caster = Scene.Session.Casting.Caster;

            if (Scene.UiScheme.Policy.WorldInput != UWWorldInputKind.RightButtonGesture || inventory == null || caster == null
                || !turn.IsAtRestOn(UWPanelTurn.SideEnum.Inventory) || inventory.CursorItem != null)
            {
                Skip("panel clicks", "no classic inventory page at rest");
                yield break;
            }

            List<string> problems = new List<string>();
            UWSessionCommand command = Scene.Session.Command;

            if (command.Mode != UWCommandMode.None)
                command.Choose(command.Mode);

            // The talk icon: the fourth of UW1's column of 18 rows a step, the bottom row's first of UW2's bar.
            Vector2 talk = IsUw2
                ? ScreenPoint(UWClassicLayoutUw2.Commands.AreaLeft + (UWClassicLayoutUw2.Commands.IconWidth / 2),
                    UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Commands.AreaTop - (UWClassicLayoutUw2.Commands.IconHeight * 3 / 2))
                : ScreenPoint(UWClickRules.CommandIcons.X0 + 12, UWClickRules.CommandIcons.Y0 + (4 * 18) + 7);

            yield return RightClick(talk, talk);

            if (command.Mode != UWCommandMode.Talk)
                problems.Add("the right button on the talk icon left the command at " + command.Mode);

            yield return RightClick(talk, talk);

            if (command.Mode != UWCommandMode.None)
                problems.Add("its second click left the command at " + command.Mode);

            UWPendingSpell spell = UWPendingSpell.Of(Scene.Session);
            UWClickRules.Area page = IsUw2 ? UWClickAreasUw2.InventoryPageUw2 : UWClickRules.InventoryPage;
            Vector2 flask = IsUw2
                ? ScreenPoint(UWClassicLayoutUw2.FlaskClicks.Right - 10, UWClassicLayoutUw2.FlaskClicks.BottomY + 5)
                : ScreenPoint(UWClickRules.Flasks.X1 - 10, UWClickRules.Flasks.Y0 + 5);
            Vector2 empty = ScreenPoint(page.X1 - 1, page.Y1 - 1);
            Vector2 compass = IsUw2
                ? ScreenPoint((UWClassicLayoutUw2.Compass.ClickLeft + UWClassicLayoutUw2.Compass.ClickRight) / 2,
                    (UWClassicLayoutUw2.Compass.ClickBottomY + UWClassicLayoutUw2.Compass.ClickTopY) / 2)
                : ScreenPoint((UWClickRules.Compass.X0 + UWClickRules.Compass.X1) / 2, (UWClickRules.Compass.Y0 + UWClickRules.Compass.Y1) / 2);

            if (IsUw2)
                caster.BeginTargetSpell(UWSpellCasting.TargetMajorClass, 0, 1);
            else
                caster.BeginTargetSpell(UWMiscSpellRules.MajorClass, 0);

            yield return Click(false, flask, flask);

            if (!spell.IsTargetSpellPending)
                problems.Add("a click on the flask ended the waiting target spell");

            long saidBefore = SaidCount();

            yield return Click(false, compass, compass);

            if (SaidCount() == saidBefore)
                problems.Add("the compass said nothing while the target spell waited");

            if (!spell.IsTargetSpellPending)
                problems.Add("a click on the compass ended the waiting target spell");

            yield return Click(false, empty, empty);

            if (spell.IsTargetSpellPending)
            {
                problems.Add("a click on an empty place of the inventory left the target spell waiting");
                spell.Cancel();
            }

            string dragged = "no single thing beside an empty place in the pack";
            int from = Array.FindIndex(inventory.Backpack, item => item != null && !item.IsStack);
            int to = Array.IndexOf(inventory.Backpack, null);
            UWObject lent = null;

            // A full pack lends its last place, what lay there comes back at the end.
            if (inventory.OpenContainer == null && from >= 0 && to < 0)
            {
                to = inventory.Backpack.Length - 1;

                if (to == from)
                    to = -1;
                else
                {
                    lent = inventory.Backpack[to];
                    inventory.Backpack[to] = null;
                }
            }

            string waited = "no place for a lockpick";

            if (inventory.OpenContainer == null && to >= 0)
            {
                UWObject pick = new UWObject((ushort)UWObjectMechanics.LockpickObjectId);

                inventory.Backpack[to] = pick;
                SmokeUseCarried(pick);
                yield return null;

                if (!SmokeUseOnWaits())
                    problems.Add("the lockpick's use did not wait for a target");

                yield return Click(false, flask, flask);

                if (!SmokeUseOnWaits())
                    problems.Add("a click on the flask ended the lockpick's wait");

                saidBefore = SaidCount();

                yield return Click(false, compass, compass);

                if (SaidCount() == saidBefore)
                    problems.Add("the compass said nothing with the lockpick in use");

                if (!SmokeUseOnWaits())
                    problems.Add("a click on the compass ended the lockpick's wait");

                yield return Click(false, empty, empty);

                if (SmokeUseOnWaits())
                {
                    problems.Add("a click on an empty place of the inventory left the lockpick waiting");
                    SmokeLetUseOnGo();
                }

                waited = "so did a lockpick in use";

                if (!inventory.RemoveItem(pick))
                    problems.Add("the lockpick was not carried after its wait");
            }

            if (inventory.OpenContainer == null && from >= 0 && to >= 0)
            {
                UWObject thing = inventory.Backpack[from];

                yield return Click(false, PackPoint(from), PackPoint(to));

                if (inventory.CursorItem != null || inventory.Backpack[to] != thing)
                    problems.Add("0x" + thing.ID.ToString("X") + " dragged from place " + from + " to " + to + ": the pointer has "
                        + CursorText() + ", the place " + (inventory.Backpack[to] == thing ? "the thing" : "something else"));
                else
                    yield return Click(false, PackPoint(to), PackPoint(from));

                dragged = "0x" + thing.ID.ToString("X") + " dragged from place " + from + " to " + to + " and back, the compass clicked with it"
                    + (lent != null ? " (a full pack lent a place)" : "");

                if (inventory.CursorItem != null || inventory.Backpack[from] != thing)
                    problems.Add("the thing is not back in place " + from + ", the pointer has " + CursorText());
                else
                {
                    // Let go over the compass it stays on the pointer, and the next click there says the status.
                    yield return Click(false, PackPoint(from), compass);

                    saidBefore = SaidCount();

                    yield return Click(false, compass, compass);

                    if (SaidCount() == saidBefore || inventory.CursorItem != thing)
                        problems.Add("the compass clicked with the thing on the pointer: " + (SaidCount() - saidBefore)
                            + " line(s) said, the pointer has " + CursorText());

                    yield return Click(false, PackPoint(from), PackPoint(from));

                    if (inventory.CursorItem != null || inventory.Backpack[from] != thing)
                        problems.Add("the thing did not go back from the compass, the pointer has " + CursorText());
                }

                if (lent != null)
                    inventory.Backpack[to] = lent;
            }

            if (problems.Count > 0)
                Fail("panel clicks", string.Join("; ", problems));
            else if (ClockFree("panel clicks"))
                Ok("panel clicks", "talk lit and put out with the right button; the target spell waited through a click on a flask and the compass and ended on the page, "
                    + waited + "; " + dragged);
        }
    }
}

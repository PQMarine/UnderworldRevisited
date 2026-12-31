using System.Collections;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// WHAT IS TYPED ON THE CLASSIC SCREEN: the count of a split stack and the name of a save.
    /// </summary>
    internal sealed class UWSmokeTyping : UWSmokeStep
    {
        public UWSmokeTyping(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>A stack split through the count prompt: it holds the clock (the second game's the input too), the
        /// scripted answer one ends it, the clock stands free; the first game's one taken from the world goes into the pack.</summary>
        internal IEnumerator Count()
        {
            int taken = -1;
            string hold;
            string what;

            if (IsUw2)
            {
                UWGameScreenUw2 screen = Uw2.Screen;
                UWObject stack = null;

                if (screen != null && Scene.Session.PlayerState.Inventory != null)
                {
                    foreach (UWObject item in Scene.Session.PlayerState.Inventory.EnumerateAll())
                    {
                        if (item != null && item.IsStack && item.StackCount > 1)
                        {
                            stack = item;
                            break;
                        }
                    }
                }

                if (stack == null)
                {
                    foreach (UWEntityInfo entity in Scene.LevelPicture.GetWorldEntities())
                    {
                        if (entity != null && entity.ObjectData != null && entity.ObjectData.IsStack
                            && entity.ObjectData.StackCount > 1)
                        {
                            stack = entity.ObjectData;
                            break;
                        }
                    }
                }

                if (stack == null)
                {
                    Skip("count", "no stack in the pack or on this level");
                    yield break;
                }

                if (!screen.CountAsk.Ask(stack, c => taken = c))
                {
                    Fail("count", "the prompt was refused");
                    yield break;
                }

                hold = UWClockHolds.QuestionHold;
                what = "id 0x" + stack.ID.ToString("X") + " x" + stack.StackCount;
            }
            else
            {
                UWEntityInfo stackThing = null;
                float best = float.MaxValue;

                foreach (UWEntityInfo entity in Scene.LevelPicture.GetWorldEntities())
                {
                    if (entity == null || !entity.CanBePickedUp || entity.ObjectData == null || !entity.ObjectData.IsStack
                        || entity.ObjectData.StackCount < 2)
                        continue;

                    float distance = Vector3.Distance(Camera.main.transform.position, entity.transform.position);

                    if (distance < best)
                    {
                        best = distance;
                        stackThing = entity;
                    }
                }

                if (stackThing == null)
                {
                    Skip("count", "no stack on this level");
                    yield break;
                }

                what = "id 0x" + stackThing.ObjectData.ID.ToString("X") + " x" + stackThing.ObjectData.StackCount;

                // The hand measures the reach before it asks (UWSessionHand.Take, player_3dget's InPickRange before
                // AskHowMany): out of it, the player goes to the stack's tile first, as the take step does.
                if (UWReachMeasure.TakeRefusal(Scene.Session, stackThing) >= 0)
                {
                    UWTilePos at = TileOf(stackThing.transform.position);

                    Scene.Session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(0, at.X, at.Y));
                    yield return Settled();
                }

                string refused = Scene.ItemDrag != null ? Scene.ItemDrag.WorldDragRefusal() : "no item drag";

                if (Scene.ItemDrag == null || !Scene.ItemDrag.TryBeginWorldDrag(stackThing) || !Scene.ItemDrag.IsAskingCount)
                {
                    Fail("count", what + ": the prompt did not come (" + (refused ?? (Scene.ItemDrag.IsDragging
                        ? "the drag began without asking" : "the take was refused")) + ")");
                    yield break;
                }

                hold = UWClockHolds.QuestionHold;
            }

            for (int frame = 0; frame < 3; frame++)
                yield return null;

            bool held = Scene.Holds.IsHeldBy(hold);
            // The session's question holds the input of both games.
            bool inputHeld = Scene.Scheme != null && Scene.Scheme.IsInputHeld;

            Scene.Input.Script.CountAnswer = 1;

            for (int frame = 0; frame < 4; frame++)
                yield return null;

            string after = "";

            if (!IsUw2)
            {
                UWInventory pack = Scene.Inventory;
                UWObject cursorItem = pack != null ? pack.Model.TakeCursorItem() : null;

                taken = cursorItem != null ? cursorItem.PieceCount : -1;

                if (cursorItem != null && !pack.Model.TryStoreAnywhere(cursorItem))
                    after = ", but the one taken could not go into the pack";
            }

            if (!held || !inputHeld)
                Fail("count", what + ": the prompt did not hold the " + (!held ? "clock" : "input"));
            else if (taken != 1)
                Fail("count", what + ": answered one, taken " + taken);
            else if (after.Length > 0)
                Fail("count", what + after);
            else if (ClockFree("count"))
                Ok("count", what + ", held the clock and the input, one taken" + (IsUw2 ? "" : " into the pack"));
        }

        /// <summary>The save name typed in the classic options and aborted as Escape does: the slot's name first, the first
        /// character replacing it, a backslash refused, the options closed, nothing saved.</summary>
        internal IEnumerator SaveName()
        {
            const int Slot = 4;
            UWSaveNameEntry entry;

            if (IsUw2)
            {
                Uw2.Screen.Hud.Options.Open();
                entry = Uw2.Screen.Hud.Options.SaveName;
            }
            else
            {
                Scene.GameUi.Options.OpenByKey();
                entry = Scene.GameUi.Options.SaveName;
            }

            yield return Frames();

            entry.Begin(Slot);
            yield return null;

            string first = entry.Text;

            entry.Type('S');
            entry.Type('m');

            entry.Type('\\');

            string typed = entry.Text;

            entry.Abort();
            yield return Frames();

            bool stillTyping = entry.IsTyping;
            bool stillOpen = IsUw2 ? Uw2.IsOptionsOpen : Scene.GameUi.Options.IsOpen;

            if (string.IsNullOrEmpty(first))
                Fail("save name", "the line did not start with the slot's name");
            else if (typed != "Sm")
                Fail("save name", "typed S, m and a backslash, the line is \"" + typed + "\"");
            else if (stillTyping || stillOpen)
                Fail("save name", "after the abort still " + (stillTyping ? "typing" : "in the options"));
            else if (ClockFree("save name"))
                Ok("save name", "slot " + Slot + " \"" + first + "\" replaced by \"Sm\" (backslash refused), aborted, nothing saved");
        }

        /// <summary>
        /// THE SECOND GAME'S CLASSIC SAVE: the options opened, slot 3's name typed and Enter's save taken
        /// (UWSaveNameEntry.Confirm) - written through the screen's own path into the run's scratch root
        /// (UWRunScript.SavegameRoot for this step only, never the player's slots). The slot holds the save with the
        /// name typed, the scroll says the outcome alone, the options are closed and the clock is free.
        /// </summary>
        internal IEnumerator SaveTypedUw2()
        {
            const int Slot = 3;
            const string Name = "Typed";
            UWGameScreenUw2 screen = Uw2.Screen;

            Scene.Program.Script.SavegameRoot = Root;

            try
            {
                screen.Hud.Options.Open();
                yield return Until("the options open", () => Uw2.IsOptionsOpen, 2f);

                screen.Hud.Options.BeginSaveName(Slot);
                yield return null;

                foreach (char letter in Name)
                    screen.Hud.Options.SaveName.Type(letter);

                screen.Hud.Options.SaveName.Confirm();
                yield return Until("the options closed", () => !Uw2.IsOptionsOpen, 2f);
            }
            finally
            {
                Scene.Program.Script.SavegameRoot = null;
            }

            string saved = UWSavegameSlots.GetName(Root, Slot);
            int lines = Scene.Scroll.Lines.Count;

            if (!UWSavegameSlots.Exists(Root, Slot))
                Fail("save typed", "nothing in the scratch slot " + Slot);
            else if (saved != Name)
                Fail("save typed", "the slot's name is \"" + saved + "\", typed \"" + Name + "\"");
            else if (screen.Hud.Options.SaveName.IsTyping || Uw2.IsOptionsOpen)
                Fail("save typed", "after the save still " + (screen.Hud.Options.SaveName.IsTyping ? "typing" : "in the options"));
            else if (lines != 1)
                Fail("save typed", "the scroll holds " + lines + " line(s), not the outcome alone");
            else if (ClockFree("save typed"))
                Ok("save typed", "slot " + Slot + " saved as \"" + Name + "\" through the screen, the outcome said, the options closed");
        }
    }
}

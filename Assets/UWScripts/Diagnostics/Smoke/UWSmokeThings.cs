using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THINGS: the creatures and pictures against the core's lists, the invisible ones, a thing used, taken and put down again, and
    /// the wear that a level change and a save must keep.
    /// </summary>
    internal sealed class UWSmokeThings : UWSmokeStep
    {
        public UWSmokeThings(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>The core's creature list (UWSessionWorld.Actors) holds the scene's creatures, each once, each view showing
        /// its actor - and every creature object of the tiles answers by its index as by its picture
        /// (UWSmokeWorldChecks.CreaturesByIndex: the world's creature members go by the index).</summary>
        internal void Actors(string step)
        {
            UWSmokeWorldChecks checks = new UWSmokeWorldChecks(Scene);
            string differs = checks.CoreActors();
            int byIndex = 0;
            int pictures = 0;
            int picturesWithoutSlot = 0;
            int bodies = 0;
            int bodiesWithoutSlot = 0;

            if (differs == null)
                differs = checks.CreaturesByIndex(out byIndex);

            // The pictures and the bodies of what lies in the level are kept under their object's slot.
            if (differs == null)
                differs = checks.SlotTables(out pictures, out picturesWithoutSlot, out bodies, out bodiesWithoutSlot);

            if (differs == null)
                Ok(step, Scene.Session.World.Actors.Count + " creatures, the core's list holds the scene's; "
                    + byIndex + " in the tiles answer by index as by picture; " + pictures + " pictures by their object's slot ("
                    + picturesWithoutSlot + " without a slot), " + bodies + " bodies (" + bodiesWithoutSlot + " without)");
            else
                Fail(step, differs);
        }

        /// <summary>
        /// THE INVISIBLE THINGS: the second game draws none with the invisible bit, also when its picture is made anew after the
        /// level's build (UWWorldView). A thing near the player gets the bit and loses it again, its picture built anew each
        /// time; and none of the level's own shows.
        /// </summary>
        internal IEnumerator Invisible()
        {
            const string step = "invisible things";

            if (!Scene.Session.Game.Facts.Objects.HidesInvisibleThings)
                yield break;

            int hidden = 0;

            foreach (UWObject thing in Scene.Level.Masterlist)
            {
                if (thing == null || !thing.IsHidden || thing is UWNpc)
                    continue;

                UWEntityInfo shown = Scene.PictureOf(thing);

                if (shown == null)
                    continue;

                hidden++;

                if (shown.gameObject.activeSelf)
                {
                    Fail(step, "id 0x" + thing.ID.ToString("X") + " at " + thing.TileX + "/" + thing.TileY + " shows");
                    yield break;
                }
            }

            UWEntityInfo near = NearestPickable();

            if (near == null)
            {
                Skip(step, "nothing near to hide");
                yield break;
            }

            UWObject obj = near.ObjectData;

            obj.IsHidden = true;
            Scene.Pictures.Redraw(obj);

            UWEntityInfo built = Scene.PictureOf(obj);
            bool gone = built != null && !built.gameObject.activeSelf;

            obj.IsHidden = false;
            Scene.Pictures.Redraw(obj);
            built = Scene.PictureOf(obj);

            bool back = built != null && built.gameObject.activeSelf;

            // The pictures replaced go at the frame's end; the next step must not find them.
            yield return null;

            if (gone && back)
                Ok(step, hidden + " of the level hidden; id 0x" + obj.ID.ToString("X") + " built anew hidden, then shown");
            else
                Fail(step, "id 0x" + obj.ID.ToString("X") + (gone ? "" : " shows with the invisible bit") + (back ? "" : " stays away without it"));
        }

        /// <summary>
        /// THE USE FROM THE PACK AND THE USE-ON MODE: a torch put into the pack is used through the game's carried use (the
        /// first game's as from the classic panel or the modern bags, the second game's as from the modern bags) - one piece of it burns in a free hand and the unlit one is used up; used again the burning one goes out;
        /// then it leaves the inventory (a full pack lends its last slot for the step). A lockpick put into the pack is used the
        /// same way: the use-on mode waits for its target (the first game's use mode, the second game's UseThing, or the
        /// modern bags' use in either), Escape's way lets it go, and the lockpick is still carried; then it leaves too. The
        /// key on a locked door is not here: the automatic key is the modern scheme's and the player's switch, and the lock
        /// rules have their self-checks.
        /// </summary>
        internal IEnumerator Use()
        {
            UWInventoryModel model = IsUw2
                ? (Scene.Session.PlayerState.Inventory)
                : (Scene.Inventory != null ? Scene.Inventory.Model : null);

            if (model == null)
            {
                Fail("use", "no inventory");
                yield break;
            }

            // A full pack lends its last slot for the step and gets it back at the end.
            int lentSlot = model.Backpack.Length - 1;
            UWObject lent = null;

            if (Array.IndexOf(model.Backpack, null) < 0)
            {
                lent = model.Backpack[lentSlot];
                model.Backpack[lentSlot] = null;
            }

            List<string> problems = new List<string>();
            string light = "the torch was not lit";

            // The light: lit, ONE piece of it goes burning into a free hand (UWItemUse.ToggleLight) and the unlit one is used
            // up; used again the burning one goes out where it lies.
            UWObject torch = new UWObject((ushort)UWObjectIds.Torch) { Quality = SmokeTorchQuality };
            HashSet<UWObject> worn = new HashSet<UWObject>(model.EquipSlots.Where(item => item != null));

            model.TryAddToBackpack(torch);

            bool used = SmokeUseCarried(torch);

            yield return Frames();

            UWObject lit = model.EquipSlots.FirstOrDefault(item => item != null && !worn.Contains(item)
                && item.ID == UWObjectIds.Torch + UWObjectIds.LitLightOffset);

            if (!used)
                problems.Add("the torch's use was refused");
            else if (lit == null)
                problems.Add("no burning torch came into a hand");
            else if (Array.IndexOf(model.Backpack, torch) >= 0)
                problems.Add("the unlit torch was not used up");

            if (lit != null)
            {
                SmokeUseCarried(lit);

                yield return Frames();

                if (lit.ID != UWObjectIds.Torch)
                    problems.Add("the torch did not go out (id 0x" + lit.ID.ToString("X") + ")");
                else
                    light = "a torch from the pack lit into a hand and put out";

                if (!model.RemoveItem(lit))
                    problems.Add("the torch in the hand was not carried any more");
            }

            model.RemoveItem(torch);

            // The use-on mode.
            UWObject pick = new UWObject((ushort)UWObjectMechanics.LockpickObjectId);
            string onCarried = "nothing said";

            if (!model.TryAddToBackpack(pick))
                problems.Add("the pack had no free slot for a lockpick");
            else
            {
                // The player's mouse must not reach the run: a click elsewhere ends the wait (UWSmokeKeyboard).
                string devicesOn = Keyboard.BackgroundDevicesOn();

                if (devicesOn.Length > 0)
                    problems.Add("the system's devices ran without the focus (" + devicesOn + ")");

                SmokeUseCarried(pick);

                yield return Frames();

                bool waits = SmokeUseOnWaits();

                SmokeLetUseOnGo();

                yield return Frames();

                if (!waits)
                    problems.Add("the lockpick's use did not wait for a target");

                if (SmokeUseOnWaits())
                    problems.Add("the use-on mode still waits after Escape's way");

                // THE CLICK ON A CARRIED THING (UWPlayerUseOn's sequence and the game's row): the pick on itself finds no lock,
                // says so and the mode ends.
                SmokeUseCarried(pick);

                yield return Frames();

                long saidBefore = SaidCount();

                UWPlayerUseOn.Of(Scene.Session).ApplyOnCarried(pick);

                if (SmokeUseOnWaits())
                    problems.Add("the use-on mode still waits after its click on a carried thing");

                if (SaidCount() > saidBefore)
                    onCarried = LastSaid();
                else
                    problems.Add("the lockpick on a carried thing said nothing");

                if (!model.RemoveItem(pick))
                    problems.Add("the lockpick was not carried after the mode");
            }

            // THE ANVIL'S REPAIR (UWAnvilRepair): a worn hand axe in the pack is estimated and the
            // question is up; the no ends it with the axe as it was. The attempt itself is not made here: it passes game time
            // and may destroy the axe (its rolls have their self-checks).
            UWObject axe = new UWObject(SmokeAxeId) { Quality = SmokeAxeQuality };
            string repair = "nothing asked";

            if (!model.TryAddToBackpack(axe))
                problems.Add("the pack had no free slot for an axe");
            else
            {
                long saidBefore = SaidCount();

                Scene.Session.AnvilRepair.Use(axe, Scene.Session.Ports.Use);

                yield return Until("the anvil's question", () => SmokeIsAsking(), 2f);

                if (SmokeIsAsking())
                {
                    repair = "the anvil asked '" + SmokeQuestion() + "'";

                    SmokeAnswerNo();

                    yield return Until("the question gone", () => !SmokeIsAsking(), 2f);

                    if (SmokeIsAsking())
                        problems.Add("the repair's question stayed up after the no");
                }
                else
                    problems.Add("the anvil asked nothing for a worn axe"
                        + (SaidCount() > saidBefore ? " and said '" + LastSaid() + "'" : ""));

                if (axe.Quality != SmokeAxeQuality)
                    problems.Add("the axe's quality changed after the no (" + axe.Quality + ")");

                if (!model.RemoveItem(axe))
                    problems.Add("the axe was not carried after the no");
            }

            if (lent != null)
            {
                model.Backpack[lentSlot] = lent;
                model.NotifyChanged();
            }

            // THE REACH FROM THE MOTION CORE (UWPlayerReach): the player's own spot is reached, a spot thirteen eighths away is
            // out of the hand's range and within the pole's, and the spot is the core's (its tile).
            UWGameSession session = Scene.Session;
            string reach = "no motion core";

            if (!session.PlayerReach.TryGetPlayerGrid(out int reachX, out int reachY, out int reachZ))
                problems.Add("the reach found no motion core");
            else
            {
                UWPlayerMotion core = session.PlayerState.Motion;

                reach = "the reach measures from " + (reachX >> 3) + "/" + (reachY >> 3) + " eighth " + (reachX & 7) + "/" + (reachY & 7)
                    + " at zpos " + reachZ;

                if ((reachX >> 3) != core.TileX || (reachY >> 3) != core.TileY || reachZ != core.FeetZPos)
                    problems.Add("the reach's place is not the motion core's (" + reach + ")");

                if (Scene.Session.PlayerReach.ForUse(reachX, reachY, reachZ, false) != UWPlayerReach.Result.Reached)
                    problems.Add("the player's own spot is not within the hand's reach");

                if (!session.PlayerReach.HasTelekinesis())
                {
                    if (Scene.Session.PlayerReach.ForUse(reachX + 13, reachY, reachZ, false) != UWPlayerReach.Result.OutOfRange)
                        problems.Add("thirteen eighths away is within the hand's reach");

                    if (Scene.Session.PlayerReach.ForUse(reachX + 13, reachY, reachZ, true) == UWPlayerReach.Result.OutOfRange)
                        problems.Add("thirteen eighths away is out of the pole's reach");

                    if (Scene.Session.PlayerReach.ForTake(reachX + 13, reachY, reachZ) != UWPlayerReach.Result.OutOfRange)
                        problems.Add("thirteen eighths away is within the take's reach");
                }
            }

            string said = light + "; a lockpick's use-on mode waited and was let go; on a carried thing it said '" + onCarried + "'; "
                + repair + "; " + reach
                + (lent != null ? " (a full pack lent a slot)" : "");

            if (problems.Count == 0)
                Ok("use", said);
            else
                Fail("use", string.Join("; ", problems));
        }

        /// <summary>A torch's quality with light left (0 is burned out).</summary>
        private const int SmokeTorchQuality = 40;

        /// <summary>The hand axe, object 0 of both games, and a worn quality for the repair's estimate.</summary>
        private const ushort SmokeAxeId = 0;

        private const int SmokeAxeQuality = 20;

        /// <summary>The game's yes/no question: up, its text, and the no.</summary>
        private bool SmokeIsAsking()
        {
            return Scene.Prompts.IsAskingYesNo;
        }

        private string SmokeQuestion()
        {
            return Scene.Prompts.YesNoQuestion;
        }

        /// <summary>The no as a key gives it: a mouse answer waits for every real button to be up, so a button held down at
        /// that moment (or let go while the window was out of focus) would keep the question's hold and fail every later
        /// step. The buttons' rule is the self-check's (SessionUseChecks).</summary>
        private void SmokeAnswerNo()
        {
            Scene.Prompts.AnswerYesNo(false, false);
        }

        internal IEnumerator TakeAndPutDown()
        {
            UWEntityInfo thing = NearestPickable();

            if (thing == null)
            {
                Skip("take", "nothing to pick up on this level");
                yield break;
            }

            string name = thing.ObjectData != null ? "id 0x" + thing.ObjectData.ID.ToString("X") : "?";

            if (IsUw2)
            {
                UWInventoryModel inventory = Scene.Session.PlayerState.Inventory;

                if (inventory == null)
                {
                    Fail("take", "no inventory");
                    yield break;
                }

                // The second game measures the reach from the view: out of it, the player goes to the thing's tile first.
                bool taken = UWWorldThings.TakeWithoutAsking(Scene, thing, UWSessionHand.WholeStack, UWTakeDestination.Pointer);

                if (!taken)
                {
                    UWTilePos at = TileOf(thing.transform.position);

                    Scene.Session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(0, at.X, at.Y));
                    yield return Settled();

                    taken = UWWorldThings.TakeWithoutAsking(Scene, thing, UWSessionHand.WholeStack, UWTakeDestination.Pointer);
                }

                if (!taken)
                {
                    Fail("take", name + " was not taken, also from its own tile (weight or a count asked)");
                    yield break;
                }

                yield return Frames();

                // Into the pack or a bag in it (a full pack has eight things in its slots).
                UWObject carried = inventory.TakeCursorItem();

                if (carried != null && inventory.TryStoreAnywhere(carried))
                    Ok("take", name + " taken and put into the pack");
                else
                    Fail("take", name + " taken, but it could not go into the pack or a bag");

                yield break;
            }

            UWInventory pack = Scene.Inventory;

            // The session's hand measures the reach (UWSessionHand.Take): out of it, the player goes to the thing's tile first,
            // as the second game's.
            bool takenUw1 = UWWorldThings.TakeWithoutAsking(Scene, thing, UWSessionHand.WholeStack, UWTakeDestination.Pointer);

            if (!takenUw1)
            {
                UWTilePos at = TileOf(thing.transform.position);

                Scene.Session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(0, at.X, at.Y));
                yield return Settled();

                takenUw1 = thing != null && UWWorldThings.TakeWithoutAsking(Scene, thing, UWSessionHand.WholeStack, UWTakeDestination.Pointer);
            }

            if (!takenUw1)
            {
                Fail("take", name + " was not taken, also from its own tile");
                yield break;
            }

            yield return Frames();

            // Put down from the bottom of the view window's middle (UWSessionHand.DropOrThrow: below the throw row).
            UWDropOutcome dropOutcome = pack.Model.CursorItem != null
                ? Scene.Session.Hand.DropOrThrow(86, 0) : UWDropOutcome.Nothing;
            bool dropped = dropOutcome == UWDropOutcome.Dropped || dropOutcome == UWDropOutcome.Thrown;

            if (dropped)
            {
                Ok("take", name + " taken and put down again in front of the player");
                yield break;
            }

            // No room ahead (a wall): into the pack or a bag in it instead.
            UWObject held = pack.Model.TakeCursorItem();

            if (Scene.ItemDrag != null)
                Scene.ItemDrag.EndEmptyDrag();

            if (held != null && pack.Model.TryStoreAnywhere(held))
                Ok("take", name + " taken; no room ahead to put it down, so into the pack");
            else
                Fail("take", name + " taken, but it could neither be put down nor stored" + (held != null && pack.Model.CursorItem == null ? " (lost from the pointer)" : ""));
        }

        /// <summary>The thing the wear step hit: its level, id, record position and the quality the blow left; no thing
        /// when the step found none.</summary>
        private int _wornLevel = -1;

        private UWObject _worn;

        private int _wornQuality;

        /// <summary>
        /// A THING KEEPS ITS WEAR (damage_object writes it into the quality; the condition of a barrel or chest cannot be seen
        /// by hand): the first thing with a body on the level (a barrel, chest, bench - the master list's order) that can take
        /// two points of damage and survive is hit for exactly two after its class shift; its quality must drop by two at once.
        /// The level change and the save and load check it again (CheckWear): the quality in the data and the hit points its
        /// new body got.
        /// </summary>
        internal IEnumerator Wear()
        {
            UWLevel level = Scene.Level;
            UWDamageable body = null;

            if (level != null)
            {
                foreach (UWObject obj in level.Masterlist)
                {
                    if (obj == null || UWObjectIds.IsCreature(obj.ID) || UWObjectIds.IsDoor(obj.ID)
                        || !(Scene.PictureOf(obj) is UWEntityInfo entity))
                        continue;

                    UWDamageable candidate = entity.GetComponentInParent<UWDamageable>();

                    if (candidate != null && !candidate.IsIndestructible && candidate.TakesBlows && candidate.Resistances == 0
                        && candidate.QualityClass <= 2 && candidate.CurrentHealth >= 4 && obj.Quality == candidate.CurrentHealth)
                    {
                        body = candidate;
                        _worn = obj;

                        break;
                    }
                }
            }

            if (body == null)
            {
                Skip("wear", "no thing with a body that survives two points on this level");
                yield break;
            }

            int before = _worn.Quality;

            Scene.Session.World.LevelWorld.Blows.Damage(UWWorld.TargetOf(body), UWBlow.PlayerBlow(2 << body.QualityClass));

            yield return Until("the blow's wear", () => _worn.Quality != before, 2f);

            _wornLevel = Scene.LevelIndex;
            _wornQuality = _worn.Quality;

            string what = "id 0x" + _worn.ID.ToString("X") + " at " + _worn.TileX + "/" + _worn.TileY;

            if (_wornQuality == before - 2 && body.CurrentHealth == _wornQuality)
                Ok("wear", what + " hit, quality " + before + " -> " + _wornQuality + " in the data at once");
            else
                Fail("wear", what + " hit, quality " + before + " -> " + _wornQuality + ", hit points " + body.CurrentHealth
                    + " (wanted " + (before - 2) + " in both)");
        }

        /// <summary>The worn thing after a rebuild: found again by id and record position on its level, its quality and its
        /// new body's hit points still the worn ones.</summary>
        internal void CheckWear(string step)
        {
            if (_worn == null)
            {
                Skip(step, "the wear step found no thing");
                return;
            }

            UWLevel level = Scene.Level;

            if (level == null || Scene.LevelIndex != _wornLevel)
            {
                Fail(step, "not on level " + (_wornLevel + 1) + " any more");
                return;
            }

            UWObject found = null;

            foreach (UWObject obj in level.Masterlist)
            {
                if (obj != null && obj.ID == _worn.ID && obj.TileX == _worn.TileX && obj.TileY == _worn.TileY
                    && obj.XPos == _worn.XPos && obj.YPos == _worn.YPos && obj.ZPos == _worn.ZPos)
                {
                    found = obj;
                    break;
                }
            }

            UWDamageable body = Scene.PictureOf(found) is UWEntityInfo entity
                ? entity.GetComponentInParent<UWDamageable>()
                : null;
            string what = "id 0x" + _worn.ID.ToString("X") + " at " + _worn.TileX + "/" + _worn.TileY;

            if (found == null)
                Fail(step, what + " not found again");
            else if (found.Quality == _wornQuality && body != null && body.CurrentHealth == _wornQuality)
                Ok(step, what + " still at quality " + _wornQuality + ", its body at " + body.CurrentHealth + " hit points");
            else
                Fail(step, what + " quality " + found.Quality + ", hit points " + (body != null ? body.CurrentHealth.ToString() : "none")
                    + " (wanted " + _wornQuality + ")");

            _worn = found ?? _worn;
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// WHAT EVERY PART OF THE SMOKE RUN HAS: the scene, the report, and the hands and eyes several parts use - a load, a move to a
    /// tile, a click, a screenshot, the nearest creature or thing. One object per part and run (UWSmokePlan).
    /// </summary>
    internal abstract class UWSmokeStep
    {
        protected UWSmokeStep(UWSmokeRun run)
        {
            Run = run;
        }

        protected UWSmokeRun Run { get; }

        protected UWSmokePlan Plan => Run.Plan;

        /// <summary>The run's own keyboard.</summary>
        protected UWSmokeKeyboard Keyboard => Run.Keyboard;

        protected UWSceneObjects Scene => Run.Scene;

        protected UWSceneUw2 Uw2 => Scene.Uw2;

        protected UWModernUi Modern => Scene.Modern;

        protected bool IsUw2 => Run.IsUw2;

        /// <summary>The scratch folder that stands for the installation's saves: SAVE1 the start, SAVE2 the run's own.</summary>
        protected string Root => Run.Root;

        protected void Ok(string step, string detail)
        {
            Run.Report.Ok(step, detail);
        }

        protected void Fail(string step, string detail)
        {
            Run.Report.Fail(step, detail);
        }

        protected void Skip(string step, string why)
        {
            Run.Report.Skip(step, why);
        }

        // ------------------------------------------------- Waiting (UWSmokeWaits)

        protected IEnumerator Until(string what, Func<bool> holds, float seconds = 5f)
        {
            return Run.Waits.Until(what, holds, seconds);
        }

        protected IEnumerator UpTo(float seconds, Func<bool> holds)
        {
            return Run.Waits.UpTo(seconds, holds);
        }

        protected IEnumerator Frames(int count = 3)
        {
            return Run.Waits.Frames(count);
        }

        protected IEnumerator Stay(float seconds, string why)
        {
            return Run.Waits.Stay(seconds, why);
        }

        /// <summary>A move to another place is asked for or its black runs.</summary>
        protected bool IsTravelling => Scene.Session.Travel != null && (Scene.Session.Travel.IsFading || Scene.Session.Travel.HasPending);

        /// <summary>The player on a level after a move, and at rest there.</summary>
        protected IEnumerator Arrived(int level)
        {
            yield return Until("the player on level " + (level + 1), () => WorldReady() && Scene.LevelIndex == level && !IsTravelling);
            yield return Settled();
        }

        /// <summary>The player at rest in a world that is shown: no move running, not falling, not sliding.</summary>
        protected IEnumerator Settled()
        {
            yield return Until("no move running, the world shown", () => WorldReady() && !IsTravelling && !Scene.Cover.IsShown);
            yield return Frames();
            yield return Until("the player at rest", () => Scene.PlayerMovement == null || Scene.PlayerMovement.Motion == null
                || Scene.PlayerMovement.Motion.MayEasyMove);
            yield return Frames();
        }

        /// <summary>A place on the screen that stands still again (a window that slides).</summary>
        protected IEnumerator Still(string what, Func<Rect> place)
        {
            Rect last = place();
            int still = 0;

            yield return Until(what + " standing still", () =>
            {
                Rect now = place();

                still = now == last ? still + 1 : 0;
                last = now;

                return still > 3;
            });
        }

        /// <summary>A screenshot of what stands now (with -smoke-shots), the pointer hidden for it.</summary>
        protected IEnumerator Shot(string name)
        {
            if (string.IsNullOrEmpty(Run.ShotsFolder))
                yield break;

            bool pointer = Scene.Input.Pointer.IsShown;

            Scene.Input.Pointer.IsShown = false;

            yield return Frames();
            yield return new WaitForEndOfFrame();

            Directory.CreateDirectory(Run.ShotsFolder);

            string path = Path.Combine(Run.ShotsFolder, (IsUw2 ? "uw2" : "uw1") + "-" + name + ".png");

            // One of a run before is not this one's.
            File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);

            yield return Until("the screenshot's file", () => File.Exists(path));
            yield return Frames();

            Scene.Input.Pointer.IsShown = pointer;
            Run.Report.Shot(name, path);
        }

        protected IEnumerator Load(string folder, int slot, string step)
        {
            Scene.Holds.ReleaseAll();

            if (!Scene.GameStart.LoadSave(folder))
            {
                Fail(step, "Restore refused " + folder);
                yield break;
            }

            yield return AwaitWorld(step);
        }

        /// <summary>The world after a restart: up within 30 s, settled, and shown (Load, QuickSlot).</summary>
        protected IEnumerator AwaitWorld(string step)
        {
            yield return Until("the world up and shown", () => WorldReady() && !ReferenceEquals(Scene.Session.Ports, Run.PortsBefore) && !Scene.Cover.IsShown, 30f);

            if (WorldReady())
            {
                yield return Settled();

                // The black loading cover must be gone, or the game is black with a working pointer.
                if (Scene.Cover.IsShown)
                    Fail(step, "the world is up, but the black loading cover still stands");
                else
                    Ok(step, "the world is up and shown");

                CheckPorts(step);
            }
            else
            {
                Fail(step, "the world did not come up within 30 s");
            }
        }

        /// <summary>EVERY SESSION HAS ITS GAME'S PORTS: a load brings a session of its own, and the front end's ports are
        /// registered with it (UWRunningGame).</summary>
        protected void CheckPorts(string step)
        {
            UWSessionPorts ports = Scene.Session.Ports;
            bool complete = IsUw2
                ? ports.Attack is UWAttackPortUw2 && ports.Hand is UWHandPortUw2 && ports.Use is UWUsePortUw2 && ports.Cast is UWCastPortUw2
                : ports.Attack is UWAttackPortUw1 && ports.Hand is UWHandPortUw1 && ports.Use is UWUsePortUw1 && ports.Cast is UWCastPortUw1;

            if (complete && !ReferenceEquals(ports, Run.PortsBefore))
                Ok(step, "the session has its game's ports");
            else
                Fail(step, complete ? "the session's ports are still those of the session before" : "the session lacks a port of its game");

            Run.PortsBefore = ports;
        }

        protected bool WorldReady()
        {
            if (Scene.Data == null)
                return false;

            if (IsUw2)
                return Scene.Game.IsSecondGameWorld && Uw2.WorldView != null && Uw2.Screen != null
                    && Scene.Session.PlayerState.PolicyUw2 != null;

            return Scene.Session.World.HasWorld && Scene.GameUi != null && Scene.Inventory != null;
        }

        /// <summary>The tile under a point of the scene.</summary>
        protected static UWTilePos TileOf(Vector3 at)
        {
            return UWTileQueries.WorldToTile(at.x, at.z);
        }

        protected static UWTilePos PlayerTile()
        {
            Camera camera = Camera.main;

            return camera != null ? TileOf(camera.transform.position)
                : new UWTilePos(0, 0);
        }

        /// <summary>The footsteps heard so far: make_noise in the core, both games.</summary>
        protected int StepsHeard()
        {
            return Scene.Session.Terrain.NoisesMade;
        }

        /// <summary>The saved game time as the save would hold it now: the first game's vitals, the second game's record.</summary>
        protected long SavedGameTime()
        {
            if (IsUw2)
                return Scene.Session.PlayerState.Record.FileUw2 != null ? Scene.Session.PlayerState.Record.FileUw2.GameClock : -1;

            return Scene.Character != null && Scene.Session.PlayerState.Vitals != null ? Scene.Session.PlayerState.Vitals.ClockValue : -1;
        }

        protected UWCritter NearestCreature(Predicate<UWCritter> which)
        {
            Camera camera = Camera.main;
            UWCritter best = null;
            float bestDistance = float.MaxValue;

            if (camera == null)
                return null;

            foreach (UWCritter critter in Scene.World.Critters)
            {
                if (critter == null || !which(critter))
                    continue;

                float distance = Vector3.Distance(camera.transform.position, critter.BodyPosition);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = critter;
                }
            }

            return best;
        }

        /// <summary>The game's carried use of today: the first game's from the classic panel or the modern bags by the scheme,
        /// the second game's as from the modern bags.</summary>
        protected bool SmokeUseCarried(UWObject item)
        {
            return UWPlayerUseOn.Of(Scene.Session).UseCarried(item, UWPlayerUseOn.FromEnum.Carried,
                IsUw2 || !Scene.UiScheme.Policy.InventoryOnFrame) == UWUseOutcome.Used;
        }

        /// <summary>A carried thing waits for what it is used on (UWPlayerUseOn: in the modern bags or on the game's pointer).</summary>
        protected bool SmokeUseOnWaits()
        {
            return UWPlayerUseOn.Of(Scene.Session).IsWaiting;
        }

        /// <summary>Escape's way out of the use-on mode.</summary>
        protected void SmokeLetUseOnGo()
        {
            UWPlayerUseOn.Of(Scene.Session).Cancel();
        }

        protected UWEntityInfo NearestPickable()
        {
            Camera camera = Camera.main;
            UWEntityInfo best = null;
            float bestDistance = float.MaxValue;

            if (camera == null)
                return null;

            foreach (UWEntityInfo entity in Scene.LevelPicture.GetWorldEntities())
            {
                if (entity == null || !entity.CanBePickedUp || entity.ObjectData == null || entity.ObjectData.HasQuantity)
                    continue;

                float distance = Vector3.Distance(camera.transform.position, entity.transform.position);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = entity;
                }
            }

            return best;
        }

        /// <summary>The clock stands free after a step, or the step failed (a hold left behind freezes the world).</summary>
        protected bool ClockFree(string step)
        {
            if (!Scene.Holds.IsHeld)
                return true;

            Fail(step, "the clock is still held afterwards: " + Scene.Holds.HoldsText);

            return false;
        }

        /// <summary>Waits until the panel stands still (a turn of eight steps, a slide of twenty frames), at most five seconds.</summary>
        protected IEnumerator WaitForPanel(Func<bool> turning)
        {
            yield return null;
            yield return Until("the panel at rest", () => !turning());
        }

        /// <summary>The middle of a pack place on the classic screen.</summary>
        protected Vector2 PackPoint(int slot)
        {
            if (!IsUw2)
            {
                UWClickRules.Area area = UWClickRules.BackpackArea(slot);

                return ScreenPoint((area.X0 + area.X1) / 2, (area.Y0 + area.Y1) / 2);
            }

            int display = Array.IndexOf(UWClassicLayoutUw2.Inventory.DisplayToSlot, slot + UWInventoryWorkspace.EquipmentSlotCount);

            return ScreenPoint((UWClassicLayoutUw2.Inventory.HitLeft[display] + UWClassicLayoutUw2.Inventory.HitRight[display]) / 2,
                (UWClassicLayoutUw2.Inventory.HitTop[display] + UWClassicLayoutUw2.Inventory.HitBottom[display]) / 2);
        }

        /// <summary>The screen point over an original pixel of the classic frame (y counted from the bottom), widened or not.</summary>
        protected Vector2 ScreenPoint(int x, int y)
        {
            UWClassicGeometry geometry = IsUw2 ? Uw2.Screen.ClassicScreen.Geometry : Scene.GameUi.ClassicScreen.Current;

            for (int extra = 0; extra <= geometry.Extra; extra++)
            {
                Vector2 at = new Vector2(geometry.LeftMarginPixels + ((x + extra + 0.5f) * geometry.ScaleX),
                    geometry.BottomMarginPixels + ((y + 0.5f) * geometry.Scale));

                if (geometry.TryGetOriginalPoint(at.x, at.y, out int column, out int row) && column == x && row == y)
                    return at;
            }

            return default;
        }

        /// <summary>The right button down at a point and up at another, the pointer held there meanwhile.</summary>
        protected IEnumerator RightClick(Vector2 from, Vector2 to)
        {
            return Click(true, from, to);
        }

        /// <summary>A button down at a point and up at another, the pointer held there meanwhile.</summary>
        protected IEnumerator Click(bool right, Vector2 from, Vector2 to)
        {
            Vector2? before = Scene.Input.Script.PointerAt;
            UnityEngine.InputSystem.InputDevice padMouse = UnityEngine.InputSystem.InputSystem.GetDevice(UWPointer.PadMouseName);

            // The Input System turns it off when a window that is shown loses the focus during the run, as the keyboard (UWSmokeKeyboard).
            if (padMouse != null && !padMouse.enabled)
                UnityEngine.InputSystem.InputSystem.EnableDevice(padMouse);

            Scene.Input.Script.PointerAt = from;
            yield return null;
            Scene.Input.Pointer.PadButton(right, true);
            yield return Frames();
            Scene.Input.Script.PointerAt = to;
            yield return Frames();
            Scene.Input.Pointer.PadButton(right, false);
            yield return Frames();
            Scene.Input.Script.PointerAt = before;
        }

        /// <summary>The first point of the screen that passes, looked for in small steps; null when none does.</summary>
        protected static Vector2? FindPoint(Func<Vector2, bool> passes)
        {
            const float Step = 6f;

            for (float y = Step; y < Screen.height; y += Step)
            {
                for (float x = Step; x < Screen.width; x += Step)
                {
                    if (passes(new Vector2(x, y)))
                        return new Vector2(x, y);
                }
            }

            return null;
        }

        /// <summary>F pressed twice while the map lies open: the font switches there and back. Null when it did, else what went
        /// wrong.</summary>
        protected IEnumerator FontOverMap(Action<string> wrong)
        {
            bool before = UWTextLabel.UseModernFont;

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.F);

            bool switched = UWTextLabel.UseModernFont != before;

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.F);

            bool back = UWTextLabel.UseModernFont == before;

            wrong(switched && back ? null : switched ? "F over the map did not switch the font back" : "F over the map did not switch the font");
        }

        /// <summary>The lines said so far and the last of them (the scroll of either game).</summary>
        protected long SaidCount()
        {
            return Scene.Scroll.SaidCount;
        }

        protected string LastSaid()
        {
            IReadOnlyList<string> lines = Scene.Scroll.Lines;

            return lines != null && lines.Count > 0 ? lines[lines.Count - 1] : "";
        }

        protected static Vector2 MiddleOfScreen => new Vector2(Screen.width / 2f, Screen.height / 2f);

        protected void Travel(int level, int tileX, int tileY)
        {
            Scene.Session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(level + 1, tileX, tileY));
        }

        /// <summary>The session's player's vitals; the frame check compares them with the components'.</summary>
        protected UWPlayerVitals VitalsOfPlayer()
        {
            return Scene.Session.PlayerState.Vitals;
        }

        /// <summary>Ends a running sequence (a dream, the death's) the regular way, so what waits for it goes on.</summary>
        protected bool EndSequence()
        {
            UWIntroPlayer player = Scene.IntroPlayer;

            if (player == null || !player.IsPlaying)
                return false;

            player.Finish();

            return true;
        }

        /// <summary>
        /// The camera pitch as the original's 16 bit angle, positive is up. ROUNDED to the unit: the
        /// camera gives an angle back a hair short - three steps down of the classic look, 16.875 degrees, as 16.874998 -
        /// and truncation would make 0xBFF of the original's 0xC00, of which the aim's part (a 0x300th) is 3 and
        /// not 4. The same trap as the yaw's (UWHeadings.DegreesToAngleUnits).
        /// </summary>
        protected static int CameraPitch(Transform camera)
        {
            float pitch = camera.eulerAngles.x;

            if (pitch > 180f)
                pitch -= 360f;

            return -Mathf.RoundToInt(pitch * UWWorldScale.FullCircleUnits / 360f);
        }

        protected UWObject InTile(int x, int y, Predicate<UWObject> which)
        {
            UWTile tile = Scene.Level.GetTile(x, y);

            return tile != null && tile.ObjectsInTile != null ? tile.ObjectsInTile.Find(o => o != null && which(o)) : null;
        }

        /// <summary>What the cursor holds: the thing's id, or "empty".</summary>
        protected string CursorText()
        {
            UWObject obj = IsUw2 ? (Scene.Session.PlayerState.Inventory != null ? Scene.Session.PlayerState.Inventory.CursorItem : null)
                : (Scene.Inventory != null ? Scene.Inventory.Model.CursorItem : null);

            return obj != null ? "holding 0x" + obj.ID.ToString("X") : "empty";
        }

        /// <summary>A move at once (NowTo) once no other move runs, and the frames until it is made.</summary>
        protected IEnumerator GoTo(int level, UWTilePos tile)
        {
            yield return Until("no move running", () => !IsTravelling);

            Scene.Holds.ReleaseAll();

            if (Scene.Data == null)
                yield break;

            Travel(level, tile.X, tile.Y);

            yield return Arrived(level);
        }
    }
}

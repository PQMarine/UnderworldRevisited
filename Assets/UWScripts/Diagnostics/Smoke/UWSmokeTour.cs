using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE TOUR THROUGH EVERY LEVEL (-smoke-only tour, Tools/Smoke/RunTour.ps1): twice through all levels of the game, once in
    /// the palette picture and once in Remastered, so every level is built and drawn in both. On each level the player stands
    /// on squares spread over it and looks to the four sides; the level fails when the log gets an error there, when a view
    /// shows no world (UWSmokeTourView), when the scene no longer shows what the core keeps (UWSmokeWorldChecks), or when he
    /// does not get there.
    ///
    /// THE PICTURES (-smoke-shots): each level's fullest view and the places of the list (UWSmokeTourPlace), each in both looks
    /// at the same moment. Beside them tour-&lt;game&gt;.txt names them for the page the script makes.
    ///
    /// The player is healed all the time and sees by a light spell. What a level does to him by itself - a conversation, a
    /// dream, a teleport - is ended and the tour goes on.
    /// </summary>
    internal sealed class UWSmokeTour : UWSmokeStep
    {
        internal const string Part = "tour";

        private const string PlacesSwitch = "-smoke-tour-places";

        /// <summary>The squares looked from on each level.</summary>
        private const int Spots = 24;

        private const int Sides = 4;

        /// <summary>The real time of every frame, however fast the computer draws them.</summary>
        private const float FrameSeconds = 1f / 60f;

        private const int PictureWidth = 1280;

        private const int PictureHeight = 800;

        private const int JpegQuality = 90;

        /// <summary>The light spells' class, and the spell's brightness.</summary>
        private const int LightClass = 0;

        private const int LightBrightness = 4;

        private const int LongStability = 255;

        /// <summary>Frames until the view and its light stand.</summary>
        private const int FramesForPicture = 12;

        /// <summary>The name at the crosshair is read anew by the real clock, which the tour outruns.</summary>
        private const float SecondsForName = 0.25f;

        /// <summary>The clock's hold while a place is taken in both looks.</summary>
        private const string Hold = "tour picture";

        /// <summary>From how far a thing or a creature is looked at, in squares, the best first.</summary>
        private static readonly double[] s_distances = { 2.3, 1.8, 1.4, 3.0 };

        private static readonly UWGraphicsDetail.ModeEnum[] s_looks = { UWGraphicsDetail.ModeEnum.Palette, UWGraphicsDetail.ModeEnum.Remastered };

        private readonly UWSmokeWorldChecks _checks;

        private readonly List<string> _index = new List<string>();

        private List<UWSmokeTourPlace> _places = new List<UWSmokeTourPlace>();

        private int _views;

        private UWSmokeTourView _seen;

        public UWSmokeTour(UWSmokeRun run) : base(run)
        {
            _checks = new UWSmokeWorldChecks(Scene);
        }

        private UWGameSession Session => Scene.Session;

        internal IEnumerator Tour()
        {
            string file = UWTestRunTools.Argument(PlacesSwitch);

            if (file != null)
                _places = UWSmokeTourPlace.Read(file, IsUw2 ? "uw2" : "uw1");

            Time.captureDeltaTime = FrameSeconds;
            Scene.Program.Script.FrameSeconds = FrameSeconds;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(PictureWidth, PictureHeight, FullScreenMode.Windowed);
            Scene.Scheme.Choose(UWControlScheme.SchemeEnum.Modern);
            Scene.Input.Pointer.IsShown = false;
            yield return Frames();

            List<int> levels = Enumerable.Range(0, Session.World.Levels.Count).Where(level => SquaresOf(level).Count > 0).ToList();

            foreach (UWGraphicsDetail.ModeEnum look in s_looks)
            {
                Scene.Graphics.SetMode(look);
                yield return Frames();

                foreach (int level in levels)
                {
                    Run.Place = "level " + (level + 1) + ", " + look;
                    yield return Level(level, look);
                }
            }

            Run.Place = null;
            WriteIndex();

            foreach (UWSmokeTourPlace place in _places.Where(place => !levels.Contains(place.Level - 1)))
                Fail("place", place.Name + ": there is no level " + place.Level);
        }

        // ------------------------------------------------- A level

        private IEnumerator Level(int level, UWGraphicsDetail.ModeEnum look)
        {
            string name = "level " + (level + 1) + " " + look;
            int errors = Run.Report.ErrorCount;
            List<string> faults = new List<string>();
            List<UWTilePos> spots = Spread(SquaresOf(level));

            yield return GoTo(level, spots[0]);
            yield return LiveFrames(10);

            if (Scene.LevelIndex != level)
            {
                Fail(name, "not reached, the player is on level " + (Scene.LevelIndex + 1));
                yield break;
            }

            Light();
            AddFault(faults, "on arrival: ", WorldFault());

            int views = _views;
            int fullest = 0;
            double most = double.MinValue;

            for (int spot = 0; spot < spots.Count; spot++)
            {
                for (int side = 0; side < Sides; side++)
                {
                    if (Scene.LevelIndex != level)
                        yield return GoTo(level, spots[spot]);

                    Stand(Middle(spots[spot]), side * 0x10000 / Sides);
                    yield return LiveFrames(side == 0 ? 8 : 3);
                    yield return Look();

                    _views++;

                    if (_seen.Fault != null)
                    {
                        string fault = "from " + spots[spot].X + "/" + spots[spot].Y + " to side " + side + ": " + _seen.Fault;

                        AddFault(faults, string.Empty, fault);
                        yield return Picture("fault-" + (level + 1) + "-" + look + "-" + spot + "-" + side);
                    }

                    double worth = Worth(spots[spot], side);

                    if (worth > most)
                    {
                        most = worth;
                        fullest = (spot * Sides) + side;
                    }
                }
            }

            if (look == s_looks[0])
            {
                Stand(Middle(spots[fullest / Sides]), fullest % Sides * 0x10000 / Sides);
                yield return BothLooks("level-" + (level + 1).ToString("00"), "level", level, "Level " + (level + 1));
                yield return Places(level, faults);
            }

            // A second of the level's own life, then what the scene shows once more.
            yield return LiveFrames(60);

            if (Scene.LevelIndex == level)
                AddFault(faults, "at the end: ", WorldFault());

            int newErrors = Run.Report.ErrorCount - errors;

            if (newErrors > 0)
                faults.Add(newErrors + " error(s) in the log");

            if (faults.Count > 0)
                Fail(name, string.Join("; ", faults));
            else
                Ok(name, spots.Count + " spots, " + (_views - views) + " views, " + Session.World.Actors.Count + " creatures");
        }

        private static void AddFault(List<string> faults, string when, string fault)
        {
            if (fault != null && faults.Count < 8)
                faults.Add(when + fault);
        }

        /// <summary>What the scene shows against what the core keeps; null when they agree.</summary>
        private string WorldFault()
        {
            return _checks.SlotTables(out int _, out int _, out int _, out int _) ?? _checks.CoreActors() ?? _checks.CreaturesByIndex(out int _);
        }

        /// <summary>Frames in which the player stays alive and whatever would hold him is ended.</summary>
        private IEnumerator LiveFrames(int count)
        {
            for (int frame = 0; frame < count; frame++)
            {
                VitalsOfPlayer()?.HealFully();

                if (Scene.Screens.IsConversationOpen)
                    Scene.Conversation.Close();

                EndSequence();
                yield return null;
            }

            if (IsTravelling)
                yield return UpTo(5f, () => !IsTravelling);
        }

        private void Light()
        {
            UWPlayerVitals vitals = VitalsOfPlayer();

            if (vitals != null && Session.PlayerState.Light.MagicBrightness < LightBrightness)
                vitals.Spells.TryAddActiveSpell(LightClass, LightBrightness, LongStability);
        }

        // ------------------------------------------------- Where the player stands

        /// <summary>The level's squares one can stand on: open, without a door and without a trigger that would act.</summary>
        private List<UWTilePos> SquaresOf(int level)
        {
            UWLevel data = Session.World.Levels[level];
            List<UWTilePos> squares = new List<UWTilePos>();

            if (data == null)
                return squares;

            for (int y = 1; y < UWWorldScale.TilesPerAxis - 1; y++)
            {
                for (int x = 1; x < UWWorldScale.TilesPerAxis - 1; x++)
                {
                    UWTile tile = data.GetTile(x, y);

                    if (tile != null && tile.TileType == UWTile.TileTypeEnum.open && !tile.HasDoor && !HasTrigger(tile))
                        squares.Add(new UWTilePos(x, y));
                }
            }

            return squares;
        }

        private static bool HasTrigger(UWTile tile)
        {
            return tile.ObjectsInTile != null && tile.ObjectsInTile.Any(thing => thing != null && UWObjectIds.IsTrigger(thing.ID));
        }

        /// <summary>Squares as far from each other as they can be, the first the one nearest to the level's middle.</summary>
        private static List<UWTilePos> Spread(List<UWTilePos> squares)
        {
            int middle = UWWorldScale.TilesPerAxis / 2;
            List<UWTilePos> chosen = new List<UWTilePos>
            {
                squares.OrderBy(square => Distance(square, new UWTilePos(middle, middle))).First()
            };

            while (chosen.Count < Spots && chosen.Count < squares.Count)
                chosen.Add(squares.OrderByDescending(square => chosen.Min(one => Distance(square, one))).First());

            return chosen;
        }

        private static int Distance(UWTilePos a, UWTilePos b)
        {
            return ((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y));
        }

        /// <summary>The middle of a square in 256ths.</summary>
        private static Vector2Int Middle(UWTilePos square)
        {
            return new Vector2Int((square.X << 8) + 0x80, (square.Y << 8) + 0x80);
        }

        /// <summary>How well the view seen last shows the level: far to see, many things and shades, nobody right before the eye.</summary>
        private double Worth(UWTilePos from, int side)
        {
            const int FarEnough = 7;
            const int PerSquare = 12;
            const int TooNear = 60;
            int ahead = 0;
            int stepX = side == 1 ? 1 : side == 3 ? -1 : 0;
            int stepY = side == 0 ? 1 : side == 2 ? -1 : 0;

            while (ahead < FarEnough && IsClear(Middle(from), Middle(new UWTilePos(from.X + (stepX * (ahead + 1)), from.Y + (stepY * (ahead + 1))))))
                ahead++;

            bool near = Session.World.Actors.Active.Any(actor => !actor.IsRemoved
                && Distance(new UWTilePos(actor.Npc.RecordTileX, actor.Npc.RecordTileY), from) <= 2);

            return (ahead * PerSquare) + Math.Min(_seen.Spread, 60) - (near ? TooNear : 0);
        }

        private void Stand(Vector2Int at, int heading)
        {
            Session.Start.Place(at.x, at.y, Session.Start.FloorFineZ(at.x, at.y));
            Session.Start.Face(heading);
            Scene.PlayerMovement?.ShowMotionNow();
        }

        /// <summary>0 north, clockwise, the full circle in 16 bits.</summary>
        private static int HeadingTo(Vector2Int from, Vector2Int to)
        {
            return (int)(Math.Atan2(to.x - from.x, to.y - from.y) / (2 * Math.PI) * 0x10000) & 0xFFFF;
        }

        // ------------------------------------------------- The places of the list

        private IEnumerator Places(int level, List<string> faults)
        {
            foreach (UWSmokeTourPlace place in _places.Where(one => one.Level == level + 1))
            {
                UWNpc creature = null;

                if (place.Creature != null)
                {
                    creature = Session.World.Actors.Active.FirstOrDefault(actor => !actor.IsDead && actor.Npc.WhoAmI == place.Creature)?.Npc;

                    if (creature == null)
                    {
                        faults.Add("place " + place.Name + ": creature " + place.Creature + " is not here");

                        continue;
                    }
                }

                Vector2Int target = creature != null ? SpotOf(creature) : Middle(place.LookAt);
                Vector2Int? stand = place.Stand != null ? Middle(place.Stand.Value)
                    : SpotBefore(target, creature != null ? creature.FacingEighth * 45.0 : (double?)null);

                if (stand == null)
                {
                    faults.Add("place " + place.Name + ": no square to look from, it is at " + (target.x >> 8) + "/" + (target.y >> 8));

                    continue;
                }

                Stand(stand.Value, HeadingTo(stand.Value, target));
                yield return BothLooks("place-" + _index.Count.ToString("00"), "place", level, place.Name,
                    creature != null ? () => Stand(stand.Value, HeadingTo(stand.Value, SpotOf(creature))) : (Action)null);
            }
        }

        private static Vector2Int SpotOf(UWNpc creature)
        {
            return new Vector2Int((creature.EighthsX << 5) + 0x10, (creature.EighthsY << 5) + 0x10);
        }

        /// <summary>A spot some squares from what is looked at, nothing between: before a creature's face, before a thing where
        /// there is most room. What stands on a slanting square or in a doorway (a creature walks) is looked at from beside
        /// that square.</summary>
        private Vector2Int? SpotBefore(Vector2Int target, double? facing)
        {
            return SpotBefore(target, facing, false) ?? SpotBefore(target, facing, true);
        }

        private Vector2Int? SpotBefore(Vector2Int target, double? facing, bool anyTargetSquare)
        {
            const int Directions = 16;

            foreach (double distance in s_distances)
            {
                Vector2Int? best = null;
                double least = double.MaxValue;

                for (int direction = 0; direction < Directions; direction++)
                {
                    double angle = direction * 360.0 / Directions;
                    double turned = facing != null ? Math.Abs(Mathf.DeltaAngle((float)angle, (float)facing.Value)) : 0;

                    if (turned >= least)
                        continue;

                    Vector2Int spot = target + new Vector2Int((int)(Math.Sin(angle * Math.PI / 180) * distance * 256),
                        (int)(Math.Cos(angle * Math.PI / 180) * distance * 256));

                    if (!IsClear(spot, target, anyTargetSquare))
                        continue;

                    best = spot;
                    least = turned;
                }

                if (best != null)
                    return best;
            }

            return null;
        }

        /// <summary>Open floor at about one height from one spot to the other, no door and no slanting wall between; the last square's own
        /// kind does not count when asked so.</summary>
        private bool IsClear(Vector2Int from, Vector2Int to, bool anyLastSquare = false)
        {
            const int Steps = 12;
            const int MostHeight = 3;
            UWLevel level = Scene.Level;
            UWTile stand = level.GetTile(from.x >> 8, from.y >> 8);

            for (int step = 0; step <= Steps; step++)
            {
                Vector2Int at = from + ((to - from) * step / Steps);
                UWTile tile = level.GetTile(at.x >> 8, at.y >> 8);

                if (anyLastSquare && step > 0 && tile != null && at.x >> 8 == to.x >> 8 && at.y >> 8 == to.y >> 8)
                    continue;

                if (tile == null || tile.HasDoor || IsWalled(tile.TileType)
                    || (tile.ObjectsInTile != null && tile.ObjectsInTile.Any(thing => thing != null && UWObjectIds.IsDoor(thing.ID)))
                    || Math.Abs(tile.FloorHeight - stand.FloorHeight) > MostHeight * UWTile.HeightLevel)
                    return false;
            }

            return !HasTrigger(stand);
        }

        private static bool IsWalled(UWTile.TileTypeEnum type)
        {
            return type != UWTile.TileTypeEnum.open && type != UWTile.TileTypeEnum.slope_n && type != UWTile.TileTypeEnum.slope_s
                && type != UWTile.TileTypeEnum.slope_e && type != UWTile.TileTypeEnum.slope_w;
        }

        // ------------------------------------------------- Pictures

        /// <summary>A flash fills the view with one colour for a moment, about every second in the first game's Void: it is waited out.</summary>
        private IEnumerator NoFlash()
        {
            const int MostFrames = 120;

            for (int frame = 0; frame < MostFrames && Session.Black.FlashPalette >= 0; frame++)
                yield return LiveFrames(1);
        }

        /// <summary>The view as it stands, measured (_seen).</summary>
        private IEnumerator Look()
        {
            yield return NoFlash();
            yield return new WaitForEndOfFrame();

            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();

            _seen = UWSmokeTourView.Of(picture);
            UnityEngine.Object.Destroy(picture);
        }

        /// <summary>The same moment in both looks, the clock held; aim turns the player once more right before.</summary>
        private IEnumerator BothLooks(string file, string kind, int level, string name, Action aim = null)
        {
            if (string.IsNullOrEmpty(Run.ShotsFolder))
                yield break;

            UWGraphicsDetail.ModeEnum before = Scene.Graphics.Mode;

            yield return LiveFrames(FramesForPicture);
            yield return NoFlash();

            // What is looked at has moved on meanwhile.
            if (aim != null)
            {
                aim();
                yield return LiveFrames(2);
            }

            Scene.Holds.Hold(Hold);
            yield return new WaitForSecondsRealtime(SecondsForName);

            foreach (UWGraphicsDetail.ModeEnum look in s_looks)
            {
                Scene.Graphics.SetMode(look);
                yield return Frames(6);
                yield return Picture(file + "-" + look);
            }

            Scene.Graphics.SetMode(before);
            Scene.Holds.Release(Hold);
            _index.Add(string.Join("|", kind, (level + 1).ToString(), GamePrefix + file, name));
        }

        private string GamePrefix => IsUw2 ? "uw2-" : "uw1-";

        private IEnumerator Picture(string name)
        {
            if (string.IsNullOrEmpty(Run.ShotsFolder))
                yield break;

            yield return new WaitForEndOfFrame();

            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();

            Directory.CreateDirectory(Run.ShotsFolder);
            File.WriteAllBytes(Path.Combine(Run.ShotsFolder, GamePrefix + name.ToLowerInvariant() + ".jpg"), picture.EncodeToJPG(JpegQuality));
            UnityEngine.Object.Destroy(picture);
        }

        /// <summary>The pictures' list: kind, level, file without its look, name.</summary>
        private void WriteIndex()
        {
            if (!string.IsNullOrEmpty(Run.ShotsFolder))
                File.WriteAllLines(Path.Combine(Run.ShotsFolder, "tour-" + (IsUw2 ? "uw2" : "uw1") + ".txt"), _index);
        }
    }
}

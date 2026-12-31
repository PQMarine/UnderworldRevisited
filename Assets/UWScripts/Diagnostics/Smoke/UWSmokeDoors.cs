using System.Collections;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// A DOOR opened and closed from the tile beside it, and what stands in its way.
    /// </summary>
    internal sealed class UWSmokeDoors : UWSmokeStep
    {
        public UWSmokeDoors(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>The nearest plain door (no portcullis, no secret door) that is shut, unlocked and without spikes, used
        /// from an open tile beside it: it opens, and used again it shuts. A level without one (the second game's smoke save
        /// stands on such a level): the next level with a plain door in its data first - the level change after this step
        /// brings the player back.</summary>
        internal IEnumerator Door()
        {
            if (Scene.Level == null)
            {
                Fail("door", "no level");
                yield break;
            }

            yield return Settled();

            if (!ChooseDoor(out UWTilePos doorTile, out UWTilePos stand))
            {
                int levels = Scene.Data.Session.World.Levels.Count;
                bool found = false;
                int travels = 0;

                // At most four levels tried (a door found in the data may be locked when it stands).
                for (int step = 1; step < levels && !found && travels < 4; step++)
                {
                    int level = (Scene.LevelIndex + step) % levels;

                    if (!IsUw2 && level >= 8)
                        continue;

                    UWLevel other = Scene.Data.Session.World.Levels[level];

                    if (other == null || !DataDoor(other, out UWTilePos otherStand))
                        continue;

                    Travel(level, otherStand.X, otherStand.Y);
                    travels++;
                    yield return Arrived(level);

                    found = ChooseDoor(out doorTile, out stand);
                }

                if (!found)
                {
                    Skip("door", "no free plain door with an open tile beside it");
                    yield break;
                }

                yield return Settled();
            }

            // Beside the door (the first game builds the level anew: find it again).
            if (IsUw2)
                Scene.Session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(0, stand.X, stand.Y));
            else
                Scene.Session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(0, stand.X, stand.Y));

            yield return Settled();

            UWDoor target = null;

            foreach (UWDoor door in UWDoor.All)
            {
                if (door != null && TileOf(door.Centre).X == doorTile.X && TileOf(door.Centre).Y == doorTile.Y)
                    target = door;
            }

            string where = "door at level " + (Scene.LevelIndex + 1) + ", " + doorTile.X + "/" + doorTile.Y + " from "
                + stand.X + "/" + stand.Y;

            if (target == null)
            {
                Fail("door", where + ": not found again after the move");
                yield break;
            }

            long saidBefore = SaidCount();

            UseDoor(target);
            yield return Until("the door open", () => !target.Actor.IsClosed && !target.Actor.IsMoving);

            bool opened = !target.Actor.IsClosed && !target.Actor.IsMoving;
            string said = SaidCount() > saidBefore ? LastSaid() : "nothing said";

            saidBefore = SaidCount();

            UseDoor(target);

            // For a failure's text: whether the second use set the door off at all (once it stood open at rest afterwards and
            // nothing told whether the use was lost or the leaf sent back).
            yield return UpTo(0.3f, () => target.Actor.IsMoving || target.Actor.IsClosed);

            bool shutBegan = target.Actor.IsMoving || target.Actor.IsClosed;
            string nearAtUse = NearestToDoor(target, out bool _);

            yield return Until("the door at rest", () => !target.Actor.IsMoving);

            bool shut = target.Actor.IsClosed && !target.Actor.IsMoving;
            string saidShut = SaidCount() > saidBefore ? LastSaid() : "nothing said";
            string stepBack = "";
            bool creatureInDoorway = false;

            // THE FIRST GAME: A CREATURE IN THE DOORWAY sends the closing leaf back, as in the original (check_door,
            // UWMobileWorld.ClosedDoorBlocked). The giant rat two tiles behind level 1's door on 24/7 comes into the open
            // doorway in about one run of ten. So the door is used again, three times at most (the rat may stand there at the
            // next use too and be gone when the step looks); and where the doorway is still blocked with a
            // creature at the door and the player on the stand tile (seven eighths from this door's spot, free from six), the
            // rule has worked and the step says so.
            for (int again = 1; again <= 3 && !IsUw2 && opened && !shut && !creatureInDoorway && shutBegan
                && !target.Actor.IsHeadingClosed; again++)
            {
                string blocker = NearestToDoor(target, out bool _);

                yield return UpTo(3f, () => !target.Actor.ClosedLeafBlocked());

                UseDoor(target);
                yield return UpTo(0.3f, () => target.Actor.IsMoving || target.Actor.IsClosed);
                yield return Until("the door at rest", () => !target.Actor.IsMoving);

                shut = target.Actor.IsClosed && !target.Actor.IsMoving;

                if (shut)
                {
                    stepBack = "; sent back open, times: " + again + " (" + blocker + " as it stood open again), shut at the next use";
                }
                else
                {
                    string now = NearestToDoor(target, out bool beside);
                    UWTilePos player = PlayerTile();

                    creatureInDoorway = beside && target.Actor != null && target.Actor.ClosedLeafBlocked()
                        && player.X == stand.X && player.Y == stand.Y;

                    if (creatureInDoorway)
                        stepBack = "; shutting it was sent back open, times: " + (again + 1) + ", the doorway is blocked and the player stands clear on "
                            + stand.X + "/" + stand.Y + ": " + now + " (the time before " + blocker + "), as in the original";
                }
            }

            // Sent back open (DoorMover: whoever stands in its tile or something in the doorway). AS IN THE ORIGINAL (the
            // second game's door at level 41, 11/33: used again from 10/33 it swings open again, a little to the west it
            // shuts): a step further away, then the door toggled as the use would.
            if (opened && !shut && !target.Actor.IsHeadingClosed)
            {
                UWTilePos back = new UWTilePos(stand.X + (stand.X - doorTile.X), stand.Y + (stand.Y - doorTile.Y));
                UWTile backTile = Scene.Level.GetTile(back.X, back.Y);

                if (backTile != null && backTile.TileType == UWTile.TileTypeEnum.open)
                {
                    if (IsUw2)
                        Scene.Session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(0, back.X, back.Y));

                    yield return Settled();

                    if (IsUw2)
                    {
                        target.Actor.Toggle(UWTrapRules.Setter.Player);
                        yield return UpTo(0.3f, () => target.Actor.IsMoving || target.Actor.IsClosed);
                        yield return Until("the door at rest", () => !target.Actor.IsMoving);

                        shut = target.Actor.IsClosed && !target.Actor.IsMoving;
                        stepBack = shut ? "; from beside it sent back open as in the original, toggled from " + back.X + "/" + back.Y + " it shut"
                            : "; toggled from " + back.X + "/" + back.Y + " it did not shut either";
                    }
                }
            }

            if (!opened)
                Fail("door", where + ": did not open (moving " + target.Actor.IsMoving + ", closed " + target.Actor.IsClosed + "; \"" + said + "\")");
            else if (!shut && !creatureInDoorway)
            {
                Vector3 at = Camera.main != null ? Camera.main.transform.position : Vector3.zero;

                Fail("door", where + ": opened, but did not shut again (moving " + target.Actor.IsMoving + ", heading closed "
                    + target.Actor.IsHeadingClosed + "; \"" + saidShut + "\"; the second use " + (shutBegan ? "set it off" : "did not set it off")
                    + ", the shut leaf is " + (target.Actor != null && target.Actor.ClosedLeafBlocked() ? "blocked" : "free")
                    + " now, the player in tile " + PlayerTile().X + "/" + PlayerTile().Y + " at " + at.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "/"
                    + at.z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "; as it set off: " + nearAtUse + ", now: "
                    + NearestToDoor(target, out bool _) + ")" + stepBack);
            }
            else if (ClockFree("door"))
                Ok("door", where + (shut ? " opened and shut" : " opened") + stepBack);
        }

        /// <summary>The nearest plain door of the level shown that is shut, unlocked, without spikes and with an open tile
        /// beside it.</summary>
        private bool ChooseDoor(out UWTilePos doorTile, out UWTilePos stand)
        {
            UWLevel level = Scene.Level;
            float best = float.MaxValue;

            doorTile = new UWTilePos(0, 0);
            stand = new UWTilePos(0, 0);

            foreach (UWDoor door in UWDoor.All)
            {
                if (door == null || door.Actor.Data == null || !IsPlainDoor(door.Actor.Data.ID) || !door.Actor.IsClosed || door.Actor.IsMoving
                    || door.Actor.IsLocked || door.Actor.IsSpiked)
                    continue;

                UWTilePos tile = TileOf(door.Centre);

                if (!OpenNeighbour(level, tile, door.Actor.Data, out UWTilePos neighbour))
                    continue;

                float distance = Vector3.Distance(Camera.main.transform.position, door.Centre);

                if (distance < best)
                {
                    best = distance;
                    doorTile = tile;
                    stand = neighbour;
                }
            }

            return best < float.MaxValue;
        }

        /// <summary>A shut plain door in a level's data with an open tile beside it - where the run goes when its level has
        /// none.</summary>
        private static bool DataDoor(UWLevel level, out UWTilePos stand)
        {
            stand = new UWTilePos(0, 0);

            if (level.TileData == null)
                return false;

            foreach (UWTile tile in level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    if (obj != null && IsPlainDoor(obj.ID)
                        && OpenNeighbour(level, new UWTilePos(obj.TileX, obj.TileY), obj, out stand))
                        return true;
                }
            }

            return false;
        }

        /// <summary>A shut door that opens by hand: neither the portcullis nor the secret door.</summary>
        private static bool IsPlainDoor(int id)
        {
            return id >= UWObjectIds.FirstDoor && id < UWObjectIds.Portcullis;
        }

        /// <summary>For the door step: the living creature nearest to a door and its tile; beside when it stands in the
        /// door's tile or one beside it.</summary>
        private string NearestToDoor(UWDoor door, out bool beside)
        {
            UWCritter best = null;

            beside = false;
            float bestDistance = float.MaxValue;

            foreach (UWCritter critter in Scene.World.Critters)
            {
                if (critter == null || critter.IsDead)
                    continue;

                float distance = Vector3.Distance(door.Centre, critter.BodyPosition);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = critter;
                }
            }

            if (best == null)
                return "none";

            UWTilePos tile = TileOf(best.BodyPosition);
            UWTilePos doorTile = TileOf(door.Centre);
            string name = best.Npc != null ? "0x" + best.Npc.ID.ToString("X") : "?";

            beside = Mathf.Abs(tile.X - doorTile.X) <= 1 && Mathf.Abs(tile.Y - doorTile.Y) <= 1;

            return "creature " + name + " in tile " + tile.X + "/" + tile.Y;
        }

        /// <summary>The door used as from the menu of a thing in the world.</summary>
        private void UseDoor(UWDoor door)
        {
            Scene.WorldInput.Modern.UseThing(door.Actor.Data, null);
        }

        /// <summary>The open tile beside a door's tile nearest to the door's own place in its tile (a door stands at one
        /// edge: from the far side its use is out of reach).</summary>
        private static bool OpenNeighbour(UWLevel level, UWTilePos tile, UWObject door, out UWTilePos neighbour)
        {
            int[] dx = { 0, 0, 1, -1 };
            int[] dy = { 1, -1, 0, 0 };
            float doorX = tile.X + ((door != null ? door.XPos : 3) + 0.5f) / 8f;
            float doorY = tile.Y + ((door != null ? door.YPos : 3) + 0.5f) / 8f;
            float best = float.MaxValue;

            neighbour = tile;

            for (int at = 0; at < 4; at++)
            {
                int x = tile.X + dx[at];
                int y = tile.Y + dy[at];

                if (x < 0 || y < 0 || x >= UWWorldScale.TilesPerAxis || y >= UWWorldScale.TilesPerAxis)
                    continue;

                UWTile levelTile = level.GetTile(x, y);

                if (levelTile == null || levelTile.TileType != UWTile.TileTypeEnum.open)
                    continue;

                float distance = ((x + 0.5f - doorX) * (x + 0.5f - doorX)) + ((y + 0.5f - doorY) * (y + 0.5f - doorY));

                if (distance < best)
                {
                    best = distance;
                    neighbour = new UWTilePos(x, y);
                }
            }

            return best < float.MaxValue;
        }
    }
}

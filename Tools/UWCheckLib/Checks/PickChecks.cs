using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE POINTER'S PICK, IN THE CORE: UWPicker runs its own ray
        /// against the bodies of what is drawn. The rules stand in numbers on bodies made by hand - a
        /// box is met where the ray enters it and not from inside, triangles from their front only, a logic volume is
        /// looked through, a model counts at its first crossed face, a sprite at a drawn pixel of its picture across the
        /// view, a creature beside its box by its picture, a deck covers what lies under it, the two readings - and a
        /// sweep of rays from the open tiles of every level against the level's own faces (UWLevelMeshBuilder's chunks)
        /// is pinned per level in Pins/pick.txt: the tile each ray meets and how far, to a sixteenth. The same sweep
        /// shows that a chunk's squares give what testing every triangle gives. Re-record with --only Pick --record when
        /// a change is meant.
        /// </summary>
        private void CheckPick(CheckContext context)
        {
            Check.Group("Pick (the pointer's ray in the core: boxes, triangles, a model's faces, a sprite's pixels, the two readings; a sweep pinned per level)");

            PickBodyRules();
            PickSiftRules();
            PickReadingRules();
            PickSpriteRules();
            PickShortcutRules();

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    Session = context.Data.Session;
                    PickSweepOf("uw1", context.Data, now);
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    Session = uw2.Session;
                    PickSweepOf("uw2", uw2, now);
                }
                else
                    Check.Pass("pick: uw2", "no second game here: skipped");

                ComparePins(context, "pick.txt", "pick", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        // ------------------------------------------------- Bodies made by hand

        private static readonly UWVector3 s_pickAhead = new UWVector3(0f, 0f, 1f);

        /// <summary>A camera looking level along +z: the view matrix's third row points back at it.</summary>
        private static readonly UWPickView s_pickLevelView = new UWPickView
        {
            HasCamera = true,
            ToCamera = new UWVector3(0f, 0f, -1f),
            UpY = 1f,
            Ahead = new UWVector3(0f, 0f, 1f)
        };

        private const int PickGoblinId = 0x46;

        private const int PickSparksId = 0x1C7;

        private const int PickBarrelId = 0x15B;

        private const int PickCoinId = 0xA0;

        private static UWPickBody PickBox(float x, float y, float z, float size, int sequence)
        {
            return new UWPickBody
            {
                Sequence = sequence,
                Pose = new UWPickPose
                {
                    Origin = new UWVector3(x, y, z),
                    Right = new UWVector3(1f, 0f, 0f),
                    Up = new UWVector3(0f, 1f, 0f),
                    Forward = new UWVector3(0f, 0f, 1f)
                },
                BoxSize = new UWVector3(size, size, size)
            };
        }

        private static UWPickBody PickThing(UWPickBody body, int objectId, bool pickable = false, bool walkedThrough = false)
        {
            body.HasEntity = true;
            body.HasObject = true;
            body.ObjectId = objectId;
            body.CanBePickedUp = pickable;
            body.WalkedThrough = walkedThrough;

            return body;
        }

        private static UWPickResult PickAlong(UWVector3 from, UWVector3 towards, UWPickView view, IUWPickDecks decks, params UWPickBody[] bodies)
        {
            return new UWPicker().Measure(bodies, from, UWPicker.Normalized(towards - from), 4000f, view, decks);
        }

        private static string PickText(UWPickResult result)
        {
            List<string> hits = new List<string>();

            foreach (UWPickHit hit in result.Hits)
                hits.Add(hit.Kind + " #" + hit.Body.Sequence + " at " + hit.Distance.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));

            return hits.Count == 0 ? "nothing" : string.Join(", ", hits);
        }

        private static bool PickNear(float a, float b)
        {
            return Math.Abs(a - b) < 0.001f;
        }

        private static void PickBodyRules()
        {
            UWVector3 eye = default(UWVector3);

            // A box: met where the ray comes in, its side looking back along the ray.
            UWPickBody box = PickBox(0f, 0f, 10f, 2f, 0);
            bool met = UWPicker.MeetBody(box, eye, s_pickAhead, 4000f, out UWPickHit hit);

            WallThat(met && hit.SurfaceDistance == 9f && hit.Point.Z == 9f && hit.Normal.Z == -1f && hit.Normal.X == 0f && hit.Triangle == -1,
                "pick: a box is met where the ray enters it, its side looking back along the ray",
                met ? "at " + hit.SurfaceDistance + ", normal " + PlaceText(hit.Normal) : "not met");

            WallThat(!UWPicker.MeetBody(box, new UWVector3(0f, 0f, 10f), s_pickAhead, 4000f, out hit)
                && !UWPicker.MeetBody(box, new UWVector3(0f, 0f, 9f), s_pickAhead, 4000f, out hit),
                "pick: from inside a box nothing of it is met, nor from a point on its very side", "the eye in its middle, and on its near side");

            WallThat(!UWPicker.MeetBody(box, eye, s_pickAhead, 8.5f, out hit) && UWPicker.MeetBody(box, eye, s_pickAhead, 9f, out hit),
                "pick: a box beyond the range is not met, one at its end is", "ranges 8.5 and 9 for a side at 9");

            WallThat(!UWPicker.MeetBody(box, eye, new UWVector3(0f, 0f, -1f), 4000f, out hit)
                && !UWPicker.MeetBody(box, new UWVector3(1.5f, 0f, 0f), s_pickAhead, 4000f, out hit),
                "pick: a box behind the eye or beside the ray is not met", "the ray turned away, and one 1.5 beside a box 2 wide");

            // The same box in a body turned a quarter: its own x points along the world's z.
            UWPickBody turned = new UWPickBody
            {
                Pose = new UWPickPose
                {
                    Right = new UWVector3(0f, 0f, 1f),
                    Up = new UWVector3(0f, 1f, 0f),
                    Forward = new UWVector3(-1f, 0f, 0f)
                },
                BoxCentre = new UWVector3(10f, 0f, 0f),
                BoxSize = new UWVector3(2f, 4f, 6f)
            };

            met = UWPicker.MeetBody(turned, eye, s_pickAhead, 4000f, out hit);

            WallThat(met && hit.SurfaceDistance == 9f && hit.Normal.Z == -1f
                && UWPicker.MeetBody(turned, new UWVector3(-2.5f, 0f, 0f), s_pickAhead, 4000f, out UWPickHit _)
                && !UWPicker.MeetBody(turned, new UWVector3(-3.5f, 0f, 0f), s_pickAhead, 4000f, out UWPickHit _),
                "pick: a turned body's box turns with it (2 deep along the ray, 6 wide across it)",
                met ? "at " + hit.SurfaceDistance + ", normal " + PlaceText(hit.Normal) : "not met");

            // Triangles: from their front only. A quad at z = 5 whose corners run clockwise seen from the eye.
            UWPickBody quad = new UWPickBody
            {
                Mesh = new UWPickMesh(new List<UWVector3>
                {
                    new UWVector3(-1f, -1f, 5f), new UWVector3(-1f, 1f, 5f), new UWVector3(1f, 1f, 5f), new UWVector3(1f, -1f, 5f)
                }, new List<int> { 0, 1, 2, 0, 2, 3 })
            };

            met = UWPicker.MeetBody(quad, eye, s_pickAhead, 4000f, out hit);

            WallThat(met && hit.SurfaceDistance == 5f && hit.Normal.Z == -1f && hit.Triangle >= 0
                && !UWPicker.MeetBody(quad, new UWVector3(0f, 0f, 10f), new UWVector3(0f, 0f, -1f), 4000f, out UWPickHit _),
                "pick: triangles are met from their front, at the first crossing, and not from behind",
                met ? "at " + hit.SurfaceDistance + ", triangle " + hit.Triangle + ", normal " + PlaceText(hit.Normal) : "not met");

            // A door's leaf is closed all round: met from either broad side at its own depth.
            UWDoorShape leaf = UWDoorGeometry.Leaf(16f, 0f, 52f);
            UWPickBody door = new UWPickBody { Mesh = new UWPickMesh(leaf.Positions, leaf.Triangles) };
            bool frontMet = UWPicker.MeetBody(door, new UWVector3(0f, 20f, -30f), s_pickAhead, 4000f, out UWPickHit front);
            bool backMet = UWPicker.MeetBody(door, new UWVector3(0f, 20f, 30f), new UWVector3(0f, 0f, -1f), 4000f, out UWPickHit back);

            WallThat(frontMet && backMet && PickNear(front.SurfaceDistance, 30f - UWDoorGeometry.LeafHalfDepth) && PickNear(back.SurfaceDistance, 30f - UWDoorGeometry.LeafHalfDepth)
                && front.Normal.Z == -1f && back.Normal.Z == 1f,
                "pick: a door's leaf is met from either broad side, at its own depth",
                (frontMet ? front.SurfaceDistance.ToString() : "not met") + " and " + (backMet ? back.SurfaceDistance.ToString() : "not met"));
        }

        /// <summary>What a body made by hand is drawn as.</summary>
        private sealed class PickDrawn : IUWPickDrawn
        {
            public UWPickMesh Model;

            public bool HasPicture;

            /// <summary>The quad from its point: 16 wide, 16 tall, standing on the point. Drawn in its left half only.</summary>
            public UWPickMesh PickModel => Model;

            public bool TryGetPictureBounds(out float minX, out float maxX, out float minY, out float maxY)
            {
                minX = -8f;
                maxX = 8f;
                minY = 0f;
                maxY = 16f;

                return HasPicture;
            }

            public bool TryGetPictureQuad(out float left, out float bottom, out float width, out float height)
            {
                left = -8f;
                bottom = 0f;
                width = 16f;
                height = 16f;

                return HasPicture;
            }

            public bool IsPictureOpaque(float across, float up)
            {
                return across < 0.5f;
            }
        }

        private sealed class PickDeck : IUWPickDecks
        {
            public int TileX;

            public int TileZ;

            public float PlaneY;

            public bool TryGetDeck(UWVector3 world, out float planeY)
            {
                UWPicker.TileOf(world, out int x, out int z);

                planeY = PlaneY;

                return x == TileX && z == TileZ;
            }
        }

        private static void PickSiftRules()
        {
            UWVector3 eye = default(UWVector3);

            // A logic volume is looked through: what stands behind it is the frontmost.
            UWPickBody volume = PickBox(0f, 0f, 10f, 4f, 0);

            volume.WalkedThrough = true;

            UWPickBody behind = PickThing(PickBox(0f, 0f, 30f, 4f, 1), PickBarrelId);
            UWPickResult result = PickAlong(eye, s_pickAhead, s_pickLevelView, null, volume, behind);

            WallThat(result.Hits.Count == 1 && result.HasFrontmost && result.FrontmostHit.Body == behind,
                "pick: a body one walks through that stands for nothing is looked through", PickText(result));

            // A model: its box is met at 80, its one drawn face stands at 100; beside the face nothing of it counts.
            UWPickBody model = PickThing(PickBox(0f, 0f, 100f, 40f, 0), PickBarrelId);

            model.EntityIsModel = true;
            model.ByModelShape = true;
            model.Drawn = new PickDrawn
            {
                Model = new UWPickMesh(new List<UWVector3> { new UWVector3(-5f, -5f, 0f), new UWVector3(5f, -5f, 0f), new UWVector3(0f, 5f, 0f) },
                    new List<int> { 0, 1, 2 })
            };

            result = PickAlong(eye, s_pickAhead, s_pickLevelView, null, model);

            UWPickResult beside = PickAlong(eye, new UWVector3(15f, 0f, 100f), s_pickLevelView, null, model);

            WallThat(result.Hits.Count == 1 && result.Hits[0].Distance == 100f && result.Hits[0].SurfaceDistance == 80f && beside.Hits.Count == 0,
                "pick: a model counts where the ray first crosses a drawn face (either side of it), not at its box, and not beside its faces",
                PickText(result) + "; beside: " + PickText(beside));

            // A thing under a table: the table's box is nearer, its face farther - the thing is read first.
            UWPickBody under = PickThing(PickBox(0f, 0f, 90f, 4f, 1), PickCoinId, true);

            result = PickAlong(eye, s_pickAhead, s_pickLevelView, null, model, under);

            WallThat(result.Hits.Count == 2 && result.Hits[0].Body == under && result.HasPickable && result.PickableHit.Body == under,
                "pick: what lies inside a model's box before its first face is read before the model", PickText(result));

            // Two bodies at one distance: the one that came into the world later is read first.
            UWPickBody later = PickThing(PickBox(0f, 0f, 50f, 4f, 5), PickCoinId, true);
            UWPickBody earlier = PickThing(PickBox(0f, 0f, 50f, 4f, 3), PickCoinId, true);

            result = PickAlong(eye, s_pickAhead, s_pickLevelView, null, later, earlier);

            UWPickResult otherWay = PickAlong(eye, s_pickAhead, s_pickLevelView, null, earlier, later);

            WallThat(result.Hits.Count == 2 && result.Hits[0].Body == later && result.PickableHit.Body == later
                && otherWay.Hits.Count == 2 && otherWay.Hits[0].Body == later,
                "pick: of two things at one distance the one that came into the world later is read first, whatever order they are given in",
                PickText(result) + "; " + PickText(otherWay));

            // A thing and bare stone at one distance (a door's leaf and its frame where they meet): the thing first,
            // though the stone came later.
            UWPickBody stone = PickBox(0f, 0f, 50f, 4f, 9);

            stone.HasEntity = true;
            result = PickAlong(eye, s_pickAhead, s_pickLevelView, null, stone, earlier);

            // The stone a hair nearer (its side at 47.995, the thing's at 48), and clearly nearer (at 47.9).
            UWPickBody hairNearer = PickBox(0f, 0f, 50f, 4.01f, 9);
            UWPickBody nearer = PickBox(0f, 0f, 50f, 4.2f, 9);

            hairNearer.HasEntity = true;
            nearer.HasEntity = true;

            UWPickResult hair = PickAlong(eye, s_pickAhead, s_pickLevelView, null, hairNearer, earlier, later);
            UWPickResult clear = PickAlong(eye, s_pickAhead, s_pickLevelView, null, nearer, earlier);

            WallThat(result.Hits.Count == 2 && result.Hits[0].Body == earlier && result.Hits[1].Body == stone
                && result.FrontmostHit.Body == earlier
                && hair.Hits.Count == 3 && hair.Hits[0].Body == later && hair.Hits[1].Body == earlier && hair.Hits[2].Body == hairNearer
                && clear.Hits.Count == 2 && clear.Hits[0].Body == nearer && !clear.HasPickable,
                "pick: a thing is read before bare stone (a frame, a wall) at its distance or within a hundredth of a unit before it, not before stone clearly nearer",
                PickText(result) + "; " + PickText(hair) + "; " + PickText(clear));

            // Switched off: not met.
            later.Enabled = false;
            earlier.Enabled = false;
            result = PickAlong(eye, s_pickAhead, s_pickLevelView, null, later, earlier);

            WallThat(result.Hits.Count == 0 && !result.HasFrontmost, "pick: a body switched off (a thing in flight) is not met", PickText(result));
        }

        private static void PickReadingRules()
        {
            UWVector3 eye = default(UWVector3);

            // What a body is.
            UWPickBody wall = PickBox(0f, 0f, 60f, 4f, 9);
            UWPickBody frame = PickBox(0f, 0f, 60f, 4f, 9);

            frame.HasEntity = true;

            UWPickBody door = PickThing(PickBox(0f, 0f, 60f, 4f, 9), 0x140);

            door.IsDoor = true;

            string kinds = UWPicker.Classify(wall) + " " + UWPicker.Classify(frame) + " " + UWPicker.Classify(door) + " "
                + UWPicker.Classify(PickThing(PickBox(0f, 0f, 0f, 1f, 0), PickGoblinId)) + " "
                + UWPicker.Classify(PickThing(PickBox(0f, 0f, 0f, 1f, 0), UWObjectIds.Bridge)) + " "
                + UWPicker.Classify(PickThing(PickBox(0f, 0f, 0f, 1f, 0), PickCoinId, true)) + " "
                + UWPicker.Classify(PickThing(PickBox(0f, 0f, 0f, 1f, 0), PickSparksId)) + " "
                + UWPicker.Classify(PickThing(PickBox(0f, 0f, 0f, 1f, 0), UWObjectMechanics.FountainWaterObjectId)) + " "
                + UWPicker.Classify(PickThing(PickBox(0f, 0f, 0f, 1f, 0), UWSilverTreeRules.TreeObjectId)) + " "
                + UWPicker.Classify(PickThing(PickBox(0f, 0f, 0f, 1f, 0), PickBarrelId)) + " "
                + UWPicker.Classify(PickThing(PickBox(0f, 0f, 0f, 1f, 0), PickBarrelId, false, true));

            Check.Str("pick: what a body is - a wall's faces, a frame, a door, a creature, a bridge, a thing to take, an effect, the fountain's water, the silver tree, a solid thing, a thing walked over",
                kinds, "Geometry Geometry Door Creature Bridge Pickable PassThroughEffect AnimatedSolid AnimatedSolid Solid WalkOver");

            // Frontmost: an effect is looked past for a thing behind it, not for a wall.
            UWPickBody sparks = PickThing(PickBox(0f, 0f, 10f, 4f, 0), PickSparksId);
            UWPickBody goblin = PickThing(PickBox(0f, 0f, 30f, 4f, 1), PickGoblinId);
            UWPickResult pastEffect = PickAlong(eye, s_pickAhead, s_pickLevelView, null, sparks, goblin, wall);
            UWPickResult atEffect = PickAlong(eye, s_pickAhead, s_pickLevelView, null, sparks, wall);

            WallThat(pastEffect.HasFrontmost && pastEffect.FrontmostHit.Body == goblin && atEffect.HasFrontmost && atEffect.FrontmostHit.Body == sparks,
                "pick: the frontmost looks past an effect at a creature behind it, and takes the effect when only a wall follows",
                PickText(pastEffect) + "; " + PickText(atEffect));

            // Pickable: a thing walked over and an effect do not stop the search, a solid thing, a creature and a wall do.
            UWPickBody bones = PickThing(PickBox(0f, 0f, 20f, 4f, 2), PickBarrelId, false, true);
            UWPickBody coin = PickThing(PickBox(0f, 0f, 40f, 4f, 3), PickCoinId, true);
            UWPickBody barrel = PickThing(PickBox(0f, 0f, 20f, 4f, 4), PickBarrelId);
            UWPickResult through = PickAlong(eye, s_pickAhead, s_pickLevelView, null, sparks, bones, coin);
            UWPickResult stoppedBySolid = PickAlong(eye, s_pickAhead, s_pickLevelView, null, barrel, coin);
            UWPickResult stoppedByCreature = PickAlong(eye, s_pickAhead, s_pickLevelView, null, goblin, coin);

            wall.Pose.Origin = new UWVector3(0f, 0f, 20f);

            UWPickResult stoppedByWall = PickAlong(eye, s_pickAhead, s_pickLevelView, null, wall, coin);

            WallThat(through.HasPickable && through.PickableHit.Body == coin && !stoppedBySolid.HasPickable && !stoppedByCreature.HasPickable
                && !stoppedByWall.HasPickable,
                "pick: the taking reaches past an effect and a thing walked over, not through a solid thing, a creature or a wall",
                PickText(through) + "; " + PickText(stoppedBySolid) + "; " + PickText(stoppedByCreature) + "; " + PickText(stoppedByWall));
        }

        private static void PickSpriteRules()
        {
            // The sprite's frame: level view, and a view pitched 45 degrees down (its lean held at the original's bound).
            bool level = UWPicker.TryGetSpriteFrame(s_pickLevelView, out UWVector3 back, out UWVector3 right, out UWVector3 up, out float scale);

            WallThat(level && back.Z == -1f && right.X == 1f && up.Y == 1f && scale == 1f,
                "pick: in a level view a sprite stands upright across the view at its full height",
                "back " + PlaceText(back) + ", right " + PlaceText(right) + ", up " + PlaceText(up) + ", height " + scale);

            float half = 0.70710678f;
            UWPickView down = new UWPickView
            {
                HasCamera = true,
                ToCamera = new UWVector3(0f, half, -half),
                UpY = half,
                Ahead = new UWVector3(0f, -half, half)
            };

            UWPicker.TryGetSpriteFrame(down, out back, out right, out up, out scale);

            WallThat(up.Y == UWPicker.SpriteHeightFloor && PickNear(UWPicker.Length(new UWVector3(up.X, 0f, up.Z)), UWPicker.SpriteLeanLimit)
                && scale == UWPicker.SpriteHeightFloor && right.X == 1f,
                "pick: looking down 45 degrees a sprite leans no further than 22.5 degrees and keeps cos 22.5 of its height",
                "up " + PlaceText(up) + ", height " + scale);

            WallThat(!UWPicker.TryGetSpriteFrame(default(UWPickView), out back, out right, out up, out scale),
                "pick: without a camera no sprite's pixels are asked", "no frame");

            // A sprite 16 wide on its point at z 50, drawn in its left half only; its box 16 all round.
            UWVector3 eye = new UWVector3(0f, 8f, 0f);
            UWPickBody sprite = PickThing(PickBox(0f, 0f, 50f, 16f, 0), PickCoinId, true);

            sprite.BoxCentre = new UWVector3(0f, 8f, 0f);
            sprite.Drawn = new PickDrawn { HasPicture = true };

            UWPickResult drawn = PickAlong(eye, new UWVector3(-4f, 8f, 50f), s_pickLevelView, null, sprite);
            UWPickResult empty = PickAlong(eye, new UWVector3(4f, 8f, 50f), s_pickLevelView, null, sprite);
            UWPickResult noCamera = PickAlong(eye, new UWVector3(4f, 8f, 50f), default(UWPickView), null, sprite);

            WallThat(drawn.Hits.Count == 1 && empty.Hits.Count == 0 && noCamera.Hits.Count == 1,
                "pick: a sprite counts where the ray meets a drawn pixel of its picture, not at an empty one of its box (by its box alone without a camera)",
                PickText(drawn) + "; " + PickText(empty) + "; " + PickText(noCamera));

            // A creature: its box 4 wide, its picture 16 - beside the box it is met by its picture alone, at the picture's depth.
            UWPickBody creature = PickThing(PickBox(0f, 0f, 50f, 4f, 0), PickGoblinId);

            creature.BoxCentre = new UWVector3(0f, 8f, 0f);
            creature.BoxSize = new UWVector3(4f, 16f, 4f);
            creature.Drawn = new PickDrawn { HasPicture = true };
            creature.ByPictureAlone = true;

            UWPickResult arm = PickAlong(eye, new UWVector3(-6f, 8f, 50f), s_pickLevelView, null, creature);
            UWPickResult air = PickAlong(eye, new UWVector3(6f, 8f, 50f), s_pickLevelView, null, creature);
            bool byPicture = arm.Hits.Count == 1 && arm.Hits[0].ByPicture && arm.Hits[0].Kind == UWPickKind.Creature;

            WallThat(byPicture && arm.Hits[0].Point.X == 0f && arm.Hits[0].Point.Z == 50f && PickNear(arm.Hits[0].Point.Y, 8f)
                && PickNear(arm.Hits[0].Distance, UWPicker.Length(new UWVector3(-6f, 0f, 50f))) && air.Hits.Count == 0,
                "pick: a creature is met by its picture beside its box - at the picture's depth, its point the creature's own spot - and not where the picture is empty",
                PickText(arm) + (byPicture ? " point " + PlaceText(arm.Hits[0].Point) : string.Empty) + "; " + PickText(air));

            creature.ByPictureAlone = false;
            arm = PickAlong(eye, new UWVector3(-6f, 8f, 50f), s_pickLevelView, null, creature);

            WallThat(arm.Hits.Count == 0, "pick: only a creature whose picture is shown is met beside its box", PickText(arm));

            // A deck at height 20 over the sprite's tile: from above the deck the sprite under it is covered.
            PickDeck deck = new PickDeck { TileX = 0, TileZ = 1, PlaneY = 20f };
            UWVector3 above = new UWVector3(0f, 60f, 40f);
            UWVector3 aim = new UWVector3(-4f, 8f, 50f);
            UWPickResult covered = PickAlong(above, aim, s_pickLevelView, deck, sprite);
            UWPickResult open = PickAlong(above, aim, s_pickLevelView, null, sprite);
            UWPickResult fromBelow = PickAlong(new UWVector3(0f, 8f, 0f), aim, s_pickLevelView, deck, sprite);

            WallThat(covered.Hits.Count == 0 && open.Hits.Count == 1 && fromBelow.Hits.Count == 1,
                "pick: a sprite under a bridge's deck is covered from above the deck, and met from below it",
                PickText(covered) + "; without a deck " + PickText(open) + "; from below " + PickText(fromBelow));
        }

        // ------------------------------------------------- The short cuts

        /// <summary>
        /// THE SHORT CUTS CHANGE NO ANSWER: bodies thrown about a room by a fixed row of numbers - boxes of every size in
        /// poses turned about the upright, and meshes large enough for squares - and rays through them from all sides,
        /// each measured with the first look by the ball and the squares along the ray, and without both.
        /// </summary>
        private static void PickShortcutRules()
        {
            uint seed = 20261203u;

            float LfNext()
            {
                seed = (seed * 1664525u) + 1013904223u;

                return (seed >> 8) / 16777216f;
            }

            List<UWPickBody> bodies = new List<UWPickBody>();

            for (int at = 0; at < 240; at++)
            {
                double turn = LfNext() * Math.PI * 2.0;
                float sin = (float)Math.Sin(turn);
                float cos = (float)Math.Cos(turn);
                UWPickBody body = new UWPickBody
                {
                    Sequence = at,
                    Pose = new UWPickPose
                    {
                        Origin = new UWVector3((LfNext() * 800f) - 400f, (LfNext() * 200f) - 100f, (LfNext() * 800f) - 400f),
                        Right = new UWVector3(cos, 0f, -sin),
                        Up = new UWVector3(0f, 1f, 0f),
                        Forward = new UWVector3(sin, 0f, cos)
                    },
                    BoxCentre = new UWVector3((LfNext() * 20f) - 10f, LfNext() * 20f, (LfNext() * 20f) - 10f),
                    BoxSize = new UWVector3(1f + (LfNext() * 60f), 1f + (LfNext() * 60f), 1f + (LfNext() * 60f))
                };

                PickThing(body, at % 3 == 0 ? PickCoinId : PickBarrelId, at % 3 == 0, at % 7 == 0);
                bodies.Add(body);
            }

            // Four meshes of 12 by 12 squares of two triangles each, a rolling floor seen from above.
            for (int mesh = 0; mesh < 4; mesh++)
            {
                List<UWVector3> corners = new List<UWVector3>();
                List<int> triangles = new List<int>();

                for (int z = 0; z <= 12; z++)
                {
                    for (int x = 0; x <= 12; x++)
                        corners.Add(new UWVector3((x * 64f) - 384f, (LfNext() * 48f) - 160f - (mesh * 30f), (z * 64f) - 384f));
                }

                for (int z = 0; z < 12; z++)
                {
                    for (int x = 0; x < 12; x++)
                    {
                        int cornerIndex = (z * 13) + x;

                        triangles.AddRange(new[] { cornerIndex, cornerIndex + 13, cornerIndex + 14, cornerIndex, cornerIndex + 14, cornerIndex + 1 });
                    }
                }

                bodies.Add(new UWPickBody
                {
                    Sequence = 240 + mesh,
                    Pose = new UWPickPose
                    {
                        Origin = new UWVector3(mesh * 37f, 0f, mesh * -53f),
                        Right = new UWVector3(1f, 0f, 0f),
                        Up = new UWVector3(0f, 1f, 0f),
                        Forward = new UWVector3(0f, 0f, 1f)
                    },
                    Mesh = new UWPickMesh(corners, triangles)
                });
            }

            foreach (UWPickBody body in bodies)
                body.SettleBound();

            UWPicker withShortcuts = new UWPicker();
            UWPicker withoutShortcuts = new UWPicker { Shortcuts = false };
            int rays = 0;
            int hits = 0;
            int differ = 0;
            int passed = 0;

            for (int at = 0; at < 4000; at++)
            {
                UWVector3 eye = new UWVector3((LfNext() * 1200f) - 600f, (LfNext() * 400f) - 100f, (LfNext() * 1200f) - 600f);
                UWVector3 aim = new UWVector3((LfNext() * 800f) - 400f, (LfNext() * 300f) - 200f, (LfNext() * 800f) - 400f);
                UWVector3 direction = UWPicker.Normalized(aim - eye);
                float range = at % 5 == 0 ? 300f : 4000f;
                UWPickResult a = withShortcuts.Measure(bodies, eye, direction, range, default(UWPickView), null);
                UWPickResult b = withoutShortcuts.Measure(bodies, eye, direction, range, default(UWPickView), null);
                bool same = a.Hits.Count == b.Hits.Count && a.HasFrontmost == b.HasFrontmost && a.HasPickable == b.HasPickable
                    && (!a.HasFrontmost || a.FrontmostHit.Body == b.FrontmostHit.Body)
                    && (!a.HasPickable || a.PickableHit.Body == b.PickableHit.Body);

                for (int hit = 0; same && hit < a.Hits.Count; hit++)
                    same = a.Hits[hit].Body == b.Hits[hit].Body && a.Hits[hit].Distance == b.Hits[hit].Distance
                        && a.Hits[hit].Triangle == b.Hits[hit].Triangle;

                rays++;
                hits += b.Hits.Count;
                passed += bodies.Count - b.Hits.Count;

                if (!same)
                    differ++;
            }

            WallThat(differ == 0 && hits > rays,
                "pick: the short cuts change no answer - the first look by a body's ball and the squares along the ray against every body by its shape and every triangle ("
                + bodies.Count + " bodies, " + rays + " rays, " + hits + " hits)", differ + " rays differ");

            // The ball holds its body: a ray aimed at a box's far corner is not let go.
            UWPickBody corner = PickBox(0f, 0f, 100f, 40f, 0);

            corner.SettleBound();

            UWPickResult atCorner = new UWPicker().Measure(new[] { corner }, default(UWVector3), UWPicker.Normalized(new UWVector3(19.99f, 19.99f, 80f)), 4000f,
                default(UWPickView), null);

            WallThat(atCorner.Hits.Count == 1 && corner.BoundRadius > 34.6f && corner.BoundRadius < 35.3f,
                "pick: a body's ball reaches a little beyond its shape's corners (half diagonal 34.64, a thousandth and half a unit more)",
                "radius " + corner.BoundRadius.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", " + PickText(atCorner));
        }

        // ------------------------------------------------- The sweep over a level's own faces

        private static readonly float[] s_pickSweepPitches = { -40f, -15f, 5f, 30f };

        private static void PickSweepOf(string game, DataImport data, SortedDictionary<string, string> now)
        {
            int offset = FloorSliceOffset(data);
            int levels = 0;
            long rays = 0;
            long compared = 0;
            int squaresDiffer = 0;
            long openAir = 0;
            UWPicker picker = new UWPicker();

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.TileData == null)
                    continue;

                UWChunkGeometry[] chunks = UWLevelMeshBuilder.Build(data.Session.Game, level, offset);
                List<UWPickBody> bodies = new List<UWPickBody>();
                List<UWPickBody> plain = new List<UWPickBody>();

                foreach (UWChunkGeometry chunk in chunks)
                {
                    if (chunk == null || chunk.IsEmpty)
                        continue;

                    bodies.Add(new UWPickBody { Owner = chunk, Sequence = bodies.Count, Mesh = new UWPickMesh(chunk.Positions, chunk.Triangles) });
                    plain.Add(new UWPickBody { Owner = chunk, Sequence = plain.Count, Mesh = new UWPickMesh(chunk.Positions, chunk.Triangles, false) });
                }

                int levelRays = 0;
                int met = 0;
                string hash;

                using (MemoryStream bytes = new MemoryStream())
                using (BinaryWriter writer = new BinaryWriter(bytes))
                using (SHA256 sha = SHA256.Create())
                {
                    for (int z = 2; z < UWWorldScale.TilesPerAxis; z += 4)
                    {
                        for (int x = 2; x < UWWorldScale.TilesPerAxis; x += 4)
                        {
                            UWTile tile = level.GetTile(x, z);

                            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                                continue;

                            // Off the tile's middle, as the smoke step's eye: a diagonal tile's middle lies in its wall's plane.
                            UWVector3 eye = new UWVector3(UWUnits.TileCentreToWorldAxis(x) + 3.7f, tile.FloorHeight + 28f,
                                UWUnits.TileCentreToWorldAxis(z) + 1.9f);

                            for (int yaw = 0; yaw < 12; yaw++)
                            {
                                foreach (float pitch in s_pickSweepPitches)
                                {
                                    double yawRadians = ((yaw * 30.0) + 11.0) * Math.PI / 180.0;
                                    double pitchRadians = pitch * Math.PI / 180.0;
                                    UWVector3 direction = new UWVector3((float)(Math.Sin(yawRadians) * Math.Cos(pitchRadians)), (float)Math.Sin(pitchRadians),
                                        (float)(Math.Cos(yawRadians) * Math.Cos(pitchRadians)));
                                    UWPickResult result = picker.Measure(bodies, eye, direction, 4000f, default(UWPickView), null);

                                    levelRays++;

                                    if (result.HasFrontmost)
                                    {
                                        UWChunkGeometry chunk = (UWChunkGeometry)result.FrontmostHit.Body.Owner;

                                        met++;
                                        writer.Write(chunk.TriangleToTile[result.FrontmostHit.Triangle]);
                                        writer.Write((int)Math.Floor(result.FrontmostHit.Distance * 16f));
                                    }
                                    else
                                        writer.Write(-1);

                                    // The squares against every triangle, for every eighth ray.
                                    if (levelRays % 8 == 0)
                                    {
                                        UWPickResult all = picker.Measure(plain, eye, direction, 4000f, default(UWPickView), null);

                                        compared++;

                                        if (all.HasFrontmost != result.HasFrontmost || (all.HasFrontmost
                                            && (all.FrontmostHit.Distance != result.FrontmostHit.Distance
                                                || all.FrontmostHit.Body.Owner != result.FrontmostHit.Body.Owner)))
                                            squaresDiffer++;
                                    }
                                }
                            }
                        }
                    }

                    writer.Flush();
                    hash = Convert.ToHexString(sha.ComputeHash(bytes.ToArray())).Substring(0, 24);
                }

                levels++;
                rays += levelRays;
                openAir += levelRays - met;
                now[string.Format("{0} level {1:D2}", game, level.LevelNumber)] = levelRays + " rays, " + met + " meet a face, " + hash;
            }

            WallThat(squaresDiffer == 0 && compared > 0,
                "pick: " + game + ": a chunk's squares give what testing every triangle gives (" + levels + " levels, " + rays + " rays from open tiles, "
                + compared + " of them compared, " + openAir + " meet no face)",
                squaresDiffer + " differ");
        }
    }
}

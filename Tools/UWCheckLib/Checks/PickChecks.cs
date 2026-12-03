using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE POINTER'S PICK, IN THE CORE (cleanup plan 2, phase D2 step W10e, 2026-12-03): UWPicker runs its own ray
        /// against the bodies of what is drawn, where UWWorldPicker asked the engine's physics until then. Before the
        /// old picker went, the running game cast the same rays through both in every level of both games and compared
        /// the answers (smoke step 'pick, old against new'). Here the rules stand in numbers on bodies made by hand - a
        /// box is met where the ray enters it and not from inside, triangles from their front only, a logic volume is
        /// looked through, a model counts at its first crossed face, a sprite at a drawn pixel of its picture across the
        /// view, a creature beside its box by its picture, a deck covers what lies under it, the two readings - and a
        /// sweep of rays from the open tiles of every level against the level's own faces (UWLevelMeshBuilder's chunks)
        /// is pinned per level in Pins/pick.txt: the tile each ray meets and how far, to a sixteenth. The same sweep
        /// shows that a chunk's squares give what testing every triangle gives. Re-record with --only Pick --record when
        /// a change is meant.
        /// </summary>
        private static void fCheckPick(CheckContext pOContext)
        {
            Check.Group("Pick (the pointer's ray in the core: boxes, triangles, a model's faces, a sprite's pixels, the two readings; a sweep pinned per level)");

            fPickBodyRules();
            fPickSiftRules();
            fPickReadingRules();
            fPickSpriteRules();
            fPickShortcutRules();

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    UWGameSession.MakeCurrent(pOContext.Data.Session);
                    fPickSweepOf("uw1", pOContext.Data, lONow);
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    UWGameSession.MakeCurrent(lOUw2.Session);
                    fPickSweepOf("uw2", lOUw2, lONow);
                }
                else
                    Check.Pass("pick: uw2", "no second game here: skipped");

                fComparePins(pOContext, "pick.txt", "pick", lONow, lsKey => lsKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        // ------------------------------------------------- Bodies made by hand

        private static readonly UWVector3 msPickAhead = new UWVector3(0f, 0f, 1f);

        /// <summary>A camera looking level along +z: the view matrix's third row points back at it.</summary>
        private static readonly UWPickView msPickLevelView = new UWPickView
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

        private static UWPickBody fPickBox(float pfX, float pfY, float pfZ, float pfSize, int piSequence)
        {
            return new UWPickBody
            {
                Sequence = piSequence,
                Pose = new UWPickPose
                {
                    Origin = new UWVector3(pfX, pfY, pfZ),
                    Right = new UWVector3(1f, 0f, 0f),
                    Up = new UWVector3(0f, 1f, 0f),
                    Forward = new UWVector3(0f, 0f, 1f)
                },
                BoxSize = new UWVector3(pfSize, pfSize, pfSize)
            };
        }

        private static UWPickBody fPickThing(UWPickBody pOBody, int piObjectId, bool pbPickable = false, bool pbWalkedThrough = false)
        {
            pOBody.HasEntity = true;
            pOBody.HasObject = true;
            pOBody.ObjectId = piObjectId;
            pOBody.CanBePickedUp = pbPickable;
            pOBody.WalkedThrough = pbWalkedThrough;

            return pOBody;
        }

        private static UWPickResult fPickAlong(UWVector3 pOFrom, UWVector3 pOTowards, UWPickView pOView, IUWPickDecks pIDecks, params UWPickBody[] pOBodies)
        {
            return new UWPicker().Measure(pOBodies, pOFrom, UWPicker.Normalized(pOTowards - pOFrom), 4000f, pOView, pIDecks);
        }

        private static string fPickText(UWPickResult pOResult)
        {
            List<string> lsHits = new List<string>();

            foreach (UWPickHit lOHit in pOResult.Hits)
                lsHits.Add(lOHit.Kind + " #" + lOHit.Body.Sequence + " at " + lOHit.Distance.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));

            return lsHits.Count == 0 ? "nothing" : string.Join(", ", lsHits);
        }

        private static bool fPickNear(float pfA, float pfB)
        {
            return Math.Abs(pfA - pfB) < 0.001f;
        }

        private static void fPickBodyRules()
        {
            UWVector3 lOEye = default(UWVector3);

            // A box: met where the ray comes in, its side looking back along the ray.
            UWPickBody lOBox = fPickBox(0f, 0f, 10f, 2f, 0);
            bool lbMet = UWPicker.MeetBody(lOBox, lOEye, msPickAhead, 4000f, out UWPickHit lOHit);

            fWallThat(lbMet && lOHit.SurfaceDistance == 9f && lOHit.Point.Z == 9f && lOHit.Normal.Z == -1f && lOHit.Normal.X == 0f && lOHit.Triangle == -1,
                "pick: a box is met where the ray enters it, its side looking back along the ray",
                lbMet ? "at " + lOHit.SurfaceDistance + ", normal " + fPlaceText(lOHit.Normal) : "not met");

            fWallThat(!UWPicker.MeetBody(lOBox, new UWVector3(0f, 0f, 10f), msPickAhead, 4000f, out lOHit)
                && !UWPicker.MeetBody(lOBox, new UWVector3(0f, 0f, 9f), msPickAhead, 4000f, out lOHit),
                "pick: from inside a box nothing of it is met, nor from a point on its very side", "the eye in its middle, and on its near side");

            fWallThat(!UWPicker.MeetBody(lOBox, lOEye, msPickAhead, 8.5f, out lOHit) && UWPicker.MeetBody(lOBox, lOEye, msPickAhead, 9f, out lOHit),
                "pick: a box beyond the range is not met, one at its end is", "ranges 8.5 and 9 for a side at 9");

            fWallThat(!UWPicker.MeetBody(lOBox, lOEye, new UWVector3(0f, 0f, -1f), 4000f, out lOHit)
                && !UWPicker.MeetBody(lOBox, new UWVector3(1.5f, 0f, 0f), msPickAhead, 4000f, out lOHit),
                "pick: a box behind the eye or beside the ray is not met", "the ray turned away, and one 1.5 beside a box 2 wide");

            // The same box in a body turned a quarter: its own x points along the world's z.
            UWPickBody lOTurned = new UWPickBody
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

            lbMet = UWPicker.MeetBody(lOTurned, lOEye, msPickAhead, 4000f, out lOHit);

            fWallThat(lbMet && lOHit.SurfaceDistance == 9f && lOHit.Normal.Z == -1f
                && UWPicker.MeetBody(lOTurned, new UWVector3(-2.5f, 0f, 0f), msPickAhead, 4000f, out UWPickHit _)
                && !UWPicker.MeetBody(lOTurned, new UWVector3(-3.5f, 0f, 0f), msPickAhead, 4000f, out UWPickHit _),
                "pick: a turned body's box turns with it (2 deep along the ray, 6 wide across it)",
                lbMet ? "at " + lOHit.SurfaceDistance + ", normal " + fPlaceText(lOHit.Normal) : "not met");

            // Triangles: from their front only. A quad at z = 5 whose corners run clockwise seen from the eye.
            UWPickBody lOQuad = new UWPickBody
            {
                Mesh = new UWPickMesh(new List<UWVector3>
                {
                    new UWVector3(-1f, -1f, 5f), new UWVector3(-1f, 1f, 5f), new UWVector3(1f, 1f, 5f), new UWVector3(1f, -1f, 5f)
                }, new List<int> { 0, 1, 2, 0, 2, 3 })
            };

            lbMet = UWPicker.MeetBody(lOQuad, lOEye, msPickAhead, 4000f, out lOHit);

            fWallThat(lbMet && lOHit.SurfaceDistance == 5f && lOHit.Normal.Z == -1f && lOHit.Triangle >= 0
                && !UWPicker.MeetBody(lOQuad, new UWVector3(0f, 0f, 10f), new UWVector3(0f, 0f, -1f), 4000f, out UWPickHit _),
                "pick: triangles are met from their front, at the first crossing, and not from behind",
                lbMet ? "at " + lOHit.SurfaceDistance + ", triangle " + lOHit.Triangle + ", normal " + fPlaceText(lOHit.Normal) : "not met");

            // A door's leaf is closed all round: met from either broad side at its own depth.
            UWDoorShape lOLeaf = UWDoorGeometry.Leaf(16f, 0f, 52f);
            UWPickBody lODoor = new UWPickBody { Mesh = new UWPickMesh(lOLeaf.Positions, lOLeaf.Triangles) };
            bool lbFront = UWPicker.MeetBody(lODoor, new UWVector3(0f, 20f, -30f), msPickAhead, 4000f, out UWPickHit lOFront);
            bool lbBack = UWPicker.MeetBody(lODoor, new UWVector3(0f, 20f, 30f), new UWVector3(0f, 0f, -1f), 4000f, out UWPickHit lOBack);

            fWallThat(lbFront && lbBack && fPickNear(lOFront.SurfaceDistance, 30f - UWDoorGeometry.LeafHalfDepth) && fPickNear(lOBack.SurfaceDistance, 30f - UWDoorGeometry.LeafHalfDepth)
                && lOFront.Normal.Z == -1f && lOBack.Normal.Z == 1f,
                "pick: a door's leaf is met from either broad side, at its own depth",
                (lbFront ? lOFront.SurfaceDistance.ToString() : "not met") + " and " + (lbBack ? lOBack.SurfaceDistance.ToString() : "not met"));
        }

        /// <summary>What a body made by hand is drawn as.</summary>
        private sealed class PickDrawn : IUWPickDrawn
        {
            public UWPickMesh Model;

            public bool HasPicture;

            /// <summary>The quad from its point: 16 wide, 16 tall, standing on the point. Drawn in its left half only.</summary>
            public UWPickMesh PickModel => Model;

            public bool TryGetPictureBounds(out float pfMinX, out float pfMaxX, out float pfMinY, out float pfMaxY)
            {
                pfMinX = -8f;
                pfMaxX = 8f;
                pfMinY = 0f;
                pfMaxY = 16f;

                return HasPicture;
            }

            public bool TryGetPictureQuad(out float pfLeft, out float pfBottom, out float pfWidth, out float pfHeight)
            {
                pfLeft = -8f;
                pfBottom = 0f;
                pfWidth = 16f;
                pfHeight = 16f;

                return HasPicture;
            }

            public bool IsPictureOpaque(float pfAcross, float pfUp)
            {
                return pfAcross < 0.5f;
            }
        }

        private sealed class PickDeck : IUWPickDecks
        {
            public int TileX;

            public int TileZ;

            public float PlaneY;

            public bool TryGetDeck(UWVector3 pOWorld, out float pfPlaneY)
            {
                UWPicker.TileOf(pOWorld, out int liX, out int liZ);

                pfPlaneY = PlaneY;

                return liX == TileX && liZ == TileZ;
            }
        }

        private static void fPickSiftRules()
        {
            UWVector3 lOEye = default(UWVector3);

            // A logic volume is looked through: what stands behind it is the frontmost.
            UWPickBody lOVolume = fPickBox(0f, 0f, 10f, 4f, 0);

            lOVolume.WalkedThrough = true;

            UWPickBody lOBehind = fPickThing(fPickBox(0f, 0f, 30f, 4f, 1), PickBarrelId);
            UWPickResult lOResult = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOVolume, lOBehind);

            fWallThat(lOResult.Hits.Count == 1 && lOResult.HasFrontmost && lOResult.FrontmostHit.Body == lOBehind,
                "pick: a body one walks through that stands for nothing is looked through", fPickText(lOResult));

            // A model: its box is met at 80, its one drawn face stands at 100; beside the face nothing of it counts.
            UWPickBody lOModel = fPickThing(fPickBox(0f, 0f, 100f, 40f, 0), PickBarrelId);

            lOModel.EntityIsModel = true;
            lOModel.ByModelShape = true;
            lOModel.Drawn = new PickDrawn
            {
                Model = new UWPickMesh(new List<UWVector3> { new UWVector3(-5f, -5f, 0f), new UWVector3(5f, -5f, 0f), new UWVector3(0f, 5f, 0f) },
                    new List<int> { 0, 1, 2 })
            };

            lOResult = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOModel);

            UWPickResult lOBeside = fPickAlong(lOEye, new UWVector3(15f, 0f, 100f), msPickLevelView, null, lOModel);

            fWallThat(lOResult.Hits.Count == 1 && lOResult.Hits[0].Distance == 100f && lOResult.Hits[0].SurfaceDistance == 80f && lOBeside.Hits.Count == 0,
                "pick: a model counts where the ray first crosses a drawn face (either side of it), not at its box, and not beside its faces",
                fPickText(lOResult) + "; beside: " + fPickText(lOBeside));

            // A thing under a table: the table's box is nearer, its face farther - the thing is read first.
            UWPickBody lOUnder = fPickThing(fPickBox(0f, 0f, 90f, 4f, 1), PickCoinId, true);

            lOResult = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOModel, lOUnder);

            fWallThat(lOResult.Hits.Count == 2 && lOResult.Hits[0].Body == lOUnder && lOResult.HasPickable && lOResult.PickableHit.Body == lOUnder,
                "pick: what lies inside a model's box before its first face is read before the model", fPickText(lOResult));

            // Two bodies at one distance: the one that came into the world later is read first.
            UWPickBody lOLater = fPickThing(fPickBox(0f, 0f, 50f, 4f, 5), PickCoinId, true);
            UWPickBody lOEarlier = fPickThing(fPickBox(0f, 0f, 50f, 4f, 3), PickCoinId, true);

            lOResult = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOLater, lOEarlier);

            UWPickResult lOOtherWay = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOEarlier, lOLater);

            fWallThat(lOResult.Hits.Count == 2 && lOResult.Hits[0].Body == lOLater && lOResult.PickableHit.Body == lOLater
                && lOOtherWay.Hits.Count == 2 && lOOtherWay.Hits[0].Body == lOLater,
                "pick: of two things at one distance the one that came into the world later is read first, whatever order they are given in",
                fPickText(lOResult) + "; " + fPickText(lOOtherWay));

            // A thing and bare stone at one distance (a door's leaf and its frame where they meet): the thing first,
            // though the stone came later.
            UWPickBody lOStone = fPickBox(0f, 0f, 50f, 4f, 9);

            lOStone.HasEntity = true;
            lOResult = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOStone, lOEarlier);

            // The stone a hair nearer (its side at 47.995, the thing's at 48), and clearly nearer (at 47.9).
            UWPickBody lOHairNearer = fPickBox(0f, 0f, 50f, 4.01f, 9);
            UWPickBody lONearer = fPickBox(0f, 0f, 50f, 4.2f, 9);

            lOHairNearer.HasEntity = true;
            lONearer.HasEntity = true;

            UWPickResult lOHair = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOHairNearer, lOEarlier, lOLater);
            UWPickResult lOClear = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lONearer, lOEarlier);

            fWallThat(lOResult.Hits.Count == 2 && lOResult.Hits[0].Body == lOEarlier && lOResult.Hits[1].Body == lOStone
                && lOResult.FrontmostHit.Body == lOEarlier
                && lOHair.Hits.Count == 3 && lOHair.Hits[0].Body == lOLater && lOHair.Hits[1].Body == lOEarlier && lOHair.Hits[2].Body == lOHairNearer
                && lOClear.Hits.Count == 2 && lOClear.Hits[0].Body == lONearer && !lOClear.HasPickable,
                "pick: a thing is read before bare stone (a frame, a wall) at its distance or within a hundredth of a unit before it, not before stone clearly nearer",
                fPickText(lOResult) + "; " + fPickText(lOHair) + "; " + fPickText(lOClear));

            // Switched off: not met.
            lOLater.Enabled = false;
            lOEarlier.Enabled = false;
            lOResult = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOLater, lOEarlier);

            fWallThat(lOResult.Hits.Count == 0 && !lOResult.HasFrontmost, "pick: a body switched off (a thing in flight) is not met", fPickText(lOResult));
        }

        private static void fPickReadingRules()
        {
            UWVector3 lOEye = default(UWVector3);

            // What a body is.
            UWPickBody lOWall = fPickBox(0f, 0f, 60f, 4f, 9);
            UWPickBody lOFrame = fPickBox(0f, 0f, 60f, 4f, 9);

            lOFrame.HasEntity = true;

            UWPickBody lODoor = fPickThing(fPickBox(0f, 0f, 60f, 4f, 9), 0x140);

            lODoor.IsDoor = true;

            string lsKinds = UWPicker.Classify(lOWall) + " " + UWPicker.Classify(lOFrame) + " " + UWPicker.Classify(lODoor) + " "
                + UWPicker.Classify(fPickThing(fPickBox(0f, 0f, 0f, 1f, 0), PickGoblinId)) + " "
                + UWPicker.Classify(fPickThing(fPickBox(0f, 0f, 0f, 1f, 0), UWObjectIds.Bridge)) + " "
                + UWPicker.Classify(fPickThing(fPickBox(0f, 0f, 0f, 1f, 0), PickCoinId, true)) + " "
                + UWPicker.Classify(fPickThing(fPickBox(0f, 0f, 0f, 1f, 0), PickSparksId)) + " "
                + UWPicker.Classify(fPickThing(fPickBox(0f, 0f, 0f, 1f, 0), UWObjectMechanics.FountainWaterObjectId)) + " "
                + UWPicker.Classify(fPickThing(fPickBox(0f, 0f, 0f, 1f, 0), UWSilverTreeRules.TreeObjectId)) + " "
                + UWPicker.Classify(fPickThing(fPickBox(0f, 0f, 0f, 1f, 0), PickBarrelId)) + " "
                + UWPicker.Classify(fPickThing(fPickBox(0f, 0f, 0f, 1f, 0), PickBarrelId, false, true));

            Check.Str("pick: what a body is - a wall's faces, a frame, a door, a creature, a bridge, a thing to take, an effect, the fountain's water, the silver tree, a solid thing, a thing walked over",
                lsKinds, "Geometry Geometry Door Creature Bridge Pickable PassThroughEffect AnimatedSolid AnimatedSolid Solid WalkOver");

            // Frontmost: an effect is looked past for a thing behind it, not for a wall.
            UWPickBody lOSparks = fPickThing(fPickBox(0f, 0f, 10f, 4f, 0), PickSparksId);
            UWPickBody lOGoblin = fPickThing(fPickBox(0f, 0f, 30f, 4f, 1), PickGoblinId);
            UWPickResult lOPastEffect = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOSparks, lOGoblin, lOWall);
            UWPickResult lOAtEffect = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOSparks, lOWall);

            fWallThat(lOPastEffect.HasFrontmost && lOPastEffect.FrontmostHit.Body == lOGoblin && lOAtEffect.HasFrontmost && lOAtEffect.FrontmostHit.Body == lOSparks,
                "pick: the frontmost looks past an effect at a creature behind it, and takes the effect when only a wall follows",
                fPickText(lOPastEffect) + "; " + fPickText(lOAtEffect));

            // Pickable: a thing walked over and an effect do not stop the search, a solid thing, a creature and a wall do.
            UWPickBody lOBones = fPickThing(fPickBox(0f, 0f, 20f, 4f, 2), PickBarrelId, false, true);
            UWPickBody lOCoin = fPickThing(fPickBox(0f, 0f, 40f, 4f, 3), PickCoinId, true);
            UWPickBody lOBarrel = fPickThing(fPickBox(0f, 0f, 20f, 4f, 4), PickBarrelId);
            UWPickResult lOThrough = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOSparks, lOBones, lOCoin);
            UWPickResult lOStoppedBySolid = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOBarrel, lOCoin);
            UWPickResult lOStoppedByCreature = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOGoblin, lOCoin);

            lOWall.Pose.Origin = new UWVector3(0f, 0f, 20f);

            UWPickResult lOStoppedByWall = fPickAlong(lOEye, msPickAhead, msPickLevelView, null, lOWall, lOCoin);

            fWallThat(lOThrough.HasPickable && lOThrough.PickableHit.Body == lOCoin && !lOStoppedBySolid.HasPickable && !lOStoppedByCreature.HasPickable
                && !lOStoppedByWall.HasPickable,
                "pick: the taking reaches past an effect and a thing walked over, not through a solid thing, a creature or a wall",
                fPickText(lOThrough) + "; " + fPickText(lOStoppedBySolid) + "; " + fPickText(lOStoppedByCreature) + "; " + fPickText(lOStoppedByWall));
        }

        private static void fPickSpriteRules()
        {
            // The sprite's frame: level view, and a view pitched 45 degrees down (its lean held at the original's bound).
            bool lbLevel = UWPicker.TryGetSpriteFrame(msPickLevelView, out UWVector3 lOBack, out UWVector3 lORight, out UWVector3 lOUp, out float lfScale);

            fWallThat(lbLevel && lOBack.Z == -1f && lORight.X == 1f && lOUp.Y == 1f && lfScale == 1f,
                "pick: in a level view a sprite stands upright across the view at its full height",
                "back " + fPlaceText(lOBack) + ", right " + fPlaceText(lORight) + ", up " + fPlaceText(lOUp) + ", height " + lfScale);

            float lfHalf = 0.70710678f;
            UWPickView lODown = new UWPickView
            {
                HasCamera = true,
                ToCamera = new UWVector3(0f, lfHalf, -lfHalf),
                UpY = lfHalf,
                Ahead = new UWVector3(0f, -lfHalf, lfHalf)
            };

            UWPicker.TryGetSpriteFrame(lODown, out lOBack, out lORight, out lOUp, out lfScale);

            fWallThat(lOUp.Y == UWPicker.SpriteHeightFloor && fPickNear(UWPicker.Length(new UWVector3(lOUp.X, 0f, lOUp.Z)), UWPicker.SpriteLeanLimit)
                && lfScale == UWPicker.SpriteHeightFloor && lORight.X == 1f,
                "pick: looking down 45 degrees a sprite leans no further than 22.5 degrees and keeps cos 22.5 of its height",
                "up " + fPlaceText(lOUp) + ", height " + lfScale);

            fWallThat(!UWPicker.TryGetSpriteFrame(default(UWPickView), out lOBack, out lORight, out lOUp, out lfScale),
                "pick: without a camera no sprite's pixels are asked", "no frame");

            // A sprite 16 wide on its point at z 50, drawn in its left half only; its box 16 all round.
            UWVector3 lOEye = new UWVector3(0f, 8f, 0f);
            UWPickBody lOSprite = fPickThing(fPickBox(0f, 0f, 50f, 16f, 0), PickCoinId, true);

            lOSprite.BoxCentre = new UWVector3(0f, 8f, 0f);
            lOSprite.Drawn = new PickDrawn { HasPicture = true };

            UWPickResult lODrawn = fPickAlong(lOEye, new UWVector3(-4f, 8f, 50f), msPickLevelView, null, lOSprite);
            UWPickResult lOEmpty = fPickAlong(lOEye, new UWVector3(4f, 8f, 50f), msPickLevelView, null, lOSprite);
            UWPickResult lONoCamera = fPickAlong(lOEye, new UWVector3(4f, 8f, 50f), default(UWPickView), null, lOSprite);

            fWallThat(lODrawn.Hits.Count == 1 && lOEmpty.Hits.Count == 0 && lONoCamera.Hits.Count == 1,
                "pick: a sprite counts where the ray meets a drawn pixel of its picture, not at an empty one of its box (by its box alone without a camera)",
                fPickText(lODrawn) + "; " + fPickText(lOEmpty) + "; " + fPickText(lONoCamera));

            // A creature: its box 4 wide, its picture 16 - beside the box it is met by its picture alone, at the picture's depth.
            UWPickBody lOCreature = fPickThing(fPickBox(0f, 0f, 50f, 4f, 0), PickGoblinId);

            lOCreature.BoxCentre = new UWVector3(0f, 8f, 0f);
            lOCreature.BoxSize = new UWVector3(4f, 16f, 4f);
            lOCreature.Drawn = new PickDrawn { HasPicture = true };
            lOCreature.ByPictureAlone = true;

            UWPickResult lOArm = fPickAlong(lOEye, new UWVector3(-6f, 8f, 50f), msPickLevelView, null, lOCreature);
            UWPickResult lOAir = fPickAlong(lOEye, new UWVector3(6f, 8f, 50f), msPickLevelView, null, lOCreature);
            bool lbByPicture = lOArm.Hits.Count == 1 && lOArm.Hits[0].ByPicture && lOArm.Hits[0].Kind == UWPickKind.Creature;

            fWallThat(lbByPicture && lOArm.Hits[0].Point.X == 0f && lOArm.Hits[0].Point.Z == 50f && fPickNear(lOArm.Hits[0].Point.Y, 8f)
                && fPickNear(lOArm.Hits[0].Distance, UWPicker.Length(new UWVector3(-6f, 0f, 50f))) && lOAir.Hits.Count == 0,
                "pick: a creature is met by its picture beside its box - at the picture's depth, its point the creature's own spot - and not where the picture is empty",
                fPickText(lOArm) + (lbByPicture ? " point " + fPlaceText(lOArm.Hits[0].Point) : string.Empty) + "; " + fPickText(lOAir));

            lOCreature.ByPictureAlone = false;
            lOArm = fPickAlong(lOEye, new UWVector3(-6f, 8f, 50f), msPickLevelView, null, lOCreature);

            fWallThat(lOArm.Hits.Count == 0, "pick: only a creature whose picture is shown is met beside its box", fPickText(lOArm));

            // A deck at height 20 over the sprite's tile: from above the deck the sprite under it is covered.
            PickDeck lODeck = new PickDeck { TileX = 0, TileZ = 1, PlaneY = 20f };
            UWVector3 lOAbove = new UWVector3(0f, 60f, 40f);
            UWVector3 lOAim = new UWVector3(-4f, 8f, 50f);
            UWPickResult lOCovered = fPickAlong(lOAbove, lOAim, msPickLevelView, lODeck, lOSprite);
            UWPickResult lOOpen = fPickAlong(lOAbove, lOAim, msPickLevelView, null, lOSprite);
            UWPickResult lOFromBelow = fPickAlong(new UWVector3(0f, 8f, 0f), lOAim, msPickLevelView, lODeck, lOSprite);

            fWallThat(lOCovered.Hits.Count == 0 && lOOpen.Hits.Count == 1 && lOFromBelow.Hits.Count == 1,
                "pick: a sprite under a bridge's deck is covered from above the deck, and met from below it",
                fPickText(lOCovered) + "; without a deck " + fPickText(lOOpen) + "; from below " + fPickText(lOFromBelow));
        }

        // ------------------------------------------------- The short cuts

        /// <summary>
        /// THE SHORT CUTS CHANGE NO ANSWER: bodies thrown about a room by a fixed row of numbers - boxes of every size in
        /// poses turned about the upright, and meshes large enough for squares - and rays through them from all sides,
        /// each measured with the first look by the ball and the squares along the ray, and without both.
        /// </summary>
        private static void fPickShortcutRules()
        {
            uint liSeed = 20261203u;

            float lfNext()
            {
                liSeed = (liSeed * 1664525u) + 1013904223u;

                return (liSeed >> 8) / 16777216f;
            }

            List<UWPickBody> lOBodies = new List<UWPickBody>();

            for (int liAt = 0; liAt < 240; liAt++)
            {
                double ldTurn = lfNext() * Math.PI * 2.0;
                float lfSin = (float)Math.Sin(ldTurn);
                float lfCos = (float)Math.Cos(ldTurn);
                UWPickBody lOBody = new UWPickBody
                {
                    Sequence = liAt,
                    Pose = new UWPickPose
                    {
                        Origin = new UWVector3((lfNext() * 800f) - 400f, (lfNext() * 200f) - 100f, (lfNext() * 800f) - 400f),
                        Right = new UWVector3(lfCos, 0f, -lfSin),
                        Up = new UWVector3(0f, 1f, 0f),
                        Forward = new UWVector3(lfSin, 0f, lfCos)
                    },
                    BoxCentre = new UWVector3((lfNext() * 20f) - 10f, lfNext() * 20f, (lfNext() * 20f) - 10f),
                    BoxSize = new UWVector3(1f + (lfNext() * 60f), 1f + (lfNext() * 60f), 1f + (lfNext() * 60f))
                };

                fPickThing(lOBody, liAt % 3 == 0 ? PickCoinId : PickBarrelId, liAt % 3 == 0, liAt % 7 == 0);
                lOBodies.Add(lOBody);
            }

            // Four meshes of 12 by 12 squares of two triangles each, a rolling floor seen from above.
            for (int liMesh = 0; liMesh < 4; liMesh++)
            {
                List<UWVector3> lOCorners = new List<UWVector3>();
                List<int> liTriangles = new List<int>();

                for (int liZ = 0; liZ <= 12; liZ++)
                {
                    for (int liX = 0; liX <= 12; liX++)
                        lOCorners.Add(new UWVector3((liX * 64f) - 384f, (lfNext() * 48f) - 160f - (liMesh * 30f), (liZ * 64f) - 384f));
                }

                for (int liZ = 0; liZ < 12; liZ++)
                {
                    for (int liX = 0; liX < 12; liX++)
                    {
                        int liCorner = (liZ * 13) + liX;

                        liTriangles.AddRange(new[] { liCorner, liCorner + 13, liCorner + 14, liCorner, liCorner + 14, liCorner + 1 });
                    }
                }

                lOBodies.Add(new UWPickBody
                {
                    Sequence = 240 + liMesh,
                    Pose = new UWPickPose
                    {
                        Origin = new UWVector3(liMesh * 37f, 0f, liMesh * -53f),
                        Right = new UWVector3(1f, 0f, 0f),
                        Up = new UWVector3(0f, 1f, 0f),
                        Forward = new UWVector3(0f, 0f, 1f)
                    },
                    Mesh = new UWPickMesh(lOCorners, liTriangles)
                });
            }

            foreach (UWPickBody lOBody in lOBodies)
                lOBody.SettleBound();

            UWPicker lOShort = new UWPicker();
            UWPicker lOLong = new UWPicker { Shortcuts = false };
            int liRays = 0;
            int liHits = 0;
            int liDiffer = 0;
            int liPassed = 0;

            for (int liAt = 0; liAt < 4000; liAt++)
            {
                UWVector3 lOEye = new UWVector3((lfNext() * 1200f) - 600f, (lfNext() * 400f) - 100f, (lfNext() * 1200f) - 600f);
                UWVector3 lOAim = new UWVector3((lfNext() * 800f) - 400f, (lfNext() * 300f) - 200f, (lfNext() * 800f) - 400f);
                UWVector3 lODirection = UWPicker.Normalized(lOAim - lOEye);
                float lfRange = liAt % 5 == 0 ? 300f : 4000f;
                UWPickResult lOA = lOShort.Measure(lOBodies, lOEye, lODirection, lfRange, default(UWPickView), null);
                UWPickResult lOB = lOLong.Measure(lOBodies, lOEye, lODirection, lfRange, default(UWPickView), null);
                bool lbSame = lOA.Hits.Count == lOB.Hits.Count && lOA.HasFrontmost == lOB.HasFrontmost && lOA.HasPickable == lOB.HasPickable
                    && (!lOA.HasFrontmost || lOA.FrontmostHit.Body == lOB.FrontmostHit.Body)
                    && (!lOA.HasPickable || lOA.PickableHit.Body == lOB.PickableHit.Body);

                for (int liHit = 0; lbSame && liHit < lOA.Hits.Count; liHit++)
                    lbSame = lOA.Hits[liHit].Body == lOB.Hits[liHit].Body && lOA.Hits[liHit].Distance == lOB.Hits[liHit].Distance
                        && lOA.Hits[liHit].Triangle == lOB.Hits[liHit].Triangle;

                liRays++;
                liHits += lOB.Hits.Count;
                liPassed += lOBodies.Count - lOB.Hits.Count;

                if (!lbSame)
                    liDiffer++;
            }

            fWallThat(liDiffer == 0 && liHits > liRays,
                "pick: the short cuts change no answer - the first look by a body's ball and the squares along the ray against every body by its shape and every triangle ("
                + lOBodies.Count + " bodies, " + liRays + " rays, " + liHits + " hits)", liDiffer + " rays differ");

            // The ball holds its body: a ray aimed at a box's far corner is not let go.
            UWPickBody lOCorner = fPickBox(0f, 0f, 100f, 40f, 0);

            lOCorner.SettleBound();

            UWPickResult lOAtCorner = new UWPicker().Measure(new[] { lOCorner }, default(UWVector3), UWPicker.Normalized(new UWVector3(19.99f, 19.99f, 80f)), 4000f,
                default(UWPickView), null);

            fWallThat(lOAtCorner.Hits.Count == 1 && lOCorner.BoundRadius > 34.6f && lOCorner.BoundRadius < 35.3f,
                "pick: a body's ball reaches a little beyond its shape's corners (half diagonal 34.64, a thousandth and half a unit more)",
                "radius " + lOCorner.BoundRadius.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", " + fPickText(lOAtCorner));
        }

        // ------------------------------------------------- The sweep over a level's own faces

        private static readonly float[] msPickSweepPitches = { -40f, -15f, 5f, 30f };

        private static void fPickSweepOf(string psGame, DataImport pOData, SortedDictionary<string, string> pONow)
        {
            int liOffset = fFloorSliceOffset(pOData);
            int liLevels = 0;
            long liRays = 0;
            long liCompared = 0;
            int liSquaresDiffer = 0;
            long liOpenAir = 0;
            UWPicker lOPicker = new UWPicker();

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null || lOLevel.TileData == null)
                    continue;

                UWChunkGeometry[] lOChunks = UWLevelMeshBuilder.Build(lOLevel, liOffset);
                List<UWPickBody> lOBodies = new List<UWPickBody>();
                List<UWPickBody> lOPlain = new List<UWPickBody>();

                foreach (UWChunkGeometry lOChunk in lOChunks)
                {
                    if (lOChunk == null || lOChunk.IsEmpty)
                        continue;

                    lOBodies.Add(new UWPickBody { Owner = lOChunk, Sequence = lOBodies.Count, Mesh = new UWPickMesh(lOChunk.Positions, lOChunk.Triangles) });
                    lOPlain.Add(new UWPickBody { Owner = lOChunk, Sequence = lOPlain.Count, Mesh = new UWPickMesh(lOChunk.Positions, lOChunk.Triangles, false) });
                }

                int liLevelRays = 0;
                int liMet = 0;
                string lsHash;

                using (MemoryStream lOBytes = new MemoryStream())
                using (BinaryWriter lOOut = new BinaryWriter(lOBytes))
                using (SHA256 lOHash = SHA256.Create())
                {
                    for (int liZ = 2; liZ < UWWorldScale.TilesPerAxis; liZ += 4)
                    {
                        for (int liX = 2; liX < UWWorldScale.TilesPerAxis; liX += 4)
                        {
                            UWTile lOTile = lOLevel.GetTile(liX, liZ);

                            if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
                                continue;

                            // Off the tile's middle, as the smoke step's eye: a diagonal tile's middle lies in its wall's plane.
                            UWVector3 lOEye = new UWVector3(UWUnits.TileCentreToWorldAxis(liX) + 3.7f, lOTile.FloorHeight + 28f,
                                UWUnits.TileCentreToWorldAxis(liZ) + 1.9f);

                            for (int liYaw = 0; liYaw < 12; liYaw++)
                            {
                                foreach (float lfPitch in msPickSweepPitches)
                                {
                                    double ldYaw = ((liYaw * 30.0) + 11.0) * Math.PI / 180.0;
                                    double ldPitch = lfPitch * Math.PI / 180.0;
                                    UWVector3 lODirection = new UWVector3((float)(Math.Sin(ldYaw) * Math.Cos(ldPitch)), (float)Math.Sin(ldPitch),
                                        (float)(Math.Cos(ldYaw) * Math.Cos(ldPitch)));
                                    UWPickResult lOResult = lOPicker.Measure(lOBodies, lOEye, lODirection, 4000f, default(UWPickView), null);

                                    liLevelRays++;

                                    if (lOResult.HasFrontmost)
                                    {
                                        UWChunkGeometry lOChunk = (UWChunkGeometry)lOResult.FrontmostHit.Body.Owner;

                                        liMet++;
                                        lOOut.Write(lOChunk.TriangleToTile[lOResult.FrontmostHit.Triangle]);
                                        lOOut.Write((int)Math.Floor(lOResult.FrontmostHit.Distance * 16f));
                                    }
                                    else
                                        lOOut.Write(-1);

                                    // The squares against every triangle, for every eighth ray.
                                    if (liLevelRays % 8 == 0)
                                    {
                                        UWPickResult lOAll = lOPicker.Measure(lOPlain, lOEye, lODirection, 4000f, default(UWPickView), null);

                                        liCompared++;

                                        if (lOAll.HasFrontmost != lOResult.HasFrontmost || (lOAll.HasFrontmost
                                            && (lOAll.FrontmostHit.Distance != lOResult.FrontmostHit.Distance
                                                || lOAll.FrontmostHit.Body.Owner != lOResult.FrontmostHit.Body.Owner)))
                                            liSquaresDiffer++;
                                    }
                                }
                            }
                        }
                    }

                    lOOut.Flush();
                    lsHash = Convert.ToHexString(lOHash.ComputeHash(lOBytes.ToArray())).Substring(0, 24);
                }

                liLevels++;
                liRays += liLevelRays;
                liOpenAir += liLevelRays - liMet;
                pONow[string.Format("{0} level {1:D2}", psGame, lOLevel.LevelNumber)] = liLevelRays + " rays, " + liMet + " meet a face, " + lsHash;
            }

            fWallThat(liSquaresDiffer == 0 && liCompared > 0,
                "pick: " + psGame + ": a chunk's squares give what testing every triangle gives (" + liLevels + " levels, " + liRays + " rays from open tiles, "
                + liCompared + " of them compared, " + liOpenAir + " meet no face)",
                liSquaresDiffer + " differ");
        }
    }
}

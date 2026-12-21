using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S HAND IN THE WORLD (cleanup plan 2, phase G step G-f3e-1, 2026-12-19; D159 to D163): taking a thing and
    /// putting the pointer's thing down or throwing it, one core path for both games (UWSessionHand) on a real level of each
    /// game. Put down in front where it fits, taken back onto the pointer and into the pack; too far; a stack's count asked
    /// through the seat, answered with a part and cancelled; too heavy; no room at a wall with the game's line and sound; a
    /// throw from high in the window; a lit light put out; the first game's moonstone noted; the second game's guarded book.
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>The seat: lines and sounds written down, the count asked when Asks.</summary>
        private sealed class RecordingHandScene : IUWHandScene
        {
            public readonly List<string> Log = new List<string>();

            public bool Asks;

            public void Say(int piGeneralString) => Log.Add("say " + piGeneralString);

            public void SayLine(string psLine) => Log.Add("line");

            public void PlaySound(int piEffect, int piVolume) => Log.Add("sound " + piEffect + " " + piVolume);

            public bool AskCount(UWObject pOThing, int piMaximum)
            {
                Log.Add("ask " + piMaximum);

                return Asks;
            }

            public IUWTrapHosts TrapHosts => null;

            public object Shooter => null;
        }

        private const int HandCoinId = 0xA0;

        private const int HandLitLightId = UWObjectIds.FirstUnlitLight + UWObjectIds.LitLightOffset;

        /// <summary>The view window's bottom middle (a drop) and a row high in it (a throw).</summary>
        private const int HandDropX = 86;

        private const int HandThrowY = 0x60;

        private static void fCheckSessionHand(CheckContext pOContext)
        {
            Check.Group("Session hand (G-f3e-1: take and drop, one core path for both games)");

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                    fCheckHandOfGame(new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1));
                else
                    Check.Pass("session hand: the first game", "no data here: skipped");

                if (pOContext.Uw2DataPath != null)
                    fCheckHandOfGame(new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2));
                else
                    Check.Pass("session hand: the second game", "no second game here: skipped");
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static void fCheckHandOfGame(DataImport pOData)
        {
            IUWGameProfile lOGame = pOData.GameData.Profile;
            bool lbUw2 = lOGame.Game == UWGame.Uw2;
            string lsGame = lbUw2 ? "UW2" : "UW1";
            UWLevel lOLevel = pOData.Levels[0];
            // The data's session, as in the game: the first game's carrying limit reads it (UWInventoryVariantUw1.CarryLimit).
            UWGameSession lOSession = pOData.Session ?? new UWGameSession(pOData.GameData, 0x4A2);
            UWSessionPlayer lOPlayer = lOSession.PlayerState;
            UWSessionWorld lOWorld = lOSession.World;
            UWSessionHand lOHand = lOSession.Hand;
            RecordingHandScene lOScene = new RecordingHandScene();

            UWGameSession.MakeCurrent(lOSession);
            lOWorld.Actors.BuildFrom(lOLevel, pOData.ObjectClassProperties, pOData.CommonObjectProperties, lOGame.Game,
                fActorWorld(pOData, lOLevel), lOSession);
            lOWorld.EnterLevel(0, lOLevel, pOData);
            lOWorld.MakeMotion(lOSession, pOData);
            lOWorld.Bodies.MakeAllFor(lOLevel, pOData.CommonObjectProperties);
            lOWorld.IsLevelBuilt = true;
            lOPlayer.MakeMotion(lOWorld.Motion, pOData.CommonObjectProperties);

            UWPlayerData.NewCharacter lONew = new UWPlayerData.NewCharacter
            {
                Name = "Selfcheck", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 10, Dexterity = 18, Intelligence = 16,
                Attack = 9, Defense = 7, MaxVitality = 35, MaxMana = 4, Skills = new int[UWPlayerData.SkillCount]
            };

            if (lbUw2)
            {
                lOPlayer.Record.Replace(UWPlayerRecordUw2.NewCharacter(lONew));
                lOPlayer.BeginSecondGame(pOData);
            }
            else
            {
                lOPlayer.Record.TakeFirstGame(UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(lONew)));
                lOPlayer.BeginFirstGame(pOData).Initialise(pOData, UWPlayerVitals.StartValues.Default, lOPlayer.Record.CharacterUw1);
            }

            UWInventoryModel lOInventory = lOPlayer.MakeInventory(() => pOData, () => lOLevel);
            IUWHandVariant lIHand = lOGame.Hand;

            // A ROOM: four rows of three open, flat, dry tiles northwards; A WALL: an open tile with a solid one north.
            bool lbRoom = fFindHandRoom(lOWorld, lOLevel, out int liRoomX, out int liRoomY);
            bool lbWall = fFindHandWall(lOWorld, lOLevel, out int liWallX, out int liWallY);

            Check.Bool("session hand " + lsGame + ": a room and a wall on level 1", lbRoom && lbWall, true);

            if (!lbRoom || !lbWall)
                return;

            fStandHand(lOPlayer, liRoomX, liRoomY);

            // WITHOUT A SEAT the rules run: put down, taken back whole.
            UWObject lOThing = new UWObject((ushort)HandCoinId) { Quality = 0x28 };

            lOInventory.PickUpToCursor(lOThing);

            UWDropOutcome leSeatless = lOHand.DropOrThrow(HandDropX, 0);
            bool lbInTile = fLiesInWorld(lOLevel, lOThing);
            UWTakeOutcome leBack = lOHand.Take(lOThing, UWSessionHand.AskCount, UWTakeDestination.Pointer);

            Check.Str("session hand " + lsGame + ": without a seat a thing is put down in front (in its tile's list, the pointer "
                + "empty) and taken back onto the pointer", leSeatless + " " + lbInTile + " " + (lOThing.TileY > liRoomY) + " | "
                + leBack + " " + ReferenceEquals(lOInventory.CursorItem, lOThing) + " " + fLiesInWorld(lOLevel, lOThing),
                "Dropped True True | Taken True False");

            lOHand.UseScene(lOScene);

            // INTO THE PACK.
            lOHand.DropOrThrow(HandDropX, 0);

            UWTakeOutcome leToPack = lOHand.Take(lOThing, UWSessionHand.WholeStack, UWTakeDestination.Pack);

            Check.Str("session hand " + lsGame + ": taken into the pack, the pointer stays empty",
                leToPack + " " + (lOInventory.CursorItem == null) + " " + (lOInventory.FindCarried(pOItem => ReferenceEquals(pOItem, lOThing)) != null)
                + " " + fLiesInWorld(lOLevel, lOThing), "Taken True True False");

            // TOO FAR: a stack put down, the player gone to the wall's tile.
            UWObject lOStack = new UWObject((ushort)HandCoinId) { Quality = 0x28, HasQuantity = true, Quantity = 5 };

            lOInventory.PickUpToCursor(lOStack);
            lOHand.DropOrThrow(HandDropX, 0);
            fStandHand(lOPlayer, liWallX, liWallY);
            lOScene.Log.Clear();

            UWTakeOutcome leFar = lOHand.Take(lOStack, UWSessionHand.AskCount, UWTakeDestination.Pointer);

            Check.Str("session hand " + lsGame + ": too far to take, the game's line, nothing asked", leFar + " [" + string.Join(", ", lOScene.Log) + "]",
                "Refused [say " + lOGame.Objects.TooFarToTakeString + "]");

            // A STACK: asked through the seat; a part taken, the rest lies there; asked again and cancelled.
            fStandHand(lOPlayer, liRoomX, liRoomY);
            lOScene.Log.Clear();
            lOScene.Asks = true;

            UWTakeOutcome leAsked = lOHand.Take(lOStack, UWSessionHand.AskCount, UWTakeDestination.Pointer);
            bool lbAsking = lOHand.IsAskingCount && ReferenceEquals(lOHand.AskedThing, lOStack);
            UWTakeOutcome lePart = lOHand.AnswerCount(2);
            UWObject lOPart = lOInventory.CursorItem;

            Check.Str("session hand " + lsGame + ": a stack's count asked (" + string.Join(", ", lOScene.Log) + "), two taken onto "
                + "the pointer, three lie there", leAsked + " " + lbAsking + " " + lePart + " " + (lOPart != null ? lOPart.Quantity : -1) + " "
                + lOStack.Quantity + " " + fLiesInWorld(lOLevel, lOStack) + " " + lOHand.IsAskingCount, "Asked True Taken 2 3 True False");

            lOInventory.TakeCursorItem();

            UWTakeOutcome leAskedAgain = lOHand.Take(lOStack, UWSessionHand.AskCount, UWTakeDestination.Pointer);
            UWTakeOutcome leCancelled = lOHand.AnswerCount(0);

            Check.Str("session hand " + lsGame + ": asked again and cancelled, nothing taken", leAskedAgain + " " + leCancelled + " "
                + (lOInventory.CursorItem == null) + " " + lOStack.Quantity + " " + fLiesInWorld(lOLevel, lOStack), "Asked Refused True 3 True");

            lOScene.Asks = false;

            // TOO HEAVY: a heap of coins beyond the character's strength (a count, below the special link's 512).
            UWObject lOHeap = new UWObject((ushort)HandCoinId) { Quality = 0x28, HasQuantity = true, Quantity = 500 };

            lOInventory.PickUpToCursor(lOHeap);
            lOHand.DropOrThrow(HandDropX, 0);
            lOScene.Log.Clear();

            bool lbCarries = lOInventory.CanCarry(lOHeap, 500);
            UWTakeOutcome leHeavy = lOHand.Take(lOHeap, UWSessionHand.WholeStack, UWTakeDestination.Pointer);

            Check.Str("session hand " + lsGame + ": a heap too heavy (" + lbCarries + "), the game's line, it stays",
                leHeavy + " [" + string.Join(", ", lOScene.Log) + "] " + fLiesInWorld(lOLevel, lOHeap),
                "Refused [say " + lOGame.Objects.TooHeavyToPickUpString + "] True");

            // A LIT LIGHT is put out on the ground (the taper stays lit, the rule set's quirk; this one is no taper).
            UWObject lOLight = new UWObject((ushort)HandLitLightId) { Quality = 0x28 };

            lOInventory.PickUpToCursor(lOLight);
            lOHand.DropOrThrow(HandDropX, 0);
            Check.Str("session hand " + lsGame + ": a lit light put down goes out", UWObjectMechanics.IsLitLight(lOLight.ID) + " "
                + fLiesInWorld(lOLevel, lOLight), "False True");

            // NO ROOM at a wall: the game's line and sound, it stays on the pointer.
            UWObject lOAgainst = new UWObject((ushort)HandCoinId) { Quality = 0x28 };

            lOInventory.PickUpToCursor(lOAgainst);
            fStandHand(lOPlayer, liWallX, liWallY);
            lOScene.Log.Clear();

            UWDropOutcome leNoRoom = lOHand.DropOrThrow(HandDropX, 0);

            Check.Str("session hand " + lsGame + ": no room at a wall, the game's line and sound, it stays on the pointer",
                leNoRoom + " [" + string.Join(", ", lOScene.Log) + "] " + ReferenceEquals(lOInventory.CursorItem, lOAgainst),
                "NoRoom [say " + lIHand.NoSpaceToDropString + ", sound " + lIHand.NoSpaceSound + " " + lIHand.NoSpaceVolume + "] True");

            // A THROW from high in the window: one flight, the pointer empty.
            fStandHand(lOPlayer, liRoomX, liRoomY);

            int liFlights = lOWorld.Motion.Mobile.FlightCount;
            UWDropOutcome leThrown = lOHand.DropOrThrow(HandDropX, HandThrowY);

            Check.Str("session hand " + lsGame + ": thrown from high in the window, a flight, the pointer empty",
                leThrown + " " + (lOWorld.Motion.Mobile.FlightCount - liFlights) + " " + (lOInventory.CursorItem == null), "Thrown 1 True");

            if (lbUw2)
            {
                // THE GUARDED BOOK: taken with its door bit, quest 106 is set.
                UWObject lOBook = new UWObject((ushort)UWHandVariantUw2.GuardedBookId) { Quality = 0x28 };
                UWPlayerFile lOFile = lOPlayer.Record.FileUw2;

                lOInventory.PickUpToCursor(lOBook);
                lOHand.DropOrThrow(HandDropX, 0);
                lOBook.DoorDirection = true;

                int liQuestBefore = UWPlayerRecordUw2.GetQuest(lOFile, UWHandVariantUw2.GuardedBookQuest);
                UWTakeOutcome leBook = lOHand.Take(lOBook, UWSessionHand.WholeStack, UWTakeDestination.Pointer);

                Check.Str("session hand UW2: the guarded book taken sets its quest", leBook + " " + liQuestBefore + " "
                    + UWPlayerRecordUw2.GetQuest(lOFile, UWHandVariantUw2.GuardedBookQuest), "Taken 0 1");
            }
            else
            {
                // THE MOONSTONE: put down, this level is noted; taken, nobody knows.
                UWObject lOMoonstone = new UWObject((ushort)UWObjectIds.Moonstone) { Quality = 0x28 };

                lOInventory.PickUpToCursor(lOMoonstone);
                lOHand.DropOrThrow(HandDropX, 0);

                int liNoted = UWGameFlags.MoonstoneLevel;

                lOHand.Take(lOMoonstone, UWSessionHand.WholeStack, UWTakeDestination.Pointer);
                Check.Str("session hand UW1: the moonstone put down notes level 1, taken it is forgotten", liNoted + " "
                    + UWGameFlags.MoonstoneLevel, "1 0");
            }

            // THE CARRIED LIGHT ANEW AFTER A DROP FROM THE POINTER (per user 2026-12-19, the second game's sphere in a hand slot
            // stayed dark): the last of the lit lights (the first game's taper, the second game's sphere) into the main
            // hand burns and gives the light; a lit lantern into the pack goes out and gives none.
            UWInventoryModel.CarriedLight lOShining = default(UWInventoryModel.CarriedLight);
            System.Action<UWInventoryModel.CarriedLight> lfLight = pOLight => lOShining = pOLight;

            lOInventory.TakeCursorItem();
            lOInventory.CarriedLightChanged += lfLight;

            UWObject lOLast = new UWObject((ushort)(UWObjectIds.LitTaper)) { Quality = 0x28 };

            lOInventory.PickUpToCursor(lOLast);
            lOShining = new UWInventoryModel.CarriedLight(-1, null, false);

            bool lbInHand = lOInventory.DropCursorItemInEquip(lOInventory.MainHandSlot);
            string lsInHand = lbInHand + " " + lOShining.ObjectId.ToString("X") + " " + (lOShining.Slot == lOInventory.MainHandSlot);

            lOInventory.EquipSlots[(int)lOInventory.MainHandSlot] = null;
            lOInventory.ApplyCarriedLight();

            UWObject lOLantern = new UWObject((ushort)HandLitLightId) { Quality = 0x28 };

            lOInventory.PickUpToCursor(lOLantern);
            lOShining = new UWInventoryModel.CarriedLight(-1, null, false);

            bool lbInPack = lOInventory.DropCursorItemInFirstFreeBackpackSlot();

            lOInventory.CarriedLightChanged -= lfLight;
            Check.Str("session hand " + lsGame + ": a burning light dropped from the pointer into the main hand gives the light "
                + "at once, a burning lantern into the pack goes out and gives none", lsInHand + " | " + lbInPack + " "
                + lOShining.ObjectId + " " + UWObjectMechanics.IsLitLight(lOLantern.ID),
                "True " + UWObjectIds.LitTaper.ToString("X") + " True | True 0 False");

            lOHand.LeaveScene(lOScene);
            lOPlayer.Clear();
        }

        /// <summary>The player in the middle of a tile, facing north.</summary>
        private static void fStandHand(UWSessionPlayer pOPlayer, int piTileX, int piTileY)
        {
            pOPlayer.Motion.PlaceInTile(piTileX, piTileY);
            pOPlayer.Motion.CameraYaw = 0;
        }

        private static bool fLiesInWorld(UWLevel pOLevel, UWObject pOThing)
        {
            UWTile lOTile = pOLevel.GetTile(pOThing.TileX, pOThing.TileY);

            return lOTile != null && lOTile.ObjectsInTile.Contains(pOThing);
        }

        private static bool fHandFloor(UWSessionWorld pOWorld, UWLevel pOLevel, int piX, int piY, int piHeight)
        {
            UWTile lOTile = pOLevel.GetTile(piX, piY);

            return lOTile != null && lOTile.TileType == UWTile.TileTypeEnum.open && lOTile.FloorHeight == piHeight
                && !pOWorld.OwnWorld.Tiles.IsDestructiveTile(lOTile);
        }

        private static bool fFindHandRoom(UWSessionWorld pOWorld, UWLevel pOLevel, out int piX, out int piY)
        {
            for (piY = 2; piY < 58; piY++)
            {
                for (piX = 2; piX < 62; piX++)
                {
                    UWTile lOTile = pOLevel.GetTile(piX, piY);
                    bool lbOpen = lOTile != null;

                    for (int liDy = 0; liDy < 4 && lbOpen; liDy++)
                    {
                        for (int liDx = -1; liDx <= 1 && lbOpen; liDx++)
                            lbOpen = fHandFloor(pOWorld, pOLevel, piX + liDx, piY + liDy, lOTile.FloorHeight);
                    }

                    if (lbOpen)
                        return true;
                }
            }

            piX = 0;
            piY = 0;

            return false;
        }

        private static bool fFindHandWall(UWSessionWorld pOWorld, UWLevel pOLevel, out int piX, out int piY)
        {
            for (piY = 2; piY < 62; piY++)
            {
                for (piX = 2; piX < 62; piX++)
                {
                    UWTile lOTile = pOLevel.GetTile(piX, piY);
                    UWTile lONorth = pOLevel.GetTile(piX, piY + 1);

                    if (lOTile != null && lONorth != null && lONorth.TileType == UWTile.TileTypeEnum.solid
                        && fHandFloor(pOWorld, pOLevel, piX, piY, lOTile.FloorHeight)
                        && fHandFloor(pOWorld, pOLevel, piX - 1, piY, lOTile.FloorHeight)
                        && fHandFloor(pOWorld, pOLevel, piX + 1, piY, lOTile.FloorHeight))
                        return true;
                }
            }

            piX = 0;
            piY = 0;

            return false;
        }
    }
}

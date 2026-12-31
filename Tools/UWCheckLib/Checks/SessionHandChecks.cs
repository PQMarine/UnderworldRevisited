using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S HAND IN THE WORLD: taking a thing and
    /// putting the pointer's thing down or throwing it, one core path for both games (UWSessionHand) on a real level of each
    /// game. Put down in front where it fits, taken back onto the pointer and into the pack; too far; a stack's count asked
    /// through the port, answered with a part and cancelled; too heavy; no room at a wall with the game's line and sound; a
    /// throw from high in the window; a lit light put out; the first game's moonstone noted; the second game's guarded book.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The port: lines and sounds written down, the count asked when Asks.</summary>
        private sealed class RecordingHandPort : SilentPresentationPort, IUWHandPort
        {
            public readonly List<string> Log;

            public RecordingHandPort(List<string> log = null)
            {
                Log = log ?? new List<string>();
            }

            public bool Asks;

            public override void AddGeneralMessage(int index) => Log.Add("say " + index);

            public override void AddMessage(string message) => Log.Add("line");

            public override void PlaySoundAtPlayer(int effect, int volume = 0) => Log.Add("sound " + effect + " " + volume);

            public bool AskCount(UWObject obj, int maximum)
            {
                Log.Add("ask " + maximum);

                return Asks;
            }

            public void PointerThingDropped() => Log.Add("dropped");
        }

        private const int HandCoinId = 0xA0;

        private const int HandLitLightId = UWObjectIds.FirstUnlitLight + UWObjectIds.LitLightOffset;

        /// <summary>The view window's bottom middle (a drop) and a row high in it (a throw).</summary>
        private const int HandDropX = 86;

        private const int HandThrowY = 0x60;

        private void CheckSessionHand(CheckContext context)
        {
            Check.Group("Session hand (G-f3e-1: take and drop, one core path for both games)");

            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                    CheckHandOfGame(new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1));
                else
                    Check.Pass("session hand: the first game", "no data here: skipped");

                if (context.Uw2DataPath != null)
                    CheckHandOfGame(new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2));
                else
                    Check.Pass("session hand: the second game", "no second game here: skipped");
            }
            finally
            {
                Session = before;
            }
        }

        private void CheckHandOfGame(DataImport data)
        {
            IUWGameProfile game = data.GameData.Profile;
            bool isUw2 = game.Game == UWGame.Uw2;
            string gameLabel = isUw2 ? "UW2" : "UW1";
            UWLevel level = data.Session.World.Levels[0];
            // The data's session, as in the game: the first game's carrying limit reads it (UWInventoryModel.CanCarry).
            UWGameSession session = data.Session ?? new UWGameSession(data.GameData, 0x4A2);
            UWSessionPlayer player = session.PlayerState;
            UWSessionWorld world = session.World;
            UWSessionHand hand = session.Hand;
            RecordingHandPort port = new RecordingHandPort();

            Session = session;
            world.Actors.BuildFrom(level, data.GameData.ObjectClassProperties, data.GameData.CommonObjectProperties, game.Game,
                ActorWorld(data, level), session);
            world.EnterLevel(0, level, data);
            world.MakeMotion(data);
            world.Bodies.MakeAllFor(level, data.GameData.CommonObjectProperties);
            world.IsLevelBuilt = true;
            player.MakeMotion(world.Motion, data.GameData.CommonObjectProperties);

            UWNewCharacter character = new UWNewCharacter(Session.Rules)
            {
                Name = "Selfcheck", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 10, Dexterity = 18, Intelligence = 16,
                Attack = 9, Defense = 7, MaxVitality = 35, MaxMana = 4, Skills = new int[UWPlayerFile.SkillCount]
            };

            if (isUw2)
            {
                player.Record.Replace(UWPlayerRecordUw2.NewCharacter(character));
                player.BeginSecondGame(data);
            }
            else
            {
                player.Record.Replace(UWPlayerRecordUw1.NewCharacter(character));
                player.BeginFirstGame(data).Initialise(UWPlayerVitals.StartValues.Default, player.Record.FileUw1);
            }

            UWInventoryModel inventory = player.MakeInventory(() => data, () => level);
            IUWHandVariant handVariant = game.Hand;
            UWHandFacts handVariantFacts = game.Facts.Hand;

            // A ROOM: four rows of three open, flat, dry tiles northwards; A WALL: an open tile with a solid one north.
            bool room = FindHandRoom(world, level, out int roomX, out int roomY);
            bool wall = FindHandWall(world, level, out int wallX, out int wallY);

            Check.Bool("session hand " + gameLabel + ": a room and a wall on level 1", room && wall, true);

            if (!room || !wall)
                return;

            StandHand(player, roomX, roomY);

            // WITHOUT A PORT the rules run: put down, taken back whole.
            UWObject obj = new UWObject((ushort)HandCoinId) { Quality = 0x28 };

            inventory.PickUpToCursor(obj);

            UWDropOutcome portless = hand.DropOrThrow(HandDropX, 0);
            bool inTile = LiesInWorld(level, obj);
            UWTakeOutcome back = hand.Take(obj, UWSessionHand.AskCount, UWTakeDestination.Pointer);

            Check.Str("session hand " + gameLabel + ": without a port a thing is put down in front (in its tile's list, the pointer "
                + "empty) and taken back onto the pointer", portless + " " + inTile + " " + (obj.TileY > roomY) + " | "
                + back + " " + ReferenceEquals(inventory.CursorItem, obj) + " " + LiesInWorld(level, obj),
                "Dropped True True | Taken True False");

            session.Ports.Hand = port;
            session.Ports.Presentation = port;

            // INTO THE PACK.
            hand.DropOrThrow(HandDropX, 0);

            UWTakeOutcome toPack = hand.Take(obj, UWSessionHand.WholeStack, UWTakeDestination.Pack);

            Check.Str("session hand " + gameLabel + ": taken into the pack, the pointer stays empty",
                toPack + " " + (inventory.CursorItem == null) + " " + (inventory.FindCarried(item => ReferenceEquals(item, obj)) != null)
                + " " + LiesInWorld(level, obj), "Taken True True False");

            // TOO FAR: a stack put down, the player gone to the wall's tile.
            UWObject stack = new UWObject((ushort)HandCoinId) { Quality = 0x28, HasQuantity = true, Quantity = 5 };

            inventory.PickUpToCursor(stack);
            hand.DropOrThrow(HandDropX, 0);
            StandHand(player, wallX, wallY);
            port.Log.Clear();

            UWTakeOutcome far = hand.Take(stack, UWSessionHand.AskCount, UWTakeDestination.Pointer);

            Check.Str("session hand " + gameLabel + ": too far to take, the game's line, nothing asked", far + " [" + string.Join(", ", port.Log) + "]",
                "Refused [say " + game.Facts.Objects.TooFarToTakeString + "]");

            // A STACK: asked through the port; a part taken, the rest lies there; asked again and cancelled.
            StandHand(player, roomX, roomY);
            port.Log.Clear();
            port.Asks = true;

            UWTakeOutcome asked = hand.Take(stack, UWSessionHand.AskCount, UWTakeDestination.Pointer);
            bool asking = hand.IsAskingCount && ReferenceEquals(hand.AskedThing, stack);
            UWTakeOutcome answered = hand.AnswerCount(2);
            UWObject part = inventory.CursorItem;

            Check.Str("session hand " + gameLabel + ": a stack's count asked (" + string.Join(", ", port.Log) + "), two taken onto "
                + "the pointer, three lie there", asked + " " + asking + " " + answered + " " + (part != null ? part.Quantity : -1) + " "
                + stack.Quantity + " " + LiesInWorld(level, stack) + " " + hand.IsAskingCount, "Asked True Taken 2 3 True False");

            inventory.TakeCursorItem();

            UWTakeOutcome askedAgain = hand.Take(stack, UWSessionHand.AskCount, UWTakeDestination.Pointer);
            UWTakeOutcome cancelled = hand.AnswerCount(0);

            Check.Str("session hand " + gameLabel + ": asked again and cancelled, nothing taken", askedAgain + " " + cancelled + " "
                + (inventory.CursorItem == null) + " " + stack.Quantity + " " + LiesInWorld(level, stack), "Asked Refused True 3 True");

            port.Asks = false;

            // TOO HEAVY: a heap of coins beyond the character's strength (a count, below the special link's 512).
            UWObject heap = new UWObject((ushort)HandCoinId) { Quality = 0x28, HasQuantity = true, Quantity = 500 };

            inventory.PickUpToCursor(heap);
            hand.DropOrThrow(HandDropX, 0);
            port.Log.Clear();

            bool carries = inventory.CanCarry(heap, 500);
            UWTakeOutcome heavy = hand.Take(heap, UWSessionHand.WholeStack, UWTakeDestination.Pointer);

            Check.Str("session hand " + gameLabel + ": a heap too heavy (" + carries + "), the game's line, it stays",
                heavy + " [" + string.Join(", ", port.Log) + "] " + LiesInWorld(level, heap),
                "Refused [say " + game.Facts.Objects.TooHeavyToPickUpString + "] True");

            // A LIT LIGHT is put out on the ground (the taper stays lit, the rule set's quirk; this one is no taper).
            UWObject litLight = new UWObject((ushort)HandLitLightId) { Quality = 0x28 };

            inventory.PickUpToCursor(litLight);
            hand.DropOrThrow(HandDropX, 0);
            Check.Str("session hand " + gameLabel + ": a lit light put down goes out", UWObjectMechanics.IsLitLight(litLight.ID) + " "
                + LiesInWorld(level, litLight), "False True");

            // NO ROOM at a wall: the game's line and sound, it stays on the pointer.
            UWObject against = new UWObject((ushort)HandCoinId) { Quality = 0x28 };

            inventory.PickUpToCursor(against);
            StandHand(player, wallX, wallY);
            port.Log.Clear();

            UWDropOutcome noRoom = hand.DropOrThrow(HandDropX, 0);

            Check.Str("session hand " + gameLabel + ": no room at a wall, the game's line and sound, it stays on the pointer",
                noRoom + " [" + string.Join(", ", port.Log) + "] " + ReferenceEquals(inventory.CursorItem, against),
                "NoRoom [say " + handVariantFacts.NoSpaceToDropString + ", sound " + handVariantFacts.NoSpaceSound + " " + handVariantFacts.NoSpaceVolume + "] True");

            // THE DYING PLAYER'S THING (punt_mouse_obj) goes down at the same wall, near him and on the floor, also from a jump.
            // The chance fixed: at a wall all 24 spots can miss, and the culling test may then take the thing.
            port.Log.Clear();
            session.Random.Reseed(1);

            bool punted = hand.DropPointerThing();
            string Lies(UWObject thing) => LiesInWorld(level, thing) + " "
                + (System.Math.Abs((thing.TileX << 3) + thing.XPos - (player.Motion.Params.X >> 5)) <= 6
                    && System.Math.Abs((thing.TileY << 3) + thing.YPos - (player.Motion.Params.Y >> 5)) <= 6) + " "
                + (thing.ZPos - (level.GetTile(thing.TileX, thing.TileY).FloorHeight >> 1));

            Check.Str("session hand " + gameLabel + ": the dying player's thing goes down at a wall, near him on the floor, the port told",
                punted + " " + (inventory.CursorItem == null) + " " + Lies(against) + " [" + string.Join(", ", port.Log) + "] again "
                + hand.DropPointerThing(), "True True True True 0 [dropped] again False");

            UWObject jumped = new UWObject((ushort)HandCoinId) { Quality = 0x28 };
            int standing = player.Motion.Params.Z;

            inventory.PickUpToCursor(jumped);
            player.Motion.Params.Z = standing + (16 << 3);
            hand.DropPointerThing();
            player.Motion.Params.Z = standing;
            Check.Str("session hand " + gameLabel + ": of a player who dies in a jump it lies on the floor too", Lies(jumped), "True True 0");
            inventory.PickUpToCursor(against);
            world.OwnWorld.Objects.Remove(against);

            // A THROW from high in the window: one flight, the pointer empty.
            StandHand(player, roomX, roomY);

            int flights = world.Motion.Mobile.FlightCount;
            UWDropOutcome thrown = hand.DropOrThrow(HandDropX, HandThrowY);

            Check.Str("session hand " + gameLabel + ": thrown from high in the window, a flight, the pointer empty",
                thrown + " " + (world.Motion.Mobile.FlightCount - flights) + " " + (inventory.CursorItem == null), "Thrown 1 True");

            if (isUw2)
            {
                // WAKING FROM THE VOID (punt_void): the thing goes down before the move is asked for.
                List<string> waking = new List<string>();
                FakeWorld dream = new FakeWorld(_context, waking) { Data = data, SessionOf = session };
                UWObject dreamt = new UWObject((ushort)HandCoinId) { Quality = 0x28 };

                inventory.PickUpToCursor(dreamt);
                session.Ports.Hand = new RecordingHandPort(waking);
                player.Record.FileUw2.Void.GoVoid(17, 40, 41, 0x80, 1, 5, 1, 1, out _, out _);
                player.Record.FileUw2.Void.PuntVoid(dream, out _);
                session.Ports.Hand = port;
                Check.Str("session hand UW2: waking from the Void the thing goes down first, then the move", Lies(dreamt) + " "
                    + (inventory.CursorItem == null) + " " + string.Join("; ", waking.GetRange(0, System.Math.Min(2, waking.Count))),
                    "True True 0 True dropped; request 17 40/41");

                // THE GUARDED BOOK: taken with its door bit, quest 106 is set.
                UWObject book = new UWObject((ushort)UWHandVariantUw2.GuardedBookId) { Quality = 0x28 };
                UWPlayerRecordUw2 file = player.Record.FileUw2;

                inventory.PickUpToCursor(book);
                hand.DropOrThrow(HandDropX, 0);
                book.DoorDirection = true;

                int questBefore = file.GetQuest(UWHandVariantUw2.GuardedBookQuest);
                UWTakeOutcome bookTaken = hand.Take(book, UWSessionHand.WholeStack, UWTakeDestination.Pointer);

                Check.Str("session hand UW2: the guarded book taken sets its quest", bookTaken + " " + questBefore + " "
                    + file.GetQuest(UWHandVariantUw2.GuardedBookQuest), "Taken 0 1");
            }
            else
            {
                // THE MOONSTONE: put down, this level is noted; taken, nobody knows.
                UWObject moonstone = new UWObject((ushort)UWObjectIds.Moonstone) { Quality = 0x28 };

                inventory.PickUpToCursor(moonstone);
                hand.DropOrThrow(HandDropX, 0);

                int noted = Session.Story.MoonstoneLevel;

                hand.Take(moonstone, UWSessionHand.WholeStack, UWTakeDestination.Pointer);
                Check.Str("session hand UW1: the moonstone put down notes level 1, taken it is forgotten", noted + " "
                    + Session.Story.MoonstoneLevel, "1 0");
            }

            // THE CARRIED LIGHT ANEW AFTER A DROP FROM THE POINTER (the second game's sphere in a hand slot
            // must not stay dark): the last of the lit lights (the first game's taper, the second game's sphere) into the main
            // hand burns and gives the light; a lit lantern into the pack goes out and gives none.
            UWInventoryModel.CarriedLight shining = default(UWInventoryModel.CarriedLight);
            System.Action<UWInventoryModel.CarriedLight> onLight = light => shining = light;

            inventory.TakeCursorItem();
            inventory.CarriedLightChanged += onLight;

            UWObject last = new UWObject((ushort)(UWObjectIds.LitTaper)) { Quality = 0x28 };

            inventory.PickUpToCursor(last);
            shining = new UWInventoryModel.CarriedLight(-1, null, false);

            bool inHand = inventory.DropCursorItemInEquip(inventory.MainHandSlot);
            string inHandReport = inHand + " " + shining.ObjectId.ToString("X") + " " + (shining.Slot == inventory.MainHandSlot);

            inventory.EquipSlots[(int)inventory.MainHandSlot] = null;
            inventory.ApplyCarriedLight();

            UWObject lantern = new UWObject((ushort)HandLitLightId) { Quality = 0x28 };

            inventory.PickUpToCursor(lantern);
            shining = new UWInventoryModel.CarriedLight(-1, null, false);

            bool inPack = inventory.DropCursorItemInFirstFreeBackpackSlot();

            inventory.CarriedLightChanged -= onLight;
            Check.Str("session hand " + gameLabel + ": a burning light dropped from the pointer into the main hand gives the light "
                + "at once, a burning lantern into the pack goes out and gives none", inHandReport + " | " + inPack + " "
                + shining.ObjectId + " " + UWObjectMechanics.IsLitLight(lantern.ID),
                "True " + UWObjectIds.LitTaper.ToString("X") + " True | True 0 False");

            session.Ports.Hand = null;
            session.Ports.Presentation = null;
            player.Clear();
        }

        /// <summary>The player in the middle of a tile, facing north.</summary>
        private static void StandHand(UWSessionPlayer player, int tileX, int tileY)
        {
            player.Motion.PlaceInTile(tileX, tileY);
            player.Motion.CameraYaw = 0;
        }

        private static bool LiesInWorld(UWLevel level, UWObject obj)
        {
            UWTile tile = level.GetTile(obj.TileX, obj.TileY);

            return tile != null && tile.ObjectsInTile.Contains(obj);
        }

        private static bool HandFloor(UWSessionWorld world, UWLevel level, int x, int y, int height)
        {
            UWTile tile = level.GetTile(x, y);

            return tile != null && tile.TileType == UWTile.TileTypeEnum.open && tile.FloorHeight == height
                && !world.OwnWorld.Tiles.IsDestructiveTile(tile);
        }

        private static bool FindHandRoom(UWSessionWorld world, UWLevel level, out int x, out int y)
        {
            for (y = 2; y < 58; y++)
            {
                for (x = 2; x < 62; x++)
                {
                    UWTile tile = level.GetTile(x, y);
                    bool open = tile != null;

                    for (int dy = 0; dy < 4 && open; dy++)
                    {
                        for (int dx = -1; dx <= 1 && open; dx++)
                            open = HandFloor(world, level, x + dx, y + dy, tile.FloorHeight);
                    }

                    if (open)
                        return true;
                }
            }

            x = 0;
            y = 0;

            return false;
        }

        private static bool FindHandWall(UWSessionWorld world, UWLevel level, out int x, out int y)
        {
            for (y = 2; y < 62; y++)
            {
                for (x = 2; x < 62; x++)
                {
                    UWTile tile = level.GetTile(x, y);
                    UWTile north = level.GetTile(x, y + 1);

                    if (tile != null && north != null && north.TileType == UWTile.TileTypeEnum.solid
                        && HandFloor(world, level, x, y, tile.FloorHeight)
                        && HandFloor(world, level, x - 1, y, tile.FloorHeight)
                        && HandFloor(world, level, x + 1, y, tile.FloorHeight))
                        return true;
                }
            }

            x = 0;
            y = 0;

            return false;
        }
    }
}

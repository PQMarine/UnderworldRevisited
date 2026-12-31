using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S USE IN THE WORLD: player_3duse and
    /// UseObj from the world, one core path for both games (UWSessionUse with UWUseDispatch and the game's IUWUseVariant) on a
    /// real level of each game. A plain thing used with its tail; too far with the game's line, a texture map object silent;
    /// the handlers (container, barrel, use mode, the light's line, the fountain's line, the switch, the
    /// game's own: the first game's shrine, glowing rock and incense, the second game's bed and rune); the things without a
    /// tail (wand, food, book, the second game's potion); and the session's sight band (UWSightBand) by its rows. The carried
    /// use goes through the same session and port (CheckCarriedUseOfGame).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The ports of the use, the talk and the lines in one: what the use asks of the front end, written
        /// down.</summary>
        private sealed class RecordingUsePort : SilentPresentationPort, IUWUsePort, IUWTalkPort, IUWSequencePort
        {
            public readonly List<string> Log;

            public RecordingUsePort(List<string> log = null)
            {
                Log = log ?? new List<string>();
            }

            /// <summary>The session speaks and shows through this one from now on.</summary>
            public void Register(UWGameSession session)
            {
                session.Ports.Use = this;
                session.Ports.Talk = this;
                session.Ports.Presentation = this;
                session.Ports.Sequence = this;
                session.Sleep.UseNightForChecks(Night);
                session.World.Traps.UseHostsForChecks(RecordsTriggers ? new RecordingTrapHosts(Log) : null);
            }

            public static void Remove(UWGameSession session)
            {
                session.Ports.Use = null;
                session.Ports.Talk = null;
                session.Ports.Presentation = null;
                session.Ports.Sequence = null;
                session.Sleep.UseNightForChecks(null);
                session.World.Traps.UseHostsForChecks(null);
            }

            public override void AddGeneralMessage(int index) => Log.Add("say " + index);

            /// <summary>The lines' own words, for the checks that ask for them (the log says "line").</summary>
            public readonly List<string> Lines = new List<string>();

            public override void AddMessage(string message)
            {
                Log.Add("line");
                Lines.Add(message);
            }

            public void PlaySoundAt(int effect, UWObject obj) => Log.Add("sound " + effect);

            /// <summary>Whether the session's trap hosts are replaced by ones that write "trigger" and fire nothing.</summary>
            public bool RecordsTriggers;

            public bool KeyUsedAutomatically { get; set; }

            public bool CanShow => true;

            /// <summary>The cutscene's port: it ends at once.</summary>
            public void Show(int cutscene, System.Action ended)
            {
                Log.Add("cutscene " + cutscene.ToString("X"));
                ended();
            }

            public void Stop(int cutscene)
            {
            }

            /// <summary>The night asked for, not slept.</summary>
            private bool Night(bool passedOut, bool bedroll, bool bed)
            {
                Log.Add(passedOut ? "pass out" : bed ? "sleep" : bedroll ? "camp bedroll" : "camp ground");

                return true;
            }

            public void BeginUseOn(UWObject tool) => Log.Add("useon");

            public void RectLook(UWObject picture) => Log.Add("look");

            public bool PicksUpIntoBags { get; set; }

            /// <summary>Where a used-up piece leaves from: wherever it lies, as from the modern scheme.</summary>
            public UWUsedFrom UsedFrom { get; set; } = UWUsedFrom.Pack;

            public void UseUpClicked(UWObject item) => Log.Add("clicked slot");

            public void OpenContainer(UWObject bag) => Log.Add("open");

            public void OpenRuneBag(UWObject runeBag) => Log.Add("runes");

            public void BeginUseOnCarried(UWObject tool) => Log.Add("useon carried");

            public void OpenMap() => Log.Add("map");

            public bool ReadBook(UWObject book)
            {
                Log.Add("read");

                return true;
            }

            public void ShowReading(UWObject book, UWReadRulesUw2.Reading read) => Log.Add("reading " + read.Kind);

            public bool UseTool(UWObject tool)
            {
                Log.Add("tool");

                return true;
            }

            public void UseOnEnded() => Log.Add("ended");

            public override void ShakeScreen(int duration) => Log.Add("shake " + duration);

            public override void PlaySoundAtPlayer(int effect, int volume = 0) => Log.Add("sound " + effect + "/" + volume);

            public void SayLook(UWObject obj) => Log.Add("look line");

            public void SayCarriedLook(UWObject obj) => Log.Add("carried look");

            public void SayPlainLook(UWObject obj, bool carried) => Log.Add(carried ? "plain carried look" : "plain look");

            public bool CanOpen { get; set; } = true;

            public bool Open(UWNpc partner, int slot)
            {
                Log.Add("talk " + slot);

                return true;
            }

            public string DescribeItem(UWObject item, int detail) => null;

            public bool ShowLookText(string text) => false;
        }

        /// <summary>The trap hosts: a set-off that reaches them writes "trigger"; they fire nothing.</summary>
        private sealed class RecordingTrapHosts : IUWTrapHosts
        {
            private readonly List<string> _log;

            public RecordingTrapHosts(List<string> log)
            {
                _log = log;
            }

            public IUWTrapHost ThroughInteraction()
            {
                _log.Add("trigger");

                return null;
            }

            public IUWTrapHost IntoScroll(UWTrapRules.Setter setter)
            {
                _log.Add("trigger");

                return null;
            }
        }

        private void CheckSessionUse(CheckContext context)
        {
            Check.Group("Session use (G-f3e-2 to G-f3e-4b: use in the world, from the pack and on another thing, the questions, look and talk, the command mode and camp, one core path for both games)");

            CheckSightBandRows();

            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                    CheckUseOfGame(new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1));
                else
                    Check.Pass("session use: the first game", "no data here: skipped");

                if (context.Uw2DataPath != null)
                    CheckUseOfGame(new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2));
                else
                    Check.Pass("session use: the second game", "no second game here: skipped");
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The band by its rows: the quadrant snapped from the yaw, the rows ahead counted against the distance,
        /// what lies behind always in it.</summary>
        private static void CheckSightBandRows()
        {
            UWSightEye north = new UWSightEye(new UWTilePos(10, 10), 0);
            UWSightEye east = new UWSightEye(new UWTilePos(10, 10), 0x4000);

            Check.Str("sight band: the quadrant of north, a hair east of north, east, south, west, a hair west of north",
                UWSightBand.QuadrantOf(0) + " " + UWSightBand.QuadrantOf(0x1FFF) + " " + UWSightBand.QuadrantOf(0x4000) + " "
                + UWSightBand.QuadrantOf(0x8000) + " " + UWSightBand.QuadrantOf(0xC000) + " " + UWSightBand.QuadrantOf(0xF000),
                "0 0 1 2 3 0");
            Check.Str("sight band: north, three rows ahead in a band of three, four not, behind always",
                UWSightBand.Reaches(north, new UWTilePos(10, 13), 3) + " " + UWSightBand.Reaches(north, new UWTilePos(10, 14), 3) + " "
                + UWSightBand.Reaches(north, new UWTilePos(10, 2), 3), "True False True");
            Check.Str("sight band: east counts the columns, a tile far to the side in the first row",
                UWSightBand.Reaches(east, new UWTilePos(14, 10), 4) + " " + UWSightBand.Reaches(east, new UWTilePos(15, 10), 4) + " "
                + UWSightBand.Reaches(east, new UWTilePos(11, 30), 4), "True False True");
        }

        private void CheckUseOfGame(DataImport data)
        {
            IUWGameProfile game = data.GameData.Profile;
            bool isUw2 = game.Game == UWGame.Uw2;
            string gameName = isUw2 ? "UW2" : "UW1";
            UWLevel level = data.Session.World.Levels[0];
            UWGameSession session = data.Session ?? new UWGameSession(data.GameData, 0x4A2);
            UWSessionPlayer player = session.PlayerState;
            UWSessionWorld world = session.World;
            RecordingUsePort port = new RecordingUsePort { RecordsTriggers = true };
            IUWUseVariant useVariant = game.Use;
            UWUseFacts useVariantFacts = game.Facts.Use;

            Session = session;
            world.Actors.BuildFrom(level, data.GameData.ObjectClassProperties, data.GameData.CommonObjectProperties, game.Game,
                ActorWorld(data, level), session);
            world.EnterLevel(0, level, data);
            world.MakeMotion(data);
            world.Bodies.MakeAllFor(level, data.GameData.CommonObjectProperties);
            world.IsLevelBuilt = true;
            player.MakeMotion(world.Motion, data.GameData.CommonObjectProperties);

            UWNewCharacter newCharacter = new UWNewCharacter(Session.Rules)
            {
                Name = "Selfcheck", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 10, Dexterity = 18, Intelligence = 16,
                Attack = 9, Defense = 7, MaxVitality = 35, MaxMana = 4, Skills = new int[UWPlayerFile.SkillCount]
            };

            if (isUw2)
            {
                player.Record.Replace(UWPlayerRecordUw2.NewCharacter(newCharacter));
                player.BeginSecondGame(data);
            }
            else
            {
                player.Record.Replace(UWPlayerRecordUw1.NewCharacter(newCharacter));
                player.BeginFirstGame(data).Initialise(UWPlayerVitals.StartValues.Default, player.Record.FileUw1);
            }

            UWInventoryModel inventory = player.MakeInventory(() => data, () => level);

            bool room = FindHandRoom(world, level, out int roomX, out int roomY);
            bool wall = FindHandWall(world, level, out int wallX, out int wallY);

            Check.Bool("session use " + gameName + ": a room and a wall on level 1", room && wall, true);

            if (!room || !wall)
                return;

            // A coin put down in front by the hand: the spot every other thing below is used at.
            StandHand(player, roomX, roomY);

            UWObject coin = new UWObject((ushort)HandCoinId) { Quality = 0x28 };

            inventory.PickUpToCursor(coin);
            session.Hand.DropOrThrow(HandDropX, 0);

            UWSessionUse use = session.Use;

            // WITHOUT A PORT the rules run, nothing is shown.
            Check.Str("session use " + gameName + ": without a port a plain thing is used", use.Use(coin).ToString(), "Used");

            port.Register(session);

            string plain = UseLog(use, port, coin);

            Check.Str("session use " + gameName + ": a plain thing does nothing, its tail runs (the spell)", plain, "Used [trigger]");

            // TOO FAR: the game's line; the texture map objects say nothing.
            StandHand(player, wallX, wallY);

            string far = UseLog(use, port, coin);
            string map = UseLog(use, port, UseThingAt(UWUseDispatch.TextureMapObjectId, coin));

            Check.Str("session use " + gameName + ": too far, the game's line (" + useVariantFacts.UnableToUseString + "); a texture map object silent",
                far + " | " + map, "Refused [say " + useVariantFacts.UnableToUseString + "] | Refused []");

            StandHand(player, roomX, roomY);

            // FROM AFAR (a rule that works it, the second game's pole): no reach measured.
            StandHand(player, wallX, wallY);
            port.Log.Clear();

            UWUseOutcome afar = use.Use(coin, false);

            Check.Str("session use " + gameName + ": worked from afar, the reach is not asked", afar + " [" + string.Join(", ", port.Log) + "]",
                "Used [trigger]");

            StandHand(player, roomX, roomY);

            // THE HANDLERS through the port, each with its tail.
            Check.Str("session use " + gameName + ": a sack and a barrel say they are empty, a door unknown to the session does nothing",
                UseLog(use, port, UseThingAt(0x80, coin)) + " | " + UseLog(use, port, UseThingAt(UWUseDispatch.BarrelId, coin))
                + " | " + UseLog(use, port, UseThingAt(0x140, coin)),
                "Used [line, trigger] | Used [line, trigger] | Used [trigger]");
            Check.Str("session use " + gameName + ": an anvil begins the use mode, a torch says the light's line",
                UseLog(use, port, UseThingAt(UWObjectMechanics.AnvilObjectId, coin)) + " | "
                + UseLog(use, port, UseThingAt(UWObjectMechanics.TorchObjectId, coin)),
                "Used [useon, trigger] | Used [say " + useVariantFacts.LightsOnlyEquippedString + ", trigger]");
            Check.Str("session use " + gameName + ": wand, food and book have no tail",
                UseLog(use, port, UseThingAt(0x98, coin)) + " | " + UseLog(use, port, UseThingAt(0xB0, coin)) + " | "
                + UseLog(use, port, UseThingAt(0x130, coin)), "Used [] | Used [] | Used []");

            // A FOUNTAIN without a spell: its line, nothing cast.
            UWObject fountain = UseThingAt(isUw2 ? UWToolRulesUw2.Fountain : UWObjectMechanics.FountainObjectId, coin);
            int fountainLine = useVariant.FountainLine(Session, fountain, level.Masterlist, out bool cast, out int major, out int minor);

            Check.Str("session use " + gameName + ": a fountain without a spell says its line (" + fountainLine + ") and casts nothing",
                UseLog(use, port, fountain) + " " + cast, "Used [say " + fountainLine + ", trigger] False");

            if (isUw2)
            {
                Check.Str("session use UW2: a fountain without a spell is dry (the line is one)", (fountainLine >= 0).ToString(), "True");
                Check.Str("session use UW2: a bed sleeps, a rune is touched without its tail, a potion has no tail, a gravestone looks",
                    UseLog(use, port, UseThingAt(0x167, coin)) + " | " + UseLog(use, port, UseThingAt(UWRuneRulesUw2.FlameRuneId, coin)) + " | "
                    + UseLog(use, port, UseThingAt(0xE1, coin)) + " | " + UseLog(use, port, UseThingAt(0x165, coin)),
                    "Used [sleep, trigger] | Used [] | Used [] | Used [look, trigger]");
                Check.Str("session use UW2: a switch asks for its traps and runs its tail",
                    UseLog(use, port, UseThingAt(0x170, coin)), "Used [trigger, trigger]");

                // THE FLAM RUNE burns the one who touches it and is gone from its tile.
                UWObject rune = WorldThingAt(level, UWRuneRulesUw2.FlameRuneId, coin);
                int vitality = player.Vitals.CurrentHP;

                use.Use(rune);
                Check.Str("session use UW2: a flam rune touched burns the player and is gone",
                    (player.Vitals.CurrentHP < vitality) + " " + LiesInWorld(level, rune), "True False");
                player.Vitals.HealFully();
            }
            else
            {
                Check.Str("session use UW1: the fountain refreshes (no spell)", fountainLine.ToString(),
                    UWObjectMechanics.FountainRefreshMessageIndex.ToString());
                string shrine = UseLog(use, port, UseThingAt(UWShrineRules.ShrineObjectId, coin)) + " "
                    + session.Prompt.IsTyping + " " + session.Prompt.TextPrompt.Length;

                session.Prompt.DropText();

                Check.Str("session use UW1: the shrine asks the mantra (the session's text question)", shrine,
                    "Used [trigger] True " + UWShrineRules.Prompt.Length);
                Check.Str("session use UW1: the cauldron its line, the incense burns, a gravestone looks",
                    UseLog(use, port, UseThingAt(UWObjectMechanics.CauldronObjectId, coin)) + " | "
                    + UseLog(use, port, UseThingAt(UWItemUse.BurningIncenseObjectId, coin)) + " | "
                    + UseLog(use, port, UseThingAt(UWEndgameRules.GravestoneObjectId, coin)),
                    "Used [say " + UWObjectMechanics.CauldronMessageIndex + ", trigger] | Used [cutscene D, trigger] | Used [look, trigger]");
                Check.Str("session use UW1: a button clicks and runs its tail, a silver tree that is no longer there stays, a bed does nothing",
                    UseLog(use, port, UseThingAt(0x170, coin)) + " | " + UseLog(use, port, UseThingAt(UWSilverTreeRules.TreeObjectId, coin))
                    + " | " + UseLog(use, port, UseThingAt(0x167, coin)),
                    "Used [sound " + UWSoundEffectId.Lockpick + ", trigger] | Used [trigger] | Used [trigger]");

                // THE BLOCK BURNS WHERE IT LIES: debris in the same place of the same tile's list.
                UWObject incense = WorldThingAt(level, UWItemUse.BurningIncenseObjectId, coin);
                int listIndex = session.World.Edit.ListIndexOf(incense);

                use.Use(incense);
                Check.Str("session use UW1: the incense lying there is debris in its place",
                    incense.ID + " " + LiesInWorld(level, incense) + " " + (session.World.Edit.ListIndexOf(incense) == listIndex)
                    + " " + (listIndex >= 0), "213 True True True");

                CheckSilverTreeTaken(session, port, level, coin);

                // THE GLOWING ROCK with none carried stays; with one carried it joins it and leaves its tile.
                UWObject rock = new UWObject((ushort)UWGlowingRockRules.GlowingRockId);

                inventory.PickUpToCursor(rock);
                session.Hand.DropOrThrow(HandDropX, 0);

                string alone = UseLog(use, port, rock) + " " + LiesInWorld(level, rock);

                Check.Str("session use UW1: a glowing rock with none carried stays", alone, "Used [trigger] True");

                UWObject carried = new UWObject((ushort)UWGlowingRockRules.GlowingRockId);

                inventory.PickUpToCursor(carried);
                inventory.DropCursorItemInFirstFreeBackpackSlot();

                string joined = UseLog(use, port, rock) + " " + LiesInWorld(level, rock);

                Check.Str("session use UW1: with one carried it joins it and leaves its tile", joined, "Used [trigger] False");
            }

            CheckCarriedUseOfGame(session, use, port, isUw2, gameName);
            CheckWorldUseOfGame(session, port, level, coin, isUw2, gameName);
            CheckUseOnOfGame(session, port, level, coin, isUw2, gameName, () => StandHand(player, wallX, wallY),
                () => StandHand(player, roomX, roomY));
            CheckLookAndTalkOfGame(session, port, level, coin, data, isUw2, gameName);
            CheckQuestionsAndCommandOfGame(session, port, gameName);
            CheckTargetSpellsOfGame(session, port, level, coin, isUw2, gameName);

            if (isUw2)
                CheckWeaponPowersUw2(session, port, level, coin);

            CheckCastingOfGame(session, isUw2, gameName);
            CheckMagicRefusalOfGame(data, session, isUw2, gameName);

            RecordingUsePort.Remove(session);
        }

        /// <summary>The silver tree withers with its line and no tail, its level is forgotten, and a tenacious seed goes to the
        /// pointer - into the bags where the scheme picks up so.</summary>
        private static void CheckSilverTreeTaken(UWGameSession session, RecordingUsePort port, UWLevel level, UWObject coin)
        {
            UWInventoryModel inventory = session.PlayerState.Inventory;
            UWObject tree = WorldThingAt(level, UWSilverTreeRules.TreeObjectId, coin);

            session.Story.SilverTreeLevel = 1;

            string taken = UseLog(session.Use, port, tree);
            UWObject seed = inventory.CursorItem;

            Check.Str("session use UW1: the silver tree withers without a tail, a tenacious seed on the pointer, its level forgotten",
                taken + " " + LiesInWorld(level, tree) + " " + (seed != null && seed.ID == UWSilverTreeRules.SeedObjectId && seed.DoorDirection)
                + " " + session.Story.SilverTreeLevel, "Used [say " + UWSilverTreeRules.WithersMessage + "] False True 0");
            inventory.TakeCursorItem();

            tree = WorldThingAt(level, UWSilverTreeRules.TreeObjectId, coin);
            port.PicksUpIntoBags = true;
            session.Use.Use(tree);
            port.PicksUpIntoBags = false;
            seed = System.Array.Find(inventory.Backpack, item => item != null && item.ID == UWSilverTreeRules.SeedObjectId);

            Check.Bool("session use UW1: ... into the bags where the scheme picks up so", inventory.CursorItem == null && seed != null, true);

            if (seed != null)
                inventory.RemoveItem(seed);
        }

        /// <summary>
        /// THE CARRIED USE: UseObj with how 1 through the same session and port - the container, the
        /// rune bag, the light, the two-object use, each with its tail (no trap hosts here: the tail shows as the spell);
        /// a plain thing Plain with its tail, a broken wand without; the map; in a conversation only a container; a spell
        /// cast on use makes the plain thing Used; each game's own bodies.
        /// </summary>
        private static void CheckCarriedUseOfGame(UWGameSession session, UWSessionUse use, RecordingUsePort port, bool isUw2, string game)
        {
            string pre = "session carried use " + game + ": ";

            Check.Str(pre + "a sack opens, the rune bag shows its runes, a torch not in a hand says so, a lockpick waits for its lock",
                CarriedLog(use, port, 0x80) + " | " + CarriedLog(use, port, UWObjectIds.RuneBag) + " | "
                + CarriedLog(use, port, UWObjectMechanics.TorchObjectId) + " | " + CarriedLog(use, port, UWObjectMechanics.LockpickObjectId),
                "Used [open, trigger] | Used [runes, trigger] | Used [say "
                + (isUw2 ? 139 : 125) + ", trigger] | Used [useon carried, trigger]");
            Check.Str(pre + "a coin and the lock have no use of their own (the tail runs), a broken wand nothing at all",
                CarriedLog(use, port, HandCoinId) + " | " + CarriedLog(use, port, UWObjectMechanics.LockObjectId) + " | "
                + CarriedLog(use, port, 0x9C), "Plain [trigger] | Plain [trigger] | Plain []");
            Check.Str(pre + "the anvil and the bones wait for their target",
                CarriedLog(use, port, UWObjectMechanics.AnvilObjectId) + " | " + CarriedLog(use, port, 0xC2),
                "Used [useon carried, trigger] | Used [useon carried, trigger]");

            // A SPELL OF ITS OWN (a ring's): cast on use, one charge spent, and the thing counts as used.
            UWObject ring = new UWObject((ushort)HandCoinId);
            UWObject charge = new UWObject(UWEnchantSpellRulesUw2.SpellObjectId)
            {
                HasQuantity = true, Quality = 2, Quantity = 512 + 8, Flags = 0x4 | 0x8
            };

            ring.Contents.Add(charge);
            port.Log.Clear();
            Check.Str(pre + "a coin casting its spell on use is used, a charge goes",
                use.UseCarried(ring) + " " + LogOf(port) + " " + charge.Quality, "Used [trigger] 1");

            Check.Str(pre + "a conversation refuses the containers but the rune bag onto the pointer",
                UWConversationTrade.RefusesContainer(new UWObject(0x80)) + " " + UWConversationTrade.RefusesContainer(new UWObject((ushort)UWObjectIds.RuneBag))
                + " " + UWConversationTrade.RefusesContainer(new UWObject((ushort)HandCoinId)), "True False False");

            session.Program.ClockHolds.SetTalking(true);

            try
            {
                Check.Str(pre + "in a conversation only a container answers (not the rune bag)",
                    CarriedLog(use, port, HandCoinId) + " | " + CarriedLog(use, port, 0x80) + " | "
                    + CarriedLog(use, port, UWObjectIds.RuneBag), "Refused [] | Used [open, trigger] | Refused []");
            }
            finally
            {
                session.Program.ClockHolds.SetTalking(false);
            }

            Check.Str(pre + "null is refused", use.UseCarried(null).ToString(), "Refused");

            if (isUw2)
            {
                Check.Str(pre + "the map unrolls (" + (UWReadRulesUw2.UnrollString + 1) + "), a book is read, class 0xD does nothing",
                    CarriedLog(use, port, UWReadRulesUw2.Map) + " | " + CarriedLog(use, port, 0x130) + " | "
                    + CarriedLog(use, port, 0x13D), "Used [say " + (UWReadRulesUw2.UnrollString + 1) + ", map] | Used [reading "
                    + UWReadRulesUw2.Use(new UWObject(0x130), true).Kind + "] | Plain []");
                Check.Str(pre + "the watch and the crystal speak, the bottle and the horn are tools, the bedroll sleeps, a key gem waits",
                    CarriedLog(use, port, UWReadRulesUw2.Pocketwatch) + " | " + CarriedLog(use, port, UWReadRulesUw2.StorageCrystal)
                    + " | " + CarriedLog(use, port, UWToolRulesUw2.StopperedBottle) + " | " + CarriedLog(use, port, UWToolRulesUw2.Horn)
                    + " | " + CarriedLog(use, port, UWSleepRules.BedrollObjectId) + " | " + CarriedLog(use, port, 0x118),
                    "Used [line, trigger] | Used [line, trigger] | Used [tool, trigger] | Used [tool, trigger]"
                    + " | Used [camp bedroll, trigger] | Used [useon carried, trigger]");
                Check.Str(pre + "a potion of UseReag and an apple are eaten without the tail but with the meal's own traps, a plant with both",
                    CarriedLog(use, port, 0xE1) + " | " + CarriedLog(use, port, 0xB0) + " | " + CarriedLog(use, port, 0xCE),
                    "Used [sound 30, line, trigger] | Used [line] | Used [sound 37, line, trigger, trigger]");
            }
            else
            {
                Check.Str(pre + "the map opens without a word, a book is read, the bedroll makes camp",
                    CarriedLog(use, port, UWObjectMechanics.MapObjectId) + " | " + CarriedLog(use, port, 0x130) + " | "
                    + CarriedLog(use, port, UWItemUse.BedrollObjectId), "Used [map] | Used [read] | Used [camp bedroll, trigger]");
                Check.Str(pre + "an apple is eaten without the tail, the dead rotworm with it",
                    CarriedLog(use, port, 0xB0) + " | " + CarriedLog(use, port, 0xD9), "Used [say 127] | Used [say 235, trigger]");
            }
        }

        /// <summary>
        /// USE-ON: UseThing's wait and ObjectActor in the core for both games - the line, the
        /// cancel, a click in reach, too far with the game's line for every waiting thing (the anvil too), a click on
        /// nothing, the pole staying after a carried target and its switch used from afar with the tail, the anvil's repair,
        /// the rock hammer by the core's rule, a door's lock from the session's doors.
        /// </summary>
        private static void CheckUseOnOfGame(UWGameSession session, RecordingUsePort port, UWLevel level, UWObject coin,
            bool isUw2, string game, System.Action standFar, System.Action standNear)
        {
            UWSessionUse use = session.Use;
            string pre = "session use-on " + game + ": ";
            int far = session.Game.Facts.Objects.CannotReachToTakeString;
            UWObject key = new UWObject(0x102);
            UWObject pole = new UWObject((ushort)UWObjectMechanics.PoleObjectId);
            UWObject anvil = new UWObject((ushort)UWObjectMechanics.AnvilObjectId);

            port.Log.Clear();
            use.BeginUseOn(key);

            string begin = LogOf(port) + " " + (use.Waiting == key);

            use.CancelUseOn();
            Check.Str(pre + "the key waits with its line, a cancel ends it", begin + " | " + LogOf(port) + " " + (use.Waiting == null),
                "[line] True | [line, ended] True");

            Check.Str(pre + "the key on a thing in reach (no lock), on nothing, too far (the game's line)",
                UseOnWorldLog(use, port, key, coin) + " | " + UseOnWorldLog(use, port, key, null) + " | "
                + Far(standFar, standNear, () => UseOnWorldLog(use, port, key, coin)),
                "[line, ended, say 4] | [line, ended] | [line, ended, say " + far + "]");
            Check.Str(pre + "the anvil in the view: nothing in reach, the reach's line too far; on a carried sword the repair's question",
                UseOnWorldLog(use, port, anvil, coin) + " | "
                + Far(standFar, standNear, () => UseOnWorldLog(use, port, anvil, coin)) + " | "
                + UseOnCarriedLog(use, port, anvil, new UWObject(RepairSwordId) { Quality = 20 }) + " " + session.Prompt.IsAskingYesNo,
                "[line, ended] | [line, ended, say " + far + "] | [line, ended] True");
            session.Prompt.Answer(false);

            port.Log.Clear();
            use.BeginUseOn(pole);
            use.ApplyOnCarried(coin);

            string poleStays = LogOf(port) + " " + (use.Waiting == pole);

            port.Log.Clear();
            use.ApplyOnCarried(null);
            Check.Str(pre + "the pole on a carried thing refuses and stays (both games), an empty place ends it",
                poleStays + " | " + LogOf(port) + " " + (use.Waiting == null),
                "[line, say " + (isUw2 ? UWToolRulesUw2.PoleCannotString : UWItemTargetRules.PoleCannotBeUsedMessage) + "] True | [ended] True");
            Check.Str(pre + "the pole on a switch: the line, then the switch used from afar with its tail",
                UseOnWorldLog(use, port, pole, UseThingAt(0x170, coin)), isUw2
                    ? "[line, ended, say " + UWToolRulesUw2.PoleTriggersString + ", trigger, trigger]"
                    : "[line, ended, say " + UWItemTargetRules.PoleTriggersSwitchMessage + ", sound " + UWSoundEffectId.Lockpick + ", trigger]");

            UWObject boulder = WorldThingAt(level, UWObjectIds.MediumBoulder, coin);

            Check.Str(pre + "the rock hammer: no effect on a coin, a boulder breaks and is gone",
                UseOnWorldLog(use, port, new UWObject((ushort)UWObjectMechanics.RockHammerObjectId), coin) + " | "
                + UseOnWorldLog(use, port, new UWObject((ushort)UWObjectMechanics.RockHammerObjectId),
                    boulder) + " " + LiesInWorld(level, boulder),
                "[line, ended, say " + Rows(isUw2).NoEffectLine + "] | [line, ended, say " + Rows(isUw2).RockBreaksLine + "] False");
            Check.Str(pre + "the oil flask on a carried coin, the bones on a coin",
                UseOnCarriedLog(use, port, new UWObject((ushort)UWObjectMechanics.OilFlaskObjectId), new UWObject(0xA0)) + " | "
                + UseOnWorldLog(use, port, new UWObject((ushort)UWEndgameRules.FirstBonesObjectId), coin),
                "[line, ended, say " + (isUw2 ? 193 : 178) + "] | [line, ended, say " + Rows(isUw2).NoEffectLine + "]");

            // A DOOR from the session's doors: the key and the spike find it there.
            UWObject door = UseThingAt(0x140, coin);

            session.World.Doors.Add(new UWDoorActor(door, UWDoorMotion.Door(), null,
                new FakeDoorHost { Level = level, Session = session }));
            Check.Str(pre + "a closed door from the session's doors: the key, the spike",
                UseOnWorldLog(use, port, key, door) + " | "
                + UseOnWorldLog(use, port, new UWObject((ushort)UWObjectMechanics.SpikeObjectId), door),
                isUw2 ? "[line, ended, say 4] | [line, ended]" : "[line, ended, say 4] | [line, ended, say 130]");
        }

        /// <summary>
        /// THE QUESTION, THE LOOK AND THE TALK: the session's yes or no question holds the game
        /// until the frame after its answer and takes one at a time; the bridge's use speaks (the core's RectLook), the
        /// second game's bottle and horn work from the world; the look in the world says its lines and then sets off the
        /// look trigger, in the pack the trigger first; TalkTo for both games - nothing, a thing, the game's own (the first
        /// game's shrine and silent decal, the second game's wisp), a creature turned against the player, one that answers
        /// on its slot.
        /// </summary>
        private static void CheckLookAndTalkOfGame(UWGameSession session, RecordingUsePort port, UWLevel level, UWObject coin,
            DataImport data, bool isUw2, string game)
        {
            UWSessionUse use = session.Use;
            UWSessionPrompt prompt = session.Prompt;
            bool? answer = null;

            // THE QUESTION: one at a time, the game held until the frame after the answer.
            bool first = prompt.Ask("Smoke? ", yes => answer = yes);
            bool second = prompt.Ask("Again? ", null);
            string shown = prompt.Question.PromptText;
            bool held = session.Program.ClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            prompt.Answer(false);

            bool heldInFrame = session.Program.ClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            session.BeginFrame(new UWFrameInput(0.01, false, false));

            Check.Str("session question " + game + ": asked once, the second refused, \"Yes\" shown, the game held, the answer no",
                first + " " + second + " " + shown + " " + held + " " + answer, "True False Smoke? Yes True False");
            Check.Str("session question " + game + ": still held in the answer's frame, free from the next",
                heldInFrame + " " + session.Program.ClockHolds.IsHeldBy(UWClockHolds.QuestionHold), "True False");

            // THE BRIDGE'S USE (RectLook with -1): "You see a bridge.", with flags of 2 and more the floor they name.
            UWObject bridge = UseThingAt(0x164, coin);
            UWObject floorBridge = UseThingAt(0x164, coin);

            floorBridge.Flags = 2;

            Check.Str("session use " + game + ": a bridge says its line (" + session.Game.Facts.Use.BridgeString + "), one with flags 2 its floor",
                UseLog(use, port, bridge) + " | " + UseLog(use, port, floorBridge),
                "Used [say " + session.Game.Facts.Use.BridgeString + ", trigger] | Used [line, trigger]");

            if (isUw2)
                Check.Str("session use UW2: the stoppered bottle and the horn work from the world (UseUnique asks no how)",
                    UseLog(use, port, UseThingAt(UWToolRulesUw2.StopperedBottle, coin)) + " | "
                    + UseLog(use, port, UseThingAt(UWToolRulesUw2.Horn, coin)), "Used [tool, trigger] | Used [tool, trigger]");

            // THE LOOK: in the world the lines, then the trigger (no trap on a coin); in the pack the trigger first.
            UWSessionLook look = session.Look;

            port.Log.Clear();
            look.LookAtWorld(coin, true);

            string world = LogOf(port);

            port.Log.Clear();
            look.LookAtCarried(coin);

            string carried = LogOf(port);

            Check.Str("session look " + game + ": in the world the lines and then the trigger, in the pack the trigger first",
                world + " | " + carried, "[look line, trigger] | [trigger, carried look]");

            // THE TALK: nothing, a thing, the game's own, a creature against the player, one that answers.
            UWSessionTalk talk = session.Talk;
            IUWConversationVariant variant = session.Game.Conversation;
            UWConversationFacts variantFacts = session.Game.Facts.Conversation;
            string nothing = "say " + variantFacts.NothingToTalkString;
            UWObjectFacts objectFacts = session.Game.Facts.Objects;

            Check.Str("click lines " + game + ": use, get and talk on nothing, get on what is not taken",
                data.GameData.Texts.General(objectFacts.NothingToUseString) + " " + data.GameData.Texts.General(objectFacts.NothingToGetString)
                + " " + data.GameData.Texts.General(variantFacts.NothingToTalkString) + " " + data.GameData.Texts.General(objectFacts.CannotPickUpString),
                "You cannot use that. Nothing to get. You cannot talk to that. You cannot pick that up.");

            // Who is talked to: a creature in both, a wisp in the second game, the shrine by the modern E in the first.
            UWObject wisp = new UWObject((ushort)UWTalkRulesUw2.WispId);
            UWObject shrineThing = new UWObject((ushort)UWShrineRules.ShrineObjectId);

            Check.Str("talk by a drag " + game + ": a creature, a coin, a wisp; the modern use talks to: a coin, the shrine",
                variant.IsTalkedTo(new UWNpc(0x44) { ID = 0x44 }) + " " + variant.IsTalkedTo(coin) + " " + variant.IsTalkedTo(wisp) + " "
                + variant.AnswersTalk(session, coin) + " " + variant.AnswersTalk(session, shrineThing),
                isUw2 ? "True False True False False" : "True False False False True");

            Check.Str("session talk " + game + ": nothing and a coin cannot be talked to", TalkLog(talk, port, null) + " | "
                + TalkLog(talk, port, coin), "False [" + nothing + "] | False [line]");

            if (isUw2)
                Check.Str("session talk UW2: a wisp talks through its stand-in (slot 0x30)",
                    TalkLog(talk, port, new UWObject((ushort)UWTalkRulesUw2.WispId)), "True [talk " + UWTalkRulesUw2.WispWhoami + "]");
            else
            {
                string shrine = TalkLog(talk, port, new UWObject((ushort)UWShrineRules.ShrineObjectId)) + " " + session.Prompt.IsTyping;

                // The mantra typed and answered: the shrine's rules chant it.
                foreach (char letter in "Ra")
                    session.Prompt.Type(letter);

                session.Prompt.AnswerText();

                Check.Str("session talk UW1: the shrine asks the mantra and chants the answer, the decal without the princess says nothing",
                    shrine + " " + LogOf(port) + " | " + TalkLog(talk, port, new UWObject((ushort)UWClickRules.SpecialDecorationObjectId)),
                    "False [] True [say 27, line] | False []");
            }

            UWNpc against = new UWNpc(0x44) { ID = 0x44, WhoAmI = 0, Goal = 5, GTarg = 1, Attitude = 1 };

            Check.Str("session talk " + game + ": a creature fighting the player gives no response", TalkLog(talk, port, against),
                "False [line]");

            UWNpc partner = null;
            int slot = 0;

            foreach (UWObject obj in level.Masterlist)
            {
                if (obj is UWNpc npc && npc.WhoAmI != 0 && new UWTalkRules(session.Game).Answer(npc, data.GameData.Conversations, false, out slot) == UWTalkRules.AnswerEnum.Talks)
                {
                    partner = npc;
                    break;
                }
            }

            Check.Str("session talk " + game + ": the first willing creature of level 1 talks on its whoami's slot",
                partner != null ? TalkLog(talk, port, partner) + " " + (slot == partner.WhoAmI) : "none",
                "True [talk " + slot + "] True");
            Check.Str("session talk: the slot of a creature without whoami is its class's", new UWTalkRules(UWGameProfiles.Uw1).SlotOf(new UWNpc(0x4A) { ID = 0x4A })
                .ToString("X"), "10A");
        }

        /// <summary>
        /// THE COUNT, THE TEXT, THE HOLD, THE COMMAND AND THE CAMP: "Move how many?" and the
        /// typed text are the session's questions beside the yes or no one, one at a time; the input stays the question's
        /// through the answer's frame and, when a mouse button answered, until the buttons are up, the clock with it; the
        /// command mode is deal_with_icons for both games (the lit icon off again, the fight the record's drawn weapon, any
        /// other icon sheathes it, the weapon hand's toggle); camp sleeps in a carried bedroll, else on the ground, and not
        /// while a night is shown.
        /// </summary>
        private static void CheckQuestionsAndCommandOfGame(UWGameSession session, RecordingUsePort port, string game)
        {
            UWSessionPrompt prompt = session.Prompt;
            int counted = -1;

            // THE COUNT: one at a time, the number clamped to the stack, a cancel takes nothing.
            bool asked = prompt.AskCount(5, count => counted = count);
            bool other = prompt.Ask("Smoke? ", null);

            prompt.AnswerCount(9);

            int clamped = counted;

            prompt.AskCount(5, count => counted = count);
            prompt.AnswerCount(0);

            Check.Str("session question " + game + ": the count asked, a yes or no refused meanwhile, 9 of 5 takes 5, a cancel none",
                asked + " " + other + " " + clamped + " " + counted, "True False 5 0");

            // THE TEXT: ten letters at most, backspace, the empty answer, the drop tells nobody.
            string typed = null;

            prompt.AskText("Chant: ", 3, text => typed = text);

            foreach (char letter in "Ohm!")
                prompt.Type(letter);

            string full = prompt.Text;

            prompt.Backspace();
            prompt.AnswerText();

            string answered = typed;

            prompt.AskText("Chant: ", 3, text => typed = text);
            prompt.Type('X');
            prompt.AnswerText(true);

            string empty = typed;

            typed = "untouched";
            prompt.AskText("Chant: ", 3, text => typed = text);
            prompt.DropText();

            Check.Str("session question " + game + ": the text keeps three of four letters, backspace, the empty answer, a drop answers nothing",
                full + " " + answered + " [" + empty + "] " + typed, "Ohm Oh [] untouched");

            // THE HOLD: through the answer's frame; answered by a button, until the buttons are up.
            session.BeginFrame(new UWFrameInput(0.01, false, false));
            prompt.Ask("Smoke? ", null);

            bool asking = prompt.HoldsInput && session.Program.ClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            prompt.Answer(true, true);

            bool answerFrame = prompt.HoldsInput;

            session.BeginFrame(new UWFrameInput(0.01, false, false, true));

            bool buttonHeld = prompt.HoldsInput && session.Program.ClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            session.BeginFrame(new UWFrameInput(0.01, false, false, false));

            bool free = !prompt.HoldsInput && !session.Program.ClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            prompt.AskCount(3, null);
            prompt.AnswerCount(1);

            bool keyFrame = prompt.HoldsInput;

            session.BeginFrame(new UWFrameInput(0.01, false, false, true));

            Check.Str("session question " + game + ": asked held, the answer's frame held, a button answer held while the button is, then free; a key answer free the next frame",
                asking + " " + answerFrame + " " + buttonHeld + " " + free + " " + keyFrame + " " + prompt.HoldsInput,
                "True True True True True False");

            // THE COMMAND MODE.
            UWSessionCommand command = session.Command;
            FightMusicPort music = new FightMusicPort();
            IUWPresentationPort shownBefore = session.Ports.Presentation;

            session.Ports.Presentation = music;

            try
            {
                command.Choose(UWCommandMode.Look);

                string look = command.Mode + " " + command.ShowsRedX;

                command.Choose(UWCommandMode.Look);

                string off = command.Mode.ToString();

                command.Choose(UWCommandMode.Talk);
                command.Choose(UWCommandMode.Fight);

                string fight = command.Mode + " " + session.PlayerState.IsWeaponDrawn;

                command.Choose(UWCommandMode.Use);

                string use = command.Mode + " " + session.PlayerState.IsWeaponDrawn;

                command.Choose(UWCommandMode.Options);
                command.ToggleFight();
                command.ToggleFight();

                Check.Str("session command " + game + ": look lit (the red X), off again, talk, the fight draws, use sheathes, options nothing, the hand toggles; the music hears of each fight",
                    look + " | " + off + " | " + fight + " | " + use + " | " + command.Mode + " | " + string.Join(" ", music.Changes),
                    "Look True | None | Fight True | Use False | None | Drawn Sheathed Drawn PutAway");

                // A begun strike is dropped by every change, the icon's and the hand's.
                command.PickFight();
                session.PlayerState.Attack.BlowPending = true;
                command.Choose(UWCommandMode.Look);

                bool afterIcon = session.PlayerState.Attack.BlowPending;

                command.PickFight();
                session.PlayerState.Attack.BlowPending = true;
                command.ToggleFight();

                // The second game's hand ends the swing itself, which needs one under way: the session tick's check.
                if (session.Game.Facts.Combat.PuntForgetsTheSwing)
                    Check.Str("session command " + game + ": the strike under way is dropped by the icon and by the hand",
                        afterIcon + " " + session.PlayerState.Attack.BlowPending, "False False");
            }
            finally
            {
                session.Ports.Presentation = shownBefore;
            }

            // CAMP: on the ground, with a bedroll in it, not while a night is shown.
            UWInventoryModel inventory = session.PlayerState.Inventory;

            port.Log.Clear();
            session.Use.Camp();

            UWObject bedroll = new UWObject((ushort)UWSleepRules.BedrollObjectId);

            inventory.PickUpToCursor(bedroll);
            inventory.DropCursorItemInFirstFreeBackpackSlot();
            session.Use.Camp();
            session.Program.ClockHolds.Hold(UWClockHolds.NightHold);

            bool night;

            try
            {
                night = session.Use.Camp();
            }
            finally
            {
                session.Program.ClockHolds.Release(UWClockHolds.NightHold);
            }

            Check.Str("session camp " + game + ": on the ground, in a carried bedroll, refused while a night is shown",
                LogOf(port) + " " + night, "[camp ground, camp bedroll] False");

            // The key and the button ask CanCamp: a character with an inventory, and in the second game no paralysis.
            string able = session.Use.CanCamp.ToString();
            UWPlayerRecordUw2 paralysed = session.PlayerState.Record.FileUw2;

            if (paralysed != null)
            {
                paralysed.SetParalysis(3);
                able += " " + session.Use.CanCamp;
                paralysed.SetParalysis(0);
            }

            Check.Str("session camp " + game + ": CanCamp, paralysed", able, paralysed != null ? "True False" : "True");

            // The track key asks CanTrack: in the second game neither paralysed nor in the black of a night.
            string track = session.Casting.CanTrack.ToString();

            session.Program.ClockHolds.Hold(UWClockHolds.NightHold);
            track += " " + session.Casting.CanTrack;
            session.Program.ClockHolds.Release(UWClockHolds.NightHold);

            if (paralysed != null)
            {
                paralysed.SetParalysis(3);
                track += " " + session.Casting.CanTrack;
                paralysed.SetParalysis(0);
            }

            Check.Str("session track " + game + ": CanTrack, in a night, paralysed", track, paralysed != null ? "True False False" : "True True");
        }

        private static string TalkLog(UWSessionTalk talk, RecordingUsePort port, UWObject obj)
        {
            port.Log.Clear();

            bool talks = talk.TalkTo(obj);

            return talks + " " + LogOf(port);
        }

        private static UWToolRows Rows(bool isUw2)
        {
            return isUw2 ? UWToolRows.Uw2 : UWToolRows.Uw1;
        }

        private static string LogOf(RecordingUsePort port)
        {
            return "[" + string.Join(", ", port.Log) + "]";
        }

        /// <summary>obj waits and the click in the view names target (null: nothing).</summary>
        private static string UseOnWorldLog(UWSessionUse use, RecordingUsePort port, UWObject obj, UWObject target)
        {
            port.Log.Clear();
            use.BeginUseOn(obj);
            use.ApplyOnWorld(target);

            return LogOf(port);
        }

        /// <summary>obj waits and the click in the pack names target; the mode ended after, or not.</summary>
        private static string UseOnCarriedLog(UWSessionUse use, RecordingUsePort port, UWObject obj, UWObject target)
        {
            port.Log.Clear();
            use.BeginUseOn(obj);
            use.ApplyOnCarried(target);

            string log = LogOf(port);

            use.CancelUseOn();

            return log;
        }

        private static string Far(System.Action standFar, System.Action standNear, System.Func<string> act)
        {
            standFar();

            try
            {
                return act();
            }
            finally
            {
                standNear();
            }
        }

        /// <summary>A carried thing of id used, with what the port was asked.</summary>
        private static string CarriedLog(UWSessionUse use, RecordingUsePort port, int id)
        {
            port.Log.Clear();

            UWUseOutcome outcome = use.UseCarried(new UWObject((ushort)id));

            return outcome + " [" + string.Join(", ", port.Log) + "]";
        }

        /// <summary>A thing of id lying where at lies (the record's tile and spot: what the reach measures).</summary>
        private static UWObject UseThingAt(int id, UWObject at)
        {
            return new UWObject((ushort)id)
            {
                TileX = at.TileX, TileY = at.TileY, XPos = at.XPos, YPos = at.YPos, ZPos = at.ZPos
            };
        }

        private static string UseLog(UWSessionUse use, RecordingUsePort port, UWObject obj)
        {
            port.Log.Clear();

            UWUseOutcome outcome = use.Use(obj);

            return outcome + " [" + string.Join(", ", port.Log) + "]";
        }
    }
}

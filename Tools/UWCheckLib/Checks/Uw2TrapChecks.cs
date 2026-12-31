using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE SECOND GAME'S TRIGGERS AND TRAP CHAINS (UWTrapRulesUw2): the trigger modes against OBJECTS.DAT, the setter test,
        /// do_math_op, the numbered variables and the variable check; on the game's own levels a one-shot set-variable chain
        /// and a variable check with its damage trap behind it.
        /// </summary>
        private void CheckUw2Traps(CheckContext context)
        {
            Check.Group("The second game's triggers and trap chains (G3 part H1)");

            Check.Str("uw2 traps: the mode of 0x1A0-0x1AC (and the same for 0x1B0-0x1BC)",
                string.Join(" ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0, 13), i => UWTrapRulesUw2.ModeOf(0x1A0 + i).ToString("X")))
                + " | " + UWTrapRulesUw2.ModeOf(0x1B4).ToString("X"),
                "0 2 4 5 7 F 6 E B A 8 9 C | 7");
            Check.Str("uw2 traps: triggers are minor 2 and 3, traps minor 0 and 1",
                UWTrapRulesUw2.IsTrigger(0x1A0) + " " + UWTrapRulesUw2.IsTrigger(0x1BF) + " " + UWTrapRulesUw2.IsTrigger(0x19F) + " "
                + UWTrapRulesUw2.IsTrap(0x180) + " " + UWTrapRulesUw2.IsTrap(0x1A0),
                "True True False True False");

            // UseTrigger's setter test: the player bit 11, a creature bit 12, a thing bit 9 (the first game lets a thing
            // through unless the trigger is enchanted without bit 11).
            UWObject playerOnly = new UWObject(0x1A0) { Flags = 4 };
            UWObject thingToo = new UWObject(0x1A0) { Flags = 5 };
            UWObject creatureOnly = new UWObject(0x1A0) { Flags = 8 };

            Check.Str("uw2 traps: who sets off flags 4, 5 and 8 (player creature thing), and the first game's thing for flags 4",
                Setters(playerOnly) + " " + Setters(thingToo) + " " + Setters(creatureOnly) + " "
                + UWTrapRules.MaySetOff(playerOnly, UWTrapRules.Setter.Thing),
                "100 101 010 True");

            Check.Str("uw2 traps: do_math_op's eight ops on 6 and 3, and 9 for an unknown op",
                UWTrapRulesUw2.DoMathOp(6, 0, 3) + " " + UWTrapRulesUw2.DoMathOp(6, 1, 3) + " " + UWTrapRulesUw2.DoMathOp(6, 2, 3) + " "
                + UWTrapRulesUw2.DoMathOp(6, 3, 3) + " " + UWTrapRulesUw2.DoMathOp(6, 4, 3) + " " + UWTrapRulesUw2.DoMathOp(6, 5, 3) + " "
                + UWTrapRulesUw2.DoMathOp(6, 6, 3) + " " + UWTrapRulesUw2.DoMathOp(6, 7, 3) + " " + UWTrapRulesUw2.DoMathOp(3, 7, 3) + " "
                + UWTrapRulesUw2.DoMathOp(9, 8, 3),
                "9 3 3 2 7 5 48 0 4 9");

            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            // A game variable keeps a byte; a quest bit is set by right > 0, toggled by op 5, left by op 1; a quest byte
            // and an X clock take the op.
            file.SetNumbered(5, 2, 300);
            file.SetNumbered(0x105, 2, 3);
            int questSet = file.GetNumbered(0x105);
            file.SetNumbered(0x105, 1, 0);
            int questKept = file.GetNumbered(0x105);
            file.SetNumbered(0x105, 5, 0);
            file.SetNumbered(0x181, 2, 7);
            file.SetNumbered(0x181, 0, 5);
            file.SetNumbered(0x19E, 4, 0x11);

            Check.Str("uw2 traps: numbered variables - var 5 := 300 keeps 44; quest 5 set, kept by op 1, toggled; quest byte 1 7 + 5; X clock 14 | 0x11",
                file.GetNumbered(5) + " " + questSet + questKept + file.GetNumbered(0x105) + " "
                + file.GetNumbered(0x181) + " " + file.GetNumbered(0x19E),
                "44 110 12 17");

            // The set trap's variable and value, the check trap's range and expectation.
            UWObject set = new UWObject((ushort)UWObjectMechanics.SetVariableTrapId) { ZPos = 17, XPos = 3, Quality = 0, Owner = 1, Heading = 2 };
            UWObject check = new UWObject((ushort)UWObjectMechanics.CheckVariableTrapId) { ZPos = 10, XPos = 0, Heading = 2, Quality = 0, Owner = 13, YPos = 6 };

            file.SetNumbered(10, 2, 1);
            file.SetNumbered(11, 2, 5);
            file.SetNumbered(12, 2, 6);

            Check.Str("uw2 traps: a set trap of z 17 fine x 3 names X clock 1 (0x191) with 1; a check of vars 10-12 packs 1 5 6 = 0x6E against (13 << 3) | 6",
                "0x" + UWTrapRulesUw2.SetVariableIndex(set).ToString("X") + " " + UWTrapRulesUw2.SetVariableValue(set) + " "
                + Session.TrapRulesUw2.CheckVariableValue(check, file) + " " + UWTrapRulesUw2.CheckVariableExpected(check) + " "
                + Session.TrapRulesUw2.CheckVariableHolds(check, file),
                "0x191 1 110 110 True");

            check.XPos = 4;

            Check.Str("uw2 traps: fine x bit 2 sums the range instead (1 + 5 + 6)", Session.TrapRulesUw2.CheckVariableValue(check, file).ToString(), "12");

            Check.Str("uw2 traps: the text index (quality * 32 + owner & 31, ours + 1) and the chain's end (door only with an owner)",
                UWTrapRulesUw2.TextIndex(new UWObject((ushort)UWObjectMechanics.TextStringTrapId) { Quality = 2, Owner = 0x24 }) + " "
                + UWTrapRulesUw2.EndsChain(new UWObject((ushort)UWObjectMechanics.DoorTrapId) { Owner = 0 }) + " "
                + UWTrapRulesUw2.EndsChain(new UWObject((ushort)UWObjectMechanics.DoorTrapId) { Owner = 3 }) + " "
                + UWTrapRulesUw2.EndsChain(new UWObject((ushort)UWObjectMechanics.DeleteObjectTrapId)),
                "69 False True True");

            IUWGameProfile uw2 = UWGameProfiles.Uw2;
            UWGameSession tables = new UWGameSession(uw2);

            Check.Str("uw2 traps: the profile's tables - built kinds (H1a, H1b, H3: the jump), the general hacks (H6: 2)",
                tables.TrapKinds.IsHandled(UWTeleportUw2.TrapId) + " " + tables.TrapKinds.IsHandled(UWObjectMechanics.DamageTrapId) + " "
                + tables.TrapKinds.IsHandled(UWObjectMechanics.ChangeTerrainTrapId) + " " + tables.TrapKinds.IsHandled(UWObjectMechanics.SpellTrapId) + " "
                + tables.TrapKinds.IsHandled(UWObjectMechanics.InventoryTrapId) + " " + tables.TrapKinds.IsHandled(0x192) + " "
                + tables.DoActions.IsHandled(2) + " " + uw2.Traps.SwapsLock(0) + " " + uw2.Traps.SwapsLock(1),
                "True True True True True True True False True");

            // H1b: what a trap as the caster casts, ObjWorn, and change_terrain's filter.
            Check.Str("uw2 traps: a spell trap casts 5/3, 11/9 (Tremor), 13/5, 14/4, 6/1 - not 0/0, 4/1, 9/1, 10/1, 11/2",
                UWTrapRulesUw2.SpellTrapCasts(5, 3) + " " + UWTrapRulesUw2.SpellTrapCasts(11, 9) + " " + UWTrapRulesUw2.SpellTrapCasts(13, 5) + " "
                + UWTrapRulesUw2.SpellTrapCasts(14, 4) + " " + UWTrapRulesUw2.SpellTrapCasts(6, 1) + " | " + UWTrapRulesUw2.SpellTrapCasts(0, 0) + " "
                + UWTrapRulesUw2.SpellTrapCasts(4, 1) + " " + UWTrapRulesUw2.SpellTrapCasts(9, 1) + " " + UWTrapRulesUw2.SpellTrapCasts(10, 1) + " "
                + UWTrapRulesUw2.SpellTrapCasts(11, 2),
                "True True True True True | False False False False False");
            Check.Str("uw2 traps: ObjWorn - armour slot 0, ring 9, a shield 0x3B in hand 7 (right-handed) or 8 (lefty), a sword there not, slot 11 not",
                UWTrapRulesUw2.ObjWorn(0x20, 0, false) + " " + UWTrapRulesUw2.ObjWorn(0x38, 9, false) + " " + UWTrapRulesUw2.ObjWorn(0x3B, 7, false) + " "
                + UWTrapRulesUw2.ObjWorn(0x3B, 8, true) + " " + UWTrapRulesUw2.ObjWorn(0x3B, 8, false) + " " + UWTrapRulesUw2.ObjWorn(0x04, 7, false) + " "
                + UWTrapRulesUw2.ObjWorn(0x20, 11, false),
                "True True True True False False False");

            Check.Str("uw2 traps: filter - on the square anything but traps and doors; from a neighbour nothing without a radius, nor off the old floor when it sinks",
                UWTrapRulesUw2.TerrainMoves(new UWObject(0x95) { ZPos = 0 }, 5, 5, 5, 5, 2, 5, null) + " "
                + UWTrapRulesUw2.TerrainMoves(new UWObject(0x1A0), 5, 5, 5, 5, 2, 5, null) + " "
                + UWTrapRulesUw2.TerrainMoves(new UWObject(0x140), 5, 5, 5, 5, 2, 5, null) + " "
                + UWTrapRulesUw2.TerrainMoves(new UWObject(0x95) { XPos = 7, YPos = 3, ZPos = 16 }, 4, 5, 5, 5, 2, 5, null) + " "
                + UWTrapRulesUw2.TerrainMoves(new UWObject(0x95) { XPos = 7, YPos = 3, ZPos = 8 }, 4, 5, 5, 5, 2, 1, null),
                "True False False False False");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2 trap chains", "no second game here: skipped");

                return;
            }

            byte[] objects = File.ReadAllBytes(Path.Combine(data, "OBJECTS.DAT"));
            string modes = string.Empty;
            string ours = string.Empty;

            for (int at = 0; at < UWTrapRulesUw2.ModeTableLength; at++)
            {
                modes += objects[UWTrapRulesUw2.ModeTableOffset + at].ToString("X");
                ours += UWTrapRulesUw2.ModeOf(0x1A0 + at).ToString("X");
            }

            Check.Str("uw2 traps: the mode table is OBJECTS.DAT's (trap_init at 0xD92)", ours, modes);

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            // Level 3, 15/53 and 16/53: two one-shot move triggers (flags 4) aim at one set-variable trap (flags 2) that
            // sets X clock 1, the castle's plot, to 1. Set off once, the trap and both triggers are gone.
            FakeTrapHost host = new FakeTrapHost(_context, import, 2);

            host.Fake.SessionOf = import.Session;

            UWObject first = FindTrigger(import.Session.World.Levels[2], 15, 53, 0x1A0);
            UWObject second = FindTrigger(import.Session.World.Levels[2], 16, 53, 0x1A0);
            int clockBefore = import.Session.PlayerState.Record.FileUw2.XClock(1);
            bool ran = Session.TrapRulesUw2.UseTrigger(null, first, UWTrapRulesUw2.MoveMode, host);

            Check.Str("uw2 chain: level 3 15/53 sets X clock 1 from 0 to 1 and takes trap and both triggers away",
                ran + " " + clockBefore + " " + import.Session.PlayerState.Record.FileUw2.XClock(1) + " "
                + (FindTrigger(import.Session.World.Levels[2], 15, 53, 0x1A0) == null) + " " + (FindTrigger(import.Session.World.Levels[2], 16, 53, 0x1A0) == null)
                + " " + (second != null),
                "True 0 1 True True True");

            // Level 52, 40/45: a repeatable move trigger to a sum check of variable 0xF4 against 1, then a poison trap of 8.
            // Variable 0: the check fails, and with nothing after its link the chain stops; set to 1, the player is poisoned.
            FakeTrapHost pits = new FakeTrapHost(_context, import, 51);

            pits.Fake.SessionOf = import.Session;

            UWObject poisonTrigger = FindTrigger(import.Session.World.Levels[51], 40, 45, 0x1A0);

            Session.TrapRulesUw2.UseTrigger(null, poisonTrigger, UWTrapRulesUw2.MoveMode, pits);
            int poisonBefore = pits.Fake.Body.Numbers.Poison;
            import.Session.PlayerState.Record.FileUw2.SetNumbered(0xF4, 2, 1);
            Session.TrapRulesUw2.UseTrigger(null, poisonTrigger, UWTrapRulesUw2.MoveMode, pits);

            // filter with COMOBJ's radius: a thing on the west neighbour reaches over the edge when fine x + radius is 8.
            int radiusId = 0x95;
            int radius = import.GameData.CommonObjectProperties.TryGet(radiusId, out UWCommonObjectProperties.Entry radiusEntry) ? radiusEntry.Radius : 0;

            Check.Str("uw2 traps: filter with the radius of 0x95 - fine x 8 - r reaches over from the west, 7 - r does not",
                (radius > 0) + " " + UWTrapRulesUw2.TerrainMoves(new UWObject((ushort)radiusId) { XPos = (ushort)(8 - radius), ZPos = 16 }, 4, 5, 5, 5, 2, 5, import.GameData.CommonObjectProperties)
                + " " + UWTrapRulesUw2.TerrainMoves(new UWObject((ushort)radiusId) { XPos = (ushort)(7 - radius), ZPos = 16 }, 4, 5, 5, 5, 2, 5, import.GameData.CommonObjectProperties),
                "True True False");

            // H1b on the game's levels. Level 25, 31/6: a use trigger to a change terrain trap at 26/2 (height 12, a type
            // from its heading and quality) and a text trap behind it.
            FakeTrapHost ice = new FakeTrapHost(_context, import, 24);

            ice.Fake.SessionOf = import.Session;

            UWObject iceTrigger = FindTriggerDeep(import.Session.World.Levels[24], 31, 6, 0x1A2);
            UWObject iceTrap = UWObjectMechanics.GetLinkedObject(iceTrigger, import.Session.World.Levels[24].Masterlist);
            int iceType = (iceTrap.Heading << 1) + (iceTrap.Quality & 1);

            Session.TrapRulesUw2.UseTrigger(null, iceTrigger, UWTrapRulesUw2.UseMode, ice);

            UWTile iceTile = import.Session.World.Levels[24].GetTile(26, 2);

            Check.Str("uw2 chain: level 25 31/6 (use) sets 26/2 to height 12 and its type, keeps floor and wall (15, 63), then speaks",
                (iceTile.FloorHeight >> 4) + " " + ((int)iceTile.TileType == iceType) + " " + (iceTrap.Quality >> 1) + " " + iceTrap.Owner + " "
                + ice.Fake.Shown.Log.Exists(l => l.StartsWith("message You hear the faint")),
                "12 True 15 63 True");

            // Level 1, 28/31: a use trigger to a door trap of quality 3 (toggle) and owner 0 - the door moves, its lock stays.
            FakeTrapHost castle = new FakeTrapHost(_context, import, 0);

            castle.Fake.SessionOf = import.Session;

            UWObject doorData = UWTrapRules.FindDoorInTile(29, 31, import.Session.World.Levels[0]);

            if (doorData != null)
                castle.Fake.DoorList.Add(new FakeDoor(castle.Fake.Log, doorData, true));

            Session.TrapRulesUw2.UseTrigger(null, FindTriggerDeep(import.Session.World.Levels[0], 28, 31, 0x1A2), UWTrapRulesUw2.UseMode, castle);

            Check.Str("uw2 chain: level 1 28/31 (use) toggles the door at 29/31 and leaves its lock (owner 0)",
                (doorData != null) + " " + castle.Fake.Log.Exists(l => l.Contains("opens")) + " " + castle.Fake.Log.Exists(l => l.Contains("lock replaced")),
                "True True False");

            // Level 13, 33/37: an unlock trigger to a delete trap on 33/37 whose victim is a damage trap there - the trap
            // goes with the hidden use trigger aiming at it (trap_obj_del -> delete_trap).
            FakeTrapHost tower = new FakeTrapHost(_context, import, 12);

            tower.Fake.SessionOf = import.Session;

            UWObject unlock = FindTriggerDeep(import.Session.World.Levels[12], 33, 37, 0x1A8);
            UWObject delete = UWObjectMechanics.GetLinkedObject(unlock, import.Session.World.Levels[12].Masterlist);
            UWObject victim = UWObjectMechanics.GetLinkedObject(delete, import.Session.World.Levels[12].Masterlist);
            bool victimThere = import.Session.World.Levels[12].GetTile(33, 37).ObjectsInTile.Contains(victim);

            Session.TrapRulesUw2.UseTrigger(null, unlock, UWTrapRulesUw2.UnlockMode, tower);

            Check.Str("uw2 chain: level 13 33/37 (unlock) deletes the damage trap there and the hidden use trigger aiming at it",
                "0x" + victim.ID.ToString("X") + " " + victimThere + " " + import.Session.World.Levels[12].GetTile(33, 37).ObjectsInTile.Contains(victim) + " "
                + (FindTrigger(import.Session.World.Levels[12], 33, 37, 0x1B2) == null),
                "0x180 True False True");

            Check.Str("uw2 chain: level 52 40/45 poisons only once variable 0xF4 is 1; the trigger stays (flags 6); a thing cannot set it off",
                poisonBefore + " " + pits.Fake.Body.Numbers.Poison + " " + (FindTrigger(import.Session.World.Levels[51], 40, 45, 0x1A0) != null) + " "
                + UWTrapRulesUw2.MaySetOff(poisonTrigger, UWTrapRules.Setter.Thing),
                "0 8 True False");

            CheckUw2TrapSearch(data);
            CheckUw2NewKinds(data);
            CheckUw2TriggerSites(data);
            CheckUw2Wandering(data);
            CheckUw2Hacks(data);
            CheckUw2WorldHacks(data);
            CheckUw2LastHacks(data);
            CheckUw2Use(data);
            CheckUw2Djinn(data);
            CheckUw2NewCharacterSave();
        }

        /// <summary>
        /// A new character saved with one thing carried (a honeycomb): the new file's workspace holds the empty record 0, the
        /// write takes the honeycomb and reads back; a workspace of the header alone is padded rather than refused.
        /// </summary>
        private void CheckUw2NewCharacterSave()
        {
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck", Strength = 20 });
            UWObject[] equipment = new UWObject[UWInventoryWorkspace.EquipmentSlotCount];
            UWObject[] backpack = new UWObject[UWInventoryWorkspace.BackpackSlotCount];

            backpack[0] = new UWObject(0xBA) { Quality = 40 };

            string fullResult = UWInventoryWorkspace.WriteInto(file, equipment, backpack, 3);
            UWInventoryWorkspace back = UWInventoryWorkspace.Read(UWPlayerRecordUw2.Read(file.ToBytes()));

            UWPlayerRecordUw2 shortFile = UWPlayerRecordUw2.Create((byte[])file.Record.Clone(), 1, new byte[UWPlayerFile.WorkspaceHeaderSize]);
            string shortResult = UWInventoryWorkspace.WriteInto(shortFile, equipment, backpack, 3);

            Check.Str("uw2 new character: a fresh file's workspace, the save with a honeycomb, read back; a header-only workspace padded",
                file.Workspace.Length + " " + (fullResult ?? "none") + " " + (back.Backpack[0] != null ? back.Backpack[0].ID.ToString("X") : "-") + " " + (shortResult ?? "none"),
                UWPlayerFile.NewWorkspaceSize + 8 + " none BA none");
        }

        /// <summary>
        /// do_filanium: level 26's mud at 58/15 is water on texture 0xC1; the basilisk oil of level 59 (a colorless potion at
        /// 53/41, spell 0xD/3 cast on use) moves the djinn clock from 0 to 2 there, never back from 3; the same potion on other
        /// water, and a potion of another spell in the mud, do nothing.
        /// </summary>
        private void CheckUw2Djinn(string data)
        {
            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            UWPlayerRecordUw2 file = import.Session.PlayerState.Record.FileUw2;
            UWTile mud = import.Session.World.Levels[25].GetTile(58, 15);
            UWTile water = null;

            for (int tile = 0; tile < 64 * 64 && water == null; tile++)
            {
                UWTile at = import.Session.World.Levels[25].GetTile(tile & 63, tile >> 6);

                if (at != null && at.TextureFloor != UWDjinnRulesUw2.MudTexture && import.GameData.Terrain.IsWaterFloor(at.TextureFloor))
                    water = at;
            }

            UWObject oil = import.Session.World.Levels[58].GetTile(53, 41).ObjectsInTile.Find(o => o != null && o.ID == 0xE6);
            UWObject otherOil = new UWObject(0xE6) { HasQuantity = oil != null && oil.HasQuantity, IsEnchanted = oil != null && oil.IsEnchanted,
                Flags = oil != null ? oil.Flags : (ushort)0, Quantity = 0x244 };

            file.SetXClock(UWPlayerRecordUw2.DjinnClock, 0);

            bool otherWater = Session.DjinnRulesUw2.OilInMud(oil, water != null ? water.TextureFloor : -1, file);
            bool otherSpell = Session.DjinnRulesUw2.OilInMud(otherOil, mud.TextureFloor, file);
            int before = file.XClock(UWPlayerRecordUw2.DjinnClock);
            bool oilSpell = Session.DjinnRulesUw2.OilInMud(oil, mud.TextureFloor, file);
            int after = file.XClock(UWPlayerRecordUw2.DjinnClock);

            file.SetXClock(UWPlayerRecordUw2.DjinnClock, 3);
            Session.DjinnRulesUw2.OilInMud(oil, mud.TextureFloor, file);

            Check.Str("uw2 djinn: level 26 58/15 is mud water (0xC1); the oil (link 0x243) moves 0 -> 2 there, not on other water, not a potion of 0x244, never back from 3",
                (mud.TextureFloor == UWDjinnRulesUw2.MudTexture) + " " + import.GameData.Terrain.IsWaterFloor(mud.TextureFloor) + " " + (oil != null ? oil.Quantity.ToString("X") : "none")
                + " " + otherWater + " " + otherSpell + " " + before + " " + oilSpell + " " + after + " " + file.XClock(UWPlayerRecordUw2.DjinnClock),
                "True True 243 False False 0 True 2 3");

            // Put down in the mud the oil sinks (obj_deal, Obj_Punt): its 0x243 is a special property, no pile (chkTenacious counts
            // is_quant without LINK_SPECIAL), so it must not read as 0x243 pieces.
            UWTileQueries queries = new UWTileQueries(import.Session.World.Levels[25], import, Session);
            bool always = true;

            for (int attempt = 0; attempt < 20; attempt++)
                always &= queries.TileSwallows(mud, oil);

            Check.Str("uw2 djinn: the oil put down in the mud sinks every time (a special property is no pile)", always.ToString(), "True");

            // remove_object's bottle: before 5 the daemon rends; from 5 elsewhere wasted; at the sigil (level 69, 21-22/52-53)
            // absorbed - clock 6, castle 0xD -> 0xE, quests[26] bit 1; the castle left alone when it is not at 0xD. Level 69
            // holds a bottle at 3/20, and it can break (its quality class is not 3).
            file.SetXClock(UWPlayerRecordUw2.DjinnClock, 4);
            UWDjinnRulesUw2.BottleOutcome early = Session.DjinnRulesUw2.BottleBroken(UWDjinnRulesUw2.BottleId, file, 69, 21, 52);
            file.SetXClock(UWPlayerRecordUw2.DjinnClock, 5);
            UWDjinnRulesUw2.BottleOutcome elsewhere = Session.DjinnRulesUw2.BottleBroken(UWDjinnRulesUw2.BottleId, file, 69, 23, 52);
            UWDjinnRulesUw2.BottleOutcome other = Session.DjinnRulesUw2.BottleBroken(0xE6, file, 69, 21, 52);
            int afterMiss = file.XClock(UWPlayerRecordUw2.DjinnClock);

            file.SetXClock(UWTrapRulesUw2.CastleXClock, 0xD);
            UWDjinnRulesUw2.BottleOutcome sigil = Session.DjinnRulesUw2.BottleBroken(UWDjinnRulesUw2.BottleId, file, 69, 22, 53);
            string absorbed = file.XClock(UWPlayerRecordUw2.DjinnClock) + " " + file.XClock(UWTrapRulesUw2.CastleXClock)
                + " " + file.GetQuest(UWDjinnRulesUw2.DaemonHeldQuest);

            file.SetXClock(UWPlayerRecordUw2.DjinnClock, 5);
            file.SetXClock(UWTrapRulesUw2.CastleXClock, 0xB);
            Session.DjinnRulesUw2.BottleBroken(UWDjinnRulesUw2.BottleId, file, 69, 21, 53);

            UWObject bottle = import.Session.World.Levels[68].Masterlist.Find(o => o != null && o.ID == UWDjinnRulesUw2.BottleId && o.TileX == 3 && o.TileY == 20);
            bool breaks = import.GameData.CommonObjectProperties.TryGet(UWDjinnRulesUw2.BottleId, out UWCommonObjectProperties.Entry bottleEntry)
                && bottleEntry.QualityClass != UWObjectDamageRules.ImmuneQualityClass;

            Check.Str("uw2 djinn: the bottle before 5 rends, from 5 elsewhere wasted, another thing nothing; at the sigil 6, castle E, quest bit; castle B stays; level 69 3/20 holds one, breakable",
                early + " " + elsewhere + " " + other + " " + afterMiss + " " + sigil + " " + absorbed + " "
                + file.XClock(UWTrapRulesUw2.CastleXClock) + " " + (bottle != null) + " " + breaks,
                "Rends Wasted NotTheBottle 5 Absorbed 6 14 1 11 True True");
        }

        /// <summary>
        /// UseRect on the wall's controls - a switch of the game's own levels flips, the lever and the switch picture step their
        /// flags - and the second game's locks: UseLockpickOn's Picklock + 1, the fumble that breaks the pick unless Dexterity
        /// saves it, "failed" for no Picklock on an unlocked lock, and UseKeyOn's "already open" on an open chest.
        /// </summary>
        private void CheckUw2Use(string data)
        {
            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            UWLevel level = import.Session.World.Levels[0];
            FakeTrapHost host = Uw2Host(import, 0);
            UWObject switchObject = null;

            for (int y = 0; y < 64 && switchObject == null; y++)
            {
                for (int x = 0; x < 64 && switchObject == null; x++)
                {
                    UWTile tile = level.GetTile(x, y);

                    if (tile != null && tile.ObjectsInTile != null)
                        switchObject = tile.ObjectsInTile.Find(o => o != null && (o.ID & 0x1F0) == 0x170);
                }
            }

            int before = switchObject != null ? switchObject.ID : -1;
            bool used = Session.UseRulesUw2.UseWallControl(switchObject, host);
            UWObject lever = new UWObject((ushort)UWUseRulesUw2.LeverId) { Flags = 7 };
            UWObject picture = new UWObject((ushort)UWUseRulesUw2.SwitchPictureId) { Flags = 2 };

            Session.UseRulesUw2.UseWallControl(lever, host);
            Session.UseRulesUw2.UseWallControl(picture, host);

            Check.Str("uw2 use: a switch of level 1 flips (index ^ 8); the lever 7 -> 0, the switch picture 2 -> 3; a chest is no control",
                (switchObject != null) + " " + used + " " + (switchObject != null && switchObject.ID == (before ^ 8)) + " " + lever.Flags + " " + picture.Flags
                + " " + Session.UseRulesUw2.UseWallControl(new UWObject(0x15D), host),
                "True True True 0 3 False");

            // The locks: a chest with a lock of key 7 in its chain.
            UWObject chest = new UWObject((ushort)UWObjectMechanics.ChestObjectId);

            System.Func<int, int, bool, UWObject> makeLock = (z, flags, add) =>
            {
                chest.Contents.Clear();

                UWObject lockObject = new UWObject((ushort)UWObjectMechanics.LockObjectId) { Quantity = 7, Flags = (ushort)flags, ZPos = z };

                if (add)
                    chest.Contents.Add(lockObject);

                return lockObject;
            };

            UWObject locked = makeLock(2, 3, true);

            Session.Random.Use(new FixedRandomSource(false));
            UWLockRules.PickResult fumble = Session.LockRulesUw2.PickLock(null, chest, locked, 0, 10);
            Session.Random.Use(new FixedRandomSource(true));
            UWLockRules.PickResult picked = Session.LockRulesUw2.PickLock(null, chest, locked, 30, 10);

            UWObject hard = makeLock(0xE, 3, true);
            UWLockRules.PickResult hard30 = Session.LockRulesUw2.PickLock(null, chest, hard, 30, 10);
            UWLockRules.PickResult hard31 = Session.LockRulesUw2.PickLock(null, chest, hard, 31, 10);
            Session.Random.Use(null);

            Check.Str("uw2 locks: the lowest roll fumbles and breaks the pick (0x86), the highest picks (0x87); a hard lock wants Picklock 31",
                fumble.Broke + " " + fumble.MessageIndex + " " + picked.Unlocked + " " + picked.MessageIndex + " "
                + hard30.Unlocked + " " + hard31.Unlocked,
                "True " + UWLockRulesUw2.PickBrokeString + " True " + UWLockRulesUw2.PickSucceededString + " False True");

            // A fumble with the dexterity roll on the highest number keeps the pick: a lock of 15 always fails its pick,
            // the roll of 0 skill is a critical failure only on the lowest number - so the same lowest source for both.
            UWObject unpickable = makeLock(0xF, 1, true);

            Session.Random.Use(new FixedRandomSource(false));
            UWLockRules.PickResult clumsy = Session.LockRulesUw2.PickLock(null, chest, unpickable, 0, 0);
            UWLockRules.PickResult agile = Session.LockRulesUw2.PickLock(null, chest, unpickable, 0, 60);
            Session.Random.Use(null);

            UWObject openLock = makeLock(2, 2, true);
            UWLockRules.PickResult noSkill = Session.LockRulesUw2.PickLock(null, chest, openLock, 0, 10);
            UWLockRules.PickResult skill = Session.LockRulesUw2.PickLock(null, chest, openLock, 5, 10);
            UWLockRules.PickResult none = Session.LockRulesUw2.PickLock(null, chest, null, 5, 10);

            Check.Str("uw2 locks: on a fumble Dexterity 60 saves the pick (failed), 0 not; no Picklock on an unlocked lock fails, with it 'not locked'; no lock",
                clumsy.Broke + " " + agile.Broke + " " + agile.MessageIndex + " " + noSkill.MessageIndex + " " + skill.MessageIndex + " " + none.MessageIndex,
                "True False " + UWLockRulesUw2.PickFailedString + " " + UWLockRulesUw2.PickFailedString + " " + UWLockRulesUw2.NotLockedString + " " + UWLockRulesUw2.NoLockString);

            // THE LOCK IN THE CHAIN: level 3's portcullis at 45/56 holds a door trap first and its lock behind it; it reads locked.
            // Across all levels, the doors whose lock is not their first object.
            UWObject portcullis = FindTrigger(import.Session.World.Levels[2], 45, 56, 0x146);
            UWLockState portLock = new UWLockState();

            portLock.EnsureResolved(portcullis);

            Check.Str("uw2 locks: level 3's portcullis at 45/56 (a door trap before its lock) is locked; doors with the lock not first, all levels",
                portLock.HasLock + " " + portLock.IsLocked + " " + DoorsWithLockBehind(import),
                "True True 16");

            UWObject key = new UWObject(0x100) { Owner = 7 };
            UWObject keyLock = makeLock(2, 1, true);
            int unlock = Session.LockRules.ToggleWithKey(null, chest, keyLock, UWLockRules.IsOpenForKey(chest), key);
            bool gone = !chest.Contents.Contains(keyLock);
            // An open container of class 0x80 (odd, below index 0xC); the chest 0x15D is furniture, not a container.
            UWObject openChest = new UWObject(0x83);
            UWObject kept = makeLock(2, 2, true);
            int open = Session.LockRules.ToggleWithKey(null, chest, kept, UWLockRules.IsOpenForKey(openChest), key);

            Check.Str("uw2 locks: the fitting key unlocks (line 6) and the lock goes; on an open container 'That is already open.' (7); open doors 0x148, not 0x140",
                unlock + " " + gone + " " + open + " " + UWLockRules.IsOpenForKey(new UWObject(0x148)) + " " + UWLockRules.IsOpenForKey(new UWObject(0x140)),
                "6 True 7 True False");
        }

        /// <summary>
        /// G3 PART H6c on a fresh world: bottles turned coins, a cure potion spoiled into a poison trap, Bliy Skup's crystals
        /// carried to the middle, and the q*bert pyramid of level 69 - a colour learnt sends the player to it, a plate takes
        /// the sequence's colours in turn.
        /// </summary>
        private void CheckUw2LastHacks(string data)
        {
            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            UWPlayerRecordUw2 file = import.Session.PlayerState.Record.FileUw2;
            UWLevel level52 = import.Session.World.Levels[51];
            FakeTrapHost tombs = Uw2Host(import, 51);
            UWObject aim = new UWObject(0x1A0) { Quality = 30, Owner = 47 };
            UWObject bottle = new UWObject((ushort)UWTrapRulesUw2.BottleId) { TileX = 30, TileY = 47 };
            UWObject potion = new UWObject((ushort)UWTrapRulesUw2.RedPotionId) { TileX = 30, TileY = 47, HasQuantity = true, Quantity = 0x200 | 0x1F, Flags = 4 };

            level52.GetTile(30, 47).ObjectsInTile.Add(bottle);
            level52.GetTile(30, 47).ObjectsInTile.Add(potion);
            tombs.World.Session.DoActions.Run(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 33 }, aim, null, tombs);
            tombs.World.Session.DoActions.Run(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 38 }, aim, null, tombs);

            UWObject poison = potion.Contents.Count == 1 ? potion.Contents[0] : null;

            Check.Str("uw2 last hacks: a bottle becomes a coin (33); a red cure potion a green one holding a poison trap of 1 to 8 (38)",
                "0x" + bottle.ID.ToString("X") + " 0x" + potion.ID.ToString("X") + " " + potion.HasQuantity + " "
                + (poison != null && poison.ID == UWObjectMechanics.DamageTrapId && poison.Owner == 1 && poison.Quality >= 1 && poison.Quality <= 8),
                "0xA0 0xE4 False True");

            // Bliy Skup's chamber (level 33): the thing 0xAE on 58/4, crystals of quality 2 on 57/4 and 59/4, his death set.
            UWLevel level33 = import.Session.World.Levels[32];
            FakeTrapHost talorus = Uw2Host(import, 32);

            talorus.Fake.RemovesFromTiles = true;
            level33.GetTile(0x3A, 4).ObjectsInTile.Add(new UWObject(0xAE) { TileX = 0x3A, TileY = 4 });
            level33.GetTile(0x39, 4).ObjectsInTile.Add(new UWObject(0xA1) { TileX = 0x39, TileY = 4, Quality = 2 });
            level33.GetTile(0x3B, 4).ObjectsInTile.Add(new UWObject(0xA1) { TileX = 0x3B, TileY = 4, Quality = 6 });

            talorus.World.Session.DoActions.Run(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 25 }, null, null, talorus);
            string alive = talorus.Fake.Spawned.Count.ToString();

            file.SetQuest(UWTrapRulesUw2.BliySkupQuest, 1);
            talorus.World.Session.DoActions.Run(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 25 }, null, null, talorus);

            Check.Str("uw2 last hacks: Bliy Skup alive nothing; dead, both crystals go to 58/3 and the quest flag clears",
                alive + " " + string.Join("|", talorus.Fake.Log.FindAll(l => l.StartsWith("spawn 161"))) + " "
                + file.GetQuest(UWTrapRulesUw2.BliySkupQuest),
                "0 spawn 161 on 58/3|spawn 161 on 58/3 0");

            // The q*bert pyramid (level 69): colour 3 learnt -> to 49/51 of level 69 falling; the pyramid's squares start at 6,
            // the sequence's first colour, so a plate on 47/53 steps it to the next learnt one (3), and after another square
            // and back round to 6.
            UWLevel level69 = import.Session.World.Levels[68];
            FakeTrapHost voidHost = Uw2Host(import, 68);

            voidHost.World.Session.DoActions.Run(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 32, Owner = 3 }, null, null, voidHost);

            UWTile first = level69.GetTile(47, 53);
            UWTile second = level69.GetTile(48, 53);
            int before = UWTrapRulesUw2.FloorSlot(first);

            QbertPress(voidHost, first);

            int firstColour = UWTrapRulesUw2.FloorSlot(first);

            QbertPress(voidHost, second);
            QbertPress(voidHost, first);

            Check.Str("uw2 last hacks: q*bert - colour 3 learnt sends the player to the pyramid; a plate on a square of 6 steps it to 3, then round to 6",
                string.Join("|", voidHost.Fake.Log.FindAll(l => l.StartsWith("request"))) + " " + before + " "
                + firstColour + " " + UWTrapRulesUw2.FloorSlot(first),
                "request 69 49/51 falls 6 3 6");
        }

        /// <summary>How many doors of all levels hold their lock behind another object (checkLock finds it in the chain).</summary>
        private static int DoorsWithLockBehind(DataImport import)
        {
            int count = 0;

            foreach (UWLevel level in import.Session.World.Levels)
            {
                if (level == null || level.Masterlist == null)
                    continue;

                foreach (UWObject door in FindDoorsWithLock(level))
                {
                    if (door.Contents[0] == null || door.Contents[0].ID != UWObjectMechanics.LockObjectId)
                        count++;
                }
            }

            return count;
        }

        /// <summary>A q*bert plate pressed on the square (do_qbert with owner 0x3F through a plate's host).</summary>
        private static void QbertPress(FakeTrapHost host, UWTile tile)
        {
            UWTrapHostAsPlayer plate = new UWTrapHostAsPlayer(host) { PlateTile = tile };

            host.World.Session.DoActions.Run(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 32, Owner = 0x3F }, null, null, plate);
        }

        /// <summary>
        /// G3 PART H6b: the blackrock gem's facets and draw, its travel from level 5's move trigger at 28/39 (the facet
        /// shown takes the player to its world, another bounces him back), a standing wave and a flipped switch on made-up
        /// traps.
        /// </summary>
        private void CheckUw2WorldHacks(string data)
        {
            Check.Str("uw2 world hacks: the gem's facets around 0xE3/0x143 (south 0 on the axis and 1 beside, west 6 and 7, north 3 on the axis and 2 beside)",
                UWTrapRulesUw2.GemFacet(0xE3, 0x14B) + " " + UWTrapRulesUw2.GemFacet(0xEB, 0x144) + " " + UWTrapRulesUw2.GemFacet(0xDB, 0x144) + " "
                + UWTrapRulesUw2.GemFacet(0xE3 - 1, 0x14B) + " " + UWTrapRulesUw2.GemFacet(0xE3, 0x13B) + " " + UWTrapRulesUw2.GemFacet(0xEB, 0x142),
                "0 1 6 7 3 2");
            Check.Str("uw2 world hacks: the gem's draw early in the plot (one facet): facet 0, or 8 when 0 is shown already",
                Session.TrapRulesUw2.GemRotate(1, 0, 0) + " " + Session.TrapRulesUw2.GemRotate(0, 0, 0), "0 8");

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            UWPlayerRecordUw2 file = import.Session.PlayerState.Record.FileUw2;
            UWLevel level5 = import.Session.World.Levels[4];
            FakeTrapHost five = Uw2Host(import, 4);
            UWObject gem = FindTrigger(level5, 28, 39, 0x1A0);

            five.Fake.Body.Floor = UWSpot.FromEighths(0xE3, 0x14B, 0);
            file.SetNumbered(UWTrapRulesUw2.GemFacetVariable, 2, 3);
            Session.TrapRulesUw2.UseTrigger(null, gem, UWTrapRulesUw2.ChainMode, five);

            bool bounced = five.Fake.Shown.Log.Contains("general " + UWTrapRulesUw2.GemOpaqueString) && !five.Fake.Log.Exists(l => l.StartsWith("request"));

            file.SetNumbered(UWTrapRulesUw2.GemFacetVariable, 2, 0);
            Session.TrapRulesUw2.UseTrigger(null, gem, UWTrapRulesUw2.ChainMode, five);

            Check.Str("uw2 world hacks: level 5's gem - at facet 0 with facet 3 shown bounced back; with 0 shown to level 9 at 33/32, world 0 visited",
                bounced + " " + string.Join("|", five.Fake.Log.FindAll(l => l.StartsWith("request"))) + " "
                + (file.GetNumbered(UWTrapRulesUw2.FirstQuestByte + UWTrapRulesUw2.WorldsVisitedQuestByte) & 1),
                "True request 9 33/32 1");

            // A standing wave from 30/30 of level 1: phase 2 lifts the square two south by 2 over the target's height.
            UWLevel level1 = import.Session.World.Levels[0];
            FakeTrapHost one = Uw2Host(import, 0);
            int baseHeight = level1.GetTile(30, 30).FloorHeight >> 4;
            UWObject wave = new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 12, Owner = 2 };

            one.World.Session.DoActions.Run(wave, new UWObject(0x1A0) { Quality = 30, Owner = 30 }, null, one);

            // A switch put on 31/31: state 1 flips a first-state switch, then not again; state 4 flips it back.
            UWObject switchObject = new UWObject(0x170) { TileX = 31, TileY = 31 };
            bool first = Session.TrapRulesUw2.FlipSwitch(switchObject, 1, one);
            bool again = Session.TrapRulesUw2.FlipSwitch(switchObject, 1, one);
            int flipped = switchObject.ID;
            bool back = Session.TrapRulesUw2.FlipSwitch(switchObject, 4, one);

            Check.Str("uw2 world hacks: a standing wave at phase 2 (two south +2, the phase now 3); flip_switch 1, 1 again, then 4",
                ((level1.GetTile(30, 28).FloorHeight >> 4) - baseHeight) + " " + wave.Owner + " | " + first + " " + again + " 0x"
                + flipped.ToString("X") + " " + back + " 0x" + switchObject.ID.ToString("X"),
                "2 3 | True False 0x178 True 0x170");
        }

        /// <summary>
        /// G3 PART H6 on a fresh world: level 3's look trigger at 44/55 brings out a hidden switch (hack 39), level 1's
        /// scheduled trigger at 25/40 sets a wall picture's owner (hack 28), and the toggle of an object's height (21/22)
        /// and the texture cycle (14) on made-up traps.
        /// </summary>
        private void CheckUw2Hacks(string data)
        {
            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            // Level 3, 44/55: look trigger -> text -> hack 39 owner 0 on a switch.
            UWLevel level3 = import.Session.World.Levels[2];
            FakeTrapHost three = Uw2Host(import, 2);
            UWObject look = FindTriggerDeep(level3, 44, 55, 0x1A3);
            UWObject text = UWObjectMechanics.GetLinkedObject(look, level3.Masterlist);
            UWObject hack = UWObjectMechanics.GetLinkedObject(text, level3.Masterlist);
            UWObject switchObject = UWObjectMechanics.GetLinkedObject(hack, level3.Masterlist);
            bool hiddenBefore = switchObject.IsHidden;

            Session.TrapRulesUw2.UseTrigger(null, look, UWTrapRulesUw2.ChainMode, three);

            Check.Str("uw2 hacks: level 3's look trigger at 44/55 speaks and shows the hidden switch (hack 39)",
                "0x" + hack.ID.ToString("X") + " q" + hack.Quality + " " + hiddenBefore + " " + switchObject.IsHidden + " "
                + three.Fake.Shown.Log.Exists(l => l.StartsWith("message ")),
                "0x183 q39 True False True");

            // Level 1, 25/40: a scheduled trigger -> hack 28 owner 44 on a wall picture (special tmap obj).
            UWLevel level1 = import.Session.World.Levels[0];
            FakeTrapHost one = Uw2Host(import, 0);
            UWObject scheduled = null;

            foreach (UWObject at in level1.GetTile(25, 40).ObjectsInTile)
            {
                UWObject trap = at != null && at.ID == 0x1AC ? UWObjectMechanics.GetLinkedObject(at, level1.Masterlist) : null;

                if (trap != null && trap.ID == UWObjectMechanics.DoTrapId && trap.Quality == 28)
                    scheduled = at;
            }

            UWObject picture = scheduled != null
                ? UWObjectMechanics.GetLinkedObject(UWObjectMechanics.GetLinkedObject(scheduled, level1.Masterlist), level1.Masterlist) : null;

            if (scheduled != null)
                Session.TrapRulesUw2.UseTrigger(null, scheduled, UWTrapRulesUw2.ChainMode, one);

            Check.Str("uw2 hacks: level 1's scheduled trigger at 25/40 sets the wall picture's owner to 44 (hack 28)",
                (picture != null ? "0x" + picture.ID.ToString("X") + " " + picture.Owner : "none"), "0x16E 44");

            // Made-up traps on level 1's lists: hack 22 lifts an object at or below the trap's height by owner, hack 14 steps a floor.
            UWObject obj = new UWObject(0x95) { ZPos = 10 };
            int index = 1000;
            UWObject was = level1.Masterlist[index];

            level1.Masterlist[index] = obj;

            UWObject raise = new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 22, Owner = 5, ZPos = 20, Quantity = (ushort)index };

            one.World.Session.DoActions.Run(raise, null, null, one);
            int first = obj.ZPos;

            one.World.Session.DoActions.Run(raise, null, null, one);
            level1.Masterlist[index] = was;

            UWTile cycle = level1.GetTile(30, 30);
            int floor = UWTrapRulesUw2.FloorSlot(cycle);
            UWObject cycleTrap = new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 14, Owner = (ushort)floor, ZPos = floor + 1 };
            UWObject aim = new UWObject(0x1A0) { Quality = 30, Owner = 30 };

            one.World.Session.DoActions.Run(cycleTrap, aim, null, one);
            int stepped = UWTrapRulesUw2.FloorSlot(cycle);

            one.World.Session.DoActions.Run(cycleTrap, aim, null, one);

            Check.Str("uw2 hacks: hack 22 takes a low object to z + owner (25), then, above, to z (20); hack 14 steps a floor on and round",
                first + " " + obj.ZPos + " " + (stepped == floor + 1) + " " + (UWTrapRulesUw2.FloorSlot(cycle) == floor),
                "25 20 True True");
        }

        /// <summary>
        /// G3 PART H5 on a fresh world: the random castle monster's draw, and the wandering monsters - every create-object
        /// trap without flags whose template is a mobile record (DoWanderingMonsters) fires at its square, the template and
        /// the copy temporary; an adventurer template makes a castle monster, hostile, the template an adventurer again, its
        /// temporary bit cleared by the new creature's set-up.
        /// </summary>
        private void CheckUw2Wandering(string data)
        {
            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            bool drawsFit = true;

            for (int draw = 0; draw < 50; draw++)
            {
                int kind = Session.TrapRulesUw2.RollCastleMonster(1, 0, 1, import.GameData.ObjectClassProperties);

                drawsFit &= kind == -1 || kind == 0x40 || kind == 0x41;
            }

            int later = Session.TrapRulesUw2.RollCastleMonster(5, 8, 10, import.GameData.ObjectClassProperties);

            Check.Str("uw2 wandering: castle monsters on level 1 at plot 0 and character level 1 are 0x40 or 0x41; on level 5 at plot 8 a creature",
                drawsFit + " " + (later >= 0x40 && later < 0x80), "True True");

            string plain = null;
            string castle = null;

            for (int levelIndex = 0; levelIndex < import.Session.World.Levels.Count && (plain == null || castle == null); levelIndex++)
            {
                UWLevel level = import.Session.World.Levels[levelIndex];

                if (level == null || level.TileData == null)
                    continue;

                foreach (UWTile tile in level.TileData)
                {
                    foreach (UWObject trap in new System.Collections.Generic.List<UWObject>(tile.ObjectsInTile))
                    {
                        if (trap == null || trap.ID != UWObjectMechanics.CreateObjectTrapId || (trap.Flags & 0xF) != 0
                            || trap.Quantity <= 0 || trap.Quantity >= UWLevArkLayout.MobileCount)
                            continue;

                        UWObject template = UWObjectMechanics.GetLinkedObject(trap, level.Masterlist);
                        bool adventurer = template != null && template.ID == UWTrapRulesUw2.AdventurerTemplateId;

                        if (template == null || (adventurer ? castle != null : plain != null))
                            continue;

                        FakeTrapHost host = Uw2Host(import, levelIndex);

                        host.AlwaysFireCreateObjectTraps = true;

                        bool fired = Session.TrapRulesUw2.FireWanderingTrap(trap, tile.X, tile.Z, host);
                        UWObject copy = host.Fake.Spawned.Count > 0 ? host.Fake.Spawned[0] : null;
                        string result = fired + " " + ((UWNpc)template).IsTemporary + " " + (copy is UWNpc copyNpc && copyNpc.IsTemporary);

                        if (adventurer)
                            castle = result + " " + (template.ID == UWTrapRulesUw2.AdventurerTemplateId) + " "
                                + (copy != null && copy.ID >= 0x40 && copy.ID < 0x7F) + " "
                                + (copy is UWNpc hostile && hostile.Attitude == UWNpc.AttitudeHostile);
                        else
                            plain = result + " " + (copy != null && copy.ID == template.ID);
                    }
                }
            }

            Check.Str("uw2 wandering: a plain wandering trap fires, its template and the copy temporary, the copy its kind",
                plain ?? "none in the levels", "True True True True");
            Check.Str("uw2 wandering: an adventurer template makes a hostile temporary castle monster, the template an adventurer again and no longer temporary (init_this_critter)",
                castle ?? "none in the levels", "True False True True True True");
        }

        /// <summary>
        /// G3 PART H4 on a fresh world: an enter trigger (level 2, 35/30) going off when the player steps onto its square, a
        /// plate (level 26, 58/15) pressed by a heavy thing put on it and flipping its state, and level 3's timer at 8/21
        /// stepping its oscillator while the player is near and not when far.
        /// </summary>
        private void CheckUw2TriggerSites(string data)
        {
            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            UWPlayerRecordUw2 file = import.Session.PlayerState.Record.FileUw2;

            // Level 2, 35/30: the enter trigger sets variable 52 to 2 (set trap q0 o2 z52 h2).
            FakeTrapHost two = Uw2Host(import, 1);
            UWLevel level2 = import.Session.World.Levels[1];
            int before = file.GetNumbered(52);

            two.Fake.Body.Feet = new UWSpot(new UWTilePos(35, 30), 3, 3, level2.GetTile(35, 30).FloorHeight >> 1);
            Session.TrapRulesUw2.MoverMoved(level2.GetTile(34, 30), 0, level2.GetTile(35, 30), level2.GetTile(35, 30).FloorHeight >> 1, two);

            Check.Str("uw2 sites: stepping onto level 2's 35/30 sets off its enter trigger (variable 52 from 0 to 2)",
                before + " " + file.GetNumbered(52), "0 2");

            // Level 25: the drain at 28/30 sends the player to 28/34, whose enter trigger sends whoever STEPS onto it back to
            // 28/29. Put there by the teleport (player_setup) only 28/30's exit plates go off.
            FakeTrapHost drainStep = Uw2Host(import, 24);
            UWLevel level25 = import.Session.World.Levels[24];

            drainStep.Fake.Body.Feet = new UWSpot(new UWTilePos(28, 34), 3, 3, level25.GetTile(28, 34).FloorHeight >> 1);
            Session.TrapRulesUw2.MoverMoved(level25.GetTile(28, 33), 0, level25.GetTile(28, 34), level25.GetTile(28, 34).FloorHeight >> 1, drainStep);

            FakeTrapHost drainArrive = Uw2Host(import, 24);

            drainArrive.Fake.Body.Feet = new UWSpot(new UWTilePos(28, 34), 3, 3, level25.GetTile(28, 34).FloorHeight >> 1);
            Session.TrapRulesUw2.PlayerSetUp(level25.GetTile(28, 30), level25.GetTile(28, 30).FloorHeight >> 1, drainArrive);

            Check.Str("uw2 sites: level 25's 28/34 sends back who steps onto it, not who is teleported there",
                string.Join(",", drainStep.Fake.Log.FindAll(s => s.StartsWith("request"))) + " | "
                + string.Join(",", drainArrive.Fake.Log.FindAll(s => s.StartsWith("request"))), "request 0 28/29 | ");

            // Level 3, 15/53: the enter trigger sits behind a move trigger, so the original never asks it (check_pplate); with
            // the fix (deviations.everyEnterExitTrigger) it sets variable 52 to 1, Miranda's meeting place.
            FakeTrapHost three = Uw2Host(import, 2);
            UWLevel level3Enter = import.Session.World.Levels[2];
            UWRulesDeviations deviations = import.Session.Rules.Deviations;
            bool fixBefore = deviations.EveryEnterExitTrigger;
            string enter = (three.World.Session == import.Session).ToString();

            foreach (bool fix in new[] { false, true })
            {
                deviations.EveryEnterExitTrigger = fix;
                file.SetNumbered(52, 0);
                three.Fake.Body.Feet = new UWSpot(new UWTilePos(15, 53), 3, 3, level3Enter.GetTile(15, 53).FloorHeight >> 1);
                Session.TrapRulesUw2.MoverMoved(level3Enter.GetTile(14, 53), 0, level3Enter.GetTile(15, 53), level3Enter.GetTile(15, 53).FloorHeight >> 1, three);
                enter += " " + file.GetNumbered(52);
            }

            deviations.EveryEnterExitTrigger = fixBefore;

            Check.Str("uw2 sites: level 3's enter trigger at 15/53 behind a move trigger - dead as in the original, with the fix it sets variable 52 to 1",
                enter, "True 0 1");

            // Level 26, 58/15: a heavy plate (fine y bit 2 set: more than 84) at its height; a thing heavier than that put on it
            // presses it - its chain runs as by the player and the plate's state flips to pressed.
            FakeTrapHost ice = Uw2Host(import, 25);
            UWLevel level26 = import.Session.World.Levels[25];
            UWTile plateTile = level26.GetTile(58, 15);
            UWObject plate = FindTrigger(level26, 58, 15, 0x1A4);
            int heavy = FirstHeavyId(import.GameData.CommonObjectProperties, (plate.YPos & 4) != 0 ? UWTrapRulesUw2.HeavyPlate : UWTrapRulesUw2.LightPlate);
            int pressedBefore = plate.YPos & 1;
            bool nothingYet = !Session.TrapRulesUw2.CheckPlates(plateTile, plate.ZPos, UWTrapRulesUw2.PressureMode, ice) || (plate.YPos & 1) == pressedBefore;
            int logBefore = Session.TrapLog.Entries.Count;

            plateTile.ObjectsInTile.Add(new UWObject((ushort)heavy) { ZPos = plate.ZPos, TileX = 58, TileY = 15 });
            Session.TrapRulesUw2.CheckPlates(plateTile, plate.ZPos, UWTrapRulesUw2.EnterMode, ice);

            Check.Str("uw2 sites: level 26's heavy plate at 58/15 (fine y bit 2) - empty nothing happens; a thing over 84 arriving presses it and it is pressed now",
                (heavy > 0) + " " + ((plate.YPos & 4) != 0) + " " + pressedBefore + " " + nothingYet + " " + (plate.YPos & 1) + " "
                + (Session.TrapRulesUw2.WeightOn(plateTile, plate.ZPos, ice) > UWTrapRulesUw2.HeavyPlate),
                "True True 0 True 1 True");

            // Taking the thing away again releases it.
            plateTile.ObjectsInTile.RemoveAll(o => o.ID == heavy && o.TileX == 58 && o.TileY == 15 && o.ZPos == plate.ZPos);
            Session.TrapRulesUw2.CheckPlates(plateTile, plate.ZPos, UWTrapRulesUw2.ReleaseMode, ice);

            Check.Str("uw2 sites: ... and taking it off releases the plate", (plate.YPos & 1).ToString(), "0");

            // Level 3, 8/21: the timer trigger (z 0x20 -> every 0x21 steps) steps the oscillator at 9/23 with the player near,
            // not with him far away.
            FakeTrapHost castle = Uw2Host(import, 2);
            UWLevel level3 = import.Session.World.Levels[2];
            UWObject timer = FindTriggerDeep(level3, 8, 21, 0x1A9);
            bool listed = level3.Timers.Contains(level3.Masterlist.IndexOf(timer));
            int start = level3.GetTile(9, 23).FloorHeight >> 4;
            int tick = Session.TrapRulesUw2.TickTimers(0, timer.ZPos + 1, new UWTilePos(50, 50), UWSpot.Nowhere.Tile, castle);
            int far = level3.GetTile(9, 23).FloorHeight >> 4;

            Session.TrapRulesUw2.TickTimers(tick, timer.ZPos + 1, new UWTilePos(9, 23), UWSpot.Nowhere.Tile, castle);

            Check.Str("uw2 sites: level 3's timer at 8/21 is in the level's list; far away nothing, near it the oscillator steps",
                listed + " " + (far == start) + " " + ((level3.GetTile(9, 23).FloorHeight >> 4) != start),
                "True True True");

            // The player standing on the oscillating square goes with its floor (raise_up / put_down for ThePlayer); three squares
            // away nothing.
            FakeTrapHost stand = Uw2Host(import, 2);
            int standBefore = level3.GetTile(9, 23).FloorHeight >> 4;
            UWSpot onItSpot = new UWSpot(new UWTilePos(9, 23), 3, 3, standBefore << 3);

            stand.Fake.Body.Floor = onItSpot;
            stand.Fake.Body.Feet = onItSpot;
            Session.TrapRulesUw2.TickTimers(0, timer.ZPos + 1, new UWTilePos(9, 23), UWSpot.Nowhere.Tile, stand);

            int after = level3.GetTile(9, 23).FloorHeight >> 4;
            string onIt = string.Join(",", stand.Fake.Body.FloorMoves);
            FakeTrapHost away = Uw2Host(import, 2);
            UWSpot threeOff = new UWSpot(new UWTilePos(12, 23), 3, 3, after << 3);

            away.Fake.Body.Floor = threeOff;
            away.Fake.Body.Feet = threeOff;
            Session.TrapRulesUw2.TickTimers(0, timer.ZPos + 1, new UWTilePos(9, 23), UWSpot.Nowhere.Tile, away);

            Check.Str("uw2 sites: the player on level 3's oscillating 9/23 is told the floor's move (old new zpos, no step of one); three squares off not",
                (after != standBefore) + " " + onIt.Split(',')[0] + " | " + away.Fake.Body.FloorMoves.Count,
                "True " + (standBefore << 3) + " " + (after << 3) + " False | 0");
        }

        /// <summary>The first object id whose COMOBJ mass is above over, or -1.</summary>
        private static int FirstHeavyId(UWCommonObjectProperties common, int over)
        {
            for (int id = 0; id < 0x180; id++)
            {
                if (common.TryGet(id, out UWCommonObjectProperties.Entry entry) && entry.MassTenthStones > over)
                    return id;
            }

            return -1;
        }

        /// <summary>
        /// G3 PART H3, the second game's own kinds: pure parts first (experience, proximity, the change fields), then on a
        /// fresh world the shipped chains of an oscillator (level 3, 8/21), a pit (3, 57/56), the bridge remover (34,
        /// 30/26), a change-from pair (5, 18/34), a sound (18, 54/50) and a jump (33, 39/13), each set off along its chain.
        /// </summary>
        private void CheckUw2NewKinds(string data)
        {
            Check.Str("uw2 kinds: experience of quality 44 owner 4, 32/0, 33/9 (doubled), 0/0",
                UWTrapRulesUw2.ExperienceOf(new UWObject(0x191) { Quality = 44, Owner = 4 }) + " "
                + UWTrapRulesUw2.ExperienceOf(new UWObject(0x191) { Quality = 32, Owner = 0 }) + " "
                + UWTrapRulesUw2.ExperienceOf(new UWObject(0x191) { Quality = 33, Owner = 9 }) + " "
                + UWTrapRulesUw2.ExperienceOf(new UWObject(0x191) { Quality = 0, Owner = 0 }),
                "100 0 18 -256");

            UWObject near = new UWObject(0x196) { Quality = 2, Owner = 2, ZPos = 50, XPos = 1, YPos = 0 };

            Check.Str("uw2 kinds: proximity 2 by 2 from 10/10 - 11/11 above (fine x lifts the upper bound), 13/10 outside, 11/11 below, 9/10 outside, nowhere",
                UWTrapRulesUw2.ProximityHolds(near, 10, 10, new UWSpot(new UWTilePos(11, 11), 0, 0, 60)) + " "
                + UWTrapRulesUw2.ProximityHolds(near, 10, 10, new UWSpot(new UWTilePos(13, 10), 0, 0, 60)) + " "
                + UWTrapRulesUw2.ProximityHolds(near, 10, 10, new UWSpot(new UWTilePos(11, 11), 0, 0, 40)) + " "
                + UWTrapRulesUw2.ProximityHolds(near, 10, 10, new UWSpot(new UWTilePos(9, 10), 0, 0, 60)) + " "
                + UWTrapRulesUw2.ProximityHolds(near, 10, 10, UWSpot.Nowhere),
                "True False False False False");

            Check.Str("uw2 kinds: a change trap's fields (wall, floor = heading + zpos bit 4 / 2, type, height = zpos & 15)",
                string.Join(",", UWTrapRulesUw2.ChangeFields(new UWObject(0x194) { Quality = 48, Heading = 4, ZPos = 127, Owner = 10 })),
                "48,12,10,15");

            if (data == null)
                return;

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            // Level 3, 8/21: a timer trigger to an oscillator raising 9/23 within 4 to 12, a step each time.
            FakeTrapHost castle = Uw2Host(import, 2);
            UWTile osc = import.Session.World.Levels[2].GetTile(9, 23);
            UWObject oscTrigger = FindTriggerDeep(import.Session.World.Levels[2], 8, 21, 0x1A9);
            int oscBefore = osc.FloorHeight >> 4;

            Session.TrapRulesUw2.UseTrigger(null, oscTrigger, UWTrapRulesUw2.ChainMode, castle);

            int oscAfter = osc.FloorHeight >> 4;

            for (int step = 0; step < 12; step++)
                Session.TrapRulesUw2.UseTrigger(null, oscTrigger, UWTrapRulesUw2.ChainMode, castle);

            Check.Str("uw2 kinds: level 3's oscillator at 9/23 steps the height up by one, turns at 12 and comes back down to 4 or above",
                (oscAfter == oscBefore + 1 || oscBefore >= 12) + " " + ((osc.FloorHeight >> 4) >= 4 && (osc.FloorHeight >> 4) <= 12),
                "True True");

            // Level 3, 57/56: a pressure trigger to a pit on its own square.
            UWTile pit = import.Session.World.Levels[2].GetTile(57, 56);
            UWObject pitTrap = UWObjectMechanics.GetLinkedObject(FindTriggerDeep(import.Session.World.Levels[2], 57, 56, 0x1B4), import.Session.World.Levels[2].Masterlist);
            int pitBefore = pit.FloorHeight >> 4;
            int pitExpected = pitBefore == 0 ? pitTrap.XPos + ((pitTrap.YPos & 7) << 3) : 0;

            Session.TrapRulesUw2.UseTrigger(null, FindTriggerDeep(import.Session.World.Levels[2], 57, 56, 0x1B4), UWTrapRulesUw2.ChainMode, castle);

            Check.Str("uw2 kinds: level 3's pit at 57/56 digs a raised square to 0 (or fills one at 0) with its floor",
                ((pit.FloorHeight >> 4) == pitExpected) + " " + (UWTrapRulesUw2.FloorSlot(pit) == (pitBefore == 0 ? pitTrap.Owner : pitTrap.Quality)),
                "True True");

            // Level 34: the move trigger held by the proximity trap at 30/33 lays six bridges (heading 4, z 70, flags 1)
            // from 30/32 south, the one at 30/26 takes them away again.
            FakeTrapHost talorus = Uw2Host(import, 33);
            UWLevel level34 = import.Session.World.Levels[33];

            Session.TrapRulesUw2.UseTrigger(null, FindTriggerDeep(level34, 30, 33, 0x1A0), UWTrapRulesUw2.ChainMode, talorus);

            string laid = string.Join(" ", System.Linq.Enumerable.Select(talorus.Fake.Spawned,
                o => o.ID.ToString("X") + "@" + o.XPos + o.YPos + "h" + o.Heading + "z" + o.ZPos + "f" + o.Flags));

            foreach (string line in talorus.Fake.Log.FindAll(l => l.StartsWith("spawn 356 on ")))
            {
                string[] at = line.Substring("spawn 356 on ".Length).Split('/');
                UWObject bridge = talorus.Fake.Spawned[talorus.Fake.Log.FindAll(l => l.StartsWith("spawn 356 on ")).IndexOf(line)];

                bridge.TileX = int.Parse(at[0]);
                bridge.TileY = int.Parse(at[1]);
                level34.GetTile(bridge.TileX, bridge.TileY).ObjectsInTile.Add(bridge);
            }

            int bridgesLaid = CountBridges(level34, 30, 27, 32, 4, 70);

            Session.TrapRulesUw2.UseTrigger(null, FindTriggerDeep(level34, 30, 26, 0x1A0), UWTrapRulesUw2.ChainMode, talorus);

            Check.Str("uw2 kinds: level 34's bridge traps lay six bridges at fine 4/4 from 30/32 south, and take them away",
                laid + " | " + bridgesLaid + " " + CountBridges(level34, 30, 27, 32, 4, 70),
                "164@44h4z70f1 164@44h4z70f1 164@44h4z70f1 164@44h4z70f1 164@44h4z70f1 164@44h4z70f1 | 6 0");

            // Level 5, 18/34: the change-from pair at 19/32 - squares of wall 0 and floor 0 take wall 48 and floor 12.
            FakeTrapHost five = Uw2Host(import, 4);
            UWLevel level5 = import.Session.World.Levels[4];
            UWObject from = UWObjectMechanics.GetLinkedObject(FindTriggerDeep(level5, 18, 34, 0x1AC), level5.Masterlist);
            UWTile match = FirstTile(level5, 19, 32, 7, 7, t => UWTrapRulesUw2.WallSlot(t) == 0 && UWTrapRulesUw2.FloorSlot(t) == 0);

            Session.TrapRulesUw2.UseTrigger(null, FindTriggerDeep(level5, 18, 34, 0x1AC), UWTrapRulesUw2.ChainMode, five);

            Check.Str("uw2 kinds: level 5's change-from at 19/32 turns a square of wall 0, floor 0 into wall 48, floor 12",
                "0x" + from.ID.ToString("X") + " " + (match != null) + " "
                + (match != null ? UWTrapRulesUw2.WallSlot(match) + "," + UWTrapRulesUw2.FloorSlot(match) : "-"),
                "0x193 True 48,12");

            // Level 18, 54/50: an enter trigger to a special effect of type 2 - sound 0x64 + 1. Level 33, 39/13: a jump.
            FakeTrapHost eighteen = Uw2Host(import, 17);

            Session.TrapRulesUw2.UseTrigger(null, FindTriggerDeep(import.Session.World.Levels[17], 54, 50, 0x1A6), UWTrapRulesUw2.ChainMode, eighteen);

            FakeTrapHost thirtyThree = Uw2Host(import, 32);

            Session.TrapRulesUw2.UseTrigger(null, FindTrigger(import.Session.World.Levels[32], 39, 13, 0x1A0), UWTrapRulesUw2.ChainMode, thirtyThree);

            Check.Str("uw2 kinds: level 18's effect plays sound 0x65; level 33's jump trap jumps the player (force 24, no stop, from speed 3 * 0x2F)",
                eighteen.Fake.Shown.Log.Contains("sound " + 0x65) + " " + string.Join("|", thirtyThree.Fake.Body.Jumps),
                "True 24 False 3");
        }

        /// <summary>A trap host on the second game's level index with the check's session.</summary>
        private FakeTrapHost Uw2Host(DataImport import, int index)
        {
            FakeTrapHost host = new FakeTrapHost(_context, import, index);

            host.Fake.SessionOf = import.Session;

            return host;
        }

        /// <summary>Bridges of that heading and height on x, fromY..toY.</summary>
        private static int CountBridges(UWLevel level, int x, int fromY, int toY, int heading, int z)
        {
            int count = 0;

            for (int y = fromY; y <= toY; y++)
                count += level.GetTile(x, y).ObjectsInTile.FindAll(o => o != null && o.ID == UWTrapRulesUw2.BridgeId
                    && o.Heading == heading && o.ZPos == z).Count;

            return count;
        }

        /// <summary>The first tile of the area that match accepts, or null.</summary>
        private static UWTile FirstTile(UWLevel level, int x, int y, int width, int depth, System.Func<UWTile, bool> match)
        {
            for (int tileX = x; tileX < x + width; tileX++)
            {
                for (int tileY = y; tileY < y + depth; tileY++)
                {
                    UWTile tile = level.GetTile(tileX, tileY);

                    if (tile != null && match(tile))
                        return tile;
                }
            }

            return null;
        }

        /// <summary>
        /// G3 PART H2 on a fresh world: level 13's trapped doors at 33/37 and 34/37 each hold a hidden use trigger (0x1B2,
        /// the kind the search finds) aiming at a damage trap on their square, and an unlock trigger (0x1A8) whose delete
        /// trap removes that damage trap. Disarmed with a sure skill, the trap leaves its square and the hidden trigger the
        /// door; unlocked (checkTrap 0xB), the other door's damage trap goes the same way.
        /// </summary>
        private void CheckUw2TrapSearch(string data)
        {
            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            UWLevel level = import.Session.World.Levels[12];
            FakeTrapHost host = new FakeTrapHost(_context, import, 12);

            host.Fake.SessionOf = import.Session;

            UWObject door = FindHolder(level, 34, 37, 0x1B2);
            UWObject hidden = FindTriggerDeep(level, 34, 37, 0x1B2);
            UWObject trap = UWObjectMechanics.GetLinkedObject(hidden, level.Masterlist);
            bool found = UWObjectSpellRulesUw2.TryFindTrap(door, level.Masterlist, out UWObject foundTrigger, out _);
            UWSkillCheck.ResultEnum? detect = import.Session.TrapRulesUw2.DetectTrap(door, level.Masterlist, 100, 13);
            UWSkillCheck.ResultEnum? none = import.Session.TrapRulesUw2.DetectTrap(new UWObject(0x95), level.Masterlist, 100, 13);
            UWSkillCheck.ResultEnum? removed = import.Session.TrapRulesUw2.RemoveTrap(door, 100, host);

            Check.Str("uw2 search: level 13's door at 34/37 holds the hidden trigger; a sure Search finds it, a plain thing has none; a sure disarm takes the damage trap off 34/37 and the trigger off the door, and says so",
                (door != null) + " " + (found && foundTrigger == hidden) + " " + (detect.HasValue && UWSkillCheck.IsSuccess(detect.Value)) + " "
                + !none.HasValue + " " + (removed.HasValue && UWSkillCheck.IsSuccess(removed.Value)) + " "
                + level.GetTile(34, 37).ObjectsInTile.Contains(trap) + " " + UWObjectSpellRulesUw2.TryFindTrap(door, level.Masterlist, out _, out _) + " "
                + host.Fake.Shown.Log.Exists(l => l.StartsWith("message The ") && l.Contains("disarmed")),
                "True True True True True False False True");

            UWObject otherDoor = FindHolder(level, 33, 37, 0x1A8);
            UWObject otherTrap = UWObjectMechanics.GetLinkedObject(FindTriggerDeep(level, 33, 37, 0x1B2), level.Masterlist);
            bool otherThere = level.GetTile(33, 37).ObjectsInTile.Contains(otherTrap);

            import.Session.TrapRulesUw2.CheckTrap(otherDoor, UWTrapRulesUw2.UnlockMode, 33, 37, host);

            Check.Str("uw2 search: unlocking the door at 33/37 (checkTrap 0xB) runs its unlock trigger, whose delete trap takes the damage trap off the square",
                (otherDoor != null) + " " + otherThere + " " + level.GetTile(33, 37).ObjectsInTile.Contains(otherTrap),
                "True True False");
        }

        /// <summary>The thing in the tile whose chain holds an object of this id (three deep), or null.</summary>
        private static UWObject FindHolder(UWLevel level, int tileX, int tileY, int id)
        {
            UWTile tile = level != null ? level.GetTile(tileX, tileY) : null;

            if (tile == null || tile.ObjectsInTile == null)
                return null;

            foreach (UWObject obj in tile.ObjectsInTile)
            {
                if (obj != null && obj.ID != id && FindHeld(obj, id, level.Masterlist, 0) != null)
                    return obj;
            }

            return null;
        }

        private static string Setters(UWObject trigger)
        {
            return (UWTrapRulesUw2.MaySetOff(trigger, UWTrapRules.Setter.Player) ? "1" : "0")
                + (UWTrapRulesUw2.MaySetOff(trigger, UWTrapRules.Setter.Creature) ? "1" : "0")
                + (UWTrapRulesUw2.MaySetOff(trigger, UWTrapRules.Setter.Thing) ? "1" : "0");
        }

        /// <summary>The first object of this id in the tile or held by something there (a switch's or a lock's trigger),
        /// three deep, or null.</summary>
        private static UWObject FindTriggerDeep(UWLevel level, int tileX, int tileY, int id)
        {
            UWTile tile = level != null ? level.GetTile(tileX, tileY) : null;

            if (tile == null || tile.ObjectsInTile == null)
                return null;

            foreach (UWObject obj in tile.ObjectsInTile)
            {
                UWObject found = FindHeld(obj, id, level.Masterlist, 0);

                if (found != null)
                    return found;
            }

            return null;
        }

        private static UWObject FindHeld(UWObject obj, int id, System.Collections.Generic.List<UWObject> master, int depth)
        {
            if (obj == null || depth > 3)
                return null;

            if (obj.ID == id)
                return obj;

            foreach (UWObject held in UWObjectChain.Held(obj, master, master.Count))
            {
                UWObject found = FindHeld(held, id, master, depth + 1);

                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>The first object of this id lying in the tile, or null.</summary>
        private static UWObject FindTrigger(UWLevel level, int tileX, int tileY, int id)
        {
            UWTile tile = level != null ? level.GetTile(tileX, tileY) : null;

            return tile != null && tile.ObjectsInTile != null ? tile.ObjectsInTile.Find(o => o != null && o.ID == id) : null;
        }
    }
}

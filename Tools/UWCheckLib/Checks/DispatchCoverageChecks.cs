using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The dispatch tables - the trap
    /// kinds and a_do actions (the first game's TrapKinds and DoActions), the variable-trap operations, the
    /// conversation functions (the first game's ConversationFunctions), the item-use rows
    /// (UWItemUse.UseTable) and the food rows (UWFoodTable) - walked over every id, quality and
    /// name the game can hand them. Each one is either handled or listed here as deliberately
    /// unhandled with the reason; anything else fails. Where the game data says which ids occur
    /// (the levels' traps, CNV.ARK's imports), the data is walked too.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckDispatchCoverage(DataImport data)
        {
            Check.Group("Dispatch coverage (trap, a_do, conversation, item-use and food tables)");

            CheckTrapKindCoverage(data);
            CheckDoActionCoverage(data);
            CheckVariableOperationCoverage(data);
            CheckConversationFunctionCoverage(data);
            CheckItemUseCoverage(data);
            CheckFoodCoverage(data);
        }

        // ------------------------------------------------------------------ traps

        /// <summary>The trap ids UseTrap (TRIGGER.C) has no case for: the original does nothing
        /// there and follows the link, ours logs NOT BUILT and follows the link too. No level holds
        /// one of them (checked below).</summary>
        private static readonly HashSet<int> s_unhandledTrapKinds = new HashSet<int>
        {
            0x18F, 0x191, 0x192, 0x193, 0x194, 0x195, 0x196, 0x197,
            0x198, 0x199, 0x19A, 0x19B, 0x19C, 0x19D, 0x19E, 0x19F,
        };

        private static void CheckTrapKindCoverage(DataImport data)
        {
            UWTrapTable traps = new UWGameSession(UWGameProfiles.Uw1).TrapKinds;
            List<string> gaps = new List<string>();
            int handledCount = 0;

            for (int id = UWTrapTable.FirstId; id < UWTrapTable.FirstId + UWTrapTable.KindCount; id++)
            {
                bool handled = traps.IsHandled(id);
                bool deliberate = s_unhandledTrapKinds.Contains(id);

                if (handled)
                    handledCount++;

                if (handled == deliberate)
                    gaps.Add(string.Format("0x{0:X3} {1} ({2})", id, data.GameData.Texts.ObjectName(id),
                        handled ? "handled but listed as unhandled" : "neither handled nor listed"));
            }

            if (gaps.Count == 0)
                Pass("dispatch: every trap id 0x180-0x19F handled or listed",
                    handledCount + " handled, " + s_unhandledTrapKinds.Count + " without a case in UseTrap");
            else
                Fail("dispatch: every trap id 0x180-0x19F handled or listed", string.Join("; ", gaps));

            ExpectBool("dispatch: a trigger id is not a trap kind", traps.IsHandled(UWObjectIds.FirstTrigger), false);
            ExpectBool("dispatch: a non-trap id is not a trap kind (no id & 0x1F alias)",
                traps.IsHandled(UWObjectMechanics.DoTrapId - 0x100), false);

            // The shipped levels: every trap there is of a handled kind.
            List<string> found = new List<string>();
            int trapCount = 0;

            foreach (UWObject trap in LevelTraps(data))
            {
                trapCount++;

                if (!traps.IsHandled(trap.ID) && !found.Contains("0x" + trap.ID.ToString("X3")))
                    found.Add("0x" + trap.ID.ToString("X3"));
            }

            if (found.Count == 0)
                Pass("dispatch: every trap in the nine levels is of a handled kind", trapCount + " traps");
            else
                Fail("dispatch: every trap in the nine levels is of a handled kind", "unhandled: " + string.Join(", ", found));
        }

        /// <summary>The qualities do_trap_hack (TRIGGER.C) has a case for: 2 crystal ball, 3 and 4
        /// eight-position switch, 5 a crime, 0x18 bullfrog, 0x28 emerald, 0x29 exploding book, 0x2A
        /// talking door, 0x32 the conversation trap, 0x39 Arial, 0x3C-0x3E quake, 0x3F the end.
        /// Every other quality is deliberately unhandled: the original returns 2 and does nothing,
        /// ours logs NOT BUILT; the chain goes on in both.</summary>
        private static readonly int[] s_originalDoActions =
        {
            0x02, 0x03, 0x04, 0x05, 0x18, 0x28, 0x29, 0x2A, 0x32, 0x39, 0x3C, 0x3D, 0x3E, 0x3F,
        };

        private static void CheckDoActionCoverage(DataImport data)
        {
            UWDoActionTable actions = new UWGameSession(UWGameProfiles.Uw1).DoActions;
            HashSet<int> original = new HashSet<int>(s_originalDoActions);
            List<string> gaps = new List<string>();

            for (int quality = 0; quality < UWDoActionTable.ActionCount; quality++)
            {
                if (actions.IsHandled(quality) != original.Contains(quality))
                    gaps.Add(string.Format("0x{0:X2} {1}", quality,
                        actions.IsHandled(quality) ? "handled, no case in do_trap_hack" : "a case in do_trap_hack, not handled"));
            }

            if (gaps.Count == 0)
                Pass("dispatch: every a_do quality 0-63 as do_trap_hack has it",
                    original.Count + " handled, " + (UWDoActionTable.ActionCount - original.Count) + " without a case");
            else
                Fail("dispatch: every a_do quality 0-63 as do_trap_hack has it", string.Join("; ", gaps));

            List<string> found = new List<string>();
            int doTraps = 0;

            foreach (UWObject trap in LevelTraps(data))
            {
                if (trap.ID != UWObjectMechanics.DoTrapId)
                    continue;

                doTraps++;

                if (!actions.IsHandled(trap.Quality) && !found.Contains(trap.Quality.ToString()))
                    found.Add(trap.Quality.ToString());
            }

            if (found.Count == 0)
                Pass("dispatch: every a_do trap in the nine levels has a handled quality", doTraps + " a_do traps");
            else
                Fail("dispatch: every a_do trap in the nine levels has a handled quality", "unhandled qualities: " + string.Join(", ", found));
        }

        /// <summary>The heading is three bits; UseTrap has cases 0-6. Heading 7 is deliberately
        /// unknown (ours logs "unknown operation" and leaves the variable); no level holds one.</summary>
        private static void CheckVariableOperationCoverage(DataImport data)
        {
            ExpectInt("dispatch: seven variable-trap operations", UWVariableTrapOperations.Count, 7);

            int result;

            ExpectBool("dispatch: variable-trap heading 7 is unknown",
                UWVariableTrapOperations.TryApply(7, 3, 1, out result) || UWVariableTrapOperations.NameOf(7) != "?", false);

            int setTraps = 0;
            int unknown = 0;

            foreach (UWObject trap in LevelTraps(data))
            {
                if (trap.ID != UWObjectMechanics.SetVariableTrapId || trap.ZPos == 0)
                    continue;

                setTraps++;

                if (trap.Heading >= UWVariableTrapOperations.Count)
                    unknown++;
            }

            ExpectInt("dispatch: set-variable traps in the nine levels with an unknown operation (of " + setTraps + ")", unknown, 0);
        }

        /// <summary>Every trap record of the nine levels in a slot that is in use. A slot on the
        /// free lists keeps whatever its last record was: LEV.ARK has records with ids 0x191-0x19D
        /// in free slots (the same slots on most levels), which nothing links to and the game never
        /// runs.</summary>
        private static IEnumerable<UWObject> LevelTraps(DataImport data)
        {
            if (data.Session.World.Levels == null)
                yield break;

            foreach (UWLevel level in data.Session.World.Levels)
            {
                if (level == null || level.Masterlist == null)
                    continue;

                HashSet<int> free = new HashSet<int>(level.FreeMobileSlots ?? new List<int>());

                free.UnionWith(level.FreeStaticSlots ?? new List<int>());

                for (int slot = 0; slot < level.Masterlist.Count; slot++)
                {
                    UWObject obj = level.Masterlist[slot];

                    if (obj != null && !free.Contains(slot)
                        && obj.ID >= UWTrapTable.FirstId && obj.ID < UWObjectIds.FirstTrigger)
                        yield return obj;
                }
            }
        }

        // ------------------------------------------------------------------ conversations

        /// <summary>The eight built-ins UWConversationVM.CallImported serves by id itself.</summary>
        private static readonly Dictionary<string, int> s_vmBuiltIns = new Dictionary<string, int>
        {
            { "babl_menu", 0x00 }, { "babl_fmenu", 0x01 }, { "print", 0x02 }, { "babl_ask", 0x03 },
            { "random", 0x05 }, { "say", 0x0D }, { "get_quest", 0x0F }, { "set_quest", 0x10 },
        };

        /// <summary>Imports that no CALLI of CNV.ARK reaches, so ours has no function for them:
        /// the original binds each (bab_fun in load_script, BABL.C, and Converse, CONVERSE.C), the
        /// compiler imported them, nothing calls them. A call would land in MissingFunctions and
        /// answer 0. Listed so that a conversation that does call one shows up as a gap.</summary>
        private static readonly Dictionary<string, string> s_uncalledImports = new Dictionary<string, string>
        {
            { "add_to_npc_inv", "inventory, never called" },
            { "append", "string built-in, never called" },
            { "copy", "string built-in, never called" },
            { "end_barter", "trade, never called" },
            { "find", "array search built-in, never called" },
            { "pause", "screen pause, never called" },
            { "plural", "string built-in, never called" },
            { "respond", "the import RESPOND_OP prints through; never called as a function" },
            { "val", "string built-in, never called" },
            { "x_obj_pos", "object position, never called" },
        };

        private static void CheckConversationFunctionCoverage(DataImport data)
        {
            UWConversations conversations = data.GameData.Conversations;

            if (conversations == null || !conversations.IsLoaded)
            {
                Fail("dispatch: conversations", "CNV.ARK is not loaded");

                return;
            }

            UWConversationFunctionTable table = UWGameProfiles.Uw1.ConversationFunctions;
            SortedDictionary<string, HashSet<int>> idsByName = new SortedDictionary<string, HashSet<int>>(System.StringComparer.Ordinal);
            HashSet<string> called = new HashSet<string>(System.StringComparer.Ordinal);
            List<string> unimportedCalls = new List<string>();
            int conversationCount = 0;
            int calls = 0;

            for (int slot = 0; slot < conversations.SlotCount; slot++)
            {
                if (!conversations.HasConversation(slot))
                    continue;

                UWConversations.Conversation conversation = conversations.GetConversation(slot);

                if (conversation == null)
                    continue;

                conversationCount++;

                Dictionary<int, string> nameById = new Dictionary<int, string>();

                foreach (UWConversations.Import import in conversation.Imports)
                {
                    if (!import.IsFunction)
                        continue;

                    if (!idsByName.TryGetValue(import.Name, out HashSet<int> ids))
                        idsByName[import.Name] = ids = new HashSet<int>();

                    ids.Add(import.IdOrAddress);
                    nameById[import.IdOrAddress] = import.Name;
                }

                // Every CALLI of the program, walked as the disassembler walks it.
                ushort[] code = conversation.Code;

                for (int at = 0; code != null && at < code.Length; at++)
                {
                    int word = code[at];

                    if (word > (int)UWConversationDisassembler.Opcode.OPNEG
                        || !UWConversationDisassembler.HasImmediateOperand((UWConversationDisassembler.Opcode)word)
                        || at + 1 >= code.Length)
                        continue;

                    int operand = code[++at];

                    if (word != (int)UWConversationDisassembler.Opcode.CALLI)
                        continue;

                    calls++;

                    if (nameById.TryGetValue(operand, out string name))
                        called.Add(name);
                    else
                        unimportedCalls.Add(slot + ":" + operand);
                }
            }

            Pass("dispatch: conversations walked", conversationCount + " conversations, " + calls + " calls, "
                + idsByName.Count + " imported function names");

            if (unimportedCalls.Count == 0)
                Pass("dispatch: every CALLI names an imported function", "none without");
            else
                Fail("dispatch: every CALLI names an imported function", string.Join(", ", unimportedCalls));

            // gronk_door is looked up by name, not by id 0x25.
            bool gronkConsistent = idsByName.TryGetValue("gronk_door", out HashSet<int> gronkIds)
                && gronkIds.Count == 1 && gronkIds.Contains(UWConversationSession.GronkDoorFunction);

            foreach (KeyValuePair<string, HashSet<int>> pair in idsByName)
                if (pair.Key != "gronk_door" && pair.Value.Contains(UWConversationSession.GronkDoorFunction))
                    gronkConsistent = false;

            ExpectBool("dispatch: gronk_door is imported as 0x25 everywhere, and 0x25 is nothing else", gronkConsistent, true);

            // The VM's built-ins go by id: their names must carry those ids everywhere.
            List<string> builtInGaps = new List<string>();

            foreach (KeyValuePair<string, int> pair in s_vmBuiltIns)
            {
                if (idsByName.TryGetValue(pair.Key, out HashSet<int> ids) && (ids.Count != 1 || !ids.Contains(pair.Value)))
                    builtInGaps.Add(pair.Key);

                foreach (KeyValuePair<string, HashSet<int>> other in idsByName)
                    if (other.Key != pair.Key && other.Value.Contains(pair.Value))
                        builtInGaps.Add(other.Key + " under " + pair.Value);
            }

            if (builtInGaps.Count == 0)
                Pass("dispatch: the VM's eight built-ins keep their ids in every conversation", string.Join(" ", s_vmBuiltIns.Keys));
            else
                Fail("dispatch: the VM's eight built-ins keep their ids in every conversation", string.Join(", ", builtInGaps));

            // Every called name: a built-in, a table entry, or listed.
            List<string> gaps = new List<string>();
            List<string> uncalled = new List<string>();

            foreach (string name in idsByName.Keys)
            {
                bool served = s_vmBuiltIns.ContainsKey(name) || table.Contains(name);

                if (!called.Contains(name))
                {
                    if (!served)
                        uncalled.Add(name);

                    continue;
                }

                if (!served)
                    gaps.Add(name);
            }

            if (gaps.Count == 0)
                Pass("dispatch: every called conversation function is served", called.Count + " names called");
            else
                Fail("dispatch: every called conversation function is served", "missing: " + string.Join(", ", gaps));

            List<string> unlisted = new List<string>();

            foreach (string name in uncalled)
                if (!s_uncalledImports.ContainsKey(name))
                    unlisted.Add(name);

            if (unlisted.Count == 0)
                Pass("dispatch: imported but never called, listed", uncalled.Count == 0 ? "none" : string.Join(" ", uncalled));
            else
                Fail("dispatch: imported but never called, listed", "not listed: " + string.Join(", ", unlisted));

            // Table entries no conversation imports (kept from the reference's list; harmless).
            List<string> unused = new List<string>();

            foreach (string name in table.Names)
                if (!idsByName.ContainsKey(name))
                    unused.Add(name);

            Pass("dispatch: table entries no conversation imports", unused.Count == 0 ? "none" : string.Join(" ", unused));
        }

        // ------------------------------------------------------------------ item use and food

        private const int CoverageMandolinId = 291;

        private const int CoverageFluteId = 292;

        /// <summary>The row of the use table a plain item of this id lands on, or "none".</summary>
        private string UseRowOf(DataImport data, UWObject item)
        {
            UWItemUseTable table = Session.ItemUse.UseTable;
            int row = table.FindRow(new UWItemUseTable.Use(item, data, null, null, UWUsedFrom.Nothing));

            return row < 0 ? "none" : table.Rows[row].Name;
        }

        private void CheckItemUseCoverage(DataImport data)
        {
            // The rows that are chosen by id: each id must reach its own row.
            (string Name, int Id)[] byId =
            {
                ("bedroll", UWItemUse.BedrollObjectId),
                ("instrument", CoverageMandolinId),
                ("instrument", CoverageFluteId),
                ("silver seed", UWItemUse.SilverSeedObjectId),
                ("leeches", UWItemUse.LeechObjectId),
                ("burning incense", UWItemUse.BurningIncenseObjectId),
                ("exploding book", UWExplodingBook.BookObjectId),
                ("fishing pole", UWItemUse.FishingPoleObjectId),
            };

            foreach ((string name, int id) in byId)
                Check.Str("dispatch: use of 0x" + id.ToString("X3") + " reaches its row", UseRowOf(data, new UWObject((ushort)id)), name);

            // The rows chosen by a property, each with an example.
            UWObject scroll = new UWObject(0x130) { IsEnchanted = true };
            UWObject wand = new UWObject(0x98) { HasQuantity = true, IsEnchanted = true, Quantity = 0x211 };

            wand.Flags |= UWObjectMechanics.SpellFormatFlag;

            Check.Str("dispatch: use of a red potion", UseRowOf(data, new UWObject(0xBB)), "potion or spell scroll");
            Check.Str("dispatch: use of an enchanted scroll", UseRowOf(data, scroll), "potion or spell scroll");
            Check.Str("dispatch: use of a charged wand", UseRowOf(data, wand), "charged item");
            Check.Str("dispatch: use of an unlit lantern", UseRowOf(data, new UWObject(0x90)), "light source");

            // Every row is reached by something above or below.
            HashSet<string> reached = new HashSet<string> { "potion or spell scroll", "charged item", "light source" };
            List<string> wrong = new List<string>();
            int none = 0;

            foreach ((string name, int id) in byId)
                reached.Add(name);

            // Every plain id: food goes to the food row, a light source to the light row, the rest
            // to its id row or to none (deliberately: the use mode or a target takes it then).
            for (int id = 0; id < 0x200; id++)
            {
                UWObject item = new UWObject((ushort)id);
                string rowName = UseRowOf(data, item);
                string expected;

                if (UWItemUse.IsPotion(item))
                    expected = "potion or spell scroll";
                else if (item.GetCategory() == UWObject.ObjectCategoryEnum.Comestibles || UWItemUse.IsEatenOnUse(id))
                    expected = "food";
                else
                {
                    expected = "none";

                    foreach ((string name, int chosenId) in byId)
                        if (chosenId == id)
                            expected = name;

                    if (expected == "none" && item.GetCategory() == UWObject.ObjectCategoryEnum.LightSources)
                        expected = "light source";
                }

                if (rowName != expected)
                    wrong.Add(string.Format("0x{0:X3} {1} (expected {2})", id, rowName, expected));

                if (rowName == "none")
                    none++;

                reached.Add(rowName);
            }

            if (wrong.Count == 0)
                Pass("dispatch: every plain id 0-0x1FF lands on its row", (0x200 - none) + " on a row, " + none + " on none (use mode or target)");
            else
                Fail("dispatch: every plain id 0-0x1FF lands on its row", string.Join("; ", wrong));

            List<string> unreached = new List<string>();

            foreach (UWItemUseTable.Row row in Session.ItemUse.UseTable.Rows)
                if (!reached.Contains(row.Name))
                    unreached.Add(row.Name);

            if (unreached.Count == 0)
                Pass("dispatch: every use row is reachable", Session.ItemUse.UseTable.Rows.Count + " rows");
            else
                Fail("dispatch: every use row is reachable", "unreached: " + string.Join(", ", unreached));
        }

        /// <summary>Food rows outside the comestibles without their own nutrition: eaten only when
        /// dropped on the head (UWItemUse.TryEat); used from the pack the candle lights and the
        /// leeches bite.</summary>
        private static readonly HashSet<int> s_headDropOnlyFood = new HashSet<int> { UWObjectIds.Candle, UWItemUse.LeechObjectId };

        private static void CheckFoodCoverage(DataImport data)
        {
            // The sixteen comestibles: a potion (its own path), a row, or plain food with a table
            // value.
            List<string> gaps = new List<string>();
            int potions = 0;
            int rows = 0;
            int plain = 0;

            for (int id = 0xB0; id <= 0xBF; id++)
            {
                UWFoodTable.Row row;

                if (UWItemUse.IsPotion(new UWObject((ushort)id)))
                    potions++;
                else if (UWFoodTable.TryGet(id, out row))
                    rows++;
                else if (data.GameData.ObjectClassProperties != null && data.GameData.ObjectClassProperties.GetFoodNutrition(id) != 0xFF)
                    plain++;
                else
                    gaps.Add("0x" + id.ToString("X2"));
            }

            if (gaps.Count == 0)
                Pass("dispatch: every comestible 0xB0-0xBF is a potion, a row or plain food",
                    potions + " potions, " + rows + " rows, " + plain + " plain");
            else
                Fail("dispatch: every comestible 0xB0-0xBF is a potion, a row or plain food", string.Join(", ", gaps));

            ExpectBool("dispatch: no food row for a potion",
                UWFoodTable.TryGet(0xBB, out _) || UWFoodTable.TryGet(0xBC, out _), false);

            // Rows outside the comestibles: eaten when used (own nutrition) or by the head drop only.
            List<string> stray = new List<string>();
            int outside = 0;

            foreach (UWFoodTable.Row row in UWFoodTable.Rows)
            {
                if ((row.Id >> 4) == 0xB)
                    continue;

                outside++;

                if (row.HasOwnNutrition == s_headDropOnlyFood.Contains(row.Id))
                    stray.Add("0x" + row.Id.ToString("X3"));
            }

            if (stray.Count == 0)
                Pass("dispatch: every food row outside the comestibles is eaten on use or by the head drop", outside + " rows");
            else
                Fail("dispatch: every food row outside the comestibles is eaten on use or by the head drop", string.Join(", ", stray));

            ExpectBool("dispatch: the four eaten on use are 0xCE, 0xCF, 0xD9 and the stew",
                UWItemUse.IsEatenOnUse(0xCE) && UWItemUse.IsEatenOnUse(0xCF) && UWItemUse.IsEatenOnUse(0xD9)
                && UWItemUse.IsEatenOnUse(UWObjectIds.RotwormStew) && !UWItemUse.IsEatenOnUse(UWObjectIds.Candle)
                && !UWItemUse.IsEatenOnUse(UWItemUse.LeechObjectId), true);
        }
    }
}

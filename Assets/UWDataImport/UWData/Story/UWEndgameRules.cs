#nullable enable

using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The decisions on the road to the end of Ultima Underworld 1: the gravestones, the
    /// burial of Garamon, the talismans in the volcano, and where magic is blocked.
    /// The flight into the void is UWEndgameSequence's, the end after it UWEndFlow's.
    ///
    /// SOURCES: the burial exists only in UW.EXE (UW1_asm.asm, UseBones_seg040_719) - the
    /// reference reads the two bits but never sets them. Talismans and void follow the
    /// reference (motion.ObjectHitsFloorTile, etherealvoid.LaunchPlayerIntoTheVoid),
    /// gravestones follow gravestone.cs.
    /// </summary>
    public sealed class UWEndgameRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.EndgameRules).</summary>
        public UWEndgameRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The gravestone (357).</summary>
        public const int GravestoneObjectId = 0x165;

        /// <summary>Bones 194 to 198 - "some_bones" and the named skulls (UWObjectIds).</summary>
        public const int FirstBonesObjectId = UWObjectIds.FirstBones;

        public const int LastBonesObjectId = UWObjectIds.LastBones;

        /// <summary>One of the five bones pictures for the character's remains, on the rules'
        /// random source, so a run can repeat it.</summary>
        public int RollBonesObjectId()
        {
            return FirstBonesObjectId + _session.Random.Next(LastBonesObjectId - FirstBonesObjectId + 1);
        }

        /// <summary>Garamon's bones carry this owner value.</summary>
        public const int GaramonBonesOwner = 0x3E;

        /// <summary>The bones a death of the player leaves carry this owner (uw1 SKILLS.C:855, bones->ol.f.owner = 0x3F).</summary>
        public const int BonesOwner = 0x3F;

        /// <summary>The grave number of "The empty grave of Garamon" ...</summary>
        public const int GaramonGrave = 0x21;

        /// <summary>... and of "The grave of Garamon", once the bones lie in it.</summary>
        public const int GaramonBuriedGrave = 0x22;

        /// <summary>The trigger that fires after the burial conversation, tile 54/52.</summary>
        public const int BurialTriggerTileX = UWQuestPlaces.BurialTriggerTileX;

        public const int BurialTriggerTileY = UWQuestPlaces.BurialTriggerTileY;

        /// <summary>The conversation with Garamon's ghost.</summary>
        public const int GaramonConversation = 0x1B;

        /// <summary>The placeholder partner from UseBones (var_22 on the stack): object 0x7E,
        /// goal 7, attitude 3, conversation slot 0x1B - in no tile.</summary>
        private const ushort PlaceholderTalkerObjectId = 0x7E;

        private const byte PlaceholderTalkerGoal = 7;

        private const byte PlaceholderTalkerAttitude = 3;

        /// <summary>Quest flag 36: how many talismans are left to destroy.</summary>
        public const int TalismanQuestFlag = UWPlayerRecordUw1.TalismanQuestFlag;

        /// <summary>Quest flag 37: the dreams (see UWSleepRules) - bit 3 marks the volcano dream.</summary>
        public const int DreamQuestFlag = UWPlayerRecordUw1.DreamQuestFlag;

        /// <summary>Level 8 (0-based 7) holds the volcano, its centre at 32/32, the lava within
        /// six tiles of it (Manhattan distance) - see UWLevelIds and UWQuestPlaces.</summary>
        public const int VolcanoLevelIndex = UWLevelIds.Volcano;

        public const int VolcanoCentre = UWQuestPlaces.VolcanoCentre;

        public const int VolcanoRadius = UWQuestPlaces.VolcanoRadius;

        /// <summary>Level 9 (0-based 8) is the Ethereal Void: no magic there.</summary>
        public const int VoidLevelIndex = UWLevelIds.Void;

        /// <summary>Destination tile in the void, 27/23.</summary>
        public const int VoidTileX = UWQuestPlaces.VoidTileX;

        public const int VoidTileY = UWQuestPlaces.VoidTileY;

        // ------------------------------------------------- Magic

        /// <summary>
        /// No magic on a tile with the no-magic bit, and in the first game none in the void (DungeonLevel 9) -
        /// for runes, wands and spell traps alike (the reference's spellcasting.CastSpell does the same).
        /// In the first game's original neither Time Freeze nor Gate Travel works on level 9.
        ///
        /// THE ONE REFUSAL OF A CAST, the player's and a creature's (do_spell, UnderworldExhumed
        /// SPELLS.C: a critter or the player is refused on an anti-magic square of its own or, in the
        /// first game, with PlayerLevel 9, before the class switch; the second game asks the square alone,
        /// uw2 SPELLS.C:89 - its level 9 is an ordinary one; UWMagicFacts.VoidRefusesMagic). The creatures'
        /// spells go through it as well (UWCreatureSpellHost.IsMagicBlocked, the caster's tile).
        /// </summary>
        public bool IsMagicBlocked(UWLevel? level, int levelIndex, UWTilePos tile)
        {
            if (level == null)
                return false;

            if (_session.Game.Facts.Magic.VoidRefusesMagic && levelIndex == _session.Rules.Levels.Void)
                return true;

            return IsAntiMagicTile(level, tile);
        }

        /// <summary>
        /// The tile's no-magic bit alone (anti_magic_p, UnderworldExhumed SPELLS.C: bit 0 of the
        /// square's door byte), without the Void: what a creature's mind asks before it starts a
        /// cast (crit_magik_attack and maybe_cast_defensive_spell, AI.C) and before it chooses to
        /// answer a far hit with magic (critter_mv) - so a caster in the Void still raises its arms,
        /// and only the cast itself is refused there (IsMagicBlocked). Off the map: false.
        /// </summary>
        public static bool IsAntiMagicTile(UWLevel? level, UWTilePos tile)
        {
            UWTile? data = level != null ? level.GetTile(tile.X, tile.Y) : null;

            return data != null && data.NoMagicAllowed;
        }

        // ------------------------------------------------- Gravestones

        /// <summary>The grave number of a gravestone - it is stored as a special value (from 512) in
        /// the link field -, or minus one.</summary>
        public static int GetGraveNumber(UWObject gravestone)
        {
            if (gravestone == null || gravestone.ID != GravestoneObjectId || !gravestone.HasQuantity
                || (gravestone.Quantity & 0x200) == 0)
                return -1;

            return gravestone.Quantity & 0x1FF;
        }

        /// <summary>The picture in CS401.N01 for a grave number: GRAVE.DAT holds one byte per number,
        /// picture plus one; zero means no picture.</summary>
        public int GetGraveFrame(int grave)
        {
            if (_session.Data == null || grave < 0)
                return -1;

            byte[] graves = _session.Data.Graves;

            return grave < graves.Length ? graves[grave] - 1 : -1;
        }

        /// <summary>The inscription: string block 8 at grave number plus one (grave 33 "The empty grave
        /// of Garamon", 34 "The grave of Garamon", 66 Korianous).
        /// </summary>
        public string GetGraveText(int grave)
        {
            if (_session.Data == null || grave < 0)
                return string.Empty;

            try
            {
                return _session.Data.GetReadableText(grave + 1);
            }
            catch (System.Exception)
            {
                return string.Empty;
            }
        }

        // ------------------------------------------------- Burial

        public static bool IsBones(int objectId)
        {
            return UWObjectIds.IsBones(objectId);
        }

        /// <summary>What bones on a target come to - UW.EXE UseBones_seg040_719.</summary>
        public enum BonesOutcome
        {
            /// <summary>No gravestone: "It seems to have no effect."</summary>
            NoEffect,

            /// <summary>Ordinary bones at a grave: "You thoughtfully give the bones a final
            /// resting place." - the bones are gone.</summary>
            RestingPlace,

            /// <summary>Garamon's bones at another grave: "The bones do not seem at rest in the
            /// grave, and you take them back." - you keep them.</summary>
            NotAtRest,

            /// <summary>Garamon's bones at his grave: both bits set, the grave reads "The grave
            /// of Garamon", the bones are gone - the conversation with his ghost and the
            /// trigger at 54/52 follow on the host.</summary>
            GaramonBuried
        }

        /// <summary>Decides the burial and applies what belongs to the data: the grave's link and
        /// the two flags.</summary>
        public static BonesOutcome UseBones(UWObject bones, UWObject target,
            ref bool talismansDestroyable, ref bool garamonBuried)
        {
            if (target.ID != GravestoneObjectId)
                return BonesOutcome.NoEffect;

            if (bones.Owner != GaramonBonesOwner)
                return BonesOutcome.RestingPlace;

            if (GetGraveNumber(target) != GaramonGrave)
                return BonesOutcome.NotAtRest;

            talismansDestroyable = true;
            garamonBuried = true;

            // Link to grave 0x22, the special value stays; the owner is stored in a separate field.
            target.Quantity = (ushort)(0x200 | GaramonBuriedGrave);

            return BonesOutcome.GaramonBuried;
        }

        /// <summary>The placeholder partner of the burial conversation. It reads its npc_ values
        /// from it and writes back into it at the end; afterwards it is forgotten.</summary>
        public static UWNpc CreateBurialPlaceholder()
        {
            return new UWNpc(PlaceholderTalkerObjectId)
            {
                ID = PlaceholderTalkerObjectId,
                Goal = PlaceholderTalkerGoal,
                Attitude = PlaceholderTalkerAttitude,
                WhoAmI = GaramonConversation
            };
        }

        /// <summary>String block 1, our numbering (UW.EXE 0x86 and 0x103, one higher in our export).</summary>
        public const int FinalRestingPlaceMessage = 0x86 + 1;

        public const int NotAtRestMessage = 0x103 + 1;

        /// <summary>
        /// Bones applied to a thing in the world, carried out: UseBones with the game's flags, the line, ordinary bones used up
        /// at a grave. Garamon's bones at his grave: the bones leave the inventory BEFORE the conversation - A DELIBERATE
        /// DEVIATION: UW.EXE deletes them afterwards through a pointer to the object in hand, and a container closed during
        /// the talk or the trade area kept them alive, with the grave already set -, then the talk with the placeholder
        /// partner (Garamon's conversation when it cannot talk), and when the conversation is over the burial trigger
        /// (FireBurialTrigger).
        /// </summary>
        public void ApplyBones(UWObject bones, UWObject target, IUWWorld? world, UWInventoryModel? inventory)
        {
            bool talismansDestroyable = _session.Story.TalismansDestroyable;
            bool garamonBuried = _session.Story.GaramonBuried;

            BonesOutcome outcome = UseBones(bones, target, ref talismansDestroyable, ref garamonBuried);

            _session.Story.TalismansDestroyable = talismansDestroyable;
            _session.Story.GaramonBuried = garamonBuried;

            switch (outcome)
            {
                case BonesOutcome.NoEffect:
                    _session.Presentation.AddGeneralMessage(UWStringIds.NoEffectMessage);
                    return;

                case BonesOutcome.RestingPlace:
                    _session.Presentation.AddGeneralMessage(FinalRestingPlaceMessage);

                    if (inventory != null)
                        inventory.TryConsumeOne(bones);

                    return;

                case BonesOutcome.NotAtRest:
                    _session.Presentation.AddGeneralMessage(NotAtRestMessage);
                    return;
            }

            if (inventory != null)
            {
                if (inventory.CursorItem == bones)
                    inventory.TakeCursorItem();
                else
                    inventory.RemoveItem(bones);
            }

            if (!_session.Talk.TalkTo(CreateBurialPlaceholder()))
                _session.Ports.Talk?.Open(null, GaramonConversation);

            UWGameSession? session = world != null ? world.Session : null;

            if (session != null)
                session.Schedule.AfterConversation(() => FireBurialTrigger(world));
        }

        /// <summary>
        /// The burial's trigger after the conversation: the first object of the tile story.burialTrigger (54/52 on level 5,
        /// an a_move trigger; UW.EXE GetTile(0x36, 0x34)) fired with its trap chain. In the original TalkTo runs to its
        /// end first; ours waits on the world's scheduler (UWWorldScheduler.AfterConversation).
        ///
        /// BUG OF THE ORIGINAL, DELIBERATELY REPRODUCED: the burial conversation has only the
        /// placeholder partner (attitude 3); what it writes back lands there and not on the Garamon the trigger then creates.
        /// </summary>
        public void FireBurialTrigger(IUWWorld? world)
        {
            UWLevel? level = world != null ? world.Level : null;

            if (level == null)
                return;

            UWTile? tile = level.GetTile(_session.Rules.Story.BurialTrigger.TileX, _session.Rules.Story.BurialTrigger.TileY);

            if (tile != null && tile.ObjectsInTile.Count > 0)
                _session.TrapRules.FireTraps(tile.ObjectsInTile[0], null, _session.World.Traps.ThroughChannel());
        }

        /// <summary>
        /// A talisman landing in the volcano's lava, with what follows: the player alive by the world's player's vitals (no
        /// vitals counts as alive), DropTalismanInLava with the game's flag; the last one: "A rending sound fills the air."
        /// and the victory check flagged for the next frame's start (editchng(0x400)). The flame of the others is the host's
        /// picture (remaining for it).
        /// </summary>
        public TalismanOutcome TalismanInLava(IUWWorld world, UWObject talisman, int tileX, int tileY, out int remaining)
        {
            remaining = 0;

            if (world == null)
                return TalismanOutcome.NotApplicable;

            UWPlayerVitals? vitals = world.Player.Vitals;
            bool alive = vitals == null || vitals.CurrentHP > 0;

            TalismanOutcome outcome = DropTalismanInLava(talisman.ID, world.LevelIndex, tileX, tileY, alive,
                _session.Story.TalismansDestroyable, out remaining);

            if (outcome == TalismanOutcome.Flame || outcome == TalismanOutcome.Last)
                _session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Destroyed, talisman.ID);

            if (outcome == TalismanOutcome.Last)
            {
                if (world.Presentation != null)
                    world.Presentation.AddGeneralMessage(UWEndgameSequence.RendingSoundMessage);

                if (world.Session != null)
                    world.Session.FlagVictoryCheck();
            }

            return outcome;
        }

        // ------------------------------------------------- Talismans in the volcano

        /// <summary>What a talisman falling into the volcano's lava comes to.</summary>
        public enum TalismanOutcome
        {
            /// <summary>Not a talisman, not the volcano, or the player is dead: nothing.</summary>
            NotApplicable,

            /// <summary>Before the burial: the dream bit is set, the talisman stays where it lies.</summary>
            DreamMarked,

            /// <summary>Counted down, the talisman perishes in flames.</summary>
            Flame,

            /// <summary>The last one: the counter reaches 0 and the rending sound plays; the
            /// talisman is gone without a flame. The journey is CheckVictory's, which watches the
            /// counter.</summary>
            Last
        }

        /// <summary>The counter after the journey: check_victory sets 0xFF so that its test does
        /// not fire again (UnderworldExhumed game/SKILLS.C).</summary>
        public const int TalismansAfterVictory = 0xFF;

        /// <summary>
        /// check_victory's test (game/SKILLS.C, the 3D view's change handler 10, run when its bit is set -
        /// UWGameSession.StepVictory): the talisman counter (quest 36) at 0 starts the journey through the moongate
        /// into the void, however it got there, so a save with the counter at 0 swirls into level 9 right after
        /// loading, as in the original. The impact of the last talisman only counts down to 0, as mob_to_static does.
        /// </summary>
        public bool AllTalismansGone()
        {
            return _session.Quests.Get(TalismanQuestFlag) == 0;
        }

        /// <summary>
        /// Following the reference's motion.ObjectHitsFloorTile. Applies the quest flag changes;
        /// remaining is how many talismans are still to go after this one (for the flame).
        /// </summary>
        public TalismanOutcome DropTalismanInLava(int objectId, int levelIndex, int tileX, int tileY,
            bool playerAlive, bool talismansDestroyable, out int remaining)
        {
            remaining = 0;

            // The volcano is the rule set's (levels.volcano, story.volcano.*); the
            // consts above are its defaults.
            UWRulesStory.VolcanoRules volcano = _session.Rules.Story.Volcano;

            if (!_session.Talismans.IsTalisman(objectId) || levelIndex != _session.Rules.Levels.Volcano
                || System.Math.Abs(tileX - volcano.Centre) + System.Math.Abs(tileY - volcano.Centre) >= volcano.Radius)
                return TalismanOutcome.NotApplicable;

            if (!playerAlive)
                return TalismanOutcome.NotApplicable;

            if (!talismansDestroyable)
            {
                _session.Quests.Set(DreamQuestFlag, _session.Quests.Get(DreamQuestFlag) | 8);

                return TalismanOutcome.DreamMarked;
            }

            // The counter is a byte that mob_to_static decrements (motion/OBJPHYS.C): from 0 it
            // wraps to 0xFF, a flame like any other.
            remaining = (_session.Quests.Get(TalismanQuestFlag) - 1) & 0xFF;

            if (remaining == 0)
            {
                _session.Quests.Set(TalismanQuestFlag, 0);

                return TalismanOutcome.Last;
            }

            _session.Quests.Set(TalismanQuestFlag, remaining);

            return TalismanOutcome.Flame;
        }
    }
}

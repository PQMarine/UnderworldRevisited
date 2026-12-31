#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S ITEM STEPS: the valuable a critter carries, from Underworld Exhumed's uw2
    /// obj/TREASURE.C (a conversation rolls the partner's inventory before its script runs, so a refused roll
    /// does not leave the trade without goods).
    /// </summary>
    public sealed class UWObjectVariantUw2 : IUWObjectVariant
    {
        private const int LevelsPerWorld = 8;

        private const int WorldStep = 3;

        private const int FirstWorldSpan = 37;

        private const int FirstWorldShift = 30;

        /// <summary>A roll of this type becomes the first: the coin, never the gold coin.</summary>
        private const int RolledAway = 1;

        /// <summary>The delgnigzator, one in the game (level 34, 31/20).</summary>
        public const int Delgnigzator = 0xAE;

        /// <summary>The pearl-tipped rod Altara makes against the Listener (conversation 45, do_inv_create).</summary>
        public const int AltarasRod = 0x112;

        /// <summary>Lit, a light sounds (UseLight, USEITEMS.C:664).</summary>
        public const int LightSound = 0x20;

        public bool LightUsedUp(int quality)
        {
            return quality <= 1;
        }

        private const int FirstLight = 0x90;

        private const int FirstBlackrockGem = 0x118;

        private const int ClassMask = 0x1F8;

        /// <summary>Our number of game_sprint 0x164, "cool "; the next is "warm ".</summary>
        private const int CoolWord = 0x164 + 1;

        public int LookQuality(int itemId, int quality)
        {
            return quality == 1 && (itemId & ClassMask) == FirstLight ? 0 : quality;
        }
        /// <summary>do_mods: warm or cool by the owner field.</summary>
        public int NameWordString(UWObject item)
        {
            if ((item.ID & ClassMask) != FirstBlackrockGem)
                return -1;

            return CoolWord + (item.Owner > 0 ? 1 : 0);
        }
        /// <summary>No talismans: an identified copper ring 0x37 - the first game's shield of Valor - would say
        /// "You see You put the instrument away.", our block 1 string 267 of the second game.</summary>

        /// <summary>CritterLook's goal for the kind by sequence (11).</summary>
        private const int SequenceKindGoal = 11;

        /// <summary>game_sprint 0x115, the first kind by sequence, in our numbering.</summary>
        private const int FirstSequenceKind = 0x115 + 1;

        /// <summary>CritterLook (uw2 LOOK.C): a nameless kind with goal 11 is named by its animation sequence (the
        /// Void's eye is "an eyeball").</summary>
        public int NamelessCreatureKindString(UWNpc npc)
        {
            if (npc.Goal != SequenceKindGoal)
                return -1;

            return FirstSequenceKind + npc.Sequence;
        }

        /// <summary>The storage crystal (ITEM_STORAGE_CRYSTAL), which AddTogether never merges (inv/INVPANEL.C:705).</summary>
        public const int StorageCrystalId = 0xA1;

        public bool NeverStacks(int itemId) => itemId == StorageCrystalId;

        /// <summary>uw2 ui/INTERACT.C:390 player_3dget, game_sprint(inrange + 0x6A), and EncumCheck's 0x6C.</summary>

        /// <summary>rand() % (37 - world * 3) - (30 - world * 3), at least 0 and never 1; the world is the
        /// level's (TREASURE.C:103-107).</summary>
        public int RollValuableType(UWGameSession session, int dungeonLevel)
        {
            int world = ((dungeonLevel - 1) / LevelsPerWorld) * WorldStep;
            int type = session.Random.Next(0, FirstWorldSpan - world) - (FirstWorldShift - world);

            return type < 0 || type == RolledAway ? 0 : type;
        }

        /// <summary>checkLock's roll (uw2 obj/OBJUSE.C): skill_check(skill, z * 3), as the first game's. The lockpick's
        /// "+ 1" is its caller's (USEITEMS.C passes -(Picklock + 1)); Open passes 45.</summary>
        public UWSkillCheck.ResultEnum PickRoll(UWGameSession session, int picklock, int lockHeight)
        {
            return session.SkillCheck.Check(picklock, lockHeight * 3);
        }

        /// <summary>checkLock (uw2 obj/OBJUSE.C) rolls first, on every lock: a critical failure is a fumble (the lockpick breaks
        /// unless Dexterity saves it, UWLockRulesUw2.PickLock), the hard lock wants 0x20 of the skill it is handed - its
        /// lockpick hands Picklock + 1, so the same 31 of Picklock as the first game's. The roll is the session game's
        /// PickRoll (both games roll alike).</summary>
        public UWLockRules.Outcome? PickLock(UWGameSession session, int skill, int difficulty)
        {
            UWSkillCheck.ResultEnum roll = session.Game.Objects.PickRoll(session, skill, difficulty);

            if ((difficulty == UWLockRules.HardLockDifficulty && skill < UWLockRules.HardLockSkill + 1)
                || difficulty == UWLockRules.UnpickableLockDifficulty || roll == UWSkillCheck.ResultEnum.Failure)
                return roll == UWSkillCheck.ResultEnum.CriticalFailure ? UWLockRules.Outcome.Fumbled : UWLockRules.Outcome.Failed;

            if (roll == UWSkillCheck.ResultEnum.CriticalFailure)
                return UWLockRules.Outcome.Fumbled;

            return null;
        }

        /// <summary>This game's UWObjectFacts.</summary>
        public static readonly UWObjectFacts Facts = new UWObjectFacts(
            lastOwnerRace: 0x1E,
            nothingToSeeString: UWTalkRulesUw2.NothingFirstString + 2 + 1,
            nothingToUseString: UWTalkRulesUw2.NothingFirstString + 1,
            nothingToGetString: UWTalkRulesUw2.NothingFirstString + 3 + 1,
            cannotPickUpString: 0x6D + 1,
            pointerSearchLegs: 9,
            hasTalismans: false,
            gathersGlowingRocks: false,
            doorSpikedString: 0x91 + 1,
            bonesLeadString: 0x1A + 1,
            burntOutQuality: 1,
            lightUsedUpString: 0x8A + 1,
            handsFullString: 0x105 + 1,
            tooFarToTakeString: 0x6A + 1,
            cannotReachToTakeString: 0x6B + 1,
            tooHeavyToPickUpString: 0x6C + 1,
            locksFreedOnSpill: true,
            saysEmptied: true,
            markedChestOnlyBreaks: true,
            hidesInvisibleThings: true,
            unprotectedQuestThings: new[] { Delgnigzator, AltarasRod });
    }
}

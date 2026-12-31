#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S ITEM STEPS: the item-use, creature-loot and lock steps of the first game.
    /// </summary>
    public sealed class UWObjectVariantUw1 : IUWObjectVariant
    {
        /// <summary>A light burned down to quality zero.</summary>
        public bool LightUsedUp(int quality)
        {
            return quality == 0;
        }

        public int LookQuality(int itemId, int quality)
        {
            return quality;
        }
        public int NameWordString(UWObject item)
        {
            return -1;
        }

        public int NamelessCreatureKindString(UWNpc npc)
        {
            return -1;
        }

        /// <summary>The first game's AddTogether has no such kind (uw1 inv/INVPANEL.C:697-721; its 0xA1 is the gold coin).</summary>
        public bool NeverStacks(int itemId) => false;

        /// <summary>uw1 ui/INTERACT.C player_3dget, game_sprint(inrange + 0x5D), and EncumCheck's 0x5F.</summary>

        /// <summary>A roll of 0 to 39 - 3 * level, less 33 - 3 * level, at least 0: the deeper the
        /// level, the dearer the valuable.</summary>
        public int RollValuableType(UWGameSession session, int dungeonLevel)
        {
            int span = 40 - (dungeonLevel * 3);
            int shift = 33 - (dungeonLevel * 3);

            if (span < 1)
                span = 1;

            int type = session.Random.Next(0, span) - shift;

            if (type < 0)
                type = 0;

            return type;
        }

        public UWSkillCheck.ResultEnum PickRoll(UWGameSession session, int picklock, int lockHeight)
        {
            return session.SkillCheck.Check(picklock, lockHeight * 3);
        }

        public UWLockRules.Outcome? PickLock(UWGameSession session, int skill, int difficulty)
        {
            return session.LockRules.PlainPick(skill, difficulty);
        }

        /// <summary>This game's UWObjectFacts.</summary>
        public static readonly UWObjectFacts Facts = new UWObjectFacts(
            lastOwnerRace: UWItemDescriptions.LastOwnerValue,
            nothingToSeeString: 155,
            nothingToUseString: 153,
            nothingToGetString: 156,
            cannotPickUpString: 0x60 + 1,
            pointerSearchLegs: 0,
            hasTalismans: true,
            gathersGlowingRocks: true,
            doorSpikedString: UWUseOn.DoorIsSpikedMessage,
            bonesLeadString: 0x16 + 1,
            burntOutQuality: 0,
            lightUsedUpString: 125,
            handsFullString: 247,
            tooFarToTakeString: UWReachRules.TooFarToTakeMessage,
            cannotReachToTakeString: UWReachRules.CannotReachMessage,
            tooHeavyToPickUpString: UWStringIds.TooHeavyToPickUpMessage,
            locksFreedOnSpill: false,
            saysEmptied: false,
            markedChestOnlyBreaks: false,
            hidesInvisibleThings: false,
            unprotectedQuestThings: System.Array.Empty<int>());
    }
}

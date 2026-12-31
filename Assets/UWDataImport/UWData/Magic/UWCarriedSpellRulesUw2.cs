#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SPELL A CARRIED THING CASTS WHEN USED: the second game's checkSpell, useNSpellCharges and
    /// UseWand (uw2 obj/OBJUSE.C:229, :353, :492) for a thing used from the pack - a wand, a potion, food with a spell.
    ///
    /// checkSpell: the thing's spell (UWObjectMechanics.TryDecodeSpell) is cast only when it is the kind cast on use
    /// (ID_FLAG11). The player may cast one every 0x2FD game clock ticks, about three game seconds ("You are not yet ready
    /// to cast another spell." with sound 0x15); UseFood clears that wait before and after, so a potion always takes. The
    /// cast goes to inanimate_spell with the player as caster and target: by class and minor for a major of 0 or more,
    /// by its number in the spell list for -1. Then one charge is spent.
    ///
    /// useNSpellCharges: the spell object's quality is its charges. With none left the quality stays 0 (and decode misses
    /// it four times in ten); spending past 0 deletes the spell object four times in ten.
    ///
    /// UseWand: a wand (0x98-0x9B) used from the pack sets off its traps, casts, and when its spell object is gone it
    /// becomes the broken wand (id + 4) with "With a loud &lt;SNAP!&gt;, the wand cracks.". A broken wand (0x9C-0x9F)
    /// does nothing, not even its traps.
    /// </summary>
    public sealed class UWCarriedSpellRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.CarriedSpellRulesUw2).</summary>
        public UWCarriedSpellRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public enum CastEnum
        {
            /// <summary>No spell cast on use (or decode missed it).</summary>
            None,

            /// <summary>Within the wait since the last cast: refused with its line and sound.</summary>
            NotReady,

            Cast
        }

        public const int FirstWand = 0x98;

        public const int LastWand = 0x9B;

        public const int FirstBrokenWand = 0x9C;

        public const int LastBrokenWand = 0x9F;

        /// <summary>A wand's broken form: item + 4 (SET_INCLASS + 4).</summary>
        public const int BrokenWandStep = 4;

        /// <summary>The potions UseReag sends to UseFood (0xE1-0xE7).</summary>
        public const int FirstPotion = 0xE1;

        public const int LastPotion = 0xE7;

        /// <summary>nextSpellTime's step: 0x2FD game clock ticks (UWThingSpellWait.Wait).</summary>
        public const int CastWait = UWThingSpellWait.Wait;

        /// <summary>"You are not yet ready to cast another spell." (0xB; our block counts one higher).</summary>
        public const int NotReadyString = 0xB + 1;

        /// <summary>play_effect_here(0x15) with the refusal.</summary>
        public const int NotReadySound = 0x15;

        /// <summary>"With a loud &lt;SNAP!&gt;, the wand cracks." (0x8B).</summary>
        public const int WandCracksString = 0x8B + 1;

        public static bool IsWand(int id) => id >= FirstWand && id <= LastWand;

        public static bool IsBrokenWand(int id) => id >= FirstBrokenWand && id <= LastBrokenWand;

        public static bool IsPotion(int id) => id >= FirstPotion && id <= LastPotion;

        /// <summary>UseFood's nextSpellTime = 0: the next cast from a thing waits for nothing.</summary>
        public void ClearWait()
        {
            _session.ThingSpellWait.Clear();
        }

        /// <summary>
        /// checkSpell in the world (how 0, uw2 obj/OBJUSE.C:353): the thing itself is the source and there is no wait; the
        /// player touching an unbroken wand casts nothing. Decode, the cast on the one who used it, one charge. True when
        /// cast.
        /// </summary>
        public bool CheckSpellInWorld(UWObject obj, Func<int, int, bool> cast)
        {
            if (IsWand(obj.ID))
                return false;

            if (!_session.ObjectMechanics.TryDecodeSpell(obj, false, out _, out int major, out int effect, out bool castOnUse)
                || !castOnUse)
                return false;

            cast(major, effect);

            UseCharges(obj, 1);

            return true;
        }

        /// <summary>
        /// checkSpell for the player (how nonzero): decode, the wait, the cast, one charge. cast(major, effect) casts -
        /// a major of 0 or more by class and minor, -1 by the spell's number (effect).
        /// </summary>
        public CastEnum CheckSpell(UWObject obj, int gameClock, Func<int, int, bool> cast)
        {
            if (!_session.ObjectMechanics.TryDecodeSpell(obj, false, out _, out int major, out int effect, out bool castOnUse)
                || !castOnUse)
                return CastEnum.None;

            // nextSpellTime is the session's (UWThingSpellWait), so it does not outlive a load.
            if (_session.ThingSpellWait.IsWaitingAt(gameClock))
                return CastEnum.NotReady;

            _session.ThingSpellWait.StartAt(gameClock);

            cast(major, effect);

            UseCharges(obj, 1);

            return CastEnum.Cast;
        }

        /// <summary>useNSpellCharges: spends count charges of the spell cast on use in the thing's contents. Returns
        /// the charges left.</summary>
        public int UseCharges(UWObject? obj, int count)
        {
            UWObject? spell = UWObjectMechanics.FindChainedSpellObject(obj);

            if (spell == null || (spell.Flags & CastOnUseFlag) == 0)
                return 0;

            int charges = spell.Quality - count;

            if (charges >= 0)
                spell.Quality = (ushort)Math.Min(charges, MaxCharges);
            else if (_session.Random.Next(10) < 4)
                obj?.Contents.Remove(spell);

            return Math.Max(charges, 0);
        }

        /// <summary>
        /// UseWand from the pack, after its traps (the caller's checkTrap with mode 4): the cast, then the crack when the
        /// spell object is gone - the wand's id goes up by four. True when it cracked (say has the line). A broken wand
        /// does nothing.
        /// </summary>
        public CastEnum UseWand(UWObject wand, int gameClock, Func<int, int, bool> cast, out bool cracked)
        {
            cracked = false;

            if (!IsWand(wand.ID))
                return CastEnum.None;

            CastEnum castResult = CheckSpell(wand, gameClock, cast);

            if (castResult != CastEnum.NotReady && !wand.HasQuantity
                && UWObjectMechanics.FindChainedSpellObject(wand) == null)
            {
                wand.ID = (ushort)(wand.ID + BrokenWandStep);
                cracked = true;
            }

            return castResult;
        }

        /// <summary>Bit 11 of the id word (ID_FLAG11), bit 2 of UWObject.Flags.</summary>
        private const int CastOnUseFlag = 0x4;

        /// <summary>Quality is six bits.</summary>
        private const int MaxCharges = 0x3F;
    }
}

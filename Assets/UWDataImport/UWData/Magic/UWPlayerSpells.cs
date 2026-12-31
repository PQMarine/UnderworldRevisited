#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The spells running on the player (the record's three slots): how they begin, count down and end (the original's
    /// PLAYTIME.C and RUNES.C), and what the spells of class 11 switch on. A part of UWPlayerVitals (Spells).
    /// </summary>
    public sealed class UWPlayerSpells
    {
        private readonly UWPlayerVitals _vitals;

        internal UWPlayerSpells(UWPlayerVitals vitals)
        {
            _vitals = vitals;
        }

        private UWPlayerFile Record => _vitals.Record;

        /// <summary>What class 11 contributes to the active spells, decoded.</summary>
        public delegate void ActiveSpellsHandler(bool hastened, bool roamingSight, bool timeFrozen,
            bool telekinesis);

        /// <summary>
        /// The set of active spells changed. What class 11 contributes is handed over decoded;
        /// everything that can also sit on equipment is recomputed by the host's status pass
        /// afterwards.
        /// </summary>
        public event ActiveSpellsHandler? ActiveSpellsChanged;

        /// <summary>
        /// The motion spells as a bit field, one bit per subclass: bit zero is Leap,
        /// one Slow Fall, two Levitate, three Water Walk, four Fly. The reference
        /// sets it the same way, namely as one shifted left by subclass minus one.
        /// </summary>
        public const int LeapBit = 0x01;

        public const int SlowFallBit = 0x02;

        public const int LevitateBit = 0x04;

        public const int WaterWalkBit = 0x08;

        public const int FlyBit = 0x10;

        /// <summary>Counts up on every change to the active spells. The UI ties its icons
        /// to it, so that expiry also reaches it.</summary>
        public int ActiveSpellVersion { get; private set; }

        /// <summary>Is Freeze Time currently active? Then no critter moves any more.</summary>
        public bool TimeIsFrozen { get; private set; }

        /// <summary>Is Telekinesis currently active? Then the hand reaches further - see
        /// UWPlayerReach.</summary>
        public bool HasTelekinesis { get; private set; }

        /// <summary>Is Roaming Sight among the active spells (the original's WizEye)? Then the view is lit at level 6 -
        /// the session's player's light takes it (UWSessionPlayer).</summary>
        public bool HasRoamingSight { get; private set; }

        public IReadOnlyList<UWActiveSpellEffect> ActiveSpells => Record.ActiveSpells;

        /// <summary>
        /// A loaded character keeps its running spells and keeps counting them down, since the
        /// stability is stored in the save game (SAVE1 has one: class 0, level 3, stability 28, a light spell).
        /// </summary>
        internal void TakeUpActiveSpells()
        {
            // As if cast one after another: a row of icons drawn for the game before is another version.
            ActiveSpellVersion += ActiveSpells.Count;

            // Even without a spell: otherwise a new start after a
            // loaded game would keep its light and speed (see EndAllSpells, same bug).
            ApplyActiveSpells();

            if (ActiveSpells.Count > 0)
                _vitals.RequestStatusPass();
        }

        /// <summary>Adds a spell to the list. Returns false if three are already running -
        /// then nothing further happens in the original.</summary>
        public bool TryAddActiveSpell(int majorClass, int minorClass, int stability)
        {
            if (!Record.ActiveSpells.TryAdd(new UWActiveSpellEffect { MajorClass = majorClass, MinorClass = minorClass, Stability = stability }))
                return false;

            ApplyActiveSpells();

            // set_curmagic ends with FixPlayerEquips: a cast spell is a status pass.
            _vitals.RequestStatusPass();

            return true;
        }

        /// <summary>Ends a specific active spell. Used by the detached view: if the camera is
        /// removed from outside - on a level change, for instance -, the spell should not
        /// remain in the icon strip without it.</summary>
        public bool EndSpellEffect(int majorClass, int minorClass)
        {
            for (int at = 0; at < ActiveSpells.Count; at++)
            {
                if (ActiveSpells[at].MajorClass != majorClass
                    || ActiveSpells[at].MinorClass != minorClass)
                    continue;

                CancelActiveSpell(at);

                return true;
            }

            return false;
        }

        public void CancelActiveSpell(int index)
        {
            if (index < 0 || index >= ActiveSpells.Count)
                return;

            // THE ICON CLICK IS THE TICK'S DISPEL (try_clear -> dispel_spell, UnderworldExhumed RUNES.C,
            // PLAYTIME.C): Levitate and Fly become Slow Fall WITH STABILITY ONE, "nearly done", ending
            // at the next tick. The Slow Fall of a cancelled fresh Fly is "nearly done" in the original;
            // one rule for both (Dispel).
            Dispel(index);

            ApplyActiveSpells();

            // try_clear runs FixPlayerEquips after the dispel.
            _vitals.RequestStatusPass();
        }

        /// <summary>All active spells end - they wear off during sleep.</summary>
        public void EndAllSpells()
        {
            Record.ActiveSpells.Clear();

            // Clearing alone is not enough: speed, light and the motion modes hang on
            // ApplyActiveSpells and would otherwise remain, although no spell is running any more.
            ApplyActiveSpells();

            // Sleep and the resurrection run FixPlayerEquips (player_sleep, do_resurrect).
            _vitals.RequestStatusPass();
        }

        /// <summary>
        /// Applies the effect of the active spells.
        ///
        /// ONLY major class 11 IS DECODED HERE - Freeze Time, Roaming Sight, Haste,
        /// Telekinesis -, because those exist exclusively as cast spells.
        ///
        /// Everything that can also be attached to a piece of equipment - light (0), motion (1),
        /// resistance (2), bonuses (3), protection (0xC) -, is computed by the host's status pass
        /// together with the worn equipment, just as the reference sends both through the same
        /// case distinction.
        /// </summary>
        private void ApplyActiveSpells()
        {
            ActiveSpellVersion++;

            bool hastened = false;
            bool roaming = false;

            TimeIsFrozen = false;
            HasTelekinesis = false;

            foreach (UWActiveSpellEffect spell in ActiveSpells)
            {
                if (spell.MajorClass != UWMiscSpellRules.MajorClass)
                    continue;

                // THE SUBCLASSES OF CLASS 11 ARE DIFFERENT HERE than when casting. The
                // reference notes the change at every single place ("Note the change
                // in mapping here") - see UWMiscSpellRules for the mapping.
                if (spell.MinorClass == UWMiscSpellRules.SpeedEffectMinor)
                    hastened = true;

                if (spell.MinorClass == UWMiscSpellRules.FreezeTimeEffectMinor)
                    TimeIsFrozen = true;

                if (spell.MinorClass == UWMiscSpellRules.TelekinesisEffectMinor)
                    HasTelekinesis = true;

                if (spell.MinorClass == UWMiscSpellRules.RoamingSightEffectMinor)
                    roaming = true;
            }

            HasRoamingSight = roaming;
            ActiveSpellsChanged?.Invoke(hastened, roaming, TimeIsFrozen, HasTelekinesis);
        }

        /// <summary>
        /// Counts down the duration of the spells (UnderworldExhumed PLAYTIME.C duration_check).
        ///
        /// A spell whose stability IS one when the tick comes ends (Dispel), any other loses a
        /// step - so a spell of stability S lasts S ticks, and it holds two and one for a whole
        /// tick each, which is when its icon says "is nearly done" (UWHudRunes). Levitate and
        /// Fly do not end but turn into Slow Fall for one more tick, so you do not plummet out
        /// of the air.
        ///
        /// The slots are walked upwards as the original walks them: when a spell ends the last
        /// one moves into its slot and is looked at in the same pass.
        /// </summary>
        internal bool TickActiveSpells()
        {
            if (ActiveSpells.Count == 0)
                return false;

            bool changed = false;

            for (int spellIndex = 0; spellIndex < ActiveSpells.Count; spellIndex++)
            {
                UWActiveSpellEffect spell = ActiveSpells[spellIndex];

                if (spell.Stability == 1)
                {
                    if (Dispel(spellIndex))
                        spellIndex--;

                    changed = true;

                    continue;
                }

                // A stored zero wraps to 255, as the high byte of the original's word does.
                spell.Stability = (spell.Stability - 1) & 0xFF;
                Record.ActiveSpells[spellIndex] = spell;
            }

            if (changed)
                ApplyActiveSpells();

            return changed;
        }

        /// <summary>
        /// Ends the active spell in slot index (UnderworldExhumed PLAYTIME.C dispel_spell, used by
        /// the tick and by the icon click). Levitate and Fly become Slow Fall with stability one
        /// and keep their slot; any other spell is removed and the LAST spell moves into the freed
        /// slot (as in the original: with three spells A, B, C, ending A leaves the icons C, B). Returns whether the slot now holds another
        /// spell that still has to be looked at.
        /// </summary>
        private bool Dispel(int index)
        {
            UWActiveSpellEffect spell = ActiveSpells[index];

            if (spell.MajorClass == MotionMajor && (spell.MinorClass == LevitateMinor || spell.MinorClass == FlyMinor))
            {
                spell.MinorClass = SlowFallMinor;
                spell.Stability = 1;
                Record.ActiveSpells[index] = spell;

                return false;
            }

            Record.ActiveSpells.RemoveAt(index);

            return index < ActiveSpells.Count;
        }

        /// <summary>Major class and subclasses of the motion spells.</summary>
        private const int MotionMajor = 1;

        private const int SlowFallMinor = 2;

        private const int LevitateMinor = 3;

        private const int FlyMinor = 5;
    }
}

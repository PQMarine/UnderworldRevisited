#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Remembers which traps fired most recently - for the overlay
    /// (UWDebugOverlay).
    ///
    /// Reason: when a damage trap hurts the player, the overlay tells WHICH trap it was. Level 7 has twenty-eight
    /// move triggers that share three traps dealing 3, 4 and 40 damage, plus eight
    /// pickup triggers at the treasure.
    ///
    /// Deliberately no log line: the overlay is on screen and can be hidden with the same key
    /// as the rest. A log in the console would not be visible while playing.
    ///
    /// Engine-free: the time stamp comes from Clock,
    /// which the Unity side connects to its game time (UWLogBridge).
    /// </summary>
    public sealed class UWTrapLog
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TrapLog).</summary>
        public UWTrapLog(UWGameSession session)
        {
            _session = session;
        }

        public struct Entry
        {
            /// <summary>The clock value when fired - the overlay computes the age from it.</summary>
            public float Time;

            public string Text;

            /// <summary>The test marks (UWTestMarks) whose square the line's chain starts on or aims at, null for none.</summary>
            public int[]? Marks;

            /// <summary>The trap kind is not built.</summary>
            public bool NotBuilt;
        }

        /// <summary>This many lines stay visible.</summary>
        public const int MaxEntries = 8;

        /// <summary>The lines of marked chains are kept apart (UWSessionDiagnostics.MarkedTrapLog), this many, so the busy
        /// chains (timers, oscillators) do not push them out.</summary>
        public const int MaxMarkedEntries = 8;

        /// <summary>The time source for Entry.Time; zero without one. The host's wiring, not
        /// game state, so it stays here.</summary>
        public static Func<float>? Clock;

        /// <summary>The lines live in the session (UWGameSession.Diagnostics):
        /// a new game starts with an empty log.</summary>
        public IReadOnlyList<Entry> Entries
        {
            get { return _session.Diagnostics.TrapLog; }
        }

        /// <summary>
        /// Extra info contributed by an individual trap type - for example the actual damage.
        /// Cleared before every trap and appended to the line afterwards. A side channel kept in
        /// the session's diagnostics (UWSessionDiagnostics.TrapDetail).
        /// </summary>
        public string? Detail
        {
            get { return _session.Diagnostics.TrapDetail; }
            set { _session.Diagnostics.TrapDetail = value; }
        }

        /// <summary>The lines of marked chains, oldest first.</summary>
        public IReadOnlyList<Entry> MarkedEntries
        {
            get { return _session.Diagnostics.MarkedTrapLog; }
        }

        public void Clear()
        {
            _session.Diagnostics.TrapLog.Clear();
            _session.Diagnostics.MarkedTrapLog.Clear();
        }

        // ------------------------------------------------- The chain being run

        /// <summary>
        /// THE TRIGGER THAT STARTED THE CHAIN and who set it off: without it a line shows only the target
        /// square, "target 29/53", while the trigger lies on 29/46, and not whether the player or Miranda stepped on it.
        /// The games' outermost trigger call opens it (UWTrapRulesUw2's UseTrigger, UWTrapRules' first trigger) and closes
        /// it when the chain is done; the lines recorded meanwhile name it. Nested calls keep the outer one.
        /// </summary>
        internal struct Chain
        {
            public UWObject Trigger;

            public string? Setter;

            public bool IsUw2;

            /// <summary>1-based.</summary>
            public int Level;

            /// <summary>The thing on the map the trigger hangs on (a door's lock, an orb, a lever), null when the trigger
            /// lies on a square itself or nothing carries it.</summary>
            public UWObject? Carrier;

            public string? CarrierName;

            /// <summary>No real trigger: the game set the trap off on its square (the wandering monsters).</summary>
            public bool ByGame;
        }

        /// <summary>The chain being run and how deep its calls nest, in the session (UWSessionDiagnostics).</summary>
        private UWSessionDiagnostics Run => _session.Diagnostics;

        /// <summary>Opens a chain (see Chain); every call is closed by EndChain, also when the chain throws. setter names
        /// who set it off where the host's firing does not tell (the wandering monsters: "the game").</summary>
        public void BeginChain(UWObject trigger, IUWTrapHost? host, string? setter = null)
        {
            if (Run.TrapChainDepth++ > 0)
                return;

            UWLevel? level = host?.World.Level;
            UWObject? carrier = setter == null && !LiesOnMap(trigger) && level != null ? CarrierOf(trigger, level.Masterlist) : null;

            Run.TrapChain = new Chain
            {
                Trigger = trigger,
                Setter = setter ?? SetterName(host),
                ByGame = setter != null,
                IsUw2 = level != null && level.IsUw2,
                Level = host != null && level != null ? _session.TrapRules.LevelIndexOf(host) + 1 : 0,
                Carrier = carrier,
                CarrierName = carrier != null && host?.World.Data != null ? GetName(carrier.ID) : null
            };
        }

        /// <summary>How far a carrier's special link chain is followed for its trigger (a door: the lock, then the trigger).</summary>
        private const int CarrierChainSteps = 8;

        /// <summary>
        /// THE THING A TRIGGER HANGS ON: the open trigger of a storeroom door on UW1 level 1 lies on
        /// the door's lock, off the map, and its target is the square beside the door, so the line would name neither the door
        /// nor the test mark on it. This finds the object on the map whose special link, or the list it starts, holds the trigger.
        /// Only when a chain opens with a trigger that has no square.
        /// </summary>
        private static UWObject? CarrierOf(UWObject trigger, List<UWObject?> master)
        {
            foreach (UWObject? carrier in master)
            {
                if (carrier == null || carrier == trigger || !LiesOnMap(carrier) || carrier.HasQuantity)
                    continue;

                foreach (UWObject held in UWObjectChain.Held(carrier, master, CarrierChainSteps))
                {
                    if (ReferenceEquals(held, trigger))
                        return carrier;
                }
            }

            return null;
        }

        public void EndChain()
        {
            if (Run.TrapChainDepth > 0 && --Run.TrapChainDepth == 0)
                Run.TrapChain = default;
        }

        /// <summary>Who set a chain off, for the log: "you", a creature by its personal name (block 7 by its whoami, as
        /// the conversation shows it) or else its kind, "a thing".</summary>
        public string? SetterName(IUWTrapHost? host)
        {
            if (host == null)
                return null;

            UWTrapFiring firing = host.Firing;

            if (firing.ByThing)
                return "a thing";

            if (!firing.ByCreature)
                return "you";

            try
            {
                List<UWObject?>? master = host.World.Level?.Masterlist;
                UWObject? creature = master != null && firing.SetterIndex > 0 && firing.SetterIndex < master.Count
                    ? master[firing.SetterIndex] : null;

                if (creature == null)
                    return "a creature";

                DataImport? data = host.World.Data;
                UWNpc? npc = creature as UWNpc;

                if (npc != null && npc.WhoAmI > 0 && npc.WhoAmI < FirstUnnamedWhoami && data != null)
                {
                    string name = data.GameData.Strings.Blocks[UWConversations.PartnerNameStringBlock]
                        .Strings[UWConversations.GetPartnerNameIndex(npc.WhoAmI)].TrimEnd('\r', '\n');

                    if (!string.IsNullOrEmpty(name))
                        return name;
                }

                return "a " + GetName(creature.ID);
            }
            catch (Exception)
            {
                return "a creature";
            }
        }

        /// <summary>From 0xF0 on a whoami has no personal name (UWConversationSession's FirstUnnamedWhoami).</summary>
        private const int FirstUnnamedWhoami = 0xF0;

        /// <summary>Records a fired trap. handled is false if we have not built this
        /// trap type at all yet - exactly what you want to see while testing.</summary>
        public void Record(UWObject trap, UWObject? trigger, bool handled)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();

            text.Append(GetName(trap.ID));
            text.AppendFormat(" (q {0}, own {1})", trap.Quality, trap.Owner);

            List<int> numbers = new List<int>();
            UWTestMarks? marks = UWTestMarks.Current;
            UWObject? origin = Run.TrapChainDepth > 0 ? Run.TrapChain.Trigger : null;

            if (trigger != null && origin != null && Run.TrapChain.ByGame)
            {
                // No trigger to name: the game set the trap off on its square.
                (int tileX, int tileY) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                text.AppendFormat("  <- {0} on {1}/{2}", Run.TrapChain.Setter, tileX, tileY);

                if (marks != null)
                    marks.Collect(Run.TrapChain.IsUw2, Run.TrapChain.Level, tileX, tileY, numbers);
            }
            else if (trigger != null)
            {
                (int tileX, int tileY) = UWObjectMechanics.GetTriggerTargetTile(trigger);
                UWObject first = origin ?? trigger;

                // The first trigger's own square (a trigger in a square's list knows it), the target when it differs, and who.
                text.AppendFormat("  <- {0}", GetName(first.ID));

                // A trigger off the map names the thing it hangs on and that thing's square.
                UWObject? at = LiesOnMap(first) ? first : origin != null ? Run.TrapChain.Carrier : null;

                if (at != null && at != first)
                    text.AppendFormat(" in {0}", Run.TrapChain.CarrierName);

                if (at != null)
                    text.AppendFormat(" on {0}/{1}", at.TileX, at.TileY);

                if (at == null || at.TileX != tileX || at.TileY != tileY)
                    text.AppendFormat(" target {0}/{1}", tileX, tileY);

                if (origin != null && !string.IsNullOrEmpty(Run.TrapChain.Setter))
                    text.AppendFormat(" by {0}", Run.TrapChain.Setter);

                // Bit 1 of the trigger flags: off means the trap is removed afterwards.
                text.Append((trigger.Flags & 0x2) != 0 ? "  [repeatable]" : "  [one-shot]");

                if (marks != null && origin != null)
                {
                    if (at != null)
                        marks.Collect(Run.TrapChain.IsUw2, Run.TrapChain.Level, at.TileX, at.TileY, numbers);

                    marks.Collect(Run.TrapChain.IsUw2, Run.TrapChain.Level, tileX, tileY, numbers);
                }
            }

            if (!string.IsNullOrEmpty(Detail))
                text.AppendFormat("  {0}", Detail);

            if (!handled)
                text.Append("  NOT BUILT");

            numbers.Sort();

            Entry entry = new Entry
            {
                Time = Clock != null ? Clock() : 0f,
                Text = text.ToString(),
                Marks = numbers.Count > 0 ? numbers.ToArray() : null,
                NotBuilt = !handled
            };

            Add(_session.Diagnostics.TrapLog, entry, MaxEntries);

            if (entry.Marks != null)
                Add(_session.Diagnostics.MarkedTrapLog, entry, MaxMarkedEntries);
        }

        /// <summary>A line of its own, not a trap's: the time pass taking a wandering creature off the level (UWLevelExit;
        /// for example the giant rat made at night that was never seen).</summary>
        public void Note(string text)
        {
            Add(_session.Diagnostics.TrapLog, new Entry { Time = Clock != null ? Clock() : 0f, Text = text }, MaxEntries);
        }

        private static void Add(List<Entry> entries, Entry entry, int max)
        {
            entries.Add(entry);

            while (entries.Count > max)
                entries.RemoveAt(0);
        }

        /// <summary>A trigger out of a square's list (a chain's parked traps and triggers) has no square: 0/0.</summary>
        private static bool LiesOnMap(UWObject obj)
        {
            return obj.TileX != 0 || obj.TileY != 0;
        }

        /// <summary>The raw object name from string block 4 (UWGameTexts.RawObjectName adds the plus
        /// one), the object number when there is none.</summary>
        public string GetName(int objectId)
        {
            return _session.Texts.RawObjectName(objectId, objectId.ToString());
        }
    }
}

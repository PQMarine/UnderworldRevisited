#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The named creatures whose death is not an ordinary one
    /// (SpecialDeathCases_ovr107_149F). Seven whoami numbers have a case there, and the
    /// routine runs at TWO moments: `ProcessDeath_seg007_1798_3577` asks it with mode 0
    /// BEFORE the death and lets its answer veto the whole thing, while
    /// `NPCInitialProcessing_seg007_2488` asks with mode 1 for a creature that is already
    /// dead, which is where the consequences belong.
    ///
    /// WHAT EACH ONE DOES
    ///
    ///   0x0B  Thorlson (conversation 11), cut content: he is TALKED TO instead of
    ///         dying, gets sixty hit points back, and the death is refused.
    ///   0x16  the golem of level 6, and this one is in the game: the first time he is beaten
    ///         down he gives 500 experience, then he stops fighting, stands, talks - and
    ///         does not die either; his hit points stay at 0 until his script sets them.
    ///         The "first time" is remembered in his own record, in the tile state bits of
    ///         byte 0x0A, which the original misuses as a marker.
    ///   0x18  the prisoner: quest flag 6, friend of the lizard folk.
    ///   0x1B  Garamon: the talismans can no longer be destroyed (PLAYER.DAT 0x62 bit 2).
    ///   0x6E  the gazer: quest flag 4.
    ///   0x8E  Rodric: quest flag 11.
    ///   0xE7  Tyball: see UWSpecialDeaths.TyballAllies - the cutscene, the dream bit, his
    ///         allies and the traps of his prison.
    ///
    /// Engine-free; what has to touch the world goes through IUWWorld, what belongs to the creature
    /// through its record (UWCreatureRef), the story bits through UWStoryFlags.
    /// </summary>
    public sealed class UWSpecialDeaths
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.SpecialDeaths).</summary>
        public UWSpecialDeaths(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>When the question is asked - the original's mode argument.</summary>
        public enum Stage
        {
            /// <summary>Mode 0: the creature is about to die and may refuse.</summary>
            Dying,

            /// <summary>Mode 1: it is dead, and the consequences follow.</summary>
            Dead
        }

        public const int TalkerWhoami = 0x0B;

        public const int MetalGolemWhoami = 0x16;

        public const int PrisonerWhoami = 0x18;

        public const int GaramonWhoami = 0x1B;

        public const int GazerWhoami = 0x6E;

        public const int RodricWhoami = 0x8E;

        public const int TyballWhoami = 0xE7;

        /// <summary>What the golem is worth, once (EXPChange with 0x1F4).</summary>
        private const int GolemExperience = 500;

        /// <summary>The hit points the nameless one gets back (byte 8 = 0x3C). The golem gets
        /// none: he stays at 0, so his script sees "beaten" (npc_hp below 10), hands over the
        /// Shield of Valor and sets his hit points to 125 itself.</summary>
        private const int SurvivorHitPoints = 60;

        private const int PrisonerQuestFlag = 6;

        private const int GazerQuestFlag = 4;

        private const int RodricQuestFlag = 11;

        /// <summary>The dying Tyball.</summary>
        private const int TyballCutscene = 2;

        /// <summary>Which bit of the dream flag Tyball's death sets (word 0x6E bit 2; bit 3 is
        /// Garamon's burial, see UWSleepRules).</summary>
        private const int TyballDreamBit = 4;

        /// <summary>Tyball's allies, by whoami, out of the table beside TyballDeath_ovr107_13D1
        /// (TybalAlliesToRemove_dseg_5c99_12C0). The original walks it from index nine down to
        /// one, so the table's first entry, 0xDE, is NOT among them.</summary>
        public static readonly int[] TyballAllies =
            { 0xD1, 0xDB, 0xD2, 0xDC, 0xD5, 0xD8, 0xD4, 0xD3, 0xDD };

        /// <summary>The tile of his prison, whose move triggers go with him (UWQuestPlaces).</summary>
        private const int TyballPrisonTileX = UWQuestPlaces.TyballPrisonTileX;

        private const int TyballPrisonTileY = UWQuestPlaces.TyballPrisonTileY;

        /// <summary>The move trigger that locked the player in.</summary>
        private const int MoveTriggerObjectId = UWObjectMechanics.MoveTriggerId;

        /// <summary>
        /// The special case of this whoami, if there is one. Returns FALSE when the creature
        /// does not die after all - only the nameless one and the golem do that, and only
        /// while dying. creature is the dying or dead creature itself (its record carries the
        /// hit points, the stand-down and the golem's marker). Without a world nothing special
        /// happens.
        /// </summary>
        public bool Apply(int whoami, Stage stage, IUWWorld? world, UWCreatureRef creature)
        {
            if (world == null)
                return true;

            if (stage == Stage.Dying)
                return ApplyWhileDying(whoami, world, creature);

            ApplyWhenDead(whoami, world);

            return true;
        }

        /// <summary>Whether this whoami has a case at all - the host can spare itself the work
        /// for everyone else.</summary>
        public static bool HasSpecialDeath(int whoami)
        {
            return whoami == TalkerWhoami || whoami == MetalGolemWhoami
                || whoami == PrisonerWhoami || whoami == GaramonWhoami
                || whoami == GazerWhoami || whoami == RodricWhoami
                || whoami == TyballWhoami;
        }

        private bool ApplyWhileDying(int whoami, IUWWorld world, UWCreatureRef creature)
        {
            UWNpc npc = creature.Npc;

            if (whoami == TalkerWhoami)
            {
                world.Creatures.TalkTo(creature);

                // Byte 8, the hit points.
                if (npc != null)
                    npc.HitPoints = SurvivorHitPoints;

                return false;
            }

            if (whoami != MetalGolemWhoami)
                return true;

            // The reward only the first time; the marker is his own tile state.
            if (TryMarkRewarded(npc))
                AwardExperience(world, GolemExperience);

            StandDown(world.Player, npc);
            world.Creatures.TalkTo(creature);

            return false;
        }

        /// <summary>The golem's marker: the original misuses the tile state bits of byte 0x0A for it,
        /// and so do we - they are recomputed by the physics anyway. True the first time, false
        /// afterwards.</summary>
        private static bool TryMarkRewarded(UWNpc npc)
        {
            if (npc == null || npc.TileState != 0)
                return false;

            npc.TileState = 1;

            return true;
        }

        /// <summary>EXPChange with the given tenths, as the golem's reward - the dungeon level is
        /// what the player stands on, exactly as with a kill.</summary>
        private void AwardExperience(IUWWorld world, int experience)
        {
            UWPlayerVitals? vitals = world.Player.Vitals;

            if (vitals != null)
                vitals.Skills.ChangeExperience(experience, world.LevelIndex + 1);
        }

        /// <summary>Ends the fight and sets the creature standing: no attacker (byte 0x12),
        /// EndCombat, animation 0x20, frame 0 - the hit points stay as they are.</summary>
        private void StandDown(IUWPlayerAvatar player, UWNpc npc)
        {
            if (npc != null)
            {
                npc.Attacker = 0;
                npc.SetAnimation(_session.Game.Critter, UWCritterBrain.AnimStanding);
                npc.Frame = 0;
            }

            player.LeaveCombatMode();
        }

        private void ApplyWhenDead(int whoami, IUWWorld world)
        {
            switch (whoami)
            {
                case PrisonerWhoami:
                    _session.Quests.Set(PrisonerQuestFlag, 1);
                    return;

                case GazerWhoami:
                    _session.Quests.Set(GazerQuestFlag, 1);
                    return;

                case RodricWhoami:
                    _session.Quests.Set(RodricQuestFlag, 1);
                    return;

                case GaramonWhoami:
                    // PLAYER.DAT 0x62 bit 2 - see UWPlayerRecordUw1.TalismansDestroyableBit.
                    _session.Story.TalismansDestroyable = false;
                    return;

                case TyballWhoami:
                    ApplyTyball(world);
                    return;
            }
        }

        /// <summary>TyballDeath_ovr107_13D1: the cutscene, the dream bit, his allies, and the
        /// move triggers of the prison he locked the player into.</summary>
        private void ApplyTyball(IUWWorld world)
        {
            world.Presentation.PlayCutscene(TyballCutscene);

            _session.Quests.Set(UWPlayerRecordUw1.DreamQuestFlag,
                _session.Quests.Get(UWPlayerRecordUw1.DreamQuestFlag) | TyballDreamBit);

            RemoveCreaturesByWhoami(world, TyballAllies);
            UWRules rules = world.Session.Rules;

            RemoveObjectsInTile(world, rules.Story.TyballPrison.TileX, rules.Story.TyballPrison.TileY,
                MoveTriggerObjectId);
        }

        /// <summary>
        /// Removes, for each of these whoami numbers, the FIRST creature that carries it in the
        /// level's list of allocated mobiles (UWLevel.GetActiveMobileOrder; see
        /// RunFunctionOnWhoAmIList_seg038_3307_D4E, which stops at the first match).
        ///
        /// ONE CREATURE PER ENTRY (RunFunctionOnWhoAmIList_seg038_3307_D4E with 0 for "go on": it
        /// stops at the first match in the active mobile list). In the original that removes nine of
        /// the fourteen - one of the three 209 guards, one of the two 219 and one of
        /// the three 220 - and so do we. The first is the first in the level's list of
        /// allocated mobiles (UWLevel.GetActiveMobileOrder, the file's list at 0x7AFC): the
        /// original's #222 before #223 and #200 is exactly that order.
        ///
        /// A snapshot from the world's search: the removals below do not disturb it. A dead one
        /// (its body destroyed) is passed over.
        /// </summary>
        public void RemoveCreaturesByWhoami(IUWWorld world, int[] whoamis)
        {
            UWLevel? level = world.Level;
            List<UWCreatureRef> creatures = new List<UWCreatureRef>();

            world.Creatures.Find(UWTileArea.WholeLevel, UWCreatureFilter.Any, creatures);

            foreach (int whoami in whoamis)
            {
                UWNpc? first = null;
                int firstOrder = int.MaxValue;

                foreach (UWCreatureRef creature in creatures)
                {
                    UWNpc npc = creature.Npc;

                    if (npc == null || npc.WhoAmI != whoami || creature.IsDead)
                        continue;

                    int order = level != null ? level.GetActiveMobileOrder(creature.Index) : int.MaxValue;

                    if (first == null || order < firstOrder)
                    {
                        first = npc;
                        firstOrder = order;
                    }
                }

                if (first != null)
                    world.Objects.Remove(first);
            }
        }

        /// <summary>Removes every object of that id from one tile (walked over a copy of the tile's
        /// list).</summary>
        public void RemoveObjectsInTile(IUWWorld world, int tileX, int tileY, int objectId)
        {
            UWLevel? level = world.Level;

            if (level == null)
                return;

            UWTile? tile = level.GetTile(tileX, tileY);

            if (tile == null)
                return;

            foreach (UWObject obj in new List<UWObject>(tile.ObjectsInTile))
            {
                if (obj != null && obj.ID == objectId)
                    world.Objects.Remove(obj);
            }
        }
    }
}

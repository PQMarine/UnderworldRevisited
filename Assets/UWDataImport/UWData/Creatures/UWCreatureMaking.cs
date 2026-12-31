#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CREATURE'S GAME SIDE MADE BY THE CORE: which creature of the level gets a body and a brain, its body's hit
    /// points, and the actor itself (the spawner's AttachCritterHealth and AttachCritterBrainUw2 rules). The view is
    /// attached afterwards (UWCreatureActor.AttachView):
    ///
    ///   - a creature with a row of the creature table and a vitality above 0 gets them (the void creatures of the first
    ///     game's level 9, with none, drift as pictures: UWVoidCreature);
    ///   - its hit points are the record's, the table's vitality where the record holds 0; the body's maximum is the larger
    ///     of the two; the armour is the row's body part (byte 0), the defence the row's;
    ///   - the resistances are COMOBJ's in the first game and none in the second.
    /// </summary>
    public sealed class UWCreatureMaking
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.CreatureMaking).</summary>
        public UWCreatureMaking(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The creature-table row that gives this object a body and a brain: a row with a vitality above 0; false
        /// for no row, no vitality, or no table.</summary>
        public static bool TryGetRow(UWObjectClassProperties? classes, int objectId, out UWObjectClassProperties.Critter row)
        {
            row = default;

            return classes != null && classes.TryGetCritter(objectId, out row) && row.Vitality > 0;
        }

        /// <summary>The body's hit points of a creature with this row (see the class).</summary>
        public UWHealth MakeHealth(int objectId, UWNpc? npc, UWObjectClassProperties.Critter row,
            UWCommonObjectProperties? common, UWGame game)
        {
            int hitPoints = npc != null && npc.HitPoints > 0 ? npc.HitPoints : row.Vitality;
            int resistances = 0;

            if (UWGameProfiles.Of(game)?.Facts.Critter.ResistancesFromCommonTable == true && common != null && common.TryGet(objectId, out UWCommonObjectProperties.Entry commonEntry))
                resistances = commonEntry.Resistances;

            UWHealth health = new UWHealth(_session);

            health.Initialise(Math.Max((int)row.Vitality, hitPoints), row.ArmourOfPart(UWArmourProtection.PartBody), 0,
                row.DefensePower, resistances, hitPoints);

            return health;
        }

        /// <summary>The actor of a creature with this row, its body made, no view yet (AttachView). npc may be null - a
        /// creature's object that carries no creature data gets the scratch record, as the spawner gave it.</summary>
        public UWCreatureActor Make(int objectId, UWNpc? npc, UWObjectClassProperties.Critter row,
            UWCommonObjectProperties? common, UWGame game, ICreatureWorld? world)
        {
            return new UWCreatureActor(npc, row, true, world, null, MakeHealth(objectId, npc, row, common, game),
                _session);
        }
    }
}

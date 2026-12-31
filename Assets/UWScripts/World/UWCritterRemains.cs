using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// What is left of a slain creature.
    ///
    /// The critter table in OBJECTS.DAT has its own field for this (BloodAndRemains): a
    /// rat leaves a pool of blood, a skeleton bones, a golem rubble, a red worm
    /// its carcass. Which object belongs to which code is in
    /// UWObjectMechanics.GetRemainsObjectId.
    ///
    /// The sequence: the creature falls (death animation, see UWCritterAnimator), and once that
    /// has played through, it disappears and the remains lie in its place. They are
    /// an ordinary world object - lookable, and depending on the kind also pickable.
    ///
    /// NO WAITING HERE: the death is one state machine
    /// on the creature's actor (UWCreatureDeath), which calls CompleteDeath once at
    /// the brain's frame 3, on the creature's own updates. So a creature dying far from the player (the brain's distance
    /// cull) or under Freeze Time still has its story consequences (Tybal, Garamon, the quest flags).
    /// </summary>
    [RequireComponent(typeof(UWDamageable))]
    public class UWCritterRemains : MonoBehaviour
    {
        private UWSceneObjects _scene;

        public void Initialise(UWObjectClassProperties.Critter stats, UWSceneObjects scene)
        {
            _scene = scene;
            _stats = stats;
            _hasStats = true;
        }

        private UWObjectClassProperties.Critter _stats;

        private bool _hasStats;

        /// <summary>
        /// Frame 3 of the death animation reached in the brain (UWCreatureDeath.OnDeathFinished, through
        /// UWCritter.CompleteDeath): the core leaves what is left in the original's order (UWCreatureRemains.Leave: the order,
        /// the loot, the blood, the corpse and the spill), and the picture goes.
        /// </summary>
        public void CompleteDeath()
        {
            if (this == null || gameObject == null)
                return;

            UWEntityInfo entity = GetComponent<UWEntityInfo>();
            UWObject data = entity != null ? entity.ObjectData : null;

            UWGameSession session = _scene.Session;
            UWWorldPlacement placement = session.World.BuiltPlacement;

            if (data is UWNpc npc && placement != null)
                session.CreatureRemains.Leave(placement, _scene.Data, npc,
                    _hasStats ? _stats : (UWObjectClassProperties.Critter?)null, session.World.HideUnseen);
            else if (data != null)
                session.World.Edit.Forget(data);

            Destroy(gameObject);
        }
    }
}

using UnityEngine;
using UWDataImport.UWData;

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
/// NO WAITING HERE ANY MORE (cleanup step 4.12, 2026-10-19; B22): the death is one state machine
/// on the creature's actor (UWCreatureActor, section "Death"), which calls CompleteDeath once at
/// the brain's frame 3, on the creature's own updates. Until then this component listened for the
/// body's Destroyed, polled the animator every frame for the end of the death pictures and, three
/// seconds of real time after the death, removed the creature itself - with remains and loot but
/// without the special death, so a creature dying far from the player (the brain's distance cull)
/// or under Freeze Time lost its story consequences (Tybal, Garamon, the quest flags).
/// </summary>
[RequireComponent(typeof(UWDamageable))]
public class UWCritterRemains : MonoBehaviour
{
    private UWLevelLoader mOLevelLoader;

    public void Initialise(UWObjectClassProperties.Critter pOStats, UWLevelLoader pOLevelLoader)
    {
        mOLevelLoader = pOLevelLoader;
        mOStats = pOStats;
        mbHasStats = true;
    }

    private UWObjectClassProperties.Critter mOStats;

    private bool mbHasStats;

    /// <summary>
    /// Frame 3 of the death animation reached in the brain (UWCreatureActor's OnDeathFinished, through
    /// UWCritter.CompleteDeath): the core leaves what is left in the original's order (UWCreatureRemains.Leave, cleanup plan
    /// 2 phase G step G-b3, 2026-12-17 - the order, the loot, the blood, the corpse and the spill lived here until then), and
    /// the picture goes.
    /// </summary>
    public void CompleteDeath()
    {
        if (this == null || gameObject == null)
            return;

        UWEntityInfo lOEntity = GetComponent<UWEntityInfo>();
        UWObject lOData = lOEntity != null ? lOEntity.ObjectData : null;
        UWCritter lOCritter = GetComponent<UWCritter>();
        UWCreatureActor lOActor = lOCritter != null ? lOCritter.Actor : null;

        if (mOLevelLoader != null && lOData is UWNpc lONpc && mOLevelLoader.LevelPlacement != null)
            UWCreatureRemains.Leave(mOLevelLoader.LevelPlacement, mOLevelLoader.UWDataImporter, lONpc,
                lOActor != null && lOActor.HasOwnData ? lOActor.Record : null, mbHasStats ? mOStats : (UWObjectClassProperties.Critter?)null,
                UWSpill.Unseen(mOLevelLoader));
        else if (mOLevelLoader != null && lOData != null)
            mOLevelLoader.ForgetObjectData(lOData);

        Destroy(gameObject);
    }
}

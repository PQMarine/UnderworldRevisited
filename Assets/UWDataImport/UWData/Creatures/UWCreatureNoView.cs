#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A CREATURE WITHOUT A PICTURE: the core's own view of an actor that
    /// no picture shows - before its picture comes, after it went, or never (a level built without Unity, a creature the
    /// build drew none for). It decides nothing and shows nothing: the creature is found by its record (Ref), a blow lands
    /// on the actor's body (DamageTarget), a committed death marks that body, and the end of a death leaves the remains by
    /// the core's rule (UWCreatureRemains.Leave, what UWCritterRemains does with a picture). The pictures' members (the
    /// body's glide, the animation, the sounds, the effects, the trace) do nothing.
    ///
    /// WHY: UWCreatureActor asks its view without a null test, so a creature can exist without a UWCritter, and a hidden
    /// one stays in the world when its picture goes.
    /// </summary>
    public sealed class UWCreatureNoView : ICreatureView
    {
        private readonly UWCreatureActor _actor;

        public UWCreatureNoView(UWCreatureActor actor)
        {
            _actor = actor;
        }

        /// <summary>The actor's body by its index (UWWorld.TargetOf with the creature's own body).</summary>
        public UWDamageTarget DamageTarget => UWDamageTarget.Creature(_actor.Index, _actor.Body);

        /// <summary>The creature as the record has it: its object, record, the record's tile, dead or not, index.</summary>
        public UWCreatureRef Ref => new UWCreatureRef(_actor.Npc, _actor.Npc,
            new UWTilePos(_actor.Npc.RecordTileX, _actor.Npc.RecordTileY), _actor.IsDead, _actor.Index);

        /// <summary>The actor's own body counts as destroyed (what the view's UWDamageable does).</summary>
        public void MarkDestroyed()
        {
            if (_actor.Health != null && !_actor.Health.IsDestroyed)
                _actor.Health.MarkDestroyed();
        }

        /// <summary>The remains by the core's rule, at the record's spot (UWCreatureRemains.Leave) - for a creature with its
        /// own data in the level built (UWSessionWorld.Placement).</summary>
        public void CompleteDeath()
        {
            UWSessionWorld? world = _actor.Session != null ? _actor.Session.World : null;
            UWWorldPlacement? placement = world != null && world.IsLevelBuilt ? world.Placement : null;

            if (world == null || placement == null || !_actor.HasOwnData)
                return;

            _actor.Session?.CreatureRemains.Leave(placement, placement.Edit.Queries.Data, _actor.Npc,
                _actor.HasStats ? _actor.Stats : (UWObjectClassProperties.Critter?)null, world.HideUnseen);
        }

        public void PlaceBody(int interval)
        {
        }

        public void SetBodyNow()
        {
        }

        public void FollowFloor(int oldZPos, int newZPos)
        {
        }

        public void ShowMotion(UWCritterBrain.Motion motion)
        {
        }

        public void PlaySound(int sound)
        {
        }

        public void PlayMissSound()
        {
        }

        public void PlayStruckSound(in UWAttackOutcome outcome)
        {
        }

        public void ShowHitEffect(int part, int damage, int missileZ)
        {
        }

        public void ShowDrowning()
        {
        }

        public void Trace(string format, params object[] arguments)
        {
        }

        public void Event(string format, params object[] arguments)
        {
        }
    }
}

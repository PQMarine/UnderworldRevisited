#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE BLOWS OF THE CORE WORLD (UWLevelWorld.Blows): one target's through UWBlowRouting on the session's bodies, a
    /// square's through UWTileBlastRules.
    /// </summary>
    public sealed class UWWorldBlows : IUWWorldBlows
    {
        private readonly UWGameSession _session;

        private readonly UWSessionWorld _world;

        private readonly UWLevelWorld _owner;

        private Bodies? _bodies;

        /// <summary>The blows of a session's core world (UWLevelWorld.Blows).</summary>
        internal UWWorldBlows(UWGameSession session, UWSessionWorld world, UWLevelWorld owner)
        {
            _session = session;
            _world = world;
            _owner = owner;
        }

        private UWLevel? Level => _owner.Level;

        /// <summary>The session's missiles (UWSessionMotion.Missiles), null before the motion is made.</summary>
        private UWMissileWorld? Missiles => _world.Motion != null ? _world.Motion.Missiles : null;

        /// <summary>A blow lands (UWBlowRouting) on the session's bodies.</summary>
        public void Damage(UWDamageTarget target, UWBlow blow)
        {
            _session.BlowRouting.Land(_bodies ?? (_bodies = new Bodies(this)), target, blow);
        }

        /// <summary>The tile blast (UWTileBlastRules.Strike); nothing before a level.</summary>
        public void StrikeTile(UWTilePos tile, int diceCount, int diceRange, int damageType, int attacker)
        {
            if (Level == null)
                return;

            _session.TileBlastRules.Strike(_owner, tile, diceCount, diceRange, damageType, attacker);
        }

        /// <summary>The bodies behind UWBlowRouting: a creature's by its index, a thing's by its object's slot, the
        /// session player's vitals, the session's missiles.</summary>
        private sealed class Bodies : IUWBlowBodies
        {
            private readonly UWWorldBlows _blows;

            public Bodies(UWWorldBlows blows)
            {
                _blows = blows;
            }

            private UWBody? BodyOf(UWDamageTarget target)
            {
                if (target.Body is UWBody body)
                    return body;

                if (target.Body == UWLevelWorld.NoBody)
                    return null;

                UWSessionWorld world = _blows._world;

                if (target.Kind == UWDamageTargetKind.Creature)
                {
                    UWCreatureActor? actor = world.Actors.AtIndex(target.Index);

                    return actor != null ? actor.Body : null;
                }

                return world.Bodies.Of(target.Object, world.Actors, _blows.Level);
            }

            public bool CreatureTakesBlows(UWDamageTarget target)
            {
                UWBody? body = BodyOf(target);

                return body != null && body.TakesBlows;
            }

            public void DamageBody(UWDamageTarget target, int damage, int damageType, int attacker)
            {
                UWBody? body = BodyOf(target);

                if (body != null)
                    body.ApplyDamage(damage, damageType, attacker);
            }

            public void PlayerStruckBy(int attacker)
            {
                _blows._session.Game.Death.PlayerStruckBy(_blows._session, attacker);
            }

            public void DamagePlayer(UWDamageRequest request)
            {
                UWPlayerVitals? vitals = _blows._session.PlayerState.Vitals;

                if (vitals != null)
                    _blows._session.DamagePipeline.Apply(vitals, request);
            }

            public void StrikeThingInFlight(int flightIndex, int damage, int damageType)
            {
                UWMissileWorld? missiles = _blows.Missiles;

                if (missiles != null)
                    missiles.StrikeThing(flightIndex, damage, damageType);
            }
        }
    }
}

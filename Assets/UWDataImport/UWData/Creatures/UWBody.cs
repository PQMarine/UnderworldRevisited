#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT A BLOW LANDS ON: a creature's, a door's, a barrel's or chest's
    /// body - its hit points (UWHealth) and the rules of a blow on it: whether it takes blows at all, the spike in front of
    /// a door, the creature's mind that takes the blow with its attacker, and the events a view or a rule listens to.
    /// Engine-free and owned by the core: a creature's by its actor (UWCreatureActor.Body), a thing's by the session world
    /// (UWBodies, by its object). The Unity component UWDamageable is its view.
    /// </summary>
    public sealed class UWBody
    {
        private readonly UWHealth _health;

        public UWBody(UWHealth health)
        {
            _health = health;
        }

        /// <summary>The engine-free hit points.</summary>
        public UWHealth Health => _health;

        /// <summary>Called when the hit points drop to 0. Doors then burst open, a barrel becomes debris - what happens in
        /// each case is decided by the subscriber, not by this class.</summary>
        public Action<UWBody>? Destroyed;

        /// <summary>On every hit, even if it does not kill - a door writes its condition into the data (UWDoor). A creature
        /// hears of its blows through CreatureTakesBlow instead.</summary>
        public Action<UWBody>? Damaged;

        /// <summary>
        /// THE CREATURE BEHIND THIS BODY TAKES EACH BLOW WITH ITS ATTACKER: called on every
        /// blow that lands, before Damaged, with what of it reached the body (after the resistances) and who dealt it - a
        /// creature's index, the player's (UWCritterBrain.PlayerIndex) or nobody (UWBlow.Nobody). The actor sets it to its
        /// TakeBlow (DamageNPC: the attacker into byte 0x12, the damage off the record's hit points) - the body subtracts
        /// nothing itself then (see ApplyDamage). The actor wires it when it makes its body.
        /// </summary>
        public Action<int, int>? CreatureTakesBlow;

        /// <summary>Something in front of the thing that takes the blow before its hit points - the spike of a closed door
        /// (UWDoorActor.TryDamageSpike). Called with the damage as it reaches the thing - after the resistances and
        /// the quality class shift - and its type; true means the blow is used up and the hit points stay. Asked only after
        /// the indestructible test and only with something left of the blow, in damage_object's order (DAMAGE.C: bit 13 and
        /// class 3 leave at once, then the shift, nothing left leaves, then the spike's strength).</summary>
        public Func<int, int, bool>? TakesBlowFirst;

        /// <summary>
        /// A BROKEN DOOR STAYS A DOOR: a closed broken door bursts open at the next
        /// blow, and it can still be spiked. In the original a door's condition is its quality, and damage_object
        /// (DAMAGE.C) lets every blow that is left after the class shift take it to 0 again and destroy it again. Set by
        /// UWDoor; a creature, barrel or chest stays out of play at 0.
        /// </summary>
        public bool TakesBlowsWhenBroken;

        /// <summary>
        /// A CREATURE'S BODY ASKS ITS DEATH MACHINE, as the original does:
        /// the actor sets this to its TakesBlows - every blow lands until the creature is removed at frame 3, the dying one
        /// included. Null for a door, a barrel or a chest, which go by their hit points and TakesBlowsWhenBroken.
        /// </summary>
        public Func<bool>? TakesBlowsRule;

        /// <summary>Whether a blow can land on this at all: a creature until its death machine removes it (TakesBlowsRule);
        /// a thing when not broken, or broken but still taking blows (TakesBlowsWhenBroken). Not indestructible is asked by
        /// ApplyDamage itself. The one test of the world's blow routing, ApplyDamage and the sites before them.</summary>
        public bool TakesBlows => TakesBlowsRule != null ? TakesBlowsRule() : !_health.IsDestroyed || TakesBlowsWhenBroken;

        /// <summary>The damage type of the last blow that landed - for a Destroyed handler, as remove_object receives the
        /// type (UWThingDestruction: a nightstand under fire smokes).</summary>
        public int LastDamageType { get; private set; }

        /// <summary>Subtracts damage and reports whether the body was destroyed by it - see UWHealth.ApplyDamage.
        /// CreatureTakesBlow and Damaged fire on every blow that lands, Destroyed after them. attacker: whom a creature
        /// holds responsible (UWBlow.Attacker); a door, a barrel or a chest keeps none.</summary>
        public bool ApplyDamage(int damage, int damageType, int attacker)
        {
            bool brokenAlready = _health.IsDestroyed;

            // TakesBlows: for a thing broken and not TakesBlowsWhenBroken, for a creature removed by its death machine.
            if (_health.IsIndestructible || !TakesBlows)
                return false;

            int scaledDamage = _health.ScaleDamage(damage, damageType);

            if (scaledDamage > 0 && TakesBlowFirst != null && TakesBlowFirst(scaledDamage, damageType))
                return false;

            // Broken already: nothing left after the shift leaves it alone (damage_object returns before anything when
            // the damage is 0). Not a dying creature: damage_critter runs with 0 too and
            // records the attacker (UnderworldExhumed combat/DAMAGE.C:187-195, critter/AI.C:1458-1513), as on a living one.
            if (brokenAlready && scaledDamage <= 0 && CreatureTakesBlow == null)
                return false;

            LastDamageType = damageType;

            // A CREATURE'S MIND TAKES THE BLOW: DamageNPC subtracts it from the record,
            // which holds the hit points (UWHealth.KeepHitPointsIn), and commits the death or lets a named creature refuse
            // it - MarkDestroyed raises Destroyed then.
            if (CreatureTakesBlow != null)
            {
                CreatureTakesBlow(scaledDamage, attacker);
                Damaged?.Invoke(this);

                return !brokenAlready && _health.IsDestroyed;
            }

            bool destroyed = _health.TakeScaledDamage(scaledDamage);

            Damaged?.Invoke(this);

            if (destroyed)
                Destroyed?.Invoke(this);

            return destroyed;
        }

        /// <summary>A creature's death is committed: Destroyed fires once, as on the blow
        /// that broke a door.</summary>
        public void MarkDestroyed()
        {
            if (_health.IsDestroyed)
                return;

            _health.MarkDestroyed();
            Destroyed?.Invoke(this);
        }
    }

    /// <summary>
    /// THE THINGS' BODIES OF THE LEVEL IN PLAY: every door, barrel, chest or
    /// other model a blow can wear, by its object, made by the core's rule (Make) when the level build places the thing
    /// and looked up by the world's blow routing (UWWorld's Bodies). WHICH THINGS, AND WHEN, ARE THE CORE'S:
    /// HasBody by the data, MakeAllFor with the level build, Renew as UWWorldEdit places a thing;
    /// the picture only shows the body it finds (UWDamageable). A creature's body is its actor's (Of falls back to
    /// UWLevelActors.ActorOf). Emptied with every level build; a thing placed again (the build, a drop) gets a new body,
    /// whose hit points come from the quality each time.
    /// </summary>
    public sealed class UWBodies
    {
        private readonly UWGameSession _session;

        /// <summary>The bodies of one session's level (UWGameSession.World).</summary>
        public UWBodies(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The bodies under the slot of their thing in the level's list.</summary>
        private readonly UWSlotMap<UWBody> _bySlot = new UWSlotMap<UWBody>();

        /// <summary>The things holding a body now.</summary>
        public int Count => _bySlot.Count;

        /// <summary>Of them, those kept by reference: their thing has no slot in the level's list.</summary>
        public int WithoutSlot => _bySlot.RestCount;

        /// <summary>Whether the thing's body is kept under the slot the thing holds in level's list now - for the
        /// smoke run's guard: every lying thing's is.</summary>
        public bool IsKeptBySlot(UWObject obj, UWLevel level)
        {
            return _bySlot.IsKeptBySlot(level, obj);
        }

        /// <summary>
        /// A THING'S BODY BY THE DATA: the hit points are the object's QUALITY,
        /// which in the original also carries the displayed condition (broken to massive, string block 5) - at least 1,
        /// quality 0 would be a thing that starts out broken; COMOBJ.DAT's quality type selects the words and its quality
        /// class the shift of every blow; word 0 bit 13 shrugs every blow off as well (UWObjectDamageRules.IsProtected).
        /// THE WEAR GOES INTO THE QUALITY AT ONCE, on every blow that lands, as damage_object does
        /// (UWObjectDamageRules.KeepWear): the data holds the
        /// condition the next build makes the hit points from. Written before the views hear of the blow.
        /// </summary>
        public UWBody Make(UWObject obj, UWCommonObjectProperties? common)
        {
            int qualityType = 0;
            int qualityClass = 0;

            if (common != null && common.TryGet(obj.ID, out UWCommonObjectProperties.Entry commonEntry))
            {
                qualityType = commonEntry.QualityType;
                qualityClass = commonEntry.QualityClass;
            }

            int initialHealth = obj.Quality < 1 ? 1 : obj.Quality;
            UWHealth health = new UWHealth(_session);

            health.Initialise(initialHealth, 0, qualityType, 0, 0, -1, qualityClass);
            health.IsProtected = _session.ObjectDamageRules.IsProtected(obj);

            UWBody newBody = new UWBody(health);

            if (obj != null)
                newBody.Damaged += body => UWObjectDamageRules.KeepWear(obj, body.Health.CurrentHealth, body.Health.InitialHealth);

            return newBody;
        }

        /// <summary>Makes the thing's body (Make) and keeps it under the thing's slot in level's list (by reference
        /// when it has none: a thing in flight), in place of one it held before. A thing whose body breaks is destroyed
        /// (UWThingDestruction).</summary>
        public UWBody MakeFor(UWObject obj, UWCommonObjectProperties? common, UWLevel? level)
        {
            UWBody body = Make(obj, common);

            _bySlot.Set(level, obj, body);

            // A door's actor bursts it open itself (UWDoorActor).
            if (!UWObjectIds.IsDoor(obj.ID))
                body.Destroyed += broken => _session.ThingDestruction.BodyBroken(obj, broken.LastDamageType);

            return body;
        }

        /// <summary>
        /// WHICH THINGS HAVE A BODY, by the data alone: every door; no creature (its body is its actor's), no trap and no
        /// trigger, not the bridge (its height 2 lies under the feet, whether a stab meets it in the original is untested);
        /// every other thing that has a COMOBJ height and is solid - what resolve_attack's probe meets (ObjectCheck), loose
        /// things too. Bolt and arrow have no height and so no body. THE WALL THINGS HAVE ONE TOO: the levers, switches,
        /// buttons and pull chains (0x161, 0x162, 0x170-0x17F), the tmap objects 0x16D (named
        /// "force field" in the original's list, a real one only in UW2) and 0x16F have a height and the touch bit in both
        /// games' COMOBJ and quality class 3 - no blow wears them
        /// (DamageObjectAndDoors). Whether a blow reaches one is the probe's: ObjectCheck passes over a thing with COMOBJ
        /// byte 3 bit 2 (IsSwitch) when the mover is a creature, the player too (uw1 motion/COLLIDE.C:501, uw2 the same), so
        /// a swing at a lever goes on to the wall; a missile meets it; the force field and the tmap object take the swing.
        /// </summary>
        public static bool HasBody([NotNullWhen(true)] UWObject? obj, UWCommonObjectProperties? common)
        {
            if (obj == null || UWObjectIds.IsCreature(obj.ID))
                return false;

            if (UWObjectIds.IsDoor(obj.ID))
                return true;

            UWObject.ObjectCategoryEnum category = obj.GetCategory();

            if (category == UWObject.ObjectCategoryEnum.Traps || category == UWObject.ObjectCategoryEnum.Triggers
                || obj.ID == UWObjectIds.Bridge)
                return false;


            return common != null && common.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry)
                && entry.Height != 0 && entry.IsSolid;
        }

        /// <summary>The thing's body anew when it has one by the data (HasBody), as it is placed (UWWorldEdit, before the
        /// views hear of it) or its kind changed (a hack trap): a body made for its old kind goes. Null when it has none.</summary>
        public UWBody? Renew(UWObject? obj, UWCommonObjectProperties? common, UWLevel? level)
        {
            if (HasBody(obj, common))
                return MakeFor(obj, common, level);

            if (obj != null)
                _bySlot.Remove(level, obj);

            return null;
        }

        /// <summary>
        /// THE LEVEL BUILD'S BODIES: the bodies of the level left behind go, and every thing of the level's tile
        /// lists that has one by the data gets it, in the build's order - the tiles that are not solid, row by row
        /// (UWObjectSpawner.Spawn walks the same). Returns how many were made.
        /// </summary>
        public int MakeAllFor(UWLevel level, UWCommonObjectProperties common)
        {
            Clear();

            if (level == null)
                return 0;

            int made = 0;

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                        continue;

                    for (int at = 0; at < tile.ObjectsInTile.Count; at++)
                    {
                        if (Renew(tile.ObjectsInTile[at], common, level) != null)
                            made++;
                    }
                }
            }

            return made;
        }

        /// <summary>The body of this object of level: a thing's kept here, else the creature's of its actor (actors),
        /// else null.</summary>
        public UWBody? Of(UWObject? obj, UWLevelActors? actors, UWLevel? level)
        {
            if (obj == null)
                return null;

            if (_bySlot.TryGet(level, obj, out UWBody? body))
                return body;

            UWCreatureActor? actor = actors != null ? actors.ActorOf(obj) : null;

            return actor != null ? actor.Body : null;
        }

        /// <summary>With every level build: the things of the level left behind hold no body any more.</summary>
        public void Clear()
        {
            _bySlot.Clear();
        }
    }
}

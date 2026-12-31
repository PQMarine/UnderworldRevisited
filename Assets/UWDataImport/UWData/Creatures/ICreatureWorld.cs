#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT A CREATURE ASKS OF THE WORLD: the level's part that its engine-free actor
    /// (UWCreatureActor) cannot
    /// answer from the data alone - the motion engines, the other creatures' actors, the player's
    /// body as the mind sees it and as a blow's defender, the melee defender search, the missile
    /// launch, the talk, the music. Everything the rules already have a world member for - the
    /// level and its tiles, the data, the doors, the blows (Damage), the presentation, the player's
    /// vitals - the actor takes from World (IUWWorld) and is not repeated here.
    ///
    /// ONE PER SESSION: UWLevelCreatures (UWSessionWorld.Creatures), its pictures and sounds through the port
    /// (IUWCreaturePort); the self-check has a fake on FakeWorld. It keeps no state of one
    /// creature: each member is handed the actor it is about.
    /// </summary>
    public interface ICreatureWorld
    {
        /// <summary>The world of the level: data, level, tiles, doors, blows, presentation, the
        /// player's avatar.</summary>
        IUWWorld? World { get; }

        // ------------------------------------------------- The motion engines (the level's)

        /// <summary>The creature motion core of the level (UWCreatureMotion on the level's motion
        /// world); null without one.</summary>
        UWCreatureMotion? Motion { get; }

        /// <summary>The level's shared path search (flood_path, beeline).</summary>
        UWTileRoute? Route { get; }

        /// <summary>The level's shared triple test; null without one (no route then either).</summary>
        UWTileTraverse? Traverse { get; }

        /// <summary>A lying object in the motion core's collision scan carries a transient index of
        /// the motion world (4096 and up, UWMobileWorld.FirstStaticIndex): true for such an index,
        /// with its level object (null when it is gone); false for a master-list index.</summary>
        bool TryGetStaticObject(int index, out UWObject? levelObject);

        /// <summary>The creature's object changed its tile: relinked into the new tile's list.</summary>
        void MoveObjectData(UWNpc npc, int tileX, int tileY);

        // ------------------------------------------------- The other creatures

        /// <summary>The actor of the creature this level object is (its entity's creature); null for
        /// an object that is no creature's or a creature without an actor.</summary>
        UWCreatureActor? ActorOf(UWObject levelObject);

        // ------------------------------------------------- The player

        /// <summary>The player's body is there (UWCharacter in the scene).</summary>
        bool HasPlayer { get; }

        /// <summary>The player as the mind sees him: position in eighths, feet, height, facing,
        /// loudness and visibility, hit points, the drawn weapon. Exists false without a player.</summary>
        CritterTarget SnapshotPlayer();

        /// <summary>The tile the view is drawn from - see ICritterHost.ViewTile.</summary>
        UWTilePos ViewTile { get; }

        /// <summary>The player as a blow's defender, his status refreshed first: the defender
        /// (UWPlayerDefender), his feet and his body's height in zpos. False without a player.</summary>
        bool TryGetPlayerAsDefender([NotNullWhen(true)] out IUWAttackDefender? defender, out int feetZ, out int bodyHeightZ);

        // ------------------------------------------------- Melee (CheckForAttackHit)

        /// <summary>The defender of this creature's blow: the nearest thing its reach probe meets
        /// along its full facing at the third of its body the ninth (0..8) picks - the player, a
        /// creature, a door or another object, or the wall - or nothing (see
        /// UWLevelCreatures.FindMeleeDefender).</summary>
        UWMeleeContact FindMeleeDefender(UWCreatureActor attacker, int ninth);

        /// <summary>The door of this door object as the object a creature bashes; Kind Nothing when
        /// it has no body to take the bash.</summary>
        UWMeleeContact DoorContact(UWObject doorData);

        /// <summary>The pictures of a blow on the player: on a hit sound 3 at the avatar with the
        /// outcome's volume, on a miss the blocked sound at his body.</summary>
        void ShowBlowOnPlayer(in UWAttackOutcome outcome);

        /// <summary>The impact flash and sound 4 with this volume where the blow met the object (a
        /// door's at its own height, towards the viewer).</summary>
        void ShowBlowOnObject(UWCreatureActor attacker, in UWMeleeContact contact, int volume);

        /// <summary>The impact flash and sound where the blow met the world (the miss sound is the
        /// attacker's view's).</summary>
        void ShowBlowOnWorld(UWCreatureActor attacker, in UWMeleeContact contact);

        // ------------------------------------------------- Missiles

        /// <summary>A missile of this object id from the creature along its facing at this pitch, on
        /// the motion core (UWMissiles.LaunchFromCreature). False when the start has no room - the
        /// original makes no missile then.</summary>
        bool LaunchMissile(UWCreatureActor launcher, int objectId, int pitch, int baseDamage, int damageType,
            int impactId, int launchSound = UWSoundEffectId.Miss);

        // ------------------------------------------------- Talk and music

        /// <summary>A conversation can start now: none is open and the screen is there.</summary>
        bool CanTalk { get; }

        /// <summary>The creature's conversation with the player (UWSessionTalk.TryTalkTo).</summary>
        void Talk(UWNpc npc);

        /// <summary>The theme playing now.</summary>
        int MusicTheme { get; }

        /// <summary>A blow was struck: the combat music timer starts anew (the running game's music director, IUWMusicDirector.MarkCombat).</summary>
        void MarkCombatMusic();
    }

    /// <summary>What a creature's blow met (UWMeleeContact.Kind).</summary>
    public enum UWMeleeContactKind
    {
        /// <summary>Nothing in reach.</summary>
        Nothing,

        Player,

        Creature,

        /// <summary>A door, a chest, a barrel - a thing with hit points that is no creature.</summary>
        Object,

        /// <summary>A wall, a floor step, an object without hit points.</summary>
        World
    }

    /// <summary>
    /// The defender a creature's blow met: what the actor needs to
    /// resolve the blow, and the world's own note of where (Place, for its pictures only).
    /// </summary>
    public readonly struct UWMeleeContact
    {
        public readonly UWMeleeContactKind Kind;

        /// <summary>Kind Creature: the defender's actor (null for a creature without one).</summary>
        public readonly UWCreatureActor? Creature;

        /// <summary>Kind Object: the thing as the target of the blow.</summary>
        public readonly UWDamageTarget Target;

        /// <summary>Kind Object: a blow lands on it (it has hit points, unbroken or a broken door).</summary>
        public readonly bool TakesBlows;

        /// <summary>Kind Object: its name for the trace (null without a body); Kind World: where.</summary>
        public readonly string? Name;

        /// <summary>The world's note of where the blow met it; only the world reads it.</summary>
        public readonly object? Place;

        public UWMeleeContact(UWMeleeContactKind kind, UWCreatureActor? creature, UWDamageTarget target, bool takesBlows,
            string? name, object? place)
        {
            Kind = kind;
            Creature = creature;
            Target = target;
            TakesBlows = takesBlows;
            Name = name;
            Place = place;
        }

        public static readonly UWMeleeContact Nothing = new UWMeleeContact(UWMeleeContactKind.Nothing, null, default, false,
            null, null);

        public static UWMeleeContact Player()
        {
            return new UWMeleeContact(UWMeleeContactKind.Player, null, default, false, null, null);
        }

        public static UWMeleeContact OfCreature(UWCreatureActor defender, object? place = null)
        {
            return new UWMeleeContact(UWMeleeContactKind.Creature, defender, default, false, null, place);
        }

        public static UWMeleeContact OfObject(UWDamageTarget target, bool takesBlows, string name, object? place)
        {
            return new UWMeleeContact(UWMeleeContactKind.Object, null, target, takesBlows, name, place);
        }

        /// <summary>The world in the way; name says where, for the trace.</summary>
        public static UWMeleeContact OfWorld(string name, object? place)
        {
            return new UWMeleeContact(UWMeleeContactKind.World, null, default, false, name, place);
        }
    }
}

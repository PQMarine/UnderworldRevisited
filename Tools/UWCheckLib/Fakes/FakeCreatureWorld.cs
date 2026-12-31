using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The creature actor's surroundings: its view, its world, the player as
    /// a defender, the bodies of a blow, and a defender that records the wear.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A view without a scene: every call a line of the log, the events apart.</summary>
        private sealed class FakeCreatureView : ICreatureView
        {
            public readonly List<string> Log = new List<string>();

            public readonly List<string> Events = new List<string>();

            /// <summary>The body's hit points, marked destroyed as UWDamageable.MarkDestroyed does.</summary>
            public UWHealth Health;

            /// <summary>Set once the actor exists: its index and record.</summary>
            public UWCreatureActor Actor;

            public UWDamageTarget DamageTarget => UWDamageTarget.Creature(Actor != null ? Actor.Index : 0);

            public UWCreatureRef Ref => new UWCreatureRef(Actor != null ? Actor.Npc : null, Actor != null ? Actor.Npc : null,
                Actor != null ? new UWTilePos(Actor.Npc.RecordTileX, Actor.Npc.RecordTileY) : UWSpot.Nowhere.Tile, Health != null && Health.IsDestroyed,
                Actor != null ? Actor.Index : 0);

            public void MarkDestroyed()
            {
                if (Health != null)
                    Health.MarkDestroyed();

                Log.Add("destroyed");
            }

            public void PlaceBody(int interval) { Log.Add("place " + interval); }

            public void SetBodyNow() { Log.Add("body now"); }

            public void FollowFloor(int oldZPos, int newZPos) { Log.Add("floor " + oldZPos + " to " + newZPos); }

            public void ShowMotion(UWCritterBrain.Motion motion) { Log.Add("motion " + motion.Animation + "/" + motion.Frame); }

            public void PlaySound(int sound) { Log.Add("sound " + sound); }

            public void PlayMissSound() { Log.Add("miss"); }

            public void PlayStruckSound(in UWAttackOutcome outcome) { Log.Add(outcome.Hit ? "struck" : "blocked"); }

            public void ShowHitEffect(int part, int damage, int missileZ) { Log.Add("hit effect " + part); }

            public void ShowDrowning() { Log.Add("drowning"); }

            public void CompleteDeath() { Log.Add("complete death"); }

            public void Trace(string format, params object[] arguments)
            {
            }

            public void Event(string format, params object[] arguments)
            {
                Events.Add(arguments == null || arguments.Length == 0 ? format : string.Format(format, arguments));
            }

            public bool HasEvent(string start)
            {
                return Events.Exists(entry => entry.StartsWith(start));
            }
        }

        /// <summary>The player as a blow's defender: no protection, no armour, a fixed defence.</summary>
        private sealed class FakePlayerDefender : IUWAttackDefender
        {
            public UWDefenderKind DefenderKind => UWDefenderKind.Player;

            public int Defence => 5;

            public int ProtectionAt(int part) => 0;

            public int ArmourAt(int part) => 0;

            public bool IsArmourMetalAt(int part) => false;

            public void OnCriticalHit(int part)
            {
            }
        }

        /// <summary>
        /// A creature world without a scene, on FakeWorld: no motion engines (a step is empty, a path
        /// search finds nothing), the actors by their level objects, the player as the check sets
        /// him, the melee contact the check hands in, and every picture, launch, talk and music call
        /// a line of the log.
        /// </summary>
        private sealed class FakeCreatureWorld : ICreatureWorld
        {
            public readonly FakeWorld WorldFake;

            public readonly List<string> Log = new List<string>();

            public readonly Dictionary<UWObject, UWCreatureActor> Actors = new Dictionary<UWObject, UWCreatureActor>();

            public FakeCreatureWorld(FakeWorld world)
            {
                WorldFake = world;
            }

            public IUWWorld World => WorldFake;

            public UWCreatureMotion Motion => null;

            public UWTileRoute Route => null;

            public UWTileTraverse Traverse => null;

            public bool TryGetStaticObject(int index, out UWObject obj)
            {
                obj = null;

                return false;
            }

            public void MoveObjectData(UWNpc npc, int tileX, int tileY) { Log.Add("relink " + tileX + "/" + tileY); }

            public UWCreatureActor ActorOf(UWObject obj)
            {
                return obj != null && Actors.TryGetValue(obj, out UWCreatureActor actor) ? actor : null;
            }

            public bool PlayerThere = true;

            public CritterTarget Player;

            public bool HasPlayer => PlayerThere;

            public CritterTarget SnapshotPlayer() => PlayerThere ? Player : new CritterTarget();

            public UWTilePos ViewTile => new UWTilePos(-100, -100);

            public bool TryGetPlayerAsDefender(out IUWAttackDefender defender, out int feetZ, out int bodyHeightZ)
            {
                Log.Add("player status");
                defender = new FakePlayerDefender();
                feetZ = Player.ZPos;
                bodyHeightZ = 16;

                return PlayerThere;
            }

            public UWMeleeContact Contact = UWMeleeContact.Nothing;

            public UWMeleeContact FindMeleeDefender(UWCreatureActor attacker, int ninth) => Contact;

            public UWMeleeContact DoorContact(UWObject doorData)
            {
                return UWMeleeContact.OfObject(UWDamageTarget.ObjectOf(doorData), true, "door", null);
            }

            public void ShowBlowOnPlayer(in UWAttackOutcome outcome) { Log.Add(outcome.Hit ? "player struck" : "player blocked"); }

            public void ShowBlowOnObject(UWCreatureActor attacker, in UWMeleeContact contact, int volume)
            {
                Log.Add("object blow " + volume);
            }

            public void ShowBlowOnWorld(UWCreatureActor attacker, in UWMeleeContact contact) { Log.Add("world blow"); }


            public bool LaunchRoom = true;

            public bool LaunchMissile(UWCreatureActor launcher, int objectId, int pitch, int baseDamage, int damageType,
                int impactId, int launchSound = UWSoundEffectId.Miss)
            {
                Log.Add(string.Format("launch {0:X} base {1} type {2}", objectId, baseDamage, damageType));

                return LaunchRoom;
            }

            public bool Talks = true;

            public bool CanTalk => Talks;

            public void Talk(UWNpc npc) { Log.Add("talk"); }

            public int Theme;

            public int MusicTheme => Theme;

            public void MarkCombatMusic() { Log.Add("mark combat"); }
        }

        /// <summary>One actor of the check: its view and its body's hit points.</summary>
        private sealed class ActorUnderTest
        {
            public UWCreatureActor Actor;

            public FakeCreatureView View;

            public UWHealth Health;

            public ICritterHost Host => Actor.Host;
        }

        /// <summary>The Unity world's bodies for one actor, as UWWorld's Bodies carry a blow out: the
        /// creature takes blows by its death machine (UWDamageable.TakesBlows asks
        /// UWCreatureActor.TakesBlows) and its body hands the damage with the attacker to DamageNPC
        /// (UWDamageable.CreatureTakesBlow, UWCritter, UWCreatureActor.TakeBlow).</summary>
        private sealed class ActorBlowBodies : IUWBlowBodies
        {
            private readonly UWCreatureActor _actor;

            public ActorBlowBodies(UWCreatureActor actor)
            {
                _actor = actor;
            }

            public bool CreatureTakesBlows(UWDamageTarget target) => _actor.TakesBlows;

            public void DamageBody(UWDamageTarget target, int damage, int damageType, int attacker)
            {
                _actor.TakeBlow(damage, attacker);
            }

            public void DamagePlayer(UWDamageRequest request)
            {
            }

            public void PlayerStruckBy(int attacker)
            {
            }

            public void StrikeThingInFlight(int flightIndex, int damage, int damageType)
            {
            }
        }

        /// <summary>The player as defender for the order check: counts the draws made before the wear.</summary>
        private sealed class WearRecordingDefender : IUWAttackDefender
        {
            private readonly RecordingRandom _random;

            public int DrawsBeforeWear = -1;

            public int WornPart = UWAttackResolution.NoPart;

            public WearRecordingDefender(RecordingRandom random)
            {
                _random = random;
            }

            public UWDefenderKind DefenderKind => UWDefenderKind.Player;

            public int Defence => 0;

            public int ProtectionAt(int part) => 0;

            public int ArmourAt(int part) => 0;

            public bool IsArmourMetalAt(int part) => false;

            public void OnCriticalHit(int part)
            {
                DrawsBeforeWear = _random.Ranges.Count;
                WornPart = part;
            }
        }
    }
}

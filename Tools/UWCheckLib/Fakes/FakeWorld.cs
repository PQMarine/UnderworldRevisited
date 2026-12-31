using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The headless world (IUWWorld) the trap, spell, sleep, story and conversation checks run on,
    /// with its presentation that logs every call, the player's body and the doors.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A presentation without a scene: every call becomes a line of the log.</summary>
        private sealed class LoggingPresentation : IUWPresentation
        {
            public readonly List<string> Log;

            public LoggingPresentation() : this(new List<string>())
            {
            }

            /// <summary>Into a log shared with another fake, to see the order across both.</summary>
            public LoggingPresentation(List<string> log)
            {
                Log = log;
            }

            /// <summary>What PlayCutscene answers - false as if no cutscene player were there.</summary>
            public bool CanPlayCutscenes = true;

            public bool ShowsMessages => true;

            public void AddMessage(string message) { Log.Add("message " + message); }

            public void AddGeneralMessage(int index) { Log.Add("general " + index); }

            public string GetGeneralMessage(int index) { return "text " + index; }

            public void PlaySoundAtPlayer(int effect, int volume = 0) { Log.Add("sound " + effect + (volume != 0 ? " +" + volume : string.Empty)); }

            public void ShowEffect(int effectObjectId, UWSpot at, float seconds, int startFrame = 0)
            {
                Log.Add("effect " + effectObjectId + " " + at);
            }

            public void ShakeScreen(int duration) { Log.Add("shake " + duration); }

            public void FlashWindow(int paletteColour, float seconds) { Log.Add("flash " + paletteColour); }

            /// <summary>How long the last black of the view window lasted; -1 for none.</summary>
            public float LastBlackSeconds = -1f;

            public void ShowNightBlack(float seconds)
            {
                LastBlackSeconds = seconds;
                Log.Add("black");
            }

            public bool PlayCutscene(int cutscene)
            {
                Log.Add("cutscene " + cutscene);

                return CanPlayCutscenes;
            }

            public void ChangeMusicTheme(int theme) { Log.Add("music " + theme); }

            public void StartMusicTheme(int theme) { Log.Add("theme " + theme); }

            public void PlayFightMusic(UWFightChange change) { Log.Add("fight music " + change); }

            public void ClearMessages() { Log.Add("clear"); }
        }

        /// <summary>A body without a scene, standing where the check puts it.</summary>
        private sealed class FakeAvatar : IUWPlayerAvatar
        {
            public UWSpot Floor = UWSpot.Nowhere;

            public UWSpot Feet = UWSpot.Nowhere;

            public float EyeX;

            public float EyeZ;

            public float Yaw;

            public bool HasBody => Floor.IsOnMap;

            public UWSpot FloorSpot => Floor;

            public UWSpot FeetSpot => Feet;

            public void GetEyePosition(out float x, out float z)
            {
                x = EyeX;
                z = EyeZ;
            }

            public float ViewYawDegrees => Yaw;

            public bool Swimming;

            public bool OnLava;

            public bool OnGround = true;

            public bool IsSwimming => Swimming;

            public bool IsOnLava => OnLava;

            public bool IsOnGround => OnGround;

            public UWInventoryModel Carried;

            public UWInventoryModel Inventory => Carried;

            public UWPlayerVitals Numbers;

            public UWPlayerVitals Vitals => Numbers;

            public bool CombatModeLeft;

            public void LeaveCombatMode() { CombatModeLeft = true; }

            public int Proof;

            public int DamageTypeProof => Proof;

            public int Bounces;

            public void BounceUp(int intensity) { Bounces++; }

            /// <summary>The jump traps' calls, as "force stop minimum".</summary>
            public readonly List<string> Jumps = new List<string>();

            public bool Jump(int force, bool stop, int minimum) { Jumps.Add(force + " " + stop + " " + minimum); return true; }

            /// <summary>The terrain changes' calls, as "old new setHeight".</summary>
            public readonly List<string> FloorMoves = new List<string>();

            public void FollowFloor(int oldZPos, int newZPos, bool setHeight) { FloorMoves.Add(oldZPos + " " + newZPos + " " + setHeight); }
        }

        /// <summary>A door without a scene: its state is what the check sets, its moves are lines of
        /// the world's log.</summary>
        private sealed class FakeDoor : UWLevelDoor
        {
            private readonly List<string> _log;

            public FakeDoor(List<string> log, UWObject data, bool closed, bool moving = false) : base(data)
            {
                _log = log;
                Closed = closed;
                Moving = moving;
            }

            public bool Closed;

            public bool Moving;

            public override bool IsClosed => Closed && !Moving;

            public override bool IsMoving => Moving;

            public override bool IsHeadingClosed => Closed;

            public override UWLockState LockState { get; } = new UWLockState();

            private string Name => Data != null ? Data.TileX + "/" + Data.TileY : "no data";

            public override void Toggle(UWTrapRules.Setter opener)
            {
                Closed = !Closed;
                _log.Add("door " + Name + (Closed ? " closes" : " opens"));
                _log.Add("door " + Name + " moved by " + opener);
            }

            public override void ReplaceLock(UWObject template)
            {
                _log.Add("door " + Name + " lock replaced");
            }
        }

        /// <summary>
        /// A world without a scene: a level the check hands in, the
        /// logging presentation, the fake body, and the travels as lines. Its blows land through the real
        /// UWBlowRouting on bodies that only log (Blows); a creature whose index is in
        /// RemovedCreatures takes none (a dying creature takes blows, only a removed one none -
        /// UWCreatureActor.TakesBlows).
        /// </summary>
        private sealed class FakeWorld : IUWWorld, IUWWorldObjects, IUWWorldCreatures, IUWWorldBlows, IUWBlowBodies
        {
            private readonly CheckContext _context;

            public readonly List<string> Log;

            public readonly List<string> BlowLines = new List<string>();

            public readonly HashSet<int> RemovedCreatures = new HashSet<int>();

            public readonly LoggingPresentation Shown;

            public FakeWorld(CheckContext context) : this(context, new List<string>(), new List<string>())
            {
            }

            /// <summary>The world's and the presentation's lines into one log (the
            /// endgame's order across messages, gate and camera).</summary>
            public FakeWorld(CheckContext context, List<string> sharedLog) : this(context, sharedLog, sharedLog)
            {
            }

            private FakeWorld(CheckContext context, List<string> log, List<string> shownLog)
            {
                _context = context;
                Log = log;
                Shown = new LoggingPresentation(shownLog);
            }

            /// <summary>Called after every travel (the endgame check stamps the clock).</summary>
            public System.Action Travelled;

            public readonly FakeAvatar Body = new FakeAvatar();

            public DataImport Data { get; set; }

            /// <summary>The session the check made current, as the game's world answers; a session of the check's own
            /// (the second game's) when one is given.</summary>
            public UWGameSession SessionOf;

            public UWGameSession Session => SessionOf ?? _context.Session;

            public UWLevel Level { get; set; }

            public int LevelIndex { get; set; }

            public int LevelCount { get; set; } = 9;

            public UWTileQueries Tiles => new UWTileQueries(Level, Data, _context.Session);

            public IUWPresentation Presentation => Shown;

            public IUWPlayerAvatar Player => Body;

            /// <summary>The fake plays the world's roles itself.</summary>
            public IUWWorldObjects Objects => this;

            public IUWWorldCreatures Creatures => this;

            public IUWWorldBlows Blows => this;

            /// <summary>IUWWorld.Travel: a move made at once is written as "travel" with the level's index (and Travelled
            /// called), a recorded one as "request" with the target's own level word.</summary>
            public bool Travel(UWTravelTarget target)
            {
                if (target.AtOnce)
                {
                    Log.Add("travel " + (target.Level - 1) + " " + target.TileX + "/" + target.TileY);
                    Travelled?.Invoke();
                }
                else
                    Log.Add("request " + target.Level + " " + target.TileX + "/" + target.TileY + (target.Falls ? " falls" : string.Empty)
                        + (target.AutomapOff ? " mapoff" : string.Empty));

                return true;
            }

            public bool Redraw(UWObject obj)
            {
                Log.Add("redraw " + (obj != null ? obj.ID : -1));

                return obj != null;
            }

            public void SetHidden(UWObject obj, bool hidden)
            {
                if (obj == null)
                    return;

                obj.IsHidden = hidden;
                Log.Add("hidden " + (IsOfLevel(obj) ? obj.ID : -1) + " " + hidden);
            }

            public int IndexOf(UWObject creature)
            {
                return Level != null ? Level.CreatureIndexOf(creature) : 0;
            }

            /// <summary>Whether the object has a place in the level's list.</summary>
            private bool IsOfLevel(UWObject obj)
            {
                return Level != null && Level.ObjectIndexOf(obj) > 0;
            }

            /// <summary>The level's creatures in the order the check adds them - the fake's
            /// UWCritter.Active.</summary>
            public readonly List<UWCreatureRef> CreatureList = new List<UWCreatureRef>();

            public int Find(UWTileArea area, UWCreatureFilter filter, List<UWCreatureRef> into)
            {
                return UWCreatureSearch.Collect(CreatureList, area, filter, into);
            }

            public void Damage(UWDamageTarget target, UWBlow blow)
            {
                _context.Session.BlowRouting.Land(this, target, blow);
            }

            public bool CreatureTakesBlows(UWDamageTarget target)
            {
                return !RemovedCreatures.Contains(target.Index);
            }

            /// <summary>A creature's line names the attacker the blow carries; an
            /// object's keeps none.</summary>
            public void DamageBody(UWDamageTarget target, int damage, int damageType, int attacker)
            {
                BlowLines.Add(target + " takes " + damage + " type " + damageType
                    + (target.Kind == UWDamageTargetKind.Creature ? " by " + attacker : ""));
            }

            /// <summary>Every request the player's end took, beside its line.</summary>
            public readonly List<UWDamageRequest> PlayerRequests = new List<UWDamageRequest>();

            public void PlayerStruckBy(int attacker)
            {
                BlowLines.Add("player struck by " + attacker);
            }

            public void DamagePlayer(UWDamageRequest request)
            {
                PlayerRequests.Add(request);

                if (request.Source == UWDamageSource.Curse)
                    BlowLines.Add("player cursed " + request.Amount);
                else if (request.Source == UWDamageSource.Backfire)
                    BlowLines.Add("player backfire " + request.Amount);
                else
                    BlowLines.Add("player takes " + request.Amount + " type " + request.Type);
            }

            public void StrikeThingInFlight(int flightIndex, int damage, int damageType)
            {
                BlowLines.Add("flight " + flightIndex + " takes " + damage + " type " + damageType);
            }


            /// <summary>The level's doors in the order the check adds them; asking for them is a line
            /// of the log ("doors"), so a check sees when the night walks them.</summary>
            public readonly List<UWLevelDoor> DoorList = new List<UWLevelDoor>();

            public IUWDoors Doors => new FakeDoors(this);

            /// <summary>quick_time as the night set it (IUWDoors.Quiet).</summary>
            public bool DoorsQuiet;

            private sealed class FakeDoors : IUWDoors
            {
                private readonly FakeWorld _world;

                public FakeDoors(FakeWorld world)
                {
                    _world = world;
                }

                public IReadOnlyList<UWLevelDoor> All
                {
                    get
                    {
                        _world.Log.Add("doors");

                        return _world.DoorList;
                    }
                }

                public UWLevelDoor Find(UWObject doorData)
                {
                    return _world.DoorList.Find(door => door.Data == doorData);
                }

                public void RunFrames(int frames)
                {
                    _world.Log.Add("door frames " + frames + (_world.DoorsQuiet ? " quiet" : ""));
                }

                public bool Quiet
                {
                    get => _world.DoorsQuiet;
                    set => _world.DoorsQuiet = value;
                }
            }

            /// <summary>What Spawn put into the level, in order.</summary>
            public readonly List<UWObject> Spawned = new List<UWObject>();

            public bool PutAt(UWObject obj, UWTilePos tile, int range)
            {
                return Spawn(obj, tile);
            }

            public bool Spawn(UWObject obj, UWTilePos tile)
            {
                Spawned.Add(obj);
                Log.Add("spawn " + (obj != null ? obj.ID : -1) + " on " + tile.X + "/" + tile.Y);

                return obj != null;
            }

            public bool SpawnNew(int objectId, UWTilePos tile, int quantity, UWWorldEdit.Arrival arrival)
            {
                Log.Add(string.Format("spawn {0:X} {1}/{2} {3:X} {4}", objectId, tile.X, tile.Y, quantity, arrival));

                return true;
            }

            /// <summary>What Remove took, in order.</summary>
            public readonly List<UWObject> Removed = new List<UWObject>();

            /// <summary>Remove takes the object out of its tile's list in Level, as the level edit
            /// does (the trap checks run on the real levels).</summary>
            public bool RemovesFromTiles;

            /// <summary>What GiveToHand answers.</summary>
            public bool HandTakes = true;

            public bool Remove(UWObject obj)
            {
                Log.Add("remove " + (obj != null ? obj.ID : -1));

                if (obj == null)
                    return false;

                Removed.Add(obj);

                if (!RemovesFromTiles)
                    return true;

                UWTile tile = Level != null ? Level.GetTile(obj.TileX, obj.TileY) : null;

                return tile != null && tile.ObjectsInTile.Remove(obj);
            }

            public bool GiveToHand(UWObject item, bool preferBags)
            {
                Log.Add("give " + (item != null ? item.ID : -1) + (preferBags ? " to the bags" : " to the hand"));

                return HandTakes && item != null;
            }

            public void TalkTo(UWCreatureRef creature)
            {
                Log.Add("talk " + creature.ObjectId);
            }

            public void DropAtPlayer(UWObject item)
            {
                Log.Add("drop " + (item != null ? item.ID : -1) + " at the player's feet");
            }

            public void DropAroundPlayer(UWObject item)
            {
                Log.Add("drop " + (item != null ? item.ID : -1) + " around the player");
            }

            public bool DropAtCreature(UWObject item, UWNpc npc)
            {
                Log.Add("drop " + (item != null ? item.ID : -1) + " at " + (npc != null ? npc.ID : -1));

                return item != null && npc != null;
            }

            public bool DropAt(UWObject obj, float worldX, float worldZ)
            {
                Log.Add("drop " + (obj != null ? obj.ID : -1) + " at " + worldX.ToString("0.00",
                    System.Globalization.CultureInfo.InvariantCulture) + "/" + worldZ.ToString("0.00",
                    System.Globalization.CultureInfo.InvariantCulture));

                return obj != null;
            }

            public bool SpawnWardRune(int tileX, int tileY)
            {
                Log.Add("ward rune on " + tileX + "/" + tileY);

                return true;
            }

            public bool DropThing(UWObject obj, int tileX, int tileY, bool pushed = false)
            {
                Log.Add("drop " + obj.ID + " on " + tileX + "/" + tileY);

                return true;
            }

            public bool DropBoulder(int objectId, int tileX, int tileY)
            {
                Log.Add("boulder " + objectId + " on " + tileX + "/" + tileY);

                return true;
            }

            /// <summary>What CanPlace answers.</summary>
            public bool CreaturesFit = true;

            public bool CanPlace(int itemId, int x8, int y8, int z, bool flier, int range)
            {
                return CreaturesFit;
            }

            public bool CanPlace(int itemId, int index, int x8, int y8, int z, bool flier, int range)
            {
                Log.Add("fits " + itemId + " #" + index + " at " + x8 + "/" + y8 + " z " + z + (flier ? " flier" : "") + " range " + range);

                return CreaturesFit;
            }

            public bool LaunchSatellite(int x8, int y8, int z, int heading, int speedByte, int owner)
            {
                Log.Add("satellite at " + x8 + "/" + y8 + " z " + z + " heading " + heading + " speed " + speedByte);

                return true;
            }

            /// <summary>The check's names for the creatures it puts into the level's tile lists (the
            /// log names them so; an unnamed one by its object id).</summary>
            public readonly Dictionary<UWObject, string> Names = new Dictionary<UWObject, string>();

            /// <summary>What a confusion or a target spell does to each creature; a creature named
            /// in Answers answers its own.</summary>
            public UWTargetSpellRules.Result TargetAnswer = UWTargetSpellRules.Result.Shown;

            public readonly Dictionary<UWObject, UWTargetSpellRules.Result> Answers =
                new Dictionary<UWObject, UWTargetSpellRules.Result>();

            public string NameOf(UWObject obj)
            {
                return obj == null ? "nothing" : Names.TryGetValue(obj, out string name) ? name : obj.ID.ToString("X");
            }

            /// <summary>Puts a creature (UWNpc, object id id) at the tail of the tile's list in
            /// Level, as a creature that walked in is relinked (UWWorldEdit.Move), under a name - and into a free slot
            /// of the level's mobile list, so it has the index IUWWorld's creature members go by (a level made without a
            /// file gets its object store for it, UWLevel.MakeObjectStore).</summary>
            public UWNpc PutCreature(int tileX, int tileY, string name, int id = UWObjectIds.FirstCreature)
            {
                UWNpc npc = new UWNpc((ushort)id) { TileX = tileX, TileY = tileY };

                Level.MakeObjectStore();
                Level.TryPlaceInFreeMobileSlot(npc, out int _);
                Level.GetTile(tileX, tileY).ObjectsInTile.Add(npc);
                Names[npc] = name;

                return npc;
            }

            /// <summary>The creature a member is handed by its index: the level's object in that slot of the mobile list,
            /// null for 0 and a slot that holds no creature's object.</summary>
            public UWObject CreatureAt(int creature)
            {
                UWObject candidate = Level != null && Level.Masterlist != null && creature >= UWLevArkLayout.FirstFreeMobileSlot
                    && UWLevArkLayout.IsMobileSlot(creature) ? Level.Masterlist[creature] : null;

                return candidate != null && Level.CreatureIndexOf(candidate) == creature ? candidate : null;
            }

            /// <summary>No creature behind the index: Missed, as the game's world answers (an area walk that hands over
            /// every object of a square asks for the loose things too; until the members went by the index this fake
            /// answered for any object).</summary>
            private UWTargetSpellRules.Result AnswerOf(UWObject creature)
            {
                if (creature == null)
                    return UWTargetSpellRules.Result.Missed;

                return Answers.TryGetValue(creature, out UWTargetSpellRules.Result answer) ? answer : TargetAnswer;
            }

            public UWTargetSpellRules.Result Confuse(int creature)
            {
                UWObject creatureObject = CreatureAt(creature);

                Log.Add("confuse " + NameOf(creatureObject));

                return AnswerOf(creatureObject);
            }

            public UWTargetSpellRules.Result CastTargetSpell(int creature, int minorClass)
            {
                UWObject creatureObject = CreatureAt(creature);

                Log.Add("target spell " + minorClass + " on " + NameOf(creatureObject));

                return AnswerOf(creatureObject);
            }

            /// <summary>As the actor's hit_critter_goal (UWCreatureSpellEffects.HitCritterGoal): one point of magic through the
            /// kind's resistance in the data, then the goal line SetGoal writes.</summary>
            public UWTargetSpellRules.Result HitGoal(int creature, int goal, int gTarg, int attitude)
            {
                UWObject creatureObject = CreatureAt(creature);
                UWCommonObjectProperties properties = Data != null ? Data.GameData.CommonObjectProperties : null;

                if (creatureObject == null)
                    return UWTargetSpellRules.Result.Missed;

                if (properties != null && properties.TryGet(creatureObject.ID, out UWCommonObjectProperties.Entry entry)
                    && _context.Session.DamageTypes.Scale(entry.Resistances, 1, UWDamageTypes.Magic) == 0)
                    return UWTargetSpellRules.Result.Spent;

                SetGoal(creature, goal, gTarg, attitude);

                return UWTargetSpellRules.Result.Shown;
            }

            public bool SetGoal(int creature, int goal, int gTarg, int attitude)
            {
                Log.Add("goal " + goal + " gtarg " + gTarg + " attitude " + attitude + " on " + NameOf(CreatureAt(creature)));

                return CreatureAt(creature) != null;
            }

            public int HitPointsOf(int creature)
            {
                return CreatureAt(creature) is UWNpc npc ? npc.HitPoints : 0;
            }

            public void ShowEffectAt(UWObject obj, int effectObjectId, float seconds, int eighths = UWAreaSpellRules.SpellEffectEighths)
            {
                Log.Add("effect " + effectObjectId + " at " + NameOf(IsOfLevel(obj) ? obj : null) + (eighths != UWAreaSpellRules.SpellEffectEighths ? " eighths " + eighths : ""));
            }

            public void StrikeTile(UWTilePos tile, int diceCount, int diceRange, int damageType, int attacker)
            {
                Log.Add("strike " + tile.X + "/" + tile.Y + " " + diceCount + "d" + diceRange + " type " + damageType
                    + " by " + attacker);
            }

            /// <summary>The travel range per creature object id (critter table 0x1C).</summary>
            public readonly Dictionary<int, int> TravelRanges = new Dictionary<int, int>();

            /// <summary>The path each creature (by object id) would find; none without an entry.</summary>
            public readonly Dictionary<int, List<UWTilePos>> Paths = new Dictionary<int, List<UWTilePos>>();

            public int TravelRangeOf(UWCreatureRef creature)
            {
                return TravelRanges.TryGetValue(creature.ObjectId, out int range) ? range : 0;
            }

            /// <summary>The height the path search leaves for the tile at this place of a creature's path (by object
            /// id, then the place in the path); PathHeight where nothing is given.</summary>
            public readonly Dictionary<int, Dictionary<int, int>> PathHeights = new Dictionary<int, Dictionary<int, int>>();

            public int PathHeight = 2;

            public bool TryGetPath(UWCreatureRef creature, UWTilePos to, int toHeight, List<UWTilePos> path, List<int> heights)
            {
                path.Clear();
                heights.Clear();

                if (!Paths.TryGetValue(creature.ObjectId, out List<UWTilePos> storedPath))
                    return false;

                path.AddRange(storedPath);

                PathHeights.TryGetValue(creature.ObjectId, out Dictionary<int, int> given);

                for (int at = 0; at < storedPath.Count; at++)
                    heights.Add(given != null && given.TryGetValue(at, out int height) ? height : PathHeight);

                Log.Add("path of " + creature.ObjectId + " to " + to.X + "/" + to.Y + " at " + toHeight);

                return true;
            }

            /// <summary>What Place answers: whether the creature fits where the ambush would set it down.</summary>
            public bool CreaturePlaced = true;

            public bool Place(UWCreatureRef creature, UWTilePos tile, int subX, int subY, int zPos, int range)
            {
                Log.Add("place " + creature.ObjectId + " on " + tile.X + "/" + tile.Y + " at " + subX + "/" + subY + " z " + zPos
                    + " range " + range + (CreaturePlaced ? "" : ": no room"));

                return CreaturePlaced;
            }

            public bool Kill(int creature)
            {
                UWObject creatureObject = CreatureAt(creature);

                Log.Add("kill " + (creatureObject != null ? creatureObject.ID : -1));

                return creatureObject != null;
            }

            public bool Teleport(int creature, UWTilePos tile, int subX, int subY, int zPos)
            {
                UWObject creatureObject = CreatureAt(creature);

                Log.Add("teleport " + (creatureObject != null ? creatureObject.ID : -1) + " to " + tile.X + "/" + tile.Y + " at " + subX + "/" + subY + " z " + zPos);

                return creatureObject != null;
            }

            public int Respawn(bool anyDistance)
            {
                Log.Add("respawn " + (anyDistance ? "anywhere" : "away from the player"));

                return 0;
            }

            public void LetTimePass()
            {
                Log.Add("time passes");
            }

            public int CollectGarbage(int range, int limit)
            {
                Log.Add("cull " + range + "/" + limit);

                return 0;
            }
        }
    }
}

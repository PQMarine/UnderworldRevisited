#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S AREA SPELLS, class 6 (UnderworldExhumed uw2 combat/SPELLS.C: nail_area, gronk_area, process_area,
    /// area_spells[] and the sp_ handlers). nail_area takes area_spells[(minor &amp; ~0xC0) - 1]: the handler, a FIXED count (the first game
    /// rolls 3d4), how far ahead of the caster the centre lies and the radius; the minor's top bits are the walk's
    /// type. Seven entries, the first game's four and three new ones:
    ///
    ///   minor  spell              count  ahead  radius  per square
    ///   1      Reveal               100    1      2     sp_true_sight: an object's trap trigger set off (Search 45)
    ///   2      Sheet Lightning        6    4      2     lightning, damage_square kind 2 (6d5 magic)
    ///   3      Mass Confusion        12    4      2     a creature to goal 2, attitude 1; sparkles on empty squares
    ///   4      Flame Wind            10    4      2     sp_meteor: an explosion and damage_square kind 1 (10d6 fire)
    ///                                                    ON THAT SQUARE ONLY - the first game burns a cross; at most
    ///                                                    five creatures, never the same square twice running, an
    ///                                                    empty square (or a thing) one time in three
    ///   5      Repel Undead          50    4      2     the player's only: undead flee, those fleeing take Casting
    ///                                                    damage; a budget of Casting * 10 hit points
    ///   6      Shockwave             50    0      1     Casting / 2 + 15 magic damage to every creature but the caster
    ///   7      Frost                  5    3      1     frost on empty squares, 10 magic-and-cold damage to all there
    ///
    /// THE WALK of type 0x80 calls the handler for EVERY OPEN SQUARE as well (with no object), then for every
    /// object on it - the first game's walk does not (UWAreaWalk's openSquares). The floating skulls of Repel
    /// Undead (item 0x13, destroy_floatskull, a world hack of WORLDEV.C) come with the world's hacks.
    /// Reveal sets off what the trap search finds: it asks the host's FireLookTrigger, which runs the second
    /// game's trap search (UWTrapRulesUw2).
    /// </summary>
    public sealed class UWAreaSpellRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.AreaSpellRulesUw2).</summary>
        public UWAreaSpellRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// A SPECIAL WEAPON'S FIREBALL (player_attack's specweap 3, COMBAT.C:808): build_new_obj(0x1C2) on the target's
        /// square at the strike height with fireball_effect's flames, then damage_square kind 1 (10d6 of fire, type 11)
        /// on every object of the square, charged to the player.
        /// </summary>
        public void WeaponFireball(IUWWorld? world, UWTile? tile)
        {
            if (world == null || tile == null)
                return;

            _session.AreaSpellRules.Explosion(world.Presentation, tile);

            UWRulesMagic.FlameWindRules square = world.Session.Rules.Magic.FlameWind;

            world.Blows.StrikeTile(new UWTilePos(tile.X, tile.Z), square.Dice, square.Sides, UWDamageTypes.Fire, UWCritterBrain.PlayerIndex);
        }

        public const int MajorClass = 6;

        /// <summary>One entry of area_spells[] (SPELLS.C:729).</summary>
        public readonly struct Entry
        {
            public readonly int Count;

            public readonly int Ahead;

            public readonly int Radius;

            public Entry(int count, int ahead, int radius)
            {
                Count = count;
                Ahead = ahead;
                Radius = radius;
            }
        }

        public const int RevealMinor = 1;

        public const int SheetLightningMinor = 2;

        public const int ConfusionMinor = 3;

        public const int FlameWindMinor = 4;

        public const int RepelUndeadMinor = 5;

        public const int ShockwaveMinor = 6;

        public const int FrostMinor = 7;

        private static readonly Entry[] s_entries =
        {
            new Entry(100, 1, 2),
            new Entry(6, 4, 2),
            new Entry(12, 4, 2),
            new Entry(10, 4, 2),
            new Entry(50, 4, 2),
            new Entry(50, 0, 1),
            new Entry(5, 3, 1),
        };

        /// <summary>The table's entry of an effect minor (1 to 7); false for another.</summary>
        public static bool TryGetEntry(int minor, out Entry entry)
        {
            entry = default;

            if (minor < RevealMinor || minor > FrostMinor)
                return false;

            entry = s_entries[minor - 1];

            return true;
        }

        /// <summary>Whether this effect minor runs (all seven do).</summary>
        public static bool IsBuilt(int minor)
        {
            return TryGetEntry(minor, out Entry _);
        }

        // The effects' pictures, the fine spot of a new object and how long a picture stays are UWAreaSpellRules':
        // both games' area spells share them.

        /// <summary>put_effect's height on an empty square: the caster's z plus this (-(z + 20)).</summary>
        private const int EmptySquareLift = 20;

        // ------------------------------------------------- Numbers of the handlers

        private const int OneInThree = 3;

        /// <summary>sp_meteor: at most this many creatures.</summary>
        private const int FlameWindMostCreatures = 5;

        /// <summary>Shockwave: Casting / 2 + 15 of type 3.</summary>
        private const int ShockwaveBase = 15;

        /// <summary>Repel Undead's budget: Casting times this in hit points.</summary>
        private const int RepelBudgetPerCasting = 10;

        /// <summary>Frost: 10 of magic and cold (0x23).</summary>
        private const int FrostDamage = 10;

        private const int FrostDamageType = UWDamageTypes.Magic | 0x20;

        /// <summary>The goal of a fleeing creature (Cause Fear, hit_critter_goal(6, ...)).</summary>
        private const int FleeingGoal = 6;

        /// <summary>The first game's class 7 minor 1, Cause Fear (UWTargetSpellRules): goal 6 against the player after the
        /// resistance check, the attitude kept - what hit_critter_goal(6, -1, 1) does in the second game.</summary>
        private const int CauseFearTargetMinor = 1;

        /// <summary>
        /// THE CAST (nail_area): the entry of the minor's effect, area_spell_state at 0, the centre the entry's
        /// distance ahead of the caster (gronk_area, move_along), the walk of the minor's top bits over the square of
        /// the entry's radius with the entry's count. False for a minor the table has not.
        /// </summary>
        public bool Cast(int fullMinor, IUWSpellHost host)
        {
            int minor = UWRunicMagic.GetEffectMinor(fullMinor);

            if ((!host.HasPlayer && !host.Cast.ByCreature) || !TryGetEntry(minor, out Entry entry))
                return false;

            UWLevel? level = host.World?.Level;

            if (level == null)
                return false;

            State state = new State(minor, host, level);
            UWTilePos centre = _session.AreaSpellRules.GetCentreTile(host, entry.Ahead);

            _session.AreaWalk.Square(level, centre, entry.Radius, entry.Count, host.Cast.AttackerIndex,
                UWRunicMagic.GetAreaTargetType(fullMinor), state.Apply, true);

            return true;
        }

        /// <summary>One cast's walk and its area_spell_state.</summary>
        private sealed class State
        {
            private readonly int _minor;

            private readonly IUWSpellHost _host;

            private readonly UWLevel _level;

            /// <summary>area_spell_state: Flame Wind's last square and creature count, Repel Undead's spent budget.</summary>
            private int _areaState;

            public State(int minor, IUWSpellHost host, UWLevel level)
            {
                _minor = minor;
                _host = host;
                _level = level;
            }

            public bool Apply(UWTile tile, UWObject? target)
            {
                switch (_minor)
                {
                    case RevealMinor:
                        return Reveal(target);

                    case SheetLightningMinor:
                        return SheetLightning(tile);

                    case ConfusionMinor:
                        return Confusion(tile, target);

                    case FlameWindMinor:
                        return FlameWind(tile, target);

                    case RepelUndeadMinor:
                        return RepelUndead(tile, target);

                    case ShockwaveMinor:
                        return Shockwave(tile, target);

                    case FrostMinor:
                        return Frost(tile, target);

                    default:
                        return false;
                }
            }

            /// <summary>sp_true_sight: an object that is no trap and carries a list has its trap trigger set off with
            /// Search 45 (UseTrigger's how 5) - the host's look trigger.</summary>
            private bool Reveal(UWObject? target)
            {
                // ol.f.link: the object's own list (word 3 without the quantity bit).
                if (target == null || target.HasQuantity || target.Contents.Count == 0
                    || UWObjectIds.Major(target.ID) == UWObjectMechanics.TrapMajorClass)
                    return false;

                return _host.FireLookTrigger(target, UWTrapRules.RevealSearchSkill);
            }

            /// <summary>sp_sheet_light: lightning at a random height, damage_square kind 2; always takes.
            /// THE ORIGINAL'S ORDER OF THE ROLLS (uw2 combat/SPELLS.C:277, as the first game's :306): build_new_obj's height, the square's damage, then add_animobj's
            /// start frame, rand() % 4.</summary>
            private bool SheetLightning(UWTile tile)
            {
                // The shared sp_sheet_light (UWAreaSpellRules.SheetLightning, both games, the original's order).
                _host.World.Session.AreaSpellRules.SheetLightning(_host.World, tile, _host.Cast.AttackerIndex);

                return true;
            }

            /// <summary>sp_confusion: sparkles on one empty square in three (taking nothing); on a creature the spell
            /// effect, then hit_critter_goal(2, 1, 1) - goal 2 against the player, attitude 1, unless resisted; it
            /// takes either way.</summary>
            private bool Confusion(UWTile tile, UWObject? target)
            {
                if (target == null)
                {
                    if (_host.World.Session.Random.Next(OneInThree) == 0)
                        EmptySquarePicture(tile, UWAreaSpellRules.SpellEffectObjectId);

                    return false;
                }

                if (!IsCreature(target))
                    return false;

                UWTargetSpellRules.Result result = _host.World.Creatures.Confuse(_host.World.Creatures.IndexOf(target));

                if (result == UWTargetSpellRules.Result.Missed)
                    return false;

                _host.World.Objects.ShowEffectAt(target, UWAreaSpellRules.SpellEffectObjectId, UWAreaSpellRules.EffectSeconds);

                return true;
            }

            /// <summary>sp_meteor: not the square of the last stroke, not after five creatures; a square or a thing only
            /// one time in three; an explosion with its flames and damage_square kind 1 on THIS square. A creature
            /// counts.</summary>
            private bool FlameWind(UWTile tile, UWObject? target)
            {
                int square = (tile.X << 6) + tile.Z;
                int last = _areaState >> 4;
                int count = _areaState & 0xF;
                bool creature = target != null && IsCreature(target);

                if (last == square || count >= FlameWindMostCreatures)
                    return false;

                if (!creature && _host.World.Session.Random.Next(OneInThree) != 0)
                    return false;

                _host.World.Session.AreaSpellRules.Explosion(_host.World.Presentation, tile);

                UWRulesMagic.FlameWindRules flame2 = _host.World.Session.Rules.Magic.FlameWind;

                _host.World.Blows.StrikeTile(new UWTilePos(tile.X, tile.Z), flame2.Dice, flame2.Sides, UWDamageTypes.Fire,
                    _host.Cast.AttackerIndex);

                if (creature)
                    count++;

                _areaState = (square << 4) | (count & 0xF);

                return true;
            }

            /// <summary>sp_repel_undead: the player's only (another caster's takes without effect); sparkles on one empty
            /// square in three; an undead creature while the budget of Casting * 10 lasts - one already fleeing takes
            /// Casting magic damage, any other is made to flee - and its hit points go onto the budget.</summary>
            private bool RepelUndead(UWTile tile, UWObject? target)
            {
                if (!_host.HasPlayer || _host.Cast.ByCreature)
                    return true;

                if (target == null)
                {
                    if (_host.World.Session.Random.Next(OneInThree) == 0)
                        EmptySquarePicture(tile, UWAreaSpellRules.SpellEffectObjectId);

                    return false;
                }

                if (!IsCreature(target) || !IsUndead(target) || Casting() * RepelBudgetPerCasting < _areaState)
                    return false;

                UWNpc? npc = target as UWNpc;
                bool took;

                if (npc != null && npc.Goal == FleeingGoal)
                    took = Wound(tile, target, Casting(), UWDamageTypes.Magic);
                else
                    took = _host.World.Creatures.CastTargetSpell(_host.World.Creatures.IndexOf(target), CauseFearTargetMinor) != UWTargetSpellRules.Result.Missed;

                _areaState += npc != null ? npc.HitPoints : 0;
                _host.World.Objects.ShowEffectAt(target, UWAreaSpellRules.SpellEffectObjectId, UWAreaSpellRules.EffectSeconds);

                return took;
            }

            /// <summary>sp_shockwave: a splash on every empty square (taking nothing), Casting / 2 + 15 magic damage on
            /// every creature but the caster.</summary>
            private bool Shockwave(UWTile tile, UWObject? target)
            {
                if (target == null)
                {
                    EmptySquarePicture(tile, UWAreaSpellRules.SplashEffectObjectId);

                    return false;
                }

                if (UWAreaWalk.MobileIndexOf(_level, target) == _host.Cast.AttackerIndex)
                    return false;

                return Wound(tile, target, (Casting() / 2) + ShockwaveBase, UWDamageTypes.Magic);
            }

            /// <summary>sp_frost: frost at a random height on an empty square (taking nothing); 10 magic-and-cold damage
            /// on a creature (wound_foe) or a thing (damage_item) there - neither takes.</summary>
            private bool Frost(UWTile tile, UWObject? target)
            {
                if (target == null)
                {
                    int roll = _host.World.Session.Random.Next(OneInThree);

                    _host.World.Session.AreaSpellRules.StrikePicture(_host.World.Presentation, tile, UWAreaSpellRules.FrostEffectObjectId, roll);

                    return false;
                }

                if (IsCreature(target))
                    return Wound(tile, target, FrostDamage, FrostDamageType);

                _host.World.Blows.Damage(UWDamageTarget.ObjectOf(target), UWBlow.Blast(FrostDamage, FrostDamageType, _host.Cast.AttackerIndex));

                return false;
            }

            /// <summary>wound_foe: the splash on the creature, the damage charged to the caster. False for no creature.</summary>
            private bool Wound(UWTile tile, UWObject? target, int damage, int type)
            {
                if (!IsCreature(target))
                    return false;

                _host.World.Objects.ShowEffectAt(target, UWAreaSpellRules.SplashEffectObjectId, UWAreaSpellRules.EffectSeconds, UWAreaSpellRules.WoundSplashEighths);
                _host.World.Blows.Damage(UWDamageTarget.Creature(UWAreaWalk.MobileIndexOf(_level, target)),
                    UWBlow.Blast(damage, type, _host.Cast.AttackerIndex));

                return true;
            }

            /// <summary>put_effect with no object: the picture at CreateObj's fine spot, the caster's height plus 20.</summary>
            private void EmptySquarePicture(UWTile tile, int objectId)
            {
                _host.World.Presentation.ShowEffect(objectId,
                    new UWSpot(new UWTilePos(tile.X, tile.Z), UWAreaSpellRules.NewObjectFine, UWAreaSpellRules.NewObjectFine, CasterZPos() + EmptySquareLift),
                    UWAreaSpellRules.EffectSeconds, 0);
            }

            private int CasterZPos()
            {
                if (_host.Cast.ByCreature)
                    return _host.Cast.CasterSpot.ZPos;

                return _host.World.Player.FeetSpot.ZPos;
            }

            /// <summary>The player's Casting - the handlers read player->skills even for another caster.</summary>
            private int Casting()
            {
                if (_host.HasPlayer)
                    return _host.PlayerCastingSkill;

                return _host.World.Player.Vitals != null
                    ? _host.World.Player.Vitals.Skills.GetSkill(UWSkill.Casting) : 0;
            }

            private static bool IsCreature([NotNullWhen(true)] UWObject? obj)
            {
                return obj != null && UWObjectIds.Major(obj.ID) == UWObjectIds.CreatureMajorClass;
            }

            /// <summary>check_res(target, 1, 0x80) == 0: the resistance byte's undead bit (UWDamageTypes.IsUndead).</summary>
            private bool IsUndead(UWObject obj)
            {
                UWCommonObjectProperties? properties = _host.World.Data != null ? _host.World.Data.GameData.CommonObjectProperties : null;

                return properties != null && properties.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry)
                    && UWDamageTypes.IsUndead(entry.Resistances);
            }
        }
    }
}

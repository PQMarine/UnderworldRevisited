#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT A TRAP DOES TO THE WORLD, ONCE FOR BOTH GAMES: the floor's creatures, the rune of
    /// warding's and the damage trap's blow on the one who set it off, the arrow and the spell trap's launch and dispatch,
    /// the crystal ball. The engine's trap host keeps only what is engine work: the missile's flight and its sound
    /// (IUWTrapHost.LaunchMissile), the player's own spell (CastOnPlayer), the vision (ShowVision); the per-game rows are on
    /// IUWTrapVariant (ArrowSound, CrystalBallBlindSearch, SpellTrapCastsOnPlayer).
    /// </summary>
    public sealed class UWTrapEffects
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TrapEffects).</summary>
        public UWTrapEffects(UWGameSession session)
        {
            _session = session;
        }

        // ------------------------------------------------- The floor's creatures

        /// <summary>
        /// THE CREATURES GO WITH THE FLOOR (change_terrain walks the square's list, creatures included, and sets their z;
        /// see UWTrapRules.SetTileHeight): every creature whose RECORD is on the square - a raised floor lifts those below
        /// the new height, a lowered one takes down those standing on the old - over the session's actors, a creature
        /// without a view included. The picture follows through the
        /// actor's view (ICreatureView.FollowFloor).
        /// </summary>
        public int MoveCreaturesWithFloor(IUWWorld? world, int tileX, int tileY, int oldZPos, int newZPos)
        {
            UWSessionWorld? sessionWorld = world != null && world.Session != null ? world.Session.World : null;

            if (sessionWorld == null || oldZPos == newZPos)
                return 0;

            List<UWCreatureActor> actors = new List<UWCreatureActor>();
            int moved = 0;

            sessionWorld.Actors.FindActors(UWTileArea.Around(new UWTilePos(tileX, tileY), 0, 0, UWCreatureTile.Record),
                UWCreatureFilter.Any, actors);

            for (int at = 0; at < actors.Count; at++)
            {
                UWNpc npc = actors[at].Npc;

                if (npc == null || npc.RecordTileX != tileX || npc.RecordTileY != tileY)
                    continue;

                bool moves = newZPos > oldZPos ? npc.ZPos < newZPos : npc.ZPos == oldZPos;

                if (!moves)
                    continue;

                int was = npc.ZPos;

                npc.ZPos = newZPos & UWObjectRecordCodec.ZPosMask;
                actors[at].View?.FollowFloor(was, newZPos);
                moved++;
            }

            return moved;
        }

        // ------------------------------------------------- The one who set it off

        /// <summary>The damage trap set off by a creature: the quality on its hit points, whack_thing with no attacker
        /// (DamageTrap_ovr107_CB2 -> DamageObject, type 4), through the world by the creature's index.</summary>
        public void DamageSetter(IUWTrapHost host, int damage)
        {
            UWTrapFiring firing = host.Firing;

            if (firing.ByCreature && firing.SetterIndex > 0)
                host.World.Blows.Damage(UWDamageTarget.Creature(firing.SetterIndex), UWBlow.Trap(damage, UWDamageTypes.Physical));
        }

        /// <summary>
        /// THE RUNE OF WARDING STRIKES (uw1 event/TRIGGER.C:403-416, uw2 :680-694): print_path_to with the ward's line from
        /// the PLAYER's square to the CREATURE's record square with radius 0 - the direction (mpos, UWShrineRules.
        /// GetCardinalDirection) only when they are on different squares - and ".\n"; then whack_thing with no attacker,
        /// the creature does not learn who laid the rune (UWBlow.Ward). The squares are those of the records, as the
        /// original's OBJ_HOMEX/Y; the line comes before the blow, with the full stop.
        /// </summary>
        public void StrikeWithWard(IUWTrapHost host, int damage, int wardMessage)
        {
            UWTrapFiring firing = host.Firing;
            IUWWorld world = host.World;

            if (!firing.ByCreature || firing.SetterIndex <= 0)
                return;

            IUWPresentation shown = world.Presentation;
            IUWPlayerAvatar player = world.Player;

            if (shown != null && shown.ShowsMessages && player.HasBody)
                shown.AddMessage(WardLine(shown.GetGeneralMessage, wardMessage, player.FloorSpot.Tile, firing.SetterSpot.Tile));

            world.Blows.Damage(UWDamageTarget.Creature(firing.SetterIndex), UWBlow.Ward(damage));
        }

        /// <summary>print_path_to(line, player, creature, radius 0): the line, the direction when the squares differ, the
        /// full stop. Public for the self-check.</summary>
        public static string WardLine(System.Func<int, string> generalMessage, int wardMessage, UWTilePos player,
            UWTilePos creature)
        {
            string line = generalMessage(wardMessage);
            int distance = System.Math.Abs(player.X - creature.X) + System.Math.Abs(player.Y - creature.Y);

            if (distance > 0)
                line += generalMessage(UWStringIds.FirstDirectionMessage
                    + UWShrineRules.GetCardinalDirection(player.X, player.Y, creature.X, creature.Y));

            return line + ".";
        }

        // ------------------------------------------------- The arrow trap

        /// <summary>What an_arrow_trap hands the launch (seg025_73C): the heading offset of two 256ths, the pitch of two
        /// steps up and the ammunition type 0x14, which is the speed byte.</summary>
        public const int ArrowHeadingOffset = 2;

        public const int ArrowPitch = 2;

        public const int ArrowSpeedByte = 0x14;

        /// <summary>
        /// an_arrow trap: a projectile over the target square. The ammunition is stored in two fields of the trap
        /// (UWObjectMechanics.GetArrowTrapAmmunitionId), the DIRECTION in its heading - eight steps of 45 degrees, plus two
        /// 256ths (seg025_73C), the pitch two steps up, the speed the trap's fixed 0x14 for every ammunition. A launcher of
        /// height 0: the missile starts at the trap's own spot, no offset, no placement test. THE DAMAGE is the ranged table's at the low four bits of the id, the
        /// Missile skill never counts for a trap. The game's sound (UWTrapFacts.ArrowSound): the second game's trap_fire
        /// (uw2 MISSILE.C:262, effect 0xA), the first game's is silent.
        /// </summary>
        public bool FireArrow(UWObject trap, int tileX, int tileY, IUWTrapHost host)
        {
            IUWWorld world = host.World;
            DataImport? data = world.Data;

            if (trap == null || data == null)
                return false;

            int ammunition = UWObjectMechanics.GetArrowTrapAmmunitionId(trap);

            if (ammunition <= 0)
                return false;

            // The base: its dice are rolled at the hit (UWAttackResolution.Missile).
            int damage = data.GameData.ObjectProperties.GetRangedDamage(ammunition);
            int heading = (((trap.Heading & 7) << 5) + ArrowHeadingOffset) & 0xFF;

            UWTrapLaunch launch = new UWTrapLaunch(ammunition, tileX, tileY, trap.XPos, trap.YPos, trap.ZPos,
                heading, ArrowPitch, ArrowSpeedByte, damage, UWDamageTypes.Missile, -1, world.Session.Game.Facts.Traps.ArrowSound, 0);

            if (!host.LaunchMissile(trap, launch))
                return false;

            UWTile? tile = world.Level != null ? world.Level.GetTile(tileX, tileY) : null;

            _session.TrapLog.Detail = string.Format("-> {0} ({1} base damage) direction {2}, start {3}/{4} xpos {5} ypos {6}, zpos {7} over the floor's {8}",
                _session.TrapLog.GetName(ammunition), damage, trap.Heading & 7, tileX, tileY, trap.XPos, trap.YPos,
                trap.ZPos, tile != null ? (tile.FloorHeight >> 4) << 3 : 0);

            return true;
        }

        // ------------------------------------------------- The spell trap

        /// <summary>Where a spell trap's class goes once the game's rules let it act (UWTrapRules.SpellTrapCastsFor, the second
        /// game's FireSpell).</summary>
        public enum SpellTrapRoute
        {
            /// <summary>A cutscene plays (class 14).</summary>
            Cutscene,

            /// <summary>A missile leaves the trap (class 5, release_missile).</summary>
            Missile,

            /// <summary>The player's own spell (the game's row: the first game's heal and special classes, the second game's
            /// special class).</summary>
            OnPlayer,

            /// <summary>do_spell with the trap as the caster: a creature-like host at the trap's spot and facing.</summary>
            AsCaster
        }

        /// <summary>The route of a class by the game's rows. Public for the self-check.</summary>
        public static SpellTrapRoute RouteOf(int majorClass, IUWTrapVariant game)
        {
            if (majorClass == UWTrapRules.CutsceneMajorClass)
                return SpellTrapRoute.Cutscene;

            if (majorClass == UWTrapRules.ProjectileMajorClass)
                return SpellTrapRoute.Missile;

            return game.SpellTrapCastsOnPlayer(majorClass) ? SpellTrapRoute.OnPlayer : SpellTrapRoute.AsCaster;
        }

        /// <summary>
        /// THE SPELL TRAP ONCE THE GAME'S RULES LET THE CLASS ACT (inanimate_spell -> do_spell with the trap as who; uw1
        /// event/TRIGGER.C:291-295, event/WORLDEV.C:299-308; the second game's the same): a cutscene plays; a
        /// missile leaves the trap's spot on the target square, flat, along the trap's heading (SpellTrapMissileHeading),
        /// with the projectile's own damage and speed and the game's launch sound, nobody's; the classes that act on the
        /// player whoever casts (the game's row) are the player's spell; the rest goes through a creature-like host at the
        /// trap's spot and facing, whose missiles leave from the trap. Until E9b the engine's host did this per game; the
        /// first game's caster host dropped a missile its spell released (latent: no shipped spell trap of that class).
        /// Also a thing's charged spell in the world.
        /// </summary>
        public bool CastSpellTrap(UWObject trap, int tileX, int tileY, int majorClass, int minorClass,
            IUWTrapHost? host)
        {
            if (host == null)
                return false;

            IUWWorld world = host.World;

            switch (RouteOf(majorClass, world.Session.Game.Traps))
            {
                case SpellTrapRoute.Cutscene:
                    // False when no cutscene player is there to show it.
                    return world.Presentation.PlayCutscene(minorClass);

                case SpellTrapRoute.Missile:
                    return LaunchFromTrap(trap, tileX, tileY,
                        world.Session.Game.Magic.GetProjectileId(UWRunicMagic.GetEffectMinor(minorClass)), host);

                case SpellTrapRoute.OnPlayer:
                    return host.CastOnPlayer(majorClass, minorClass);

                default:
                    UWSpot spot = new UWSpot(new UWTilePos(tileX, tileY), trap.XPos, trap.YPos, trap.ZPos);
                    IUWSpellHost spellHost = new UWCreatureSpellHost(world, UWCastContext.Creature(0, spot, (trap.Heading & 7) << 5),
                        projectile => LaunchFromTrap(trap, tileX, tileY, projectile, host));

                    return world.Session.SpellCasting.ApplyEffect(new UWRunicMagic.Spell(-1, majorClass, minorClass, 0), true, spellHost);
            }
        }

        /// <summary>release_missile from a trap (spell_fire for an object): the trap's spot on the target square, flat, along
        /// the trap's heading, the projectile's own damage and speed, the game's launch sound and volume; nobody's missile.
        /// Both games'.</summary>
        public bool LaunchFromTrap(UWObject trap, int tileX, int tileY, int projectile, IUWTrapHost host)
        {
            IUWWorld world = host.World;
            DataImport? data = world.Data;

            if (projectile < 0 || data == null)
                return false;

            IUWCombatVariant combat = world.Session.Game.Combat;
            int sound = combat.SpellMissileLaunchSound(projectile);

            return host.LaunchMissile(trap, new UWTrapLaunch(projectile, tileX, tileY, trap.XPos & 7, trap.YPos & 7,
                trap.ZPos, UWTrapRules.SpellTrapMissileHeading(trap), 0, data.GameData.ObjectProperties.GetRangedSpeed(projectile),
                data.GameData.ObjectProperties.GetRangedDamage(projectile),
                UWRunicMagic.GetProjectileDamageType(projectile, data.GameData.ObjectProperties), UWRunicMagic.GetProjectileImpactId(projectile),
                sound, combat.MissileLaunchVolume(sound, projectile)));
        }

        // ------------------------------------------------- The crystal ball

        /// <summary>
        /// crystal_ball (uw1 game/PLAYER.C:448, uw2 :463): the view goes to the trap's spot on the square, facing its heading,
        /// lit at 6, until a key; the second game first returns when the player's Search is 45 ("why 45 in search stops it
        /// is not known" - Reveal's look trigger; UWTrapFacts.CrystalBallBlindSearch). BOTH games run their status pass
        /// when it ends (FixPlayerEquips after cameras_fade): the
        /// player's own light back, a worn curse strikes.
        /// </summary>
        public bool CrystalBall(UWObject trap, int tileX, int tileY, IUWTrapHost host)
        {
            IUWWorld world = host.World;

            UWGameSession session = world.Session;
            int blind = session.Game.Facts.Traps.CrystalBallBlindSearch;
            UWPlayerVitals? vitals = world.Player.Vitals;

            if (blind >= 0 && vitals != null && vitals.Skills.GetSkill(UWSkill.Search) == blind)
            {
                _session.TrapLog.Detail = "-> Search " + blind + " (Reveal): no vision";

                return true;
            }

            return host.ShowVision(trap, tileX, tileY, () => session.PlayerState.Host?.RequestStatusPass());
        }
    }

    /// <summary>One missile a trap launches from a spot (UWMissileWorld.LaunchFromSpot's values), with the game's launch
    /// sound (-1 silent) and its volume.</summary>
    public readonly struct UWTrapLaunch
    {
        public readonly int ItemId;
        public readonly int TileX;
        public readonly int TileY;
        public readonly int XPos;
        public readonly int YPos;
        public readonly int ZPos;
        public readonly int Heading;
        public readonly int Pitch;
        public readonly int SpeedByte;
        public readonly int BaseDamage;
        public readonly int DamageType;
        public readonly int ImpactId;
        public readonly int Sound;
        public readonly int Volume;

        public UWTrapLaunch(int itemId, int tileX, int tileY, int xPos, int yPos, int zPos, int heading, int pitch,
            int speedByte, int baseDamage, int damageType, int impactId, int sound, int volume)
        {
            ItemId = itemId;
            TileX = tileX;
            TileY = tileY;
            XPos = xPos;
            YPos = yPos;
            ZPos = zPos;
            Heading = heading;
            Pitch = pitch;
            SpeedByte = speedByte;
            BaseDamage = baseDamage;
            DamageType = damageType;
            ImpactId = impactId;
            Sound = sound;
            Volume = volume;
        }
    }
}

using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT A TRAP DOES TO THE WORLD, ONCE FOR BOTH GAMES (cleanup plan 2, phase E2, E9b): the floor's creatures, the rune of
	/// warding's and the damage trap's blow on the one who set it off, the arrow and the spell trap's launch and dispatch,
	/// the crystal ball. Until E9b these were members of the engine's trap host (UWTriggerSystem.UWTrapHost) - the
	/// creatures over the scene's views, the ward's direction from the gliding pictures, the launch values and the per-game
	/// branches on UWGameRun. The host keeps only what is engine work: the missile's flight and its sound
	/// (IUWTrapHost.LaunchMissile), the player's own spell (CastOnPlayer), the vision (ShowVision); the per-game rows are on
	/// IUWTrapVariant (ArrowSound, CrystalBallBlindSearch, SpellTrapCastsOnPlayer).
	/// </summary>
	public static class UWTrapEffects
	{
		// ------------------------------------------------- The floor's creatures

		/// <summary>
		/// THE CREATURES GO WITH THE FLOOR (change_terrain walks the square's list, creatures included, and sets their z;
		/// see UWTrapRules.SetTileHeight): every creature whose RECORD is on the square - a raised floor lifts those below
		/// the new height, a lowered one takes down those standing on the old - over the session's actors, a creature
		/// without a view included (E9b, candidate 4; the scene's views until then). The picture follows through the
		/// actor's view (ICreatureView.FollowFloor).
		/// </summary>
		public static int MoveCreaturesWithFloor(IUWWorld pIWorld, int piTileX, int piTileY, int piOldZPos, int piNewZPos)
		{
			UWSessionWorld lOWorld = pIWorld != null && pIWorld.Session != null ? pIWorld.Session.World : null;

			if (lOWorld == null || piOldZPos == piNewZPos)
				return 0;

			List<UWCreatureActor> lOActors = new List<UWCreatureActor>();
			int liMoved = 0;

			lOWorld.Actors.FindActors(UWTileArea.Around(new UWTilePos(piTileX, piTileY), 0, 0, UWCreatureTile.Record),
				UWCreatureFilter.Any, lOActors);

			for (int liAt = 0; liAt < lOActors.Count; liAt++)
			{
				UWCritterRecord lORecord = lOActors[liAt].Record;

				if (lORecord == null || lORecord.TileX != piTileX || lORecord.TileY != piTileY)
					continue;

				bool lbMoves = piNewZPos > piOldZPos ? lORecord.ZPos < piNewZPos : lORecord.ZPos == piOldZPos;

				if (!lbMoves)
					continue;

				int liWas = lORecord.ZPos;

				lORecord.ZPos = piNewZPos;
				lOActors[liAt].View?.FollowFloor(liWas, piNewZPos);
				liMoved++;
			}

			return liMoved;
		}

		// ------------------------------------------------- The one who set it off

		/// <summary>The damage trap set off by a creature: the quality on its hit points, whack_thing with no attacker
		/// (DamageTrap_ovr107_CB2 -> DamageObject, type 4), through the world by the creature's index.</summary>
		public static void DamageSetter(IUWTrapHost pIHost, int piDamage)
		{
			UWTrapFiring lOFiring = pIHost.Firing;

			if (lOFiring.ByCreature && lOFiring.SetterIndex > 0 && pIHost.World != null)
				pIHost.World.Damage(UWDamageTarget.Creature(lOFiring.SetterIndex), UWBlow.Trap(piDamage, UWDamageTypes.Physical));
		}

		/// <summary>
		/// THE RUNE OF WARDING STRIKES (uw1 event/TRIGGER.C:403-416, uw2 :680-694): print_path_to with the ward's line from
		/// the PLAYER's square to the CREATURE's record square with radius 0 - the direction (mpos, UWShrineRules.
		/// GetCardinalDirection) only when they are on different squares - and ".\n"; then whack_thing with no attacker,
		/// the creature does not learn who laid the rune (UWBlow.Ward). E9b, candidate 3: the squares of the records, as the
		/// original's OBJ_HOMEX/Y; until then the angle between the player's eye and the creature's gliding picture, and the
		/// blow before the line, without the full stop.
		/// </summary>
		public static void StrikeWithWard(IUWTrapHost pIHost, int piDamage, int piWardMessage)
		{
			UWTrapFiring lOFiring = pIHost.Firing;
			IUWWorld lIWorld = pIHost.World;

			if (!lOFiring.ByCreature || lOFiring.SetterIndex <= 0 || lIWorld == null)
				return;

			IUWPresentation lOShown = lIWorld.Presentation;
			IUWPlayerAvatar lIPlayer = lIWorld.Player;

			if (lOShown != null && lOShown.ShowsMessages && lIPlayer != null && lIPlayer.HasBody)
				lOShown.AddMessage(WardLine(lOShown.GetGeneralMessage, piWardMessage, lIPlayer.FloorSpot.Tile, lOFiring.SetterSpot.Tile));

			lIWorld.Damage(UWDamageTarget.Creature(lOFiring.SetterIndex), UWBlow.Ward(piDamage));
		}

		/// <summary>print_path_to(line, player, creature, radius 0): the line, the direction when the squares differ, the
		/// full stop. Public for the self-check.</summary>
		public static string WardLine(System.Func<int, string> pfGeneralMessage, int piWardMessage, UWTilePos pOPlayer,
			UWTilePos pOCreature)
		{
			string lsLine = pfGeneralMessage(piWardMessage);
			int liDistance = System.Math.Abs(pOPlayer.X - pOCreature.X) + System.Math.Abs(pOPlayer.Y - pOCreature.Y);

			if (liDistance > 0)
				lsLine += pfGeneralMessage(UWStringIds.FirstDirectionMessage
					+ UWShrineRules.GetCardinalDirection(pOPlayer.X, pOPlayer.Y, pOCreature.X, pOCreature.Y));

			return lsLine + ".";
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
		/// height 0: the missile starts at the trap's own spot, no offset, no placement test (the level 8 bolt comes out of
		/// the southern wall, per user 2026-09-07). THE DAMAGE is the ranged table's at the low four bits of the id, the
		/// Missile skill never counts for a trap. The game's sound (IUWTrapVariant.ArrowSound): the second game's trap_fire
		/// (uw2 MISSILE.C:262, effect 0xA), the first game's is silent.
		/// </summary>
		public static bool FireArrow(UWObject pOTrap, int piTileX, int piTileY, IUWTrapHost pIHost)
		{
			IUWWorld lIWorld = pIHost.World;
			DataImport lOData = lIWorld != null ? lIWorld.Data : null;

			if (pOTrap == null || lOData == null || lOData.ObjectProperties == null)
				return false;

			int liAmmunition = UWObjectMechanics.GetArrowTrapAmmunitionId(pOTrap);

			if (liAmmunition <= 0)
				return false;

			// The base: its dice are rolled at the hit (UWAttackResolution.Missile).
			int liDamage = lOData.ObjectProperties.GetRangedDamage(liAmmunition);
			int liHeading = (((pOTrap.Heading & 7) << 5) + ArrowHeadingOffset) & 0xFF;

			UWTrapLaunch lOLaunch = new UWTrapLaunch(liAmmunition, piTileX, piTileY, pOTrap.XPos, pOTrap.YPos, pOTrap.ZPos,
				liHeading, ArrowPitch, ArrowSpeedByte, liDamage, UWDamageTypes.Missile, -1, lIWorld.Session.Game.Traps.ArrowSound, 0);

			if (!pIHost.LaunchMissile(pOTrap, lOLaunch))
				return false;

			// The start point belongs in the log too (per user, 2026-09-07: "I could not tell where our bolt spawns.").
			UWTile lOTile = lIWorld.Level != null ? lIWorld.Level.GetTile(piTileX, piTileY) : null;

			UWTrapLog.Detail = string.Format("-> {0} ({1} base damage) direction {2}, start {3}/{4} xpos {5} ypos {6}, zpos {7} over the floor's {8}",
				UWTrapLog.GetName(lOData, liAmmunition), liDamage, pOTrap.Heading & 7, piTileX, piTileY, pOTrap.XPos, pOTrap.YPos,
				pOTrap.ZPos, lOTile != null ? (lOTile.FloorHeight >> 4) << 3 : 0);

			return true;
		}

		// ------------------------------------------------- The spell trap

		/// <summary>Where a spell trap's class goes once the game's rules let it act (UWTrapRules.SpellTrapCastsFor, the second
		/// game's fFireSpell).</summary>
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
		public static SpellTrapRoute RouteOf(int piMajorClass, IUWTrapVariant pIGame)
		{
			if (piMajorClass == UWTrapRules.CutsceneMajorClass)
				return SpellTrapRoute.Cutscene;

			if (piMajorClass == UWTrapRules.ProjectileMajorClass)
				return SpellTrapRoute.Missile;

			return pIGame.SpellTrapCastsOnPlayer(piMajorClass) ? SpellTrapRoute.OnPlayer : SpellTrapRoute.AsCaster;
		}

		/// <summary>
		/// THE SPELL TRAP ONCE THE GAME'S RULES LET THE CLASS ACT (inanimate_spell -> do_spell with the trap as who; uw1
		/// event/TRIGGER.C:291-295, event/WORLDEV.C:299-308; the second game's the same, G3 part H1b): a cutscene plays; a
		/// missile leaves the trap's spot on the target square, flat, along the trap's heading (SpellTrapMissileHeading),
		/// with the projectile's own damage and speed and the game's launch sound, nobody's; the classes that act on the
		/// player whoever casts (the game's row) are the player's spell; the rest goes through a creature-like host at the
		/// trap's spot and facing, whose missiles leave from the trap. Until E9b the engine's host did this per game; the
		/// first game's caster host dropped a missile its spell released (latent: no shipped spell trap of that class).
		/// Also a thing's charged spell in the world (UWTriggerSystem.CastSpellFromThing).
		/// </summary>
		public static bool CastSpellTrap(UWObject pOTrap, int piTileX, int piTileY, int piMajorClass, int piMinorClass,
			IUWTrapHost pIHost)
		{
			IUWWorld lIWorld = pIHost.World;

			if (pOTrap == null || lIWorld == null)
				return false;

			switch (RouteOf(piMajorClass, lIWorld.Session.Game.Traps))
			{
				case SpellTrapRoute.Cutscene:
					// False when no cutscene player is there to show it.
					return lIWorld.Presentation.PlayCutscene(piMinorClass);

				case SpellTrapRoute.Missile:
					return LaunchFromTrap(pOTrap, piTileX, piTileY,
						lIWorld.Session.Game.Magic.GetProjectileId(UWRunicMagic.GetEffectMinor(piMinorClass)), pIHost);

				case SpellTrapRoute.OnPlayer:
					return pIHost.CastOnPlayer(piMajorClass, piMinorClass);

				default:
					UWSpot lOSpot = new UWSpot(new UWTilePos(piTileX, piTileY), pOTrap.XPos, pOTrap.YPos, pOTrap.ZPos);
					IUWSpellHost lIHost = new UWCreatureSpellHost(lIWorld, UWCastContext.Creature(0, lOSpot, (pOTrap.Heading & 7) << 5),
						piProjectile => LaunchFromTrap(pOTrap, piTileX, piTileY, piProjectile, pIHost));

					return UWSpellCasting.ApplyEffect(new UWRunicMagic.Spell(-1, piMajorClass, piMinorClass, 0), true, lIHost);
			}
		}

		/// <summary>release_missile from a trap (spell_fire for an object): the trap's spot on the target square, flat, along
		/// the trap's heading, the projectile's own damage and speed, the game's launch sound and volume; nobody's missile.
		/// Both games' (the first game's since E6d, D40).</summary>
		public static bool LaunchFromTrap(UWObject pOTrap, int piTileX, int piTileY, int piProjectile, IUWTrapHost pIHost)
		{
			IUWWorld lIWorld = pIHost.World;
			DataImport lOData = lIWorld != null ? lIWorld.Data : null;

			if (piProjectile < 0 || lOData == null || lOData.ObjectProperties == null)
				return false;

			IUWCombatVariant lICombat = lIWorld.Session.Game.Combat;
			int liSound = lICombat.SpellMissileLaunchSound(piProjectile);

			return pIHost.LaunchMissile(pOTrap, new UWTrapLaunch(piProjectile, piTileX, piTileY, pOTrap.XPos & 7, pOTrap.YPos & 7,
				pOTrap.ZPos, UWTrapRules.SpellTrapMissileHeading(pOTrap), 0, lOData.ObjectProperties.GetRangedSpeed(piProjectile),
				lOData.ObjectProperties.GetRangedDamage(piProjectile),
				UWRunicMagic.GetProjectileDamageType(piProjectile, lOData.ObjectProperties), UWRunicMagic.GetProjectileImpactId(piProjectile),
				liSound, lICombat.MissileLaunchVolume(liSound, piProjectile)));
		}

		// ------------------------------------------------- The crystal ball

		/// <summary>
		/// crystal_ball (uw1 game/PLAYER.C:448, uw2 :463): the view goes to the trap's spot on the square, facing its heading,
		/// lit at 6, until a key; the second game first returns when the player's Search is 45 ("why 45 in search stops it
		/// is not known" - Reveal's look trigger; IUWTrapVariant.CrystalBallBlindSearch). BOTH games run their status pass
		/// when it ends (FixPlayerEquips after cameras_fade; E9b, candidate 5 - the second game's had none until then): the
		/// player's own light back, a worn curse strikes.
		/// </summary>
		public static bool CrystalBall(UWObject pOTrap, int piTileX, int piTileY, IUWTrapHost pIHost)
		{
			IUWWorld lIWorld = pIHost.World;

			if (pOTrap == null || lIWorld == null)
				return false;

			UWGameSession lOSession = lIWorld.Session;
			int liBlind = lOSession.Game.Traps.CrystalBallBlindSearch;
			UWPlayerVitals lOVitals = lIWorld.Player != null ? lIWorld.Player.Vitals : null;

			if (liBlind >= 0 && lOVitals != null && lOVitals.GetSkill(UWPlayerData.Skill.Search) == liBlind)
			{
				UWTrapLog.Detail = "-> Search " + liBlind + " (Reveal): no vision";

				return true;
			}

			return pIHost.ShowVision(pOTrap, piTileX, piTileY, () => lOSession.PlayerState.Host?.RequestStatusPass());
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

		public UWTrapLaunch(int piItemId, int piTileX, int piTileY, int piXPos, int piYPos, int piZPos, int piHeading, int piPitch,
			int piSpeedByte, int piBaseDamage, int piDamageType, int piImpactId, int piSound, int piVolume)
		{
			ItemId = piItemId;
			TileX = piTileX;
			TileY = piTileY;
			XPos = piXPos;
			YPos = piYPos;
			ZPos = piZPos;
			Heading = piHeading;
			Pitch = piPitch;
			SpeedByte = piSpeedByte;
			BaseDamage = piBaseDamage;
			DamageType = piDamageType;
			ImpactId = piImpactId;
			Sound = piSound;
			Volume = piVolume;
		}
	}
}

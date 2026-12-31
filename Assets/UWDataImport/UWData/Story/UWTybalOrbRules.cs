#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// TYBAL'S ORB and what hangs on it.
    ///
    /// THE BIT: PLAYER.DAT 0x60 bit 5, set when the orb rock breaks the orb (see
    /// UseOrbRock), cleared for a new character.
    ///
    /// THE LAIR DRAINS MANA while the orb stands (LevelChangeEvents_ovr140_906, the level 7
    /// branch):
    ///   entering level 7: the maximum mana goes into PLAYER.DAT 0xB0, maximum and current
    ///   mana become 0 - no spell can be cast down there;
    ///   leaving level 7: the maximum comes back from 0xB0, the current mana is a QUARTER of it
    ///   (ovr140_9AD, sar 2; the original does not fill it up);
    ///   breaking the orb: the bit is set and the maximum AND the current mana come back from
    ///   0xB0, and Tybal loses half his hit points for good (TybalWhoAmI).
    /// Once the orb is broken none of this happens.
    ///
    /// THE MAGES OF THE LAIR (kind 0x13), while the orb stands and they are on level 7:
    /// stand-off 1 and no spells (the goal 5 attack and the two magic routines check the level,
    /// the bit and the kind) - the brain asks OrbStands through ICritterHost.TybalOrbStands.
    /// NOT TYBAL: he is kind 0x19 and casts with the orb whole, in the original as in ours.
    ///
    /// THE ORB IS BROKEN BY THROWING the orb rock at it - the collision uses the
    /// thrown object on what it hits (UWCommonObjectProperties.UsedWhenThrown); from the hand
    /// the rock asks for a target the same way.
    /// </summary>
    public sealed class UWTybalOrbRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TybalOrbRules).</summary>
        public UWTybalOrbRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Tybal's whoami. Breaking the orb runs over every creature of the level with this
        /// number (RunFunctionOnWhoAmIList_seg038_3307_D4E): hit points halved plus one
        /// (WeakenedHitPoints) and word 0x0D bit 9, no healing on leaving the level
        /// (UWNpc.NoLevelExitHealing) - he stays weak.</summary>
        public const int TybalWhoAmI = 231;

        public static int WeakenedHitPoints(int hitPoints)
        {
            return (hitPoints / 2) + 1;
        }

        /// <summary>Tybal's lair, level 7 - zero-based, as the port counts levels.</summary>
        public const int LairLevelIndex = UWLevelIds.Lair;

        /// <summary>
        /// WHERE A NEW MAXIMUM MANA GOES (ovr143_95). After a level-up and a skill gain UW.EXE recomputes the
        /// maximum, ((Mana + 1) * intelligence) >> 3, and writes it into PLAYER.DAT 0xB0, the
        /// backup, when the dungeon level is 7 - otherwise into the maximum. So on level 7 a mantra
        /// for Mana leaves the flask at "0 of 0" in the original. Leaving the lair
        /// or breaking the orb then hands it out.
        ///
        /// UW.EXE tests the level only, not the orb's bit: with the orb broken a gain on level 7
        /// would vanish into the backup until the next recomputation elsewhere. Ours keeps it
        /// aside only while the orb stands - a deliberate deviation.
        /// A DEVIATION SWITCH
        /// (deviations.orbManaAsideOnlyWhileOrbStands, ManaAsideOnlyWhileOrbStands): off, the level
        /// alone decides, as UW.EXE does.
        /// </summary>
        public bool KeepsMaxManaAside(int levelIndex)
        {
            return _session.Rules.Deviations.OrbManaAsideOnlyWhileOrbStands
                ? OrbStands(levelIndex)
                : levelIndex == _session.Rules.Levels.Lair;
        }

        /// <summary>Our deviation is on by default (the rule set's
        /// deviations.orbManaAsideOnlyWhileOrbStands).</summary>
        public const bool ManaAsideOnlyWhileOrbStands = true;

        /// <summary>Does the orb still stand, and is this its level? For Tybal's rule.</summary>
        public bool OrbStands(int levelIndex)
        {
            return levelIndex == _session.Rules.Levels.Lair && !_session.Story.OrbDestroyed;
        }

        /// <summary>
        /// A real level change (not a jump within a level, not loading a save): leaving the lair
        /// gives the mana back, entering it takes it. Both only while the orb stands.
        /// </summary>
        public void OnLevelChange(UWPlayerVitals? vitals, int fromIndex, int toIndex)
        {
            if (vitals == null || _session.Story.OrbDestroyed || fromIndex == toIndex)
                return;

            int lair = _session.Rules.Levels.Lair;

            if (fromIndex == lair)
                vitals.SetMana(_session.Story.OrbManaBackup, ManaOnLeavingLair(_session.Story.OrbManaBackup));

            if (toIndex == lair)
            {
                _session.Story.OrbManaBackup = vitals.MaxMana;
                vitals.SetMana(0, 0);
            }
        }

        /// <summary>The current mana on leaving the lair: a quarter of the maximum given back
        /// (LevelChangeEvents_ovr140_906, label 9AD).</summary>
        public static int ManaOnLeavingLair(int maximum)
        {
            return maximum >> 2;
        }

        /// <summary>The orb is broken: the bit, and the mana back from the backup, maximum AND current
        /// (the orb routine writes 0xB0 into both).
        /// Tybal is weakened by the host, see WeakenedHitPoints.</summary>
        public void OnOrbDestroyed(UWPlayerVitals vitals)
        {
            if (_session.Story.OrbDestroyed)
                return;

            _session.Story.OrbDestroyed = true;

            vitals.SetMana(_session.Story.OrbManaBackup, _session.Story.OrbManaBackup);
        }

        // ------------------------------------------------- Breaking the orb

        /// <summary>String block 1: "The orb is destroyed!"</summary>
        private const int OrbDestroyedMessage = 134;

        /// <summary>The class-7 picture the smashed orb leaves: offset 4 with a duration of 5
        /// (TybalsOrb_seg040_A12 pushes 4 and 5 into SpawnClass7Object).</summary>
        public const int OrbEffectObjectId = 0x1C0 + 4;

        private static bool IsOrb(UWObject target)
        {
            return target.ID == UWObjectMechanics.TyballOrbObjectId;
        }

        /// <summary>How long the orb's picture stays where it stood (as long as a splash's, UWEffectPictures).</summary>
        public const float OrbEffectSeconds = 0.6f;

        /// <summary>
        /// The orb rock from the hand on a thing in the world (TybalsOrb_seg040_A12). On the orb it breaks, leaves its picture
        /// where it stood (BreakOrb), the rock leaves the inventory, and the line is "The orb is destroyed!"; on anything else
        /// only "It seems to have no effect." - the rock survives that.
        /// </summary>
        public void UseOrbRock(IUWWorld world, UWObject target, UWObject rock, UWInventoryModel? inventory)
        {
            if (!IsOrb(target))
            {
                _session.Presentation.AddGeneralMessage(UWStringIds.NoEffectMessage);

                return;
            }

            BreakOrb(world, target);

            if (inventory != null)
                inventory.RemoveItem(rock);

            _session.Presentation.AddGeneralMessage(OrbDestroyedMessage);
        }

        /// <summary>
        /// The orb rock THROWN at Tybal's orb (the collision's object use): the same breaking as from the hand, but the rock
        /// is not used up - it lies where it fell, as in the original. A throw at anything else says
        /// nothing, and neither does one after the orb is gone.
        /// </summary>
        public void SmashOrb(IUWWorld world, UWObject orb)
        {
            if (!IsOrb(orb) || _session.Story.OrbDestroyed)
                return;

            BreakOrb(world, orb);
            _session.Presentation.AddGeneralMessage(OrbDestroyedMessage);
        }

        /// <summary>
        /// The orb goes, its picture stays for a moment where it stood (its own spot), the bit and the mana follow
        /// (OnOrbDestroyed with the world's player's vitals), and every Tybal on the level - the session's creature actors -
        /// loses half his strength for good (WeakenByBrokenOrb). ONCE ONLY: a thrown rock sweeps the orb again in the next
        /// frames, and without the guard Tybal would be halved repeatedly. False when the orb was already broken.
        /// </summary>
        public bool BreakOrb(IUWWorld world, UWObject orb)
        {
            if (_session.Story.OrbDestroyed || world == null)
                return false;

            UWSpot where = new UWSpot(new UWTilePos(orb.TileX, orb.TileY), orb.XPos, orb.YPos, orb.ZPos);

            world.Objects.Remove(orb);

            if (world.Presentation != null)
                world.Presentation.ShowEffect(OrbEffectObjectId, where, OrbEffectSeconds);

            UWPlayerVitals? vitals = world.Player.Vitals;

            if (vitals != null)
                OnOrbDestroyed(vitals);

            UWLevelActors? actors = world.Session != null ? world.Session.World.Actors : null;

            if (actors == null)
                return true;

            System.Collections.Generic.List<UWCreatureActor> found = new System.Collections.Generic.List<UWCreatureActor>();

            actors.FindActors(UWTileArea.WholeLevel, UWCreatureFilter.Any, found);

            for (int at = 0; at < found.Count; at++)
            {
                if (found[at].IsTybal)
                    found[at].SpellEffects.WeakenByBrokenOrb();
            }

            return true;
        }
    }
}

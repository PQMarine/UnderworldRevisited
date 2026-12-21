namespace UWDataImport.UWData
{
	/// <summary>
	/// THE STEPS OF THE MOTION RULES WHERE THE GAMES PART (Docs/UW2-PLAN.md section 4.3, phase 0
	/// step 2, 2026-10-28), from Underworld Exhumed's list of differences (docs/UW1-UW2-DIFFERENCES.md,
	/// "Movement and physics"). The numbers that differ (the turn rate's divisor, the view's swing of
	/// 0x400 or 0x600 a step, a bounced mover's upward speed) are rule set entries; what only the
	/// second game has (no fall damage in world 8, paralysis, ice and currents) comes with its variant
	/// in phase 4, and the first game's talismans in the lava stay its own.
	/// </summary>
	public interface IUWMotionVariant
	{
		/// <summary>A base speed scaled by the motion state's share (UW1: the rule set's tenths,
		/// PHYSICS.C:582; UW2: twentieths, the swimming share from the Swimming skill,
		/// PHYSICS.C:748-760).</summary>
		int ScaleSpeed(UWRulesMotion.SpeedRules pORules, int piBase, int piState, int piSwimmingSkill);

		/// <summary>The turn rate in a motion state (UW1: the rule set's turn step as it is; UW2: the
		/// state's twentieths below levitation, PHYSICS.C:767; UW2 plan phase 2 step 4).</summary>
		int ScaleTurn(int piTurnStep, int piState);

		/// <summary>How far the view swings towards the motion a step while sliding (UW1 0x400,
		/// PHYSICS.C:411; UW2 0x600, PHYSICS.C:591).</summary>
		int FacingFollow { get; }

		/// <summary>Whether a fall hurts on this 1-based level (UW1: always; UW2: not on 65 to 72,
		/// PHYSICS.C:604).</summary>
		bool FallHurts(int piLevel);

		/// <summary>Whether the ground state rules of the second game run: ice blends the motion, a
		/// current pushes the swimmer (UW2 plan phase 2 step 4, part C; PHYSICS.C:399-470, :561, :578).</summary>
		bool IceAndCurrents { get; }

		/// <summary>Whether the lava spares the player this time (UW1: with the dragon skin boots
		/// on, PLAYMOVE.C:505; UW2: never, PLAYMOVE.C:520).</summary>
		bool LavaSpares(bool pbDragonSkinBoots);

		/// <summary>The damage a moving object's impact does to itself, 0 for none (UW1: above 0x100,
		/// the impact's high byte, OBJPHYS.C:305; UW2: above 0x180, a creature a quarter, an object
		/// of fewer than 0x20 hit points four times, OBJPHYS.C:299-305).</summary>
		int ImpactDamage(int piImpact, bool pbCreature, int piHitPoints);

		/// <summary>Whether a thing's hit points are written back after its impact, so an impact that does
		/// not destroy it leaves no wear (UW1: yes, OBJPHYS.C:316-319; UW2: no, the wear stays and adds up
		/// from throw to throw, OBJPHYS.C:295-312 - how a potion thrown at a wall again and again breaks
		/// in the second game, UWObjectDamageRules.DebrisLosesSpellApplied).</summary>
		bool ImpactWearUndone { get; }

		/// <summary>Whether a fall onto the floor with these terrain bits (the collision's low byte) stops the
		/// mover dead as in water (do_zbounce; UW1: bit 0 set, MOTION.C:505; UW2: the low two bits exactly 1,
		/// MOTION.C:514 - its ice, 3, bounces).</summary>
		bool LandsInWater(int piFlags);

		/// <summary>Whether an object put down in water splashes (obj_deal; UW1: no, OBJPHYS.C:562; UW2: put_effect(obj, 6,
		/// 3) before do_filanium, OBJPHYS.C:556). A thrown one splashes in both (mob_to_static).</summary>
		bool PutDownSplashes { get; }

		/// <summary>Whether a thing lying on ice stays where it lies (obj_deal; UW1: no ice case, OBJPHYS.C:560-570;
		/// UW2: "(hits0 &amp; 7) == 7" does nothing, OBJPHYS.C:565). On ice the centre's floor bit is 8 &lt;&lt; 3, not 8, so
		/// without the case the ground test finds no floor and sets the thing moving again (per user 2026-11-21: a
		/// note thrown in the ice caves never came to rest and kept making its landing sound).</summary>
		bool IceHoldsPlacedObjects { get; }

		/// <summary>Whether nothing comes to rest in the Void level (UWRulesLevels.Void): UW1's obj_deal frees it there
		/// (PlayerLevel == LEVEL_VOID, uw1 motion/OBJPHYS.C:455); UW2 has no such case (OBJPHYS.C:446-450). GitHub issue 41,
		/// 2026-11-26: the second game took the first game's rule, so a thing thrown on its level 9 (the Prison Tower)
		/// vanished.</summary>
		bool NothingRestsInVoid { get; }

		/// <summary>Whether the teleport blink holds the player where the trigger stopped him, no movement frame between
		/// (UW2's new_player_pos fades, moves, fades in; per user 2026-11-22, level 3 50/27); UW1 false (twins Z1, 2026-12-16,
		/// a game test in UWSessionMovement.Step until then).</summary>
		bool BlinkHoldsMovement { get; }

		/// <summary>Whether a mobile thing of this item strikes a mobile again after it struck one (do_objhit's b15 bit 7: two
		/// mobile non-creatures that met pass through each other from then on). UW1: never (uw1 motion/OBJPHYS.C:173);
		/// UW2: the fireball 0x1D and the resilient sphere 0x13F are exempt (uw2 OBJPHYS.C:165-167). Per user 2026-11-26,
		/// UW2 level 67 at 15/15: the fireball bouncing to and fro over the bridge struck the player once and then passed
		/// through him on every pass; in the original it strikes him each time.</summary>
		bool StrikesMobilesAgain(int piItemId);

		/// <summary>The sound of a fall into water by the mover's mass (do_zbounce; UW1: 5 at (mass - 600) / 50,
		/// MOTION.C:509; UW2: 0x18 under 20, 0x19 under 100, else 5, all at 0, MOTION.C:518-526).</summary>
		int WaterLandingSound(int piMass, out int piVolume);
	}
}

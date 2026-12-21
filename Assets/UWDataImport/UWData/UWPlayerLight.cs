using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER'S LIGHT (cleanup plan 2 phase E step E2a, 2026-12-04): what the player sees by. In the original it
	/// is the one quantity the whole scene is lit from (SHADES.DAT by the distance), and what the rules measure sight
	/// in - the rows the automap's exploration reaches, the second game's view distance.
	///
	/// THE ONE HOME of the player's brightness (UWLighting.fBrightness until this step): level 6 while Roaming Sight
	/// is active or a crystal ball shows its vision (set_light(6) in FixPlayerEquips and crystal_ball), otherwise the
	/// LARGER of the carried and the cast brightness - the original does not add them ("if (lightlevel &lt;
	/// minorclass) lightlevel = minorclass") - and never below the second game's minimum of the place where that
	/// counts (set_light(max(light_act, loc_lght)), uw2 game/PLAYDATA.C:413-416).
	///
	/// Owned by the session's player (UWSessionPlayer.Light). WHAT THE PLAYER'S STATUS MAKES OF IT is the session's
	/// player's to write (phase E step E3g, 2026-12-05): the cast or worn light from every status refresh
	/// (UWArmourProtection.Status.Brightness, the status pass's brightest of class 0) and Roaming Sight from the active
	/// spells - both games, where each game's component wrote them through UWLighting before. The Unity side's
	/// UWLighting writes what only it knows - the carried source, the place's minimum, the crystal ball's visions, the
	/// debug's brightness -, hears Changed for the status's part and draws the scene's light from it.
	/// </summary>
	public sealed class UWPlayerLight
	{
		/// <summary>The object id of the carried light source that burns (the lit number: lantern 148, torch 149,
		/// candle 150), 0 without one.</summary>
		public int CarriedLightObjectId;

		/// <summary>The carried source as the inventory last told it - its id, where it burns and the handedness - for the
		/// picture's side of the body (cleanup plan 2, G-f2: UWLighting kept it until then).</summary>
		public UWInventoryModel.CarriedLight Carried { get; private set; }

		/// <summary>
		/// THE CARRIED LIGHT FROM THE SESSION'S INVENTORY (G-f2; the inventory's CarriedLightChanged went to UWLighting until
		/// then): the id and the place, told (Changed) so the picture follows.
		/// </summary>
		public void TakeCarried(UWInventoryModel.CarriedLight pOLight)
		{
			CarriedLightObjectId = pOLight.ObjectId;
			Carried = pOLight;
			Changed?.Invoke();
		}

		/// <summary>OBJECTS.DAT's light sources, for the carried one's brightness; null before the data is there.</summary>
		public UWObjectProperties ObjectProperties;

		/// <summary>Brightness of the carried light source, 0 to 4; 0 without the data.</summary>
		public int CarriedBrightness => ObjectProperties != null ? ObjectProperties.GetLightBrightness(CarriedLightObjectId) : 0;

		/// <summary>Brightness of an active light spell or a worn light enchantment, 0 to 5 (the status pass's brightest
		/// of class 0). Written by the session's player from the status; a change is told (Changed).</summary>
		public int MagicBrightness
		{
			get => miMagicBrightness;
			set
			{
				if (miMagicBrightness == value)
					return;

				miMagicBrightness = value;
				Changed?.Invoke();
			}
		}

		private int miMagicBrightness;

		/// <summary>What the status or the inventory makes of the light changed (MagicBrightness, RoamingSight, TakeCarried):
		/// the picture is set up anew. The other members are written by the picture's own component, which sets itself up
		/// then.</summary>
		public event Action Changed;

		/// <summary>The second game's minimum light where the view is (UWDarknessUw2.TileMinimum, DL.DAT); none in
		/// the first game.</summary>
		public int LevelMinimum = UWDarknessUw2.NoMinimum;

		/// <summary>Roaming Sight is among the active spells (the original's WizEye). Written by the session's player from
		/// the vitals' active spells; a change is told (Changed).</summary>
		public bool RoamingSight
		{
			get => mbRoamingSight;
			set
			{
				if (mbRoamingSight == value)
					return;

				mbRoamingSight = value;
				Changed?.Invoke();
			}
		}

		private bool mbRoamingSight;

		/// <summary>How many crystal ball visions are showing (hack trap 2).</summary>
		public int CrystalBallViews;

		/// <summary>The debug's full brightness (key B): the highest level whatever is carried. It counts for the
		/// rules' level too, as it did in UWLighting.GameLightLevel.</summary>
		public bool FullBrightness;

		/// <summary>The brightness before the cap. pbMinimumCounts false leaves the place's minimum out - for a
		/// picture that draws it as ambient light instead (Remastered).</summary>
		public int Brightness(bool pbMinimumCounts)
		{
			int liMinimum = pbMinimumCounts ? LevelMinimum : 0;

			// WizEye's 6 is compared with the level's minimum like any light (uw2 game/PLAYDATA.C:413-416).
			if (RoamingSight || CrystalBallViews > 0)
				return Math.Max(UWMiscSpellRules.RemoteViewLightLevel, liMinimum);

			return Math.Max(Math.Max(CarriedBrightness, MagicBrightness), liMinimum);
		}

		/// <summary>The light level, capped to the eight entries of SHADES.DAT.</summary>
		public int Level(bool pbMinimumCounts)
		{
			if (FullBrightness)
				return UWShades.EntryCount - 1;

			return Math.Min(Math.Max(Brightness(pbMinimumCounts), 0), UWShades.EntryCount - 1);
		}

		/// <summary>THE LIGHT LEVEL OF THE RULES: the place's minimum always counts, in every render mode (until
		/// 2026-11-26 the rules read the picture's level, so the render mode changed what the player explored;
		/// cleanup plan 2, section 2 item 1).</summary>
		public int RuleLevel => Level(true);
	}
}

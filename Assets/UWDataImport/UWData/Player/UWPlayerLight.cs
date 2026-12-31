#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER'S LIGHT: what the player sees by. In the original it
    /// is the one quantity the whole scene is lit from (SHADES.DAT by the distance), and what the rules measure sight
    /// in - the rows the automap's exploration reaches, the second game's view distance.
    ///
    /// THE ONE HOME of the player's brightness: level 6 while Roaming Sight
    /// is active or a crystal ball shows its vision (set_light(6) in FixPlayerEquips and crystal_ball), otherwise the
    /// LARGER of the carried and the cast brightness - the original does not add them ("if (lightlevel &lt;
    /// minorclass) lightlevel = minorclass") - and never below the second game's minimum of the place where that
    /// counts (set_light(max(light_act, loc_lght)), uw2 game/PLAYDATA.C:413-416).
    ///
    /// Owned by the session's player (UWSessionPlayer.Light). WHAT THE PLAYER'S STATUS MAKES OF IT is the session's
    /// player's to write: the cast or worn light from every status refresh
    /// (UWArmourProtection.Status.Brightness, the status pass's brightest of class 0) and Roaming Sight from the active
    /// spells - both games. The Unity side's
    /// UWLighting writes what only it knows - the carried source, the place's minimum, the crystal ball's visions, the
    /// debug's brightness -, hears Changed for the status's part and draws the scene's light from it.
    /// </summary>
    public sealed class UWPlayerLight
    {
        /// <summary>The object id of the carried light source that burns (the lit number: lantern 148, torch 149,
        /// candle 150), 0 without one.</summary>
        public int CarriedLightObjectId;

        /// <summary>The carried source as the inventory last told it - its id, where it burns and the handedness - for the
        /// picture's side of the body.</summary>
        public UWInventoryModel.CarriedLight Carried { get; private set; }

        /// <summary>
        /// THE CARRIED LIGHT FROM THE SESSION'S INVENTORY: the id and the place, told (Changed) so the picture follows.
        /// </summary>
        public void TakeCarried(UWInventoryModel.CarriedLight light)
        {
            CarriedLightObjectId = light.ObjectId;
            Carried = light;
            Changed?.Invoke();
        }

        /// <summary>OBJECTS.DAT's light sources, for the carried one's brightness; null before the data is there.</summary>
        public UWObjectProperties? ObjectProperties;

        /// <summary>Brightness of the carried light source, 0 to 4; 0 without the data.</summary>
        public int CarriedBrightness => ObjectProperties != null ? ObjectProperties.GetLightBrightness(CarriedLightObjectId) : 0;

        /// <summary>Brightness of an active light spell or a worn light enchantment, 0 to 5 (the status pass's brightest
        /// of class 0). Written by the session's player from the status; a change is told (Changed).</summary>
        public int MagicBrightness
        {
            get => _magicBrightness;
            set
            {
                if (_magicBrightness == value)
                    return;

                _magicBrightness = value;
                Changed?.Invoke();
            }
        }

        private int _magicBrightness;

        /// <summary>What the status or the inventory makes of the light changed (MagicBrightness, RoamingSight, TakeCarried):
        /// the picture is set up anew. The other members are written by the picture's own component, which sets itself up
        /// then.</summary>
        public event Action? Changed;

        /// <summary>The second game's minimum light where the view is (UWDarknessUw2.TileMinimum, DL.DAT); none in
        /// the first game.</summary>
        public int LevelMinimum = UWDarknessUw2.NoMinimum;

        /// <summary>Roaming Sight is among the active spells (the original's WizEye). Written by the session's player from
        /// the vitals' active spells; a change is told (Changed).</summary>
        public bool RoamingSight
        {
            get => _roamingSight;
            set
            {
                if (_roamingSight == value)
                    return;

                _roamingSight = value;
                Changed?.Invoke();
            }
        }

        private bool _roamingSight;

        /// <summary>How many crystal ball visions are showing (hack trap 2).</summary>
        public int CrystalBallViews;

        /// <summary>The debug's full brightness (key B): the highest level whatever is carried. It counts for the
        /// rules' level too (RuleLevel).</summary>
        public bool FullBrightness;

        /// <summary>The brightness before the cap. minimumCounts false leaves the place's minimum out - for a
        /// picture that draws it as ambient light instead (Remastered).</summary>
        public int Brightness(bool minimumCounts)
        {
            int minimum = minimumCounts ? LevelMinimum : 0;

            // WizEye's 6 is compared with the level's minimum like any light (uw2 game/PLAYDATA.C:413-416).
            if (RoamingSight || CrystalBallViews > 0)
                return Math.Max(UWMiscSpellRules.RemoteViewLightLevel, minimum);

            return Math.Max(Math.Max(CarriedBrightness, MagicBrightness), minimum);
        }

        /// <summary>The light level, capped to the eight entries of SHADES.DAT.</summary>
        public int Level(bool minimumCounts)
        {
            if (FullBrightness)
                return UWShades.EntryCount - 1;

            return Math.Min(Math.Max(Brightness(minimumCounts), 0), UWShades.EntryCount - 1);
        }

        /// <summary>THE LIGHT LEVEL OF THE RULES: the place's minimum always counts, in every render mode, so the
        /// render mode does not change what the player explores.</summary>
        public int RuleLevel => Level(true);
    }
}

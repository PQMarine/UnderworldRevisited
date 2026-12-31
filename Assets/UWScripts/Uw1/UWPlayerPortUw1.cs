using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The first game's port of the player on the screen (IUWPlayerPort): the flasks, the music of a hit and a kill, the shake's
    /// drawer, Roaming Sight's view and the maze navigation. The scene's UWCharacter is looked up at the call; without one (the
    /// main menu, between two scenes) nothing is shown.
    /// </summary>
    public sealed class UWPlayerPortUw1 : IUWPlayerPort
    {
        private readonly UWSceneObjects _scene;

        public UWPlayerPortUw1(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>Before the flask pictures are handed over (UWCharacter.Init) there is nothing to draw yet.</summary>
        public void ShowVitals()
        {
            if (_scene.Character != null)
                _scene.Character.Flasks.Refresh();
        }

        /// <summary>The combat music hears of a creature's blow or missile, or of his own missile (UWMusic, hit or not;
        /// UWDamageMusic). The killing blow changes no music (uw1 critter/AI.C:1490-1495).</summary>
        public void TellMusicPlayerDamaged(int hitPoints, int maxHitPoints, bool ownMissile)
        {
            _scene.Audio.MusicUw1?.PlayerDamaged(hitPoints, maxHitPoints, ownMissile);
        }

        /// <summary>The camera's drawer of the session's shake is made, a blow's level stamped for the debug overlay.</summary>
        public void ShowShake(int combatLevel)
        {
            if (combatLevel >= 0 && _scene.Character != null)
                _scene.Character.StampShake(combatLevel);

            UWScreenShake.Ensure(_scene);
        }

        /// <summary>A dragon nods and the victory fanfare plays for every creature, with or without a reward (uw1
        /// combat/COMBAT.C:836 player_killed_a sets MUSIC_VICTORY before the experience is worked out; the second game always
        /// plays it).</summary>
        public void ShowKill(bool rewarded)
        {
            UWHudDragons.Request(UWHudDragons.NodAnimation);
            _scene.Audio.MusicUw1?.Request(UWMusicSelector.FanfareTheme);
        }

        /// <summary>Roaming Sight's view. SPEED does not make the player walk faster -
        /// UWPlayerPolicyUw1.OnActiveSpellsChanged.</summary>
        public void ShowSpells(bool roamingSight)
        {
            if (_scene.Character != null)
                _scene.Character.ShowRoamingSight(roamingSight);
        }

        /// <summary>The maze navigation recolours the level's geometry. (The light is the session's player's, which hears the
        /// host itself; the motion's abilities are read from the status by the movement's step.) Not delivered while the level's
        /// picture is not there yet: the status is stale until it is.</summary>
        public bool ShowStatus(UWArmourProtection.Status status)
        {
            if (_scene.Character == null)
                return true;

            UWLevelPicture picture = _scene.LevelPicture;

            if (picture == null)
                return false;

            if (_scene.Session.World.WantMazeNavigation(status.HasMazeNavigation))
                picture.RebuildGeometry();

            return true;
        }
    }
}

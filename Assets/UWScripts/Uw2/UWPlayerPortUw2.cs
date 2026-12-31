using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>The second game's port of the player on the screen (IUWPlayerPort): the music of a hit and a kill, the shake's
    /// drawer, Roaming Sight's view (UWVitalsUw2) and the rune icons.</summary>
    public sealed class UWPlayerPortUw2 : IUWPlayerPort
    {
        private readonly UWSceneObjects _scene;

        private UWSceneUw2 Uw2 => _scene.Uw2;

        public UWPlayerPortUw2(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The flasks read the record, which the host writes.</summary>
        public void ShowVitals()
        {
        }

        /// <summary>The danger or combat theme - not when it killed him (crit_die returns first, AI.C:1505).</summary>
        public void TellMusicPlayerDamaged(int hitPoints, int maxHitPoints, bool ownMissile)
        {
            _scene.Audio.MusicUw2?.PlayerDamaged(hitPoints, maxHitPoints, false);
        }

        /// <summary>The camera's drawer of the session's shake.</summary>
        public void ShowShake(int combatLevel)
        {
            UWScreenShake.Ensure(_scene);
        }

        /// <summary>player_killed_a: the victory theme for every creature the player kills, reward or not.</summary>
        public void ShowKill(bool rewarded)
        {
            _scene.Audio.MusicUw2?.Request(UWMusicSelectorUw2.VictoryTheme);
        }

        /// <summary>The view follows the effect, as in the first game - every ending (its time, its icon, the night,
        /// a load) comes through here - and the rune icons follow.</summary>
        public void ShowSpells(bool roamingSight)
        {
            if (Uw2.Vitals != null)
                Uw2.Vitals.ShowRoamingSight(roamingSight);

            if (Uw2.Screen != null)
                Uw2.Screen.Hud.Runes.Show();
        }

        /// <summary>The motion spells (Leap, Slow Fall, Levitate, Water Walk, Fly, Bouncing) are read from the status by the
        /// movement's step, the light by the session's player: nothing of the status is shown here.</summary>
        public bool ShowStatus(UWArmourProtection.Status status)
        {
            return true;
        }
    }
}

#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE PLAYER ON THE SCREEN: the pictures and sounds the core's player policies (UWPlayerPolicyUw1,
    /// UWPlayerPolicyUw2) hand on, one per game's front end. The rules themselves - the record writes, the clock, the ticks,
    /// the shake's rounds, the lore reset, the wear, the schedules - are the core's; the flash and the lines go through the
    /// session's presentation.
    ///
    /// Without a port nothing is shown (the self-check); in the first moments of a scene, before its components are there,
    /// the port shows nothing either.
    /// </summary>
    public interface IUWPlayerPort
    {
        /// <summary>Health, mana or poison changed (the first game's flasks; the second game's read the record).</summary>
        void ShowVitals();

        /// <summary>The combat music hears of damage to the player that did not kill him.</summary>
        void TellMusicPlayerDamaged(int hitPoints, int maxHitPoints, bool ownMissile);

        /// <summary>A shake began on the session's rounds (UWSessionPlayer.Shake): the camera's drawer is made if it is not
        /// there. combatLevel is the blow's level (0 to 3), -1 for the tremor channel.</summary>
        void ShowShake(int combatLevel);

        /// <summary>The player killed a creature (the fanfare, the first game's dragons).</summary>
        void ShowKill(bool rewarded);

        /// <summary>The active spells changed: the detached view of Roaming Sight and what shows the spells.</summary>
        void ShowSpells(bool roamingSight);

        /// <summary>The status was made anew (the first game's crown of maze navigation recolours the level). False when
        /// it could not be delivered yet: the status is marked stale and made anew next frame.</summary>
        bool ShowStatus(UWArmourProtection.Status status);
    }
}

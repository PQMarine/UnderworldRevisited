#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SPECIAL WEAPONS' POWERS (player_attack, UnderworldExhumed uw2 combat/COMBAT.C:790): after a
    /// hit that fires (UWCombatVariantUw2.PowerFires). Powers 1 to 4 need a creature (IsMobElem; tx is its square): 1 heals
    /// the player by the damage done (only with tx > 0), 2 sp_ward_undead, 3 a fireball on its square (tx > 0), 4 sp_hold -
    /// the spells with the player as caster. 5 and 6 on a door: the Open spell's pick, then OpenDoor. The first game has no
    /// special weapons, so none fires there.
    /// </summary>
    public sealed class UWWeaponPowersUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The powers of one game session (UWGameSession.WeaponPowersUw2).</summary>
        public UWWeaponPowersUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The power of the blow that hit: its weapon's, on what it struck.</summary>
        public void Fire(UWStrikeResult result)
        {
            UWObject? target = result.Target;
            UWLevel? level = _session.World.CurrentLevel;

            if (target == null || level == null)
                return;

            int power = result.WeaponPower;
            bool creature = result.Actor != null;
            bool onMap = target.TileX > 0;
            UWCombatLog? log = _session.CombatLog.Recording;
            UWCombatParty party = log == null ? UWCombatParty.None
                : result.Actor != null ? log.PartyOf(result.Actor) : log.ThingParty(target.ID);

            switch (power)
            {
                case UWCombatVariantUw2.HealPower:
                    UWPlayerVitals? vitals = _session.PlayerState.Vitals;

                    if (creature && onMap && vitals != null)
                    {
                        int before = vitals.CurrentHP;

                        vitals.Heal(result.Damage);
                        log?.WeaponPower(power, party, vitals.CurrentHP - before);
                    }

                    break;

                case UWCombatVariantUw2.WardUndeadPower:
                case UWCombatVariantUw2.HoldPower:
                    UWPlayerCaster? caster = creature ? _session.Casting.Caster : null;

                    if (caster != null && _session.TargetSpellRulesUw2.Cast(power == UWCombatVariantUw2.HoldPower
                        ? UWTargetSpellRulesUw2.Paralyze : UWTargetSpellRulesUw2.SmiteUndead, target, caster))
                        log?.WeaponPower(power, party);

                    break;

                case UWCombatVariantUw2.FireballPower:
                    if (creature && onMap)
                    {
                        log?.WeaponPower(power, party);
                        _session.AreaSpellRulesUw2.WeaponFireball(_session.World.OwnWorld, level.GetTile(target.TileX, target.TileY));
                    }

                    break;

                case UWCombatVariantUw2.OpenDoorPower:
                case UWCombatVariantUw2.EveryHitPower:
                    UWLevelDoor? door = _session.World.Doors.Find(target);

                    if (door == null)
                        break;

                    _session.ObjectSpellCastUw2.OpenByWeapon(target);
                    door.Open(UWTrapRules.Setter.Player);
                    log?.WeaponPower(power, party);

                    break;
            }
        }
    }
}

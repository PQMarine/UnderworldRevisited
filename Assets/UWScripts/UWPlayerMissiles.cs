using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

/// <summary>
/// THE PLAYER'S RANGED COMBAT (cleanup step 5.14, 2026-10-22: out of Interaction, which keeps the
/// public surface and forwards): bow, crossbow and sling, whose rules are the core's since cleanup
/// plan 2 phase G step G-b5 (UWPlayerRangedRules, 2026-12-18) - here the host's pieces are handed
/// in: the flights, the presentation, the lines and the aim - and the base damage of a missile
/// thrown by hand. The launcher, its ammunition and the shot on the release are the session's attack's
/// since cleanup plan 2 G-f3d-2 (UWSessionAttack); the first game's seat asks the ammunition of the
/// weapon in hand here.
/// </summary>
public sealed class UWPlayerMissiles
{
    private readonly IUWMissileHost mIHost;

    public UWPlayerMissiles(IUWMissileHost pIHost)
    {
        mIHost = pIHost;
    }

    private UWDataImport.DataImport fData()
    {
        return mIHost.GameData;
    }

    private int fMissileSkill()
    {
        return mIHost.MeleeVitals != null ? mIHost.MeleeVitals.GetSkill(UWPlayerData.Skill.Missile) : 0;
    }

    /// <summary>Which ammunition belongs to this weapon (UWPlayerRangedRules.TryGetAmmunitionId).</summary>
    public bool TryGetAmmunitionId(int piWeaponId, out int piAmmunitionId)
    {
        return UWPlayerRangedRules.TryGetAmmunitionId(fData(), piWeaponId, out piAmmunitionId);
    }

    /// <summary>
    /// The base damage of a missile the player throws BY HAND - see UWPlayerThrow.
    ///
    /// Charge 0x80 at the hit, like every missile hit (missile_thwack), where the dice are rolled
    /// since cleanup step 4.9b (2026-10-18). The Missile skill scales only ammunition
    /// (UWPlayerAttack.GetThrownMissileBaseDamage, 2026-10-12).
    /// </summary>
    public int GetThrownMissileBaseDamage(int piObjectId)
    {
        if (fData() == null || fData().ObjectProperties == null)
            return UWAttackResolution.NoMissileDamage;

        return UWPlayerAttack.GetThrownMissileBaseDamage(fData(), piObjectId, fMissileSkill());
    }

    /// <summary>The damage type of a class 1 object the player throws: -ammo of its missile
    /// table row (UWPlayerAttack.GetMissileDamageType) - 0x40 for ammunition.</summary>
    public int GetThrownMissileDamageType(int piObjectId)
    {
        return UWPlayerAttack.GetMissileDamageType(fData(), piObjectId);
    }
}

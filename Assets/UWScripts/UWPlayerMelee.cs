using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE PLAYER'S BLOW AT ITS HIT FRAME - THE SHOW (cleanup step 5.14, 2026-10-22: out of Interaction, which keeps the
/// public surface and forwards). The rules are the core's since cleanup plan 2 phase G step G-b6 (2026-12-18,
/// UWPlayerStrikeRules: the probe and the target by the level data, the hit, the wear, Altara's dagger, a result for the
/// show); until then they lived here and found the target, its body, the part and the facing through the pictures'
/// components. Here the result is shown: the miss sound, the wall's spark, the blocked and the hit sound at the struck
/// body, blood or flash at the original's height (hitz), the second splat of a bleeding critical, the eyes, the special
/// weapon's power. The pictures are UWHitFeedback's; what the release kept (charge, kind, ninth) is UWPlayerAttackState's.
/// Both games strike here (IUWMeleeHost).
/// </summary>
public sealed class UWPlayerMelee
{
    private readonly IUWMeleeHost mOHost;

    private readonly UWHitFeedback mOFeedback;

    public UWPlayerMelee(IUWMeleeHost pOHost, UWHitFeedback pOFeedback)
    {
        mOHost = pOHost;
        mOFeedback = pOFeedback;
    }

    private UWLevelLoader fLoader()
    {
        return mOHost.LevelLoader;
    }

    /// <summary>The session's core world (D152, G-f4b).</summary>
    private static IUWWorld fWorld() => UWGameSession.Current.World.LevelWorld;

    /// <summary>The blow at its hit frame: the session's attack decides (UWSessionAttack, UWPlayerStrikeRules.Strike; this
    /// class called the rule until cleanup plan 2 G-f3d-2), this shows it.</summary>
    public void Show(UWStrikeResult pOResult)
    {
        fLog(pOResult);
        fShow(pOResult);
    }

    /// <summary>A critical hit on the player wears the piece the body part picks (UWPlayerStrikeRules.WearOnCriticalHit) -
    /// called by the creature's blow.</summary>
    public void WearOnCriticalHit(int piPart)
    {
        UWLevelLoader lOLoader = fLoader();

        UWPlayerStrikeRules.WearOnCriticalHit(fWorld(), lOLoader != null ? lOLoader.LevelPlacement : null, mOHost.GameData,
            mOHost.MeleeInventory, mOHost, piPart);
    }

    private static void fLog(UWStrikeResult pOResult)
    {
        if (UnderworldRevisited.UWSettings.Instance == null || !UnderworldRevisited.UWSettings.Instance.LogAttacks)
            return;

        UWStrikeProbe lOProbe = pOResult.Probe;

        Debug.Log(string.Format("[Attack] probe at eighths {0}/{1}, z {2}, radius {3}, height {4}: {5}, target {6}, check {7}, damage {8} ({9} before armour).",
            lOProbe.At.X, lOProbe.At.Y, lOProbe.BottomZ, lOProbe.Radius + 1, lOProbe.HeightZ, pOResult.Kind,
            pOResult.Target != null ? pOResult.Target.ID : -1, pOResult.Numbers.Check, pOResult.Numbers.Damage, pOResult.Numbers.DamageBeforeArmour));
    }

    private void fShow(UWStrikeResult pOResult)
    {
        switch (pOResult.Kind)
        {
            case UWStrikeKind.Wall:
                // find_wall_coll's spark where the walk entered the wall, its sound, and the delayed picture.
                mOFeedback.ShowWallImpact(new Vector3(UWUnits.EighthsToWorldAxis(pOResult.WallX8), UWUnits.ZPosToWorld(pOResult.WallZ),
                    UWUnits.EighthsToWorldAxis(pOResult.WallY8)), pOResult.WallSound);
                break;

            case UWStrikeKind.Blocked:
            case UWStrikeKind.Hit:
                fShowAtTarget(pOResult);
                break;
        }

        // A SWING INTO THE AIR still makes the miss sound (effect 0x0A; do_miss), at a wall by the game.
        if (pOResult.MissSound)
            UWAudioService.PlayEffect(UWSoundEffectId.Miss);
    }

    /// <summary>
    /// The blocked or the hit at the struck body: the sound on the body's bounds nearest the probe's centre, then for a hit
    /// that did damage the picture at the original's height (hitz: the probe's bottom plus a sixth of the attacker's height;
    /// a creature's at the height of the part hit), a bleeding critical's second splat, the eyes of a creature, and the
    /// special weapon's power.
    /// </summary>
    private void fShowAtTarget(UWStrikeResult pOResult)
    {
        UWEntityInfo lOEntity = fEntityOf(pOResult, out UWPickTarget lOShape);
        UWStrikeProbe lOProbe = pOResult.Probe;
        UWPlayerMotion lOMotion = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Motion : null;
        float lfFeetY = lOMotion != null ? UWPlayerMovement.FeetPointOf(lOMotion).y + UWPlayerMovement.BottomAboveFeet : 0f;
        float lfBottom = lfFeetY + (lOProbe.OffsetExact * UWWorldScale.ZPosStep);
        float lfHeight = lOProbe.HeightZ * UWWorldScale.ZPosStep;
        Vector3 lOCentre = new Vector3(UWUnits.EighthsToWorldAxis(lOProbe.At.X), lfBottom + (lfHeight * 0.5f), UWUnits.EighthsToWorldAxis(lOProbe.At.Y));
        Vector3 lOPoint = lOShape != null ? lOShape.WorldBounds.ClosestPoint(lOCentre) : lOCentre;

        if (pOResult.Kind == UWStrikeKind.Blocked)
        {
            UWAudioService.PlayEffectAt(pOResult.BlockedSound, lOPoint);
            return;
        }

        UWAudioService.PlayEffectAt(pOResult.HitSound, lOPoint, pOResult.HitVolume);

        // Armour that swallows the whole blow leaves no visible trace (AttackerAppliesFinalDamage skips blood, flash and
        // eyes when the damage after armour is 0).
        if (pOResult.Damage != 0 && lOEntity != null)
        {
            Vector3 lOFlashPoint = new Vector3(lOPoint.x, lfBottom + (lOProbe.HitAboveBottom * UWWorldScale.ZPosStep), lOPoint.z);

            mOFeedback.ShowHitEffect(lOEntity, lOFlashPoint, 0f, pOResult.Part);

            // A CRITICAL THAT DRAWS BLOOD SPLASHES TWICE (do_damage): the second splat 2 below or 3 above the first.
            if (pOResult.Critical && pOResult.Bleeds)
                mOFeedback.ShowHitEffect(lOEntity, lOFlashPoint, mOFeedback.SecondSplatOffset(lOEntity), pOResult.Part);

            // The eyes show the condition of the CREATURE just hit - not of a door, a chest or a barrel.
            UWDamageable lODamageable = lOEntity.GetComponentInParent<UWDamageable>();

            if (mOHost.ShowsFoeCondition && lODamageable != null && Interaction.IsCreatureEntity(lOEntity))
                mOFeedback.ShowEyes(lOEntity, lODamageable);
        }

        // THE SPECIAL WEAPON'S POWER after the hit (player_attack, COMBAT.C:790; the second game's, UWAttackUw2).
        if (pOResult.PowerFires)
            mOHost.WeaponPowerOnHit(pOResult.WeaponPower, lOEntity, pOResult.Damage);
    }

    /// <summary>The struck thing's picture and its shape: a creature's through its actor's view, a thing's through the
    /// loader's registry; null when it has none.</summary>
    private UWEntityInfo fEntityOf(UWStrikeResult pOResult, out UWPickTarget pOShape)
    {
        pOShape = null;

        UWCritter lOCritter = pOResult.Actor != null ? pOResult.Actor.View as UWCritter : null;
        UWEntityInfo lOEntity = null;

        if (lOCritter != null)
        {
            lOEntity = lOCritter.GetComponentInParent<UWEntityInfo>();
            pOShape = UWPickTarget.ShapeOf(lOCritter);
        }
        else if (pOResult.Target != null && fLoader() != null && fLoader().TryGetEntity(pOResult.Target, out lOEntity) && lOEntity != null)
        {
            if (lOEntity.PartOf != null)
                lOEntity = lOEntity.PartOf;

            pOShape = UWPickTarget.ShapeOf(lOEntity);
        }

        return lOEntity;
    }
}

using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cleanup step 4.6 (2026-10-18): the weapon hand moved out of UWCharacter.Update into the engine-free UWWeaponSwing;
    /// since cleanup plan 2 E5b/E5c it steps in the original's weap_frame on the 32-tick grid and the attack is the core's
    /// UWPlayerAttackController over it (D31: the attack reads the step at its stage, the hand steps after it). Pinned:
    /// drawing in half a second, the wind-up to the hold at the grid's borders, the charge and the gem by it, the release
    /// on to the blow, the blow read at step 6 with its noise, the early release running back one frame a step, the
    /// launcher fixed at the press (aim at the hold, the shot on the release, ready at once), a launcher without
    /// ammunition refusing until the button is up, the switch in two motions, the music's events.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckWeaponSwing(DataImport pOData)
        {
            Check.Group("Weapon hand (UWWeaponSwing - cleanup step 4.6)");

            fExpectInt("swing: an eighth charge rounds to even, 12", UWWeaponSwing.GetChargeForGem(0.125f), 12);
            fExpectInt("swing: 0.135 rounds up to 14", UWWeaponSwing.GetChargeForGem(0.135f), 14);
            fExpectInt("swing: below zero is zero", UWWeaponSwing.GetChargeForGem(-1f), 0);
            fExpectInt("swing: above full is full", UWWeaponSwing.GetChargeForGem(2f), UWCombat.FullCharge);

            fCheckStepGrid();
            fCheckAttackAim(pOData);

            if (pOData == null || pOData.WeaponAnimations == null || pOData.PowerGem == null)
                return;

            UWPowerGem lOGem = pOData.PowerGem;
            UWWeaponSwing lOSwing = new UWWeaponSwing();
            FakeWeaponHand lOHand = new FakeWeaponHand();
            FakeAttackHost lOHost = new FakeAttackHost();
            UWPlayerAttackController lOAttack = new UWPlayerAttackController(new UWPlayerAttackState());
            List<string> lOTold = lOHost.Told;

            lOSwing.CombatModeEntered += () => lOTold.Add("drawn");
            lOSwing.CombatModeLeft += () => lOTold.Add("left");

            // One frame as the game runs it: the attack at its stage, the hand's steps after it (D31).
            void Frame(double pdSeconds, bool pbDown, bool pbHeld)
            {
                UWAttackFrameInput lOFrame = new UWAttackFrameInput
                {
                    WentDown = pbDown, Held = pbHeld, WentUp = !pbHeld, AimsAtWorld = true, PointerAimsAtWorld = true,
                    PointerInWorld = true, Kind = AttackTypes.Slash, Column = UWAttackFrameInput.NoColumn
                };

                lOAttack.Run(lOFrame, lOSwing, lOHost, fFine(pdSeconds), UWPlayerAttackState.ChargeStepTicks);
                lOSwing.Tick(fFine(pdSeconds), lOHand);
            }

            lOSwing.Init(pOData.WeaponAnimations, lOGem, WeaponTypes.RightHandAxe);

            UWWeaponAnimation lOAxe = pOData.WeaponAnimations.GetWeaponAnimation(WeaponTypes.RightHandAxe);

            fExpectBool("swing: starts sheathed, the gem inactive, the ready frame chosen",
                lOSwing.State == UWWeaponSwing.AttackStatusEnum.Seathed && lOSwing.GemPicture == lOGem.Inactive
                && lOSwing.Frame == lOAxe.GetReadyFrame() && !lOSwing.DrawWWeapon && !lOSwing.CanAttack, true);

            lOSwing.SetWeaponType(WeaponTypes.RightHandMace);
            fExpectBool("swing: outside combat mode a switch is silent",
                lOSwing.WeaponType == WeaponTypes.RightHandMace && lOSwing.State == UWWeaponSwing.AttackStatusEnum.Seathed, true);
            lOSwing.SetWeaponType(WeaponTypes.RightHandAxe);

            Frame(0.1, true, true);
            fExpectBool("swing: a press while sheathed begins nothing", lOAttack.Phase == UWPlayerAttackController.PhaseEnum.None
                && lOTold.Count == 0, true);

            lOHand.IsCombatModeActive = true;
            Frame(0.1, false, false);
            fExpectBool("swing: combat mode draws, the gem unpowered, the music told",
                lOSwing.State == UWWeaponSwing.AttackStatusEnum.Readying && lOSwing.CurrentReadyWeaponTime == 0f
                && lOSwing.GemPicture == lOGem.Unpowered && lOSwing.DrawWWeapon && string.Join(" ", lOTold) == "drawn", true);

            Frame(0.25, false, false);
            fExpectBool("swing: a quarter second draws half way", lOSwing.CurrentReadyWeaponTime == 0.5f
                && lOSwing.State == UWWeaponSwing.AttackStatusEnum.Readying, true);
            Frame(0.25, false, false);
            fExpectBool("swing: half a second and the weapon is ready", lOSwing.CurrentReadyWeaponTime == 1f
                && lOSwing.CanAttack && lOSwing.IsReady, true);

            lOTold.Clear();
            Frame(0.01, true, true);
            fExpectBool("swing: the press begins the wind-up, the ready picture until the grid's next border, quiet",
                lOSwing.State == UWWeaponSwing.AttackStatusEnum.PowerUp && lOSwing.Step == -1 && lOSwing.Frame == lOAxe.GetReadyFrame()
                && lOSwing.Point == UWSwingPoint.LeadIn && lOAttack.Phase == UWPlayerAttackController.PhaseEnum.Raising
                && string.Join(" ", lOTold) == "begin", true);

            int liFrames = 0;

            while (!lOSwing.IsWindupComplete && liFrames < 100)
            {
                Frame(0.13, false, true);
                liFrames++;
            }

            fExpectInt("swing: steps 0, 1, 2 and the hold 3 at the grid's borders (the original's adjust_weapon)", liFrames, 4);
            fExpectBool("swing: at the hold, nothing charged yet, quiet until the attack reads it",
                lOSwing.Point == UWSwingPoint.Hold && lOAttack.State.PlayPow == 0 && lOTold.Count == 1, true);

            Frame(0.01, false, true);
            fExpectBool("swing: the hold held is loud (the original's noise 10) and starts the charge's clock",
                lOSwing.Point == UWSwingPoint.Hold && lOTold.Contains("noise " + UWPlayerVitals.ChargingNoise)
                && lOAttack.State.PlayPow == 0, true);

            Frame(0.07, false, true);
            int liPow = lOAttack.State.PlayPow;
            fExpectBool("swing: then the weapon's speed per 16 ticks, the gem by 1 + charge / 12",
                liPow == lOHost.Speed && lOSwing.GemPicture == lOGem.Powering[UWPowerGem.GetFrame(liPow) - 2], true);

            for (int liStep = 0; liStep < 20; liStep++)
                Frame(0.07, false, true);

            fExpectBool("swing: a full charge runs the green cycle", lOAttack.State.PlayPow == UWCombat.FullCharge
                && lOGem.FullyPowered.Contains(lOSwing.GemPicture), true);

            lOTold.Clear();
            Frame(0.01, false, false);
            fExpectBool("swing: the release goes on from the hold, the blow waiting for its step, not loud yet",
                lOSwing.State == UWWeaponSwing.AttackStatusEnum.Release && lOSwing.Step == UWWeaponSwing.HoldStep
                && lOAttack.State.BlowPending && lOAttack.State.PendingCharge == 1f && string.Join(" ", lOTold) == "letgo", true);

            int liStepAtStrike = -1;

            liFrames = 0;

            while (lOSwing.IsSwinging && liFrames < 100)
            {
                int liBefore = lOSwing.Step;
                int liTold = lOTold.Count;

                Frame(0.13, false, false);

                if (lOTold.Count > liTold && lOTold.Contains("strike") && liStepAtStrike < 0)
                    liStepAtStrike = liBefore;

                liFrames++;
            }

            fExpectInt("swing: the blow is read at the original's step 6, after the hand stepped there (D31)", liStepAtStrike,
                UWWeaponSwing.StrikeStep);
            fExpectBool("swing: once, loud (the original's noise 15), the gem dark", fCount(lOTold, "strike") == 1
                && lOTold.Contains("noise " + UWPlayerVitals.StrikeNoise) && lOSwing.GemPicture == lOGem.Unpowered, true);

            Frame(0.01, false, false);
            fExpectBool("swing: after step 8 ready again, the attack done", lOSwing.CanAttack
                && lOAttack.Phase == UWPlayerAttackController.PhaseEnum.None && !lOAttack.State.IsAttacking, true);

            lOTold.Clear();
            Frame(0.01, true, true);
            Frame(0.13, false, true);
            Frame(0.13, false, true);
            fExpectInt("swing: two borders after the press the wind-up's step 1", lOSwing.Step, 1);
            Frame(0.01, false, false);
            fExpectBool("swing: let go in the wind-up it runs back, the attack done",
                lOSwing.State == UWWeaponSwing.AttackStatusEnum.PowerDown && lOAttack.Phase == UWPlayerAttackController.PhaseEnum.None
                && lOTold.Contains("letgo"), true);

            // From frame 1 one frame a step (the original's weap_frame -= 2, then the step's ++weap_frame): frame 0, then
            // ready.
            Frame(0.13, false, false);
            fExpectBool("swing: running back one frame a step shows the first wind-up frame",
                lOSwing.State == UWWeaponSwing.AttackStatusEnum.PowerDown
                && lOSwing.Frame == lOAxe.GetPowerupFrame(lOSwing.AttackType, 0), true);
            Frame(0.13, false, false);
            fExpectBool("swing: back at ready after two steps, nothing struck", lOSwing.CanAttack && fCount(lOTold, "strike") == 0, true);

            lOSwing.SetWeaponType(WeaponTypes.RightHandSword);
            fExpectBool("swing: in combat a switch first sheathes the old weapon",
                lOSwing.State == UWWeaponSwing.AttackStatusEnum.Seathing && lOSwing.WeaponType == WeaponTypes.RightHandAxe
                && lOSwing.CurrentReadyWeaponTime == 1f, true);
            Frame(0.5, false, false);
            fExpectBool("swing: then draws the new one", lOSwing.State == UWWeaponSwing.AttackStatusEnum.Readying
                && lOSwing.WeaponType == WeaponTypes.RightHandSword, true);
            Frame(0.5, false, false);

            // A launcher: fixed at the press (E5 candidate 6), aimed at the hold, the shot on the release.
            lOSwing.HasRangedWeapon = true;
            lOHost.Launcher = true;
            fExpectBool("swing: a launcher is not held up into view", lOSwing.DrawWWeapon, false);

            lOTold.Clear();
            Frame(0.01, true, true);
            fExpectBool("swing: a launcher's press begins a shot, the gem red", string.Join(" ", lOTold) == "begin shot"
                && lOAttack.IsFireMode && lOSwing.GemPicture == lOGem.Unpowered, true);

            liFrames = 0;

            while (!lOAttack.IsAiming && liFrames < 100)
            {
                Frame(0.13, false, true);
                liFrames++;
            }

            fExpectBool("swing: at the hold the aim, the gem green (frame 9, the first green picture), quiet",
                lOSwing.IsWindupComplete && UWPowerGem.RangedFrame - 2 >= lOGem.Powering.Count && lOSwing.GemPicture == lOGem.FullyPowered[0]
                && !lOTold.Exists(s => s.StartsWith("noise")), true);

            // The shot ends at once (issue 24, missile_finish and adjust_weapon): ready again on the release, no release
            // frames, no blow.
            lOHost.Launcher = false;
            Frame(0.01, false, false);
            fExpectBool("swing: the release shoots once the aim was up, ready again at once, the gem unpowered, no blow",
                lOTold.Contains("shot") && lOSwing.CanAttack && lOSwing.GemPicture == lOGem.Unpowered && fCount(lOTold, "strike") == 0
                && lOAttack.Phase == UWPlayerAttackController.PhaseEnum.None, true);

            lOHost.Launcher = true;
            lOHost.Ammunition = false;
            lOTold.Clear();
            Frame(0.01, true, true);
            Frame(0.01, false, true);
            fExpectBool("swing: a launcher without ammunition refuses, once, until the button is up",
                string.Join(" ", lOTold) == "refused" && lOSwing.CanAttack && lOAttack.IsRefused, true);
            Frame(0.01, false, false);
            fExpectBool("swing: and the button up ends the refusal", lOAttack.IsRefused, false);
            lOHost.Ammunition = true;
            lOHost.Launcher = false;

            lOTold.Clear();
            lOHand.IsCombatModeActive = false;
            Frame(0.01, false, false);
            fExpectBool("swing: leaving combat mode sheathes, the gem inactive, the music told",
                lOSwing.State == UWWeaponSwing.AttackStatusEnum.Seathing && lOSwing.GemPicture == lOGem.Inactive
                && string.Join(" ", lOTold) == "left", true);
        }

        /// <summary>The kind and column by the scheme's source and the charge speed, once for both games (E5d).</summary>
        private static void fCheckAttackAim(DataImport pOData)
        {
            UWAttackFrameInput lOFrame = new UWAttackFrameInput();
            int liTwelve = (int)(12 * UWWorldScale.FullCircleUnits / 360);

            lOFrame.AimBy(UWAttackKindSource.PointerThirdsInView, 0.9f, 0.9f, 0.1f, 0);
            fExpectBool("aim: the classic upper right ninth is a bash in the right column",
                lOFrame.Kind == AttackTypes.Hack && lOFrame.Column == 2, true);
            lOFrame.AimBy(UWAttackKindSource.PointerThirdsOnScreen, 0.9f, 0.9f, 0.1f, 0);
            fExpectBool("aim: the modern free pointer's lower third of the screen a thrust, no column",
                lOFrame.Kind == AttackTypes.Stab && lOFrame.Column == UWAttackFrameInput.NoColumn, true);
            lOFrame.AimBy(UWAttackKindSource.ViewPitch, 0.1f, 0.1f, 0.1f, liTwelve + 1);
            fExpectBool("aim: the locked view looking up 12 degrees a bash", lOFrame.Kind == AttackTypes.Hack
                && lOFrame.Column == UWAttackFrameInput.NoColumn, true);
            lOFrame.AimBy(UWAttackKindSource.ViewPitch, 0.9f, 0.9f, 0.9f, -liTwelve - 1);
            fExpectBool("aim: looking down 12 degrees a thrust", lOFrame.Kind == AttackTypes.Stab, true);
            lOFrame.AimBy(UWAttackKindSource.ViewPitch, 0.9f, 0.9f, 0.9f, liTwelve - 1);
            fExpectBool("aim: less a slash", lOFrame.Kind == AttackTypes.Slash, true);

            fExpectInt("charge speed: without a table the fallback", UWPlayerAttackState.ChargeSpeedOf(null, 5),
                UWPlayerAttackState.FallbackChargeSpeed);

            if (pOData == null || pOData.ObjectClassProperties == null)
                return;

            int liFist = UWPlayerAttackState.ChargeSpeedOf(pOData.ObjectClassProperties, UWCombat.FistObjectId);

            fExpectBool("charge speed: an empty hand and a non-weapon charge as the fist",
                liFist > 0 && UWPlayerAttackState.ChargeSpeedOf(pOData.ObjectClassProperties, -1) == liFist
                && UWPlayerAttackState.ChargeSpeedOf(pOData.ObjectClassProperties, 0x80) == liFist, true);
        }

        /// <summary>The original's 32-tick grid (UWStepGrid, E5b): a step at each border, from the next one after a restart
        /// (one the frame crossed included), none dropped after a long frame.</summary>
        private static void fCheckStepGrid()
        {
            UWStepGrid lOGrid = new UWStepGrid();
            const int Tick = UWSessionClock.FineTicksPerTick;

            lOGrid.Add(16 * Tick);
            lOGrid.Restart();
            fExpectBool("grid: no step before the first border", lOGrid.Take(), false);
            lOGrid.Add(16 * Tick);
            fExpectBool("grid: a step at the border of 32 ticks, one", lOGrid.Take() && !lOGrid.Take(), true);
            lOGrid.Add(100 * Tick);
            bool lbFirst = lOGrid.Take();
            lOGrid.Add(0);
            bool lbSecond = lOGrid.Take();
            lOGrid.Add(0);
            bool lbThird = lOGrid.Take();
            lOGrid.Add(0);
            fExpectBool("grid: a frame over three borders gives their steps one a frame after it", lbFirst && lbSecond && lbThird
                && !lOGrid.Take(), true);
            lOGrid.Add(10 * Tick);
            lOGrid.Restart();
            fExpectBool("grid: a restart waits for the next border", lOGrid.Take(), false);
            lOGrid.Add(30 * Tick);
            fExpectBool("grid: and steps there", lOGrid.Take(), true);
            lOGrid.Add(20 * Tick);
            lOGrid.Restart();
            fExpectBool("grid: a restart in a frame that crossed a border steps at once (update_screen after player_attack)",
                lOGrid.Take(), true);
        }

        private static int fCount(List<string> pOList, string psItem)
        {
            int liCount = 0;

            foreach (string lsItem in pOList)
                if (lsItem == psItem)
                    liCount++;

            return liCount;
        }
    }
}

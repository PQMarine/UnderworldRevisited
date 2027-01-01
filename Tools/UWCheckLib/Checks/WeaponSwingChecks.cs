using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The weapon hand is the engine-free UWWeaponSwing. It steps in the original's weap_frame on the 32-tick grid and the
    /// attack is the core's UWPlayerAttackController over it (the attack reads the step at its stage, the hand steps
    /// after it). Pinned:
    /// drawing in half a second, the wind-up to the hold at the grid's borders, the charge and the gem by it, the release
    /// on to the blow, the blow read at step 6 with its noise, the early release running back one frame a step, the
    /// launcher fixed at the press (aim at the hold, the shot on the release, ready at once), a launcher without
    /// ammunition refusing until the button is up, the switch in two motions, the music's events.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckWeaponSwing(DataImport data)
        {
            Check.Group("Weapon hand (UWWeaponSwing - cleanup step 4.6)");

            ExpectInt("swing: an eighth charge rounds to even, 12", UWWeaponSwing.GetChargeForGem(0.125f), 12);
            ExpectInt("swing: 0.135 rounds up to 14", UWWeaponSwing.GetChargeForGem(0.135f), 14);
            ExpectInt("swing: below zero is zero", UWWeaponSwing.GetChargeForGem(-1f), 0);
            ExpectInt("swing: above full is full", UWWeaponSwing.GetChargeForGem(2f), UWCombat.FullCharge);

            CheckStepGrid();
            CheckAttackAim(data);

            if (data == null || data.GameData.WeaponAnimations == null || data.GameData.PowerGem == null)
                return;

            UWPowerGem gem = data.GameData.PowerGem;
            UWWeaponSwing swing = new UWWeaponSwing();
            FakeWeaponHand hand = new FakeWeaponHand();
            FakeAttackHost host = new FakeAttackHost();
            UWPlayerAttackController attack = new UWPlayerAttackController(new UWPlayerAttackState());
            List<string> told = host.Told;


            // One frame as the game runs it: the attack at its stage, the hand's steps after it.
            void Frame(double seconds, bool down, bool held)
            {
                UWAttackFrameInput frame = new UWAttackFrameInput
                {
                    WentDown = down, Held = held, WentUp = !held, AimsAtWorld = true, PointerAimsAtWorld = true,
                    PointerInWorld = true, Kind = AttackTypes.Slash, Column = UWAttackFrameInput.NoColumn
                };

                attack.Run(frame, swing, host, Fine(seconds), UWPlayerAttackState.ChargeStepTicks);
                swing.Tick(Fine(seconds), hand);
            }

            swing.Init(data.GameData.WeaponAnimations, gem, WeaponTypes.RightHandAxe);

            UWWeaponAnimation axe = data.GameData.WeaponAnimations.GetWeaponAnimation(WeaponTypes.RightHandAxe);

            ExpectBool("swing: starts sheathed, the gem inactive, the ready frame chosen",
                swing.State == UWWeaponSwing.AttackStatusEnum.Seathed && swing.GemPicture == gem.Inactive
                && swing.Frame == axe.GetReadyFrame() && !swing.DrawWWeapon && !swing.CanAttack, true);

            CheckWeaponColours(data, axe.GetReadyFrame());

            swing.SetWeaponType(WeaponTypes.RightHandMace);
            ExpectBool("swing: outside combat mode a switch is silent",
                swing.WeaponType == WeaponTypes.RightHandMace && swing.State == UWWeaponSwing.AttackStatusEnum.Seathed, true);
            swing.SetWeaponType(WeaponTypes.RightHandAxe);

            Frame(0.1, true, true);
            ExpectBool("swing: a press while sheathed begins nothing", attack.Phase == UWPlayerAttackController.PhaseEnum.None
                && told.Count == 0, true);

            hand.IsCombatModeActive = true;
            Frame(0.1, false, false);
            ExpectBool("swing: combat mode draws, the gem unpowered",
                swing.State == UWWeaponSwing.AttackStatusEnum.Readying && swing.CurrentReadyWeaponTime == 0f
                && swing.GemPicture == gem.Unpowered && swing.DrawWWeapon, true);

            Frame(0.25, false, false);
            ExpectBool("swing: a quarter second draws half way", swing.CurrentReadyWeaponTime == 0.5f
                && swing.State == UWWeaponSwing.AttackStatusEnum.Readying, true);
            Frame(0.25, false, false);
            ExpectBool("swing: half a second and the weapon is ready", swing.CurrentReadyWeaponTime == 1f
                && swing.CanAttack && swing.IsReady, true);

            told.Clear();
            Frame(0.01, true, true);
            ExpectBool("swing: the press begins the wind-up, the ready picture until the grid's next border, quiet",
                swing.State == UWWeaponSwing.AttackStatusEnum.PowerUp && swing.Step == -1 && swing.Frame == axe.GetReadyFrame()
                && swing.Point == UWSwingPoint.LeadIn && attack.Phase == UWPlayerAttackController.PhaseEnum.Raising
                && string.Join(" ", told) == "begin", true);

            int frames = 0;

            while (!swing.IsWindupComplete && frames < 100)
            {
                Frame(0.13, false, true);
                frames++;
            }

            ExpectInt("swing: steps 0, 1, 2 and the hold 3 at the grid's borders (the original's adjust_weapon)", frames, 4);
            ExpectBool("swing: at the hold, nothing charged yet, quiet until the attack reads it",
                swing.Point == UWSwingPoint.Hold && attack.State.PlayPow == 0 && told.Count == 1, true);

            Frame(0.01, false, true);
            ExpectBool("swing: the hold held is loud (the original's noise 10) and starts the charge's clock",
                swing.Point == UWSwingPoint.Hold && told.Contains("noise " + UWPlayerNoise.ChargingNoise)
                && attack.State.PlayPow == 0, true);

            Frame(0.07, false, true);
            int pow = attack.State.PlayPow;
            ExpectBool("swing: then the weapon's speed per 16 ticks, the gem by 1 + charge / 12",
                pow == host.Speed && swing.GemPicture == gem.Powering[UWPowerGem.GetFrame(pow) - 2], true);

            for (int step = 0; step < 20; step++)
                Frame(0.07, false, true);

            ExpectBool("swing: a full charge runs the green cycle", attack.State.PlayPow == UWCombat.FullCharge
                && gem.FullyPowered.Contains(swing.GemPicture), true);

            told.Clear();
            Frame(0.01, false, false);
            ExpectBool("swing: the release goes on from the hold, the blow waiting for its step, not loud yet",
                swing.State == UWWeaponSwing.AttackStatusEnum.Release && swing.Step == UWWeaponSwing.HoldStep
                && attack.State.BlowPending && attack.State.PendingCharge == 1f && string.Join(" ", told) == "letgo", true);

            int stepAtStrike = -1;

            frames = 0;

            while (swing.IsSwinging && frames < 100)
            {
                int before = swing.Step;
                int toldCount = told.Count;

                Frame(0.13, false, false);

                if (told.Count > toldCount && told.Contains("strike") && stepAtStrike < 0)
                    stepAtStrike = before;

                frames++;
            }

            ExpectInt("swing: the blow is read at the original's step 6, after the hand stepped there (D31)", stepAtStrike,
                UWWeaponSwing.StrikeStep);
            ExpectBool("swing: once, loud (the original's noise 15), the gem dark", Count(told, "strike") == 1
                && told.Contains("noise " + UWPlayerNoise.StrikeNoise) && swing.GemPicture == gem.Unpowered, true);

            Frame(0.01, false, false);
            ExpectBool("swing: after step 8 ready again, the attack done", swing.CanAttack
                && attack.Phase == UWPlayerAttackController.PhaseEnum.None && !attack.State.IsAttacking, true);

            told.Clear();
            Frame(0.01, true, true);
            Frame(0.13, false, true);
            Frame(0.13, false, true);
            ExpectInt("swing: two borders after the press the wind-up's step 1", swing.Step, 1);
            Frame(0.01, false, false);
            ExpectBool("swing: let go in the wind-up it runs back, the attack done",
                swing.State == UWWeaponSwing.AttackStatusEnum.PowerDown && attack.Phase == UWPlayerAttackController.PhaseEnum.None
                && told.Contains("letgo"), true);

            // From frame 1 one frame a step (the original's weap_frame -= 2, then the step's ++weap_frame): frame 0, then
            // ready.
            Frame(0.13, false, false);
            ExpectBool("swing: running back one frame a step shows the first wind-up frame",
                swing.State == UWWeaponSwing.AttackStatusEnum.PowerDown
                && swing.Frame == axe.GetPowerupFrame(swing.AttackType, 0), true);
            Frame(0.13, false, false);
            ExpectBool("swing: back at ready after two steps, nothing struck", swing.CanAttack && Count(told, "strike") == 0, true);

            swing.SetWeaponType(WeaponTypes.RightHandSword);
            ExpectBool("swing: in combat a switch first sheathes the old weapon",
                swing.State == UWWeaponSwing.AttackStatusEnum.Seathing && swing.WeaponType == WeaponTypes.RightHandAxe
                && swing.CurrentReadyWeaponTime == 1f, true);
            Frame(0.5, false, false);
            ExpectBool("swing: then draws the new one", swing.State == UWWeaponSwing.AttackStatusEnum.Readying
                && swing.WeaponType == WeaponTypes.RightHandSword, true);
            Frame(0.5, false, false);

            // A launcher: fixed at the press (E5 candidate 6), aimed at the hold, the shot on the release.
            swing.HasRangedWeapon = true;
            host.Launcher = true;
            ExpectBool("swing: a launcher is not held up into view", swing.DrawWWeapon, false);

            told.Clear();
            Frame(0.01, true, true);
            ExpectBool("swing: a launcher's press begins a shot, the gem red", string.Join(" ", told) == "begin shot"
                && attack.IsFireMode && swing.GemPicture == gem.Unpowered, true);

            frames = 0;

            while (!attack.IsAiming && frames < 100)
            {
                Frame(0.13, false, true);
                frames++;
            }

            ExpectBool("swing: at the hold the aim, the gem green (frame 9, the first green picture), quiet",
                swing.IsWindupComplete && UWPowerGem.RangedFrame - 2 >= gem.Powering.Count && swing.GemPicture == gem.FullyPowered[0]
                && !told.Exists(s => s.StartsWith("noise")), true);

            // The shot ends at once (issue 24, missile_finish and adjust_weapon): ready again on the release, no release
            // frames, no blow.
            host.Launcher = false;
            Frame(0.01, false, false);
            ExpectBool("swing: the release shoots once the aim was up, ready again at once, the gem unpowered, no blow",
                told.Contains("shot") && swing.CanAttack && swing.GemPicture == gem.Unpowered && Count(told, "strike") == 0
                && attack.Phase == UWPlayerAttackController.PhaseEnum.None, true);

            host.Launcher = true;
            host.Ammunition = false;
            told.Clear();
            Frame(0.01, true, true);
            Frame(0.01, false, true);
            ExpectBool("swing: a launcher without ammunition refuses, once, until the button is up",
                string.Join(" ", told) == "refused" && swing.CanAttack && attack.IsRefused, true);
            Frame(0.01, false, false);
            ExpectBool("swing: and the button up ends the refusal", attack.IsRefused, false);
            host.Ammunition = true;
            host.Launcher = false;

            told.Clear();
            hand.IsCombatModeActive = false;
            Frame(0.01, false, false);
            ExpectBool("swing: leaving combat mode sheathes, the gem inactive",
                swing.State == UWWeaponSwing.AttackStatusEnum.Seathing && swing.GemPicture == gem.Inactive, true);
        }

        /// <summary>The kind and column by the scheme's source and the charge speed, once for both games.</summary>
        private static void CheckAttackAim(DataImport data)
        {
            UWAttackFrameInput frame = new UWAttackFrameInput();
            int twelve = (int)(12 * UWWorldScale.FullCircleUnits / 360);

            frame.AimBy(UWAttackKindSource.PointerThirdsInView, 0.9f, 0.9f, 0.1f, 0);
            ExpectBool("aim: the classic upper right ninth is a bash in the right column",
                frame.Kind == AttackTypes.Hack && frame.Column == 2, true);
            frame.AimBy(UWAttackKindSource.PointerThirdsOnScreen, 0.9f, 0.9f, 0.1f, 0);
            ExpectBool("aim: the modern free pointer's lower third of the screen a thrust, no column",
                frame.Kind == AttackTypes.Stab && frame.Column == UWAttackFrameInput.NoColumn, true);
            frame.AimBy(UWAttackKindSource.ViewPitch, 0.1f, 0.1f, 0.1f, twelve + 1);
            ExpectBool("aim: the locked view looking up 12 degrees a bash", frame.Kind == AttackTypes.Hack
                && frame.Column == UWAttackFrameInput.NoColumn, true);
            frame.AimBy(UWAttackKindSource.ViewPitch, 0.9f, 0.9f, 0.9f, -twelve - 1);
            ExpectBool("aim: looking down 12 degrees a thrust", frame.Kind == AttackTypes.Stab, true);
            frame.AimBy(UWAttackKindSource.ViewPitch, 0.9f, 0.9f, 0.9f, twelve - 1);
            ExpectBool("aim: less a slash", frame.Kind == AttackTypes.Slash, true);

            ExpectInt("charge speed: without a table the fallback", UWPlayerAttackState.ChargeSpeedOf(null, 5),
                UWPlayerAttackState.FallbackChargeSpeed);

            if (data == null || data.GameData.ObjectClassProperties == null)
                return;

            int fist = UWPlayerAttackState.ChargeSpeedOf(data.GameData.ObjectClassProperties, UWCombat.FistObjectId);

            ExpectBool("charge speed: an empty hand and a non-weapon charge as the fist",
                fist > 0 && UWPlayerAttackState.ChargeSpeedOf(data.GameData.ObjectClassProperties, -1) == fist
                && UWPlayerAttackState.ChargeSpeedOf(data.GameData.ObjectClassProperties, 0x80) == fist, true);
        }

        /// <summary>The original's 32-tick grid (UWStepGrid): a step at each border, from the next one after a restart
        /// (one the frame crossed included), none dropped after a long frame.</summary>
        private static void CheckStepGrid()
        {
            UWStepGrid grid = new UWStepGrid();
            const int Tick = UWSessionClock.FineTicksPerTick;

            grid.Add(16 * Tick);
            grid.Restart();
            ExpectBool("grid: no step before the first border", grid.Take(), false);
            grid.Add(16 * Tick);
            ExpectBool("grid: a step at the border of 32 ticks, one", grid.Take() && !grid.Take(), true);
            grid.Add(100 * Tick);
            bool first = grid.Take();
            grid.Add(0);
            bool second = grid.Take();
            grid.Add(0);
            bool third = grid.Take();
            grid.Add(0);
            ExpectBool("grid: a frame over three borders gives their steps one a frame after it", first && second && third
                && !grid.Take(), true);
            grid.Add(10 * Tick);
            grid.Restart();
            ExpectBool("grid: a restart waits for the next border", grid.Take(), false);
            grid.Add(30 * Tick);
            ExpectBool("grid: and steps there", grid.Take(), true);
            grid.Add(20 * Tick);
            grid.Restart();
            ExpectBool("grid: a restart in a frame that crossed a border steps at once (update_screen after player_attack)",
                grid.Take(), true);
        }

        private static int Count(List<string> list, string item)
        {
            int count = 0;

            foreach (string entry in list)
                if (entry == item)
                    count++;

            return count;
        }

        /// <summary>load_weapcm (ui/PANELS.C): the second body's hand in WEAPONS.CM's second set, every other body's as the file's
        /// own palette 30, which is the first set.</summary>
        private static void CheckWeaponColours(DataImport data, UWTexture picture)
        {
            UWWeaponColours colours = new UWWeaponColours(data.GameData);
            UWMiscDataFiles.WeaponPalettes sets = data.GameData.MiscDataFiles.WeaponAttackPalettes;
            UWTexture second = colours.Of(picture, 1);

            string Indices(UWTexture of)
            {
                byte[] main = of.GetMainPaletteIndices();
                SortedSet<string> seen = new SortedSet<string>();

                for (int at = 0; at < main.Length; at++)
                    seen.Add(of.PaletteIndices[at].ToString("X") + "=" + main[at].ToString("X2"));

                return string.Join(" ", seen);
            }

            string Expected(int set)
            {
                SortedSet<string> seen = new SortedSet<string>();

                foreach (byte index in picture.PaletteIndices)
                    seen.Add(index.ToString("X") + "=" + sets.Get(set)[index].ToString("X2"));

                return string.Join(" ", seen);
            }

            ExpectBool("weapon colours: bodies 0, 2, 3 and 4 have the picture itself", colours.Of(picture, 0) == picture
                && colours.Of(picture, 2) == picture && colours.Of(picture, 3) == picture && colours.Of(picture, 4) == picture, true);
            Check.Str("weapon colours: the picture's own are the first set", Indices(picture), Expected(0));
            Check.Str("weapon colours: body 1 has the second set", Indices(second), Expected(1));
            ExpectBool("weapon colours: ... on the same pixels, made once", second.PaletteIndices == picture.PaletteIndices
                && colours.Of(picture, 1) == second && second != picture, true);

            List<UWTexture> all = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WEAPONS);
            int others = all.FindAll(one => one.HasPixels && Indices(colours.Of(one, 1)) != Indices(one)).Count;

            Console.WriteLine("  weapon colours: " + others + " of " + all.Count + " pictures have skin in them, "
                + BitConverter.ToString(sets.Get(0)) + " against " + BitConverter.ToString(sets.Get(1)));
            ExpectBool("weapon colours: many of the pictures show skin", others > 50, true);
        }
    }
}

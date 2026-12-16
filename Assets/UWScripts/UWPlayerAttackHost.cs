using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// WHERE THE PLAYER SITS, for the attack (cleanup plan 2 phase E2 step E5d, 2026-12-09): what is each game's own around
/// the one attack - the devices (which button, where a press aims, where the pointer is in the view), the screens that
/// hold the attack or keep the button up, what else may take the press (a page, a spell, a drop), and the game's notes
/// at the begin, the blow and the let-go. The first game's is UWAttackSeatUw1 over Interaction, the second game's
/// UWAttackUw2's.
/// </summary>
public interface IUWAttackSeat
{
    /// <summary>The attack does not run this frame: a screen of the game's own has the game (player_attack does not run
    /// then, and afterwards the button as it is then decides).</summary>
    bool HoldsAttack { get; }

    /// <summary>The attack waits and the button reads as up (IUWAttackHost.IsBusy).</summary>
    bool IsBusy { get; }

    /// <summary>The button and where it aims: WentDown, Held, WentUp, FromPad, AimsAtWorld, PointerAimsAtWorld,
    /// PointerInWorld. The kind is the attack's (UWAttackFrameInput.AimBy).</summary>
    UWAttackFrameInput ReadDevices();

    /// <summary>The pointer's height and position across in the game's view window, 0 the bottom or the left (the
    /// classic ninths).</summary>
    float UpInView(Vector2 pOPointer);

    float AcrossInView(Vector2 pOPointer);

    /// <summary>Beside aiming at the world: nothing else of the game took this press (IUWAttackHost.PressAimed).</summary>
    bool PressFree(in UWAttackFrameInput pOFrame);

    /// <summary>A held, aimed press may begin a swing now (IUWAttackHost.CanBegin).</summary>
    bool CanBegin(in UWAttackFrameInput pOFrame);

    void OnBegin(bool pbFireMode, bool pbRefused);

    /// <summary>Just before the blow is resolved.</summary>
    void BeforeStrike();

    void OnLetGo();
}

/// <summary>
/// THE PLAYER'S ATTACK ON THE ENGINE'S SIDE, ONCE FOR BOTH GAMES (cleanup plan 2 phase E2 step E5d, 2026-12-09 -
/// UWPlayerAttackInput's and UWAttackUw2's copies until then): the frame's input (a run's scripted frame, or the seat's
/// devices with the kind by the scheme's source, UWAttackFrameInput.AimBy, the view's pitch the session player's), the
/// core's player_attack over it (UWPlayerAttackController), and the game around the attack as its host: the charge speed
/// of the weapon in hand (UWPlayerAttackState.ChargeSpeedOf), the launcher and its ammunition and the shot
/// (UWPlayerMissiles), the blow (UWPlayerMelee), the noise on the session's player. What is each game's own is its seat
/// (IUWAttackSeat).
/// </summary>
public sealed class UWPlayerAttackHost : IUWAttackHost
{
    private readonly IUWAttackSeat mISeat;

    private readonly UWPlayerMelee mOMelee;

    private readonly UWPlayerMissiles mOMissiles;

    private readonly UWPlayerAttackController mOController;

    public UWPlayerAttackHost(IUWAttackSeat pISeat, UWPlayerAttackState pOState, UWPlayerMelee pOMelee, UWPlayerMissiles pOMissiles)
    {
        mISeat = pISeat;
        mOMelee = pOMelee;
        mOMissiles = pOMissiles;
        mOController = new UWPlayerAttackController(pOState);
    }

    /// <summary>The press, the kind, the charge and what the release kept.</summary>
    public UWPlayerAttackState State => mOController.State;

    /// <summary>A launcher's swing is at its hold: the aiming pointer, and a release shoots.</summary>
    public bool IsAiming => mOController.IsAiming;

    /// <summary>
    /// THE FRAME'S ATTACK INPUT (cleanup plan 2 phase E2, E5-0, D34): a run's scripted frame (UWAttackFrameScript), or the
    /// seat's devices with the kind and the column by the scheme's source - the classic pointer's ninth of the view, the
    /// modern free pointer's third of the screen, the modern locked view's pitch (E5d; the second game took the pitch for
    /// the free pointer too until E5 candidate 4).
    /// </summary>
    public UWAttackFrameInput ReadFrame()
    {
        if (UWAttackFrameScript.Scripted.HasValue)
            return UWAttackFrameScript.Scripted.Value;

        UWAttackFrameInput lOFrame = mISeat.ReadDevices();
        Vector2 lOPointer = UWPointer.Position;
        UWGameSession lOSession = UWGameSession.Current;

        lOFrame.AimBy(UWControlScheme.Ui.AttackKindSource, mISeat.UpInView(lOPointer), mISeat.AcrossInView(lOPointer),
            lOPointer.y / Mathf.Max(1f, Screen.height), lOSession != null ? lOSession.PlayerState.ViewPitch : 0);

        return lOFrame;
    }

    /// <summary>One frame of the attack at the game's attack stage, over its hand (the first game's after the physics,
    /// player_attack in display_scr; the second game's at its own stage).</summary>
    public void Run(IUWSwingView pIView)
    {
        if (mISeat.HoldsAttack)
            return;

        mOController.Run(ReadFrame(), pIView, this, UWGameSession.Current.Clock.FrameFineTicks,
            UWRules.Current.Combat.Player.ChargeStepTicks);
    }

    /// <summary>clear_fight_state: a blow under way ends here, the weapon ready.</summary>
    public void Clear(IUWSwingView pIView)
    {
        mOController.Clear(pIView);
    }

    /// <summary>The weapon went away or came out: the charge, a blow waiting for its step, the phase are forgotten.</summary>
    public void Reset()
    {
        mOController.Reset();
    }

    // ------------------------------------------------- IUWAttackHost

    bool IUWAttackHost.IsBusy => mISeat.IsBusy;

    bool IUWAttackHost.PressAimed(in UWAttackFrameInput pOFrame)
    {
        return pOFrame.AimsAtWorld && mISeat.PressFree(pOFrame);
    }

    bool IUWAttackHost.CanBegin(in UWAttackFrameInput pOFrame)
    {
        return mISeat.CanBegin(pOFrame);
    }

    bool IUWAttackHost.HoldsLauncher()
    {
        return mOMissiles.HoldsLauncher();
    }

    /// <summary>A LAUNCHER WITHOUT AMMUNITION does not begin at all (UWPlayerMissiles.CheckAmmunitionToBegin): the message
    /// at once, and the press is spent until the button comes up, as check_ammo's caller does with mouse_release.</summary>
    bool IUWAttackHost.CheckAmmunitionToBegin()
    {
        return mOMissiles.CheckAmmunitionToBegin();
    }

    int IUWAttackHost.ChargeSpeed()
    {
        DataImport lOData = mOMissiles.GameData;
        UWObject lOWeapon = mOMissiles.WeaponInHand();

        return UWPlayerAttackState.ChargeSpeedOf(lOData != null ? lOData.ObjectClassProperties : null, lOWeapon != null ? lOWeapon.ID : -1);
    }

    void IUWAttackHost.OnBegin(bool pbFireMode, bool pbRefused)
    {
        mISeat.OnBegin(pbFireMode, pbRefused);
    }

    void IUWAttackHost.MakeNoise(int piLevel)
    {
        UWSessionPlayer.CurrentVitals?.MakeNoise(piLevel);
    }

    /// <summary>The blow at the swing's strike step (UWPlayerMelee.Strike).</summary>
    void IUWAttackHost.Strike()
    {
        if (State.PendingKind == AttackTypes.Ready)
            return;

        mISeat.BeforeStrike();
        mOMelee.Strike();
    }

    /// <summary>
    /// A LAUNCHER SHOOTS ON RELEASE, not at a hit frame: PlayerCombat_seg022_11BA calls MissileRelease_seg025_9F the moment
    /// the button comes up, with the pointer in the view window (seg013_1CC9_115) - twang, launch sound and the no-room
    /// message come at once (per user on the original, 2026-09-24). Only with the pointer in the world on the release (uw1
    /// combat/COMBAT.C:692-695; cleanup plan 2, G9) - the controller asks.
    /// </summary>
    void IUWAttackHost.Shoot()
    {
        mOMissiles.TryShoot();
    }

    void IUWAttackHost.OnLetGo()
    {
        mISeat.OnLetGo();
    }
}

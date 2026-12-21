using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// WHERE THE PLAYER SITS, for the attack (cleanup plan 2 phase E2 step E5d, 2026-12-09): what is each game's own around
/// the one attack - the devices (which button, where a press aims, where the pointer is in the view), the screens that
/// hold the weapon or the attack or keep the button up, what else may take the press (a page, a spell, a drop), the
/// let-go's note, and the second game's fight command and modal screens for its hand. The first game's is
/// UWAttackSeatUw1 over Interaction, the second game's UWAttackUw2's. The begin's weapon kind and the status before the
/// blow are the core's since G-f3d-2 (UWSessionAttack).
/// </summary>
public interface IUWAttackSeat
{
    /// <summary>The weapon's stages do not run at all (the first game's conversation and modal screens).</summary>
    bool HoldsWeapon { get; }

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

    void OnLetGo();

    /// <summary>The second game's fight command wants the weapon drawn; the first game's hand reads the drawn weapon.</summary>
    bool FightCommand { get; }

    /// <summary>The second game's screen of its own is in front (its hand's swing stands).</summary>
    bool IsModal { get; }
}

/// <summary>
/// THE SCENE'S SEAT AT THE SESSION'S ATTACK, ONCE FOR BOTH GAMES (cleanup plan 2 phase G step G-f3d-2, 2026-12-19;
/// UWPlayerAttackHost until then, which ran player_attack itself): the frame's input written into the session before the
/// tick (WriteInput, D158 (a): the game's seat's devices, the scheme's source of the kind and the pointer's place), and the
/// core's IUWAttackScene over the game's seat - the holds, the press, the let-go -, the blow's show (UWPlayerMelee), the
/// shot's aim and shooter (the game's missile host). The attack itself is the session's (UWSessionAttack).
/// </summary>
public sealed class UWAttackScene : IUWAttackScene
{
    /// <summary>The seat of the game in play, null without one (the driver hands it to the session each frame).</summary>
    public static UWAttackScene Current { get; private set; }

    private readonly IUWAttackSeat mISeat;

    private readonly UWPlayerMelee mOMelee;

    private readonly IUWMissileHost mIShooter;

    public UWAttackScene(IUWAttackSeat pISeat, UWPlayerMelee pOMelee, IUWMissileHost pIShooter)
    {
        mISeat = pISeat;
        mOMelee = pOMelee;
        mIShooter = pIShooter;
        Current = this;
    }

    /// <summary>The game's component goes: the seat with it.</summary>
    public void Leave()
    {
        if (Current == this)
            Current = null;

        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession != null && lOSession.Attack.Scene == this)
            lOSession.Attack.UseScene(null);
    }

    /// <summary>
    /// THE FRAME'S ATTACK INPUT INTO THE SESSION, before its tick (UWGameTickDriver; D158 (a)): the seat of the game in play,
    /// and the seat's devices with the scheme's source of the kind and the pointer's place - the classic pointer's ninth of
    /// the view, the modern free pointer's third of the screen; the modern locked view's pitch is the session's. While the
    /// seat holds the weapon or the attack the devices are not read (as player_attack did not read them then).
    /// </summary>
    public static void WriteInput(UWGameSession pOSession)
    {
        UWAttackScene lOScene = Current;

        pOSession.Attack.UseScene(lOScene);

        if (lOScene == null || lOScene.HoldsWeapon || lOScene.HoldsAttack)
        {
            pOSession.Attack.TakeNoInput();
            return;
        }

        IUWAttackSeat lISeat = lOScene.mISeat;
        UWAttackFrameInput lOFrame = lISeat.ReadDevices();
        Vector2 lOPointer = UWPointer.Position;

        pOSession.Attack.TakeInput(lOFrame, UWControlScheme.Ui.AttackKindSource, lISeat.UpInView(lOPointer), lISeat.AcrossInView(lOPointer),
            lOPointer.y / Mathf.Max(1f, Screen.height));
    }

    // ------------------------------------------------- IUWAttackScene

    public bool HoldsWeapon => mISeat.HoldsWeapon;

    public bool HoldsAttack => mISeat.HoldsAttack;

    public bool IsBusy => mISeat.IsBusy;

    public bool PressFree(in UWAttackFrameInput pOFrame)
    {
        return mISeat.PressFree(pOFrame);
    }

    public bool CanBegin(in UWAttackFrameInput pOFrame)
    {
        return mISeat.CanBegin(pOFrame);
    }

    public void OnLetGo()
    {
        mISeat.OnLetGo();
    }

    public IUWStrikeHost StrikeHost => mIShooter;

    /// <summary>The blow's show at the struck body (UWPlayerMelee.Show).</summary>
    public void ShowStrike(UWStrikeResult pOResult)
    {
        mOMelee.Show(pOResult);
    }

    public object Shooter => mIShooter;

    public void AimMissile(int piSpeedByte, out int piHeading, out int piPitch)
    {
        mIShooter.AimMissile(piSpeedByte, out piHeading, out piPitch);
    }

    public bool FightCommand => mISeat.FightCommand;

    public bool IsModal => mISeat.IsModal;
}

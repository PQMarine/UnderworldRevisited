using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SCENE'S SEATS AT THE PLAYER'S HAND (cleanup plan 2 phase G step G-f3e-1, 2026-12-19; D159 to D163): what each game's
/// front end gives the session's hand (UWSessionHand) - its scroll, the count box, the trap hosts, the throw's shooter.
/// The take and the put-down are the core's for both games; the picture chooses what and where and hands it over through
/// Hand, which seats the game's front end first. Until this step the first game's UWWorldPickup and UWPlayerThrow and the
/// second game's copies in UWWorldViewUw2 carried the sequences.
/// </summary>
public abstract class UWHandScene : IUWHandScene
{
    public abstract void Say(int piGeneralString);

    public abstract void SayLine(string psLine);

    public void PlaySound(int piEffect, int piVolume)
    {
        UWAudioService.PlayEffect(piEffect, piVolume);
    }

    public abstract bool AskCount(UWObject pOThing, int piMaximum);

    public IUWTrapHosts TrapHosts => UWTriggerSystem.Hosts;

    public abstract object Shooter { get; }

    /// <summary>The session's hand with this seat in it, null without a session.</summary>
    protected UWSessionHand fSeated()
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession == null)
            return null;

        lOSession.Hand.UseScene(this);

        return lOSession.Hand;
    }
}

/// <summary>The first game's seat: its scroll (Interaction), the classic drag's "Move how many?" (UWItemDrag), the player
/// as the shooter (Interaction's missile host).</summary>
public sealed class UWHandSceneUw1 : UWHandScene
{
    private static readonly UWHandSceneUw1 msSeat = new UWHandSceneUw1();

    /// <summary>The session's hand, seated for the first game.</summary>
    public static UWSessionHand Hand => msSeat.fSeated();

    /// <summary>A pictured thing the picker judged pickable, taken whole or piCount of it without asking (the modern E,
    /// the free pointer's drag, the world menu). True when it was taken.</summary>
    public static bool TakeWithoutAsking(UWEntityInfo pOEntity, int piCount, UWTakeDestination peTo)
    {
        UWSessionHand lOHand = Hand;

        return pOEntity != null && pOEntity.ObjectData != null && pOEntity.CanBePickedUp && lOHand != null
            && lOHand.Take(pOEntity.ObjectData, piCount, peTo) == UWTakeOutcome.Taken;
    }

    public override void Say(int piGeneralString)
    {
        if (UWScene.Interaction != null)
            UWScene.Interaction.AddGeneralMessage(piGeneralString);
    }

    public override void SayLine(string psLine)
    {
        if (UWScene.Interaction != null)
            UWScene.Interaction.AddMessage(psLine);
    }

    /// <summary>Only the classic drag from the world asks (UWItemDrag.TryBeginWorldDrag); its answer comes back from the
    /// prompt (UWItemDrag.fUpdateCountPrompt).</summary>
    public override bool AskCount(UWObject pOThing, int piMaximum)
    {
        return UWScene.ItemDrag != null && UWScene.ItemDrag.BeginWorldCount(piMaximum);
    }

    public override object Shooter => UWScene.Interaction;
}

/// <summary>The second game's seat: its scroll (UWGameScreenUw2.Say over its block 1), its count line
/// (UWGameScreenUw2.AskCount), the player's attack as the shooter (UWAttackUw2).</summary>
public sealed class UWHandSceneUw2 : UWHandScene
{
    private static readonly UWHandSceneUw2 msSeat = new UWHandSceneUw2();

    /// <summary>The session's hand, seated for the second game.</summary>
    public static UWSessionHand Hand => msSeat.fSeated();

    public override void Say(int piGeneralString)
    {
        DataImport lOData = UWGameSession.Current != null ? UWGameSession.Current.World.Data : null;

        if (lOData != null)
            UWGameScreenUw2.Say(UWText.Block(lOData, 1, piGeneralString, string.Empty));
    }

    public override void SayLine(string psLine)
    {
        UWGameScreenUw2.Say(psLine);
    }

    /// <summary>The classic screen's count line (and a conversation's): its answer goes back to the hand; a cancelled
    /// line answers nothing, the question goes with the next take.</summary>
    public override bool AskCount(UWObject pOThing, int piMaximum)
    {
        return UWGameScreenUw2.Current != null && UWGameScreenUw2.Current.AskCount(pOThing, piTaken =>
        {
            UWSessionHand lOHand = Hand;

            if (lOHand != null)
                lOHand.AnswerCount(piTaken);
        });
    }

    public override object Shooter => UWAttackUw2.Current;
}

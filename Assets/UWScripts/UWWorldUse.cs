using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// USING A THING IN THE WORLD (cleanup step 5.14, 2026-10-22: out of Interaction, which keeps the
/// public surface and forwards): the sight for talking to a creature, the conversation partners and
/// TalkTo's refusals; every other use goes to the session's (UWSessionUse with UWUseSceneUw1, cleanup
/// plan 2 G-f3e-2: the reach, the doors, UseObj's dispatch, the use trigger and the spell a thing
/// carries). Both schemes' gestures resolve to UseTarget, TalkTo and TalkToThing; the conversation
/// traps and the talking door start their conversations here too.
/// </summary>
public sealed class UWWorldUse
{
    private readonly Interaction mOInteraction;

    public UWWorldUse(Interaction pOInteraction)
    {
        mOInteraction = pOInteraction;
    }

    private UWDataImport.DataImport fData()
    {
        return mOInteraction.GameData;
    }

    private UWLevelLoader fLoader()
    {
        return mOInteraction.LevelLoader;
    }

    private UWInventory fInventory()
    {
        return mOInteraction.Inventory;
    }

    /// <summary>
    /// THE AUTOMATIC KEY: the scheme's (UWUiSchemePolicy.KeyUsedAutomatically, the modern one) and the player's switch
    /// (UWUserSettings.AutoKey, Gameplay, Aids; 2026-11-19, a wish from a forum post). Off, the key is used by hand as in
    /// the original, and the crosshair shows no key (UWModernWorldInput.GetCrosshairLock). The second game's since part
    /// U4e step 2 of the UW2 plan, through its own lock rule; one search for both since E7c (UWPlayerUse.KeyAtHand).
    /// </summary>
    public static bool KeyUsedAutomatically => UWControlScheme.Ui.Policy.KeyUsedAutomatically && UWUserSettings.AutoKey;

    /// <summary>
    /// Use: a creature with something to say is talked to (as far as the eye sees, no reach of its own: per user on the
    /// original, 2026-09-19; beyond the light's band nothing happens), anything else is the session's use (UWSessionUse,
    /// cleanup plan 2 G-f3e-2: player_3duse's reach and line, UseObj's dispatch, the use trigger and the thing's spell).
    /// Until G-f3e-2 the door, the use trigger first, the effects, the inscription and the spell were carried out here.
    /// </summary>
    public void UseTarget(UWEntityInfo pOTarget)
    {
        if (mOInteraction.LogUseAttempts)
        {
            Debug.Log(string.Format("[Use] Target={0} Id={1} IsDoor={2}",
                pOTarget == null ? "none" : pOTarget.name,
                pOTarget == null || pOTarget.ObjectData == null ? -1 : pOTarget.ObjectData.ID,
                pOTarget != null && pOTarget.IsDoor));
        }

        if (Interaction.IsCreatureEntity(pOTarget))
        {
            if (mOInteraction.IsWithinSight(pOTarget.transform.position))
                TalkTo(pOTarget);

            return;
        }

        if (pOTarget == null || pOTarget.ObjectData == null)
            return;

        UWSessionUse lOUse = UWUseSceneUw1.Use;

        if (lOUse != null)
            lOUse.Use(pOTarget.ObjectData);
    }

    /// <summary>
    /// TALK: the session's TalkTo (UWSessionTalk, cleanup plan 2 G-f3e-4a) - a creature's conversation or the refusal's
    /// line, the shrine's mantra, the princess, "You cannot talk to that!"; the conversation opens through the seat
    /// (UWUseSceneUw1.OpenConversation). True when a conversation opened. Until G-f3e-4a the refusals (fRefusesTalk with
    /// UWClickRules.CreatureAnswers; per user 2026-10-01: Oradinar, sent off by his own conversation, cannot be talked to;
    /// whoami 255, the Slasher of Veils and the animals, per user 2026-09-14) and the slot (whoami, or the class's
    /// conversation for 0 - the wisp on level 4, 0x7A, talks with 314, per user 2026-09-13) were worked out here.
    /// </summary>
    public bool TalkTo(UWEntityInfo pOTarget)
    {
        UWGameSession lOSession = UWGameSession.Current;

        return lOSession != null && UWUseSceneUw1.Use != null
            && lOSession.Talk.TalkTo(pOTarget != null ? pOTarget.ObjectData : null);
    }

    /// <summary>Talk mode over a thing that is no creature - the shrine, Arial on her wall, or the refusal: the same
    /// TalkTo.</summary>
    public void TalkToThing(UWEntityInfo pOTarget)
    {
        TalkTo(pOTarget);
    }

    /// <summary>A line of the conversation block (7) into the message scroll - "You get no
    /// response.", "You cannot talk to that!".</summary>
    public void AddConversationBlockMessage(int piIndex)
    {
        try
        {
            string lsMessage = fData().Strings.Blocks[UWConversations.PartnerNameStringBlock].Strings[piIndex];

            if (!string.IsNullOrWhiteSpace(lsMessage))
                mOInteraction.AddMessage(lsMessage.TrimEnd('\r', '\n'));
        }
        catch
        {
            // a missing entry is not an error
        }
    }

    /// <summary>Barrel, chest or nightstand in the world (see UWPlayerUse.UseContainer): the 3D-model
    /// containers of major class 5, minor class 1 (barrel 0x15B, chest 0x15D, nightstand 0x15E,
    /// which does nothing when used - UWUseDispatch).</summary>
    public static bool IsWorldContainer(UWEntityInfo pOTarget)
    {
        int liId = pOTarget != null && pOTarget.ObjectData != null ? pOTarget.ObjectData.ID : -1;
        return UWObjectMechanics.IsWorldContainer(liId);
    }

    /// <summary>Starts a conversation with an NPC the player did not click on - for the a_do trap 50, which knows its
    /// conversation partner via its object slot (see UWTriggerSystem.fFireConversationTrap), a critter that comes to talk
    /// and Garamon's burial: TalkTo as for a click (gronkify_talkto_player and crit_talk call it too), unless a
    /// conversation runs.</summary>
    public bool TryTalkToNpcData(UWObject pONpcData)
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (pONpcData == null || mOInteraction.ConversationScreen == null || UWConversationController.IsAnyOpen
            || lOSession == null || UWUseSceneUw1.Use == null)
            return false;

        return lOSession.Talk.TalkTo(pONpcData);
    }

    /// <summary>Starts a conversation without a counterpart in the world - for the talking door
    /// (a_do trap 42), whose conversation slot is hard-wired and belongs to no
    /// NPC.</summary>
    public bool BeginConversation(int piSlot)
    {
        return mOInteraction.ConversationScreen != null && fData() != null
            && !UWConversationController.IsAnyOpen
            && mOInteraction.ConversationScreen.Begin(fData(), null, piSlot);
    }
}

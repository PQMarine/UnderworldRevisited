using UWDataImport.UWData;

/// <summary>
/// Spell class 11 on the Unity side. The casting itself is engine-free since 2026-09-18
/// (UWMiscSpellRules, P3 of the engine separation); what stays here are the three spells
/// that go onto a CLICKED target - Unlock, Name Enchantment, Remove Trap - because they are
/// nothing but calls on the door lock and the Interaction. The constants the character and
/// the camera read are forwarded so their call sites stay as they were.
/// </summary>
public static class UWMiscSpell
{
    /// <summary>See UWMiscSpellRules.FreezeTimeEffectMinor.</summary>
    public const int FreezeTimeEffectMinor = UWMiscSpellRules.FreezeTimeEffectMinor;

    public const int RoamingSightEffectMinor = UWMiscSpellRules.RoamingSightEffectMinor;

    public const int SpeedEffectMinor = UWMiscSpellRules.SpeedEffectMinor;

    public const int TelekinesisEffectMinor = UWMiscSpellRules.TelekinesisEffectMinor;

    /// <summary>Spell class 11.</summary>
    public const int MajorClass = UWMiscSpellRules.MajorClass;

    // ------------------------------------------------- Class 11 target spells

    /// <summary>
    /// A class 11 spell that goes onto a clicked target in reach (see
    /// UWPendingSpell.fApplyTargetSpell): Unlock, Name Enchantment and Remove Trap.
    ///
    /// EACH SPEAKS FOR ITSELF, as obj_spells (UnderworldExhumed SPELLS.C, read 2026-10-12):
    /// Unlock says "The spell unlocks the lock." or "The spell has no discernable effect.",
    /// Name Enchantment is a look, Remove Trap on a thing without a trap says nothing, and any
    /// other minor (Strengthen Door) does nothing at all. Until 2026-10-12 a miss of Remove Trap
    /// or Name Enchantment printed "The spell has no discernable effect.".
    /// </summary>
    public static void CastOnTarget(int piMinorClass, UWEntityInfo pOTarget,
        Interaction pOInteraction, UWLevelLoader pOLevelLoader)
    {
        if (pOTarget == null || pOInteraction == null)
            return;

        switch (piMinorClass)
        {
            case UWMiscSpellRules.UnlockSpell:
                fUnlock(pOTarget, pOInteraction, pOLevelLoader);
                break;

            case UWMiscSpellRules.NameEnchantmentSpell:
                fNameEnchantment(pOTarget, pOInteraction);
                break;

            case UWMiscSpellRules.RemoveTrapSpell:
                fRemoveTrap(pOTarget.ObjectData, pOLevelLoader);
                break;
        }
    }

    /// <summary>
    /// The spell Remove Trap on a thing in the world (reference: trapdisarming.TrapDisarmSpell; Interaction's
    /// TryRemoveTrapWithSpell until cleanup plan 2 E7f).
    ///
    /// IT DOES NOT ASK AND ROLLS WITH FIXED VALUES: 45 for detecting, 45 for disarming (obj_spells, UnderworldExhumed
    /// SPELLS.C). Against the target 8, skill_check (SKILLCHK.C) adds 0 to 30 to 37 and always grades it 2: the spell
    /// never fails and never sets the trap off. (Until 2026-10-12 this said it could.) No trap on the thing: no word.
    /// </summary>
    private static void fRemoveTrap(UWObject pOThing, UWLevelLoader pOLevelLoader)
    {
        if (pOThing == null || pOLevelLoader == null || pOLevelLoader.CurrentLevel == null)
            return;

        if (UWTrapDisarming.SpellFinds(pOThing, pOLevelLoader.CurrentLevel.Masterlist))
            UWPlayerUse.Current.DisarmTrap(pOThing, UWTrapDisarming.SpellTrapSkill);
    }

    /// <summary>
    /// A class 11 target spell on an item in the inventory - see UWPendingSpell.ResolveInInventory.
    ///
    /// ALL THREE TAKE A CARRIED THING as one in the world (uw1 ui/INTERACT.C:710 hands the inventory click to
    /// ObjectActor, combat/SPELLS.C:734-757 obj_spells asks nothing about where it is; cleanup plan 2, G19, 2026-11-27 -
    /// until then only Name Enchantment, and Open and Remove Trap said nothing; the second game took carried things
    /// already): Open picks the lock of a carried chest with 45 ("The spell unlocks the lock." or "The spell has no
    /// discernable effect."), Remove Trap finds and clears a carried thing's trap, the poisoned potion's included, and
    /// says nothing when there is none.
    /// </summary>
    public static bool CastOnItem(int piMinorClass, UWObject pOItem, Interaction pOInteraction)
    {
        if (pOItem == null || pOInteraction == null)
            return false;

        switch (piMinorClass)
        {
            case UWMiscSpellRules.NameEnchantmentSpell:
                return pOInteraction.IdentifyItem(pOItem);

            case UWMiscSpellRules.UnlockSpell:
                pOInteraction.AddGeneralMessage(UWLockRules.CastUnlock(null, pOItem, UWLockRules.FindLoadedLock(pOItem)));
                return true;

            case UWMiscSpellRules.RemoveTrapSpell:
                string lsLine = pOInteraction.GameData != null && pOInteraction.GameData.Session.PlayerState.Record.CharacterUw1 != null
                    ? UWTrapDisarming.RemoveCarriedTrapWithSpell(pOItem, pOInteraction.GameData.Session.PlayerState.Record.CharacterUw1.InventoryRecords,
                        pOInteraction.GameData)
                    : null;

                if (!string.IsNullOrEmpty(lsLine))
                    pOInteraction.AddMessage(lsLine);

                return true;
        }

        return false;
    }

    /// <summary>
    /// Name Enchantment: the item is identified from now on, and the description comes
    /// along right away (see UWLoreCheck).
    ///
    /// This applies in the world as in the backpack - the spell explicitly also works on
    /// carried items (per user, 2026-09-10). CastOnItem takes the path there.
    ///
    /// WHAT CANNOT BE IDENTIFIED (a creature, a door, a directional thing) is simply looked at:
    /// the original's case is LookAt with the identify level, which describes anything
    /// lookable (obj_spells and LookAt, UnderworldExhumed SPELLS.C and LOOK.C, read 2026-10-12).
    /// </summary>
    private static void fNameEnchantment(UWEntityInfo pOTarget, Interaction pOInteraction)
    {
        if (pOTarget.ObjectData != null && pOInteraction.IdentifyItem(pOTarget.ObjectData))
            return;

        string lsLook = pOInteraction.GetLookDescription(pOTarget);

        if (!string.IsNullOrEmpty(lsLook))
            pOInteraction.AddMessage(lsLook);

        // And SpecialLook's line, which LookAt prints after the sentence (a spiked door,
        // 2026-10-15).
        string lsSpecial = pOInteraction.GetSpecialLookLine(pOTarget);

        if (!string.IsNullOrEmpty(lsSpecial))
            pOInteraction.AddMessage(lsSpecial);
    }

    /// <summary>
    /// Unlock: picks the lock of whatever is pointed at, a door or a barrel or chest, with a
    /// skill of 45 (UWLockRules.CastUnlock, read 2026-09-25 - the original's Unlock case hands
    /// UnlockDoor 0xFFD3). So difficulty 15 withstands it and a hard lock can resist; "The
    /// spell unlocks the lock." or "The spell has no discernable effect.". Until then ours
    /// always unlocked, only doors, and answered a failure with "That is not locked.".
    ///
    /// NO OPENING. Unlocking does not open the door - the same already applies to the
    /// key (see UWItemTargetUse, confirmed by user).
    /// </summary>
    private static bool fUnlock(UWEntityInfo pOTarget, Interaction pOInteraction,
        UWLevelLoader pOLevelLoader)
    {
        // A door's lock, else a chest's or barrel's - the one lookup the key, the pick and the
        // spell share (UWDoor.ResolveLockTarget, 2026-10-12).
        UWDoor.ResolveLockTarget(pOTarget, pOLevelLoader != null ? pOLevelLoader.CurrentLevel : null,
            out UWLockState lODoorLock, out UWObject lOContainerLock);

        pOInteraction.AddGeneralMessage(UWLockRules.CastUnlock(lODoorLock,
            lOContainerLock != null ? pOTarget.ObjectData : null, lOContainerLock));

        return true;
    }
}

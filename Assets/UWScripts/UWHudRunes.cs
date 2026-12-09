using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

/// <summary>
/// The HUD section "the rune shelf, the spell entry points, the active spell icons and the flask clicks".
/// Its own class since 2026-09-18 (stage two of the HUD rebuild); the owner hands in the game
/// data, the frame, the character, the interaction and the inventory through mOUi. UWGameUI
/// keeps the public entry points as forwards.
/// </summary>
public sealed class UWHudRunes
{
    private readonly UWGameUI mOUi;

    internal UWHudRunes(UWGameUI pOUi)
    {
        mOUi = pOUi;
    }

    // ------------------------------------------------- Selected runes

    /// <summary>
    /// The hollow between compass and life flask, in which the selected runes lie.
    ///
    /// Measured on the main screen (see the removed tool UWMainCropDump): the recessed area reaches
    /// from X 174 to 219 and from Y 136 to 153. Three rune tiles of 14 pixels each fit
    /// exactly with a spacing of 15 - the last one ends on the right edge.
    /// </summary>
    private const float SelectedRuneLeft = UWClassicLayout.RuneHollow.RuneLeft;

    private const float SelectedRuneTop = UWClassicLayout.RuneHollow.RuneTop;

    private const float SelectedRunePitch = UWClassicLayout.RuneHollow.RunePitch;

    /// <summary>
    /// THE SELECTION (cleanup 5.10, 2026-10-20): the runes in the hollow, how a click adds, puts,
    /// clears and loads them and the flag of the last cast live in the engine-free
    /// UWRuneShelfModel; this class draws them and is the Unity door the modern parts go through
    /// (the input-mode gate, the redraw). The modern hollow, rune panel and help window read
    /// Shelf.
    /// </summary>
    private readonly UWRuneShelfModel mOShelf = new UWRuneShelfModel();

    private RawImage[] mSelectedRuneImages;

    internal UWRuneShelfModel Shelf
    {
        get { return mOShelf; }
    }

    /// <summary>The selected runes, from left to right. Read by UWSavegameWriter for the
    /// save game.</summary>
    public System.Collections.Generic.IReadOnlyList<int> SelectedRunes
    {
        get { return mOShelf.Selected; }
    }

    /// <summary>
    /// Empties rune shelf and casting hollow and redraws both - for Armageddon
    /// (see UWMiscSpell). The bag itself lives in the player data
    /// (UWPlayerData.ClearRunes), the selection by contrast in UWRuneShelfModel.
    /// </summary>
    public void ClearRuneShelf()
    {
        mOShelf.Clear();

        fRefreshSelectedRunes();
        mOUi.Panel.fRefreshRunes();
    }

    /// <summary>Puts the given runes into the casting hollow, replacing what lay there - for the
    /// help window's spell list (a click equips a spell, per user 2026-09-27). The caller makes
    /// sure the runes are in the bag.</summary>
    internal void PutOnShelf(System.Collections.Generic.IReadOnlyList<int> pORunes)
    {
        mOShelf.Put(pORunes);

        fRefreshSelectedRunes();
    }

    /// <summary>For the modern rune panel (UWModernRunePanel): a rune into the hollow, appended on
    /// the right - from the fourth on the left one drops out, as on the shelf.</summary>
    internal void AddToShelf(int piRune)
    {
        if (fInAnotherInputMode())
            return;

        fAddRune(piRune);
    }

    /// <summary>
    /// ANOTHER INPUT MODE HOLDS THE RUNES: try_cast and mous_in_rune (UnderworldExhumed RUNES.C)
    /// return at once while GameInputMode is not 0 - a spell waiting for its target or aim, an
    /// item being used on something (UseThing), an item on the pointer. Neither a cast nor a
    /// rune click does anything then. Until 2026-10-13 ours cast anyway and the second spell
    /// replaced the waiting one (reference audit, spells UNCLEAR 3).
    /// </summary>
    internal bool InAnotherInputMode => fInAnotherInputMode();

    /// <summary>Whether the pointer lies on the casting hollow or, with the shelf shown, on a
    /// rune or the clear strip - where the original's try_cast and mous_in_rune swallow a click
    /// in another input mode, so a use mode must not end there (UWClassicUseMode.Update).</summary>
    internal bool IsPointerOverRunes(Vector2 pOScreenPos)
    {
        if (mOUi.ClassicScreen.IsPointerInOriginalArea(pOScreenPos, UWClickRules.RuneShelf, out int _, out int _))
            return true;

        if (!mOUi.Panel.Turn.IsAtRestOn(UWPanelTurn.SideEnum.Runes) || mOUi.Panel.mRuneRoot == null)
            return false;

        return fGetRuneUnderMouse(pOScreenPos) >= 0 || fIsInRuneClearArea(pOScreenPos);
    }

    /// <summary>GameInputMode is not 0: modes 1 to 3 (fHoldsInputMode) or the roaming view's 8 (uw1 combat/SPELLS.C:792 adds
    /// it; RUNES.C:122 mous_in_rune and :195 try_cast return for it too - cleanup plan 2, G13, 2026-11-27: until then a rune
    /// click, the modern panel and the action bar cast during Roaming Sight; the second game held them already).</summary>
    private bool fInAnotherInputMode()
    {
        return fHoldsInputMode() || UWRoamingSight.IsAnyRunning;
    }

    /// <summary>GameInputMode 1 to 3: a target spell or a missile's aim waiting, a thing on the pointer or used on another.</summary>
    private bool fHoldsInputMode()
    {
        if (mOUi.mOInteraction == null)
            mOUi.mOInteraction = mOUi.GetComponent<Interaction>();

        UWInventory lOInventory = UWScene.Inventory;

        return (mOUi.mOInteraction != null && mOUi.mOInteraction.IsSpellTargeting)
            || (lOInventory != null && (lOInventory.UseModeItem != null || lOInventory.CursorItem != null))
            || (UWModernBags.Instance != null && UWModernBags.Instance.IsUsing);
    }

    /// <summary>A rune into the hollow, appended on the right - from the fourth on the left one
    /// drops out, and the first rune after a cast starts a new shelf (UWRuneShelfModel.Add).</summary>
    private void fAddRune(int piRune)
    {
        mOShelf.Add(piRune);

        fRefreshSelectedRunes();
    }

    /// <summary>For the modern rune panel: the right button on a rune looks at it.</summary>
    internal void LookAtRune(int piRune)
    {
        fLookAtRune(piRune);
    }

    /// <summary>Casts what lies in the hollow - UWGameActions.CastShelf, the one entry of every
    /// trigger since cleanup 5.17 (2026-10-23): the modern rune panel's hollow and the rune
    /// hollow, a click into the classic hollow (fUpdateSpellCast), the pad's LT, and F8, the
    /// original's cast key: the same handler as a click into the hollow (PlayerAttemptsSpellCast in
    /// its key table; CastByKey until then).</summary>
    internal void CastShelf()
    {
        fCastSelectedRunes();
    }

    /// <summary>
    /// For the modern action bar (UWModernActionBar): casts a rune sequence by the same rules as
    /// the hollow, without touching what lies there. The caller makes sure the runes are in the
    /// bag.
    /// </summary>
    internal void CastSequence(int piSequence)
    {
        if (mOUi.mOInteraction == null)
            mOUi.mOInteraction = mOUi.GetComponent<Interaction>();

        if (mOUi.mOInteraction == null || mOUi.mOUWData == null || mOUi.mCharacter == null || fInAnotherInputMode())
            return;

        UWSpellCasting.CastRunes((piSequence >> 10) & 0x1F, (piSequence >> 5) & 0x1F, piSequence & 0x1F, fMakeSpellHost());
        fAfterModernCast();
    }

    /// <summary>
    /// THE MODERN SCHEME'S AIM (per user, 2026-10-04): the right button switches the pointer
    /// there, so the LEFT button gives the target (UWPendingSpell.UpdateTargeting). By the
    /// POINTER'S STATE: locked, a projectile flies at once towards the crosshair - one aims with
    /// the view already (Interaction.FirePendingSpell); free, it waits for the click and flies
    /// there, the original's target pointer showing - which also keeps the original's way of
    /// preparing a spell and loosing it later (the mana is paid on release). A spell that waits
    /// for a target (Open, Remove Trap, Name Enchantment) always waits: on the world, or on a bag
    /// slot (UWModernBags). Escape lets either go.
    /// </summary>
    private void fAfterModernCast()
    {
        if (mOUi.mOInteraction != null)
            mOUi.mOInteraction.AfterModernCast();
    }

    /// <summary>Clicks on the rune shelf: left selects a rune, right looks at it, and
    /// the strip at the bottom clears the selection.</summary>
    internal void fUpdateRuneClicks()
    {
        if (!mOUi.Panel.Turn.IsAtRestOn(UWPanelTurn.SideEnum.Runes) || mOUi.Panel.mRuneRoot == null)
            return;

        if (!UWPointer.HasMouse)
            return;

        bool lbLeft = UWMouseButtons.LeftPressed;
        bool lbRight = UWMouseButtons.RightPressed;

        if (!lbLeft && !lbRight)
            return;

        // mous_in_rune does nothing at all in another input mode - no clearing, no look, no rune.
        if (fInAnotherInputMode())
            return;

        Vector2 lOPosition = UWPointer.Position;

        // The clear strip first: it lies below the compartments and does not overlap
        // with them.
        if (lbLeft && fIsInRuneClearArea(lOPosition))
        {
            mOShelf.Clear();
            fRefreshSelectedRunes();

            return;
        }

        int liRune = fGetRuneUnderMouse(lOPosition);

        if (liRune < 0)
            return;

        if (lbRight)
        {
            fLookAtRune(liRune);

            return;
        }

        // Appended on the right; from the fourth on the left one drops out.
        fAddRune(liRune);
    }

    /// <summary>Which rune lies under the pointer? The original's gapless cells
    /// (UWRuneTabletGeometry.RuneCellAt, decision 27, 2026-10-20), only for a rune whose picture is
    /// shown. Until cleanup 5.10 RectangleContainsScreenPoint on each 16 x 16 picture, then the
    /// same pictures in the model, with gaps between them.</summary>
    private int fGetRuneUnderMouse(Vector2 pOScreenPos)
    {
        RawImage[] lOImages = mOUi.Panel.mRuneSlotImages;

        if (lOImages == null || !fToShelf(pOScreenPos, out Vector2 lOLocal))
            return -1;

        return UWRuneTabletGeometry.Uw1.RuneCellAt(lOLocal.x, -lOLocal.y,
            liRune => liRune < lOImages.Length && lOImages[liRune] != null && lOImages[liRune].enabled);
    }

    /// <summary>Is the pointer on the clear strip? Computed in panel coordinates,
    /// because the strip has no hit area of its own.</summary>
    private bool fIsInRuneClearArea(Vector2 pOScreenPos)
    {
        if (!fToShelf(pOScreenPos, out Vector2 lOLocal))
            return false;

        // mRuneRoot has its pivot at top left, Y runs negative downwards.
        return lOLocal.x >= 0f && lOLocal.x <= UWHudPanel.PanelWidth
            && UWRuneTabletGeometry.Uw1.IsClearStrip(-lOLocal.y);
    }

    /// <summary>A screen point in the rune page's own coordinates (mRuneRoot, pivot at the top
    /// left, Y negative downwards), wherever the frame and the panel lie.</summary>
    private bool fToShelf(Vector2 pOScreenPos, out Vector2 pOLocal)
    {
        pOLocal = Vector2.zero;

        return mOUi.Panel.mRuneRoot != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
            mOUi.Panel.mRuneRoot, pOScreenPos, null, out pOLocal);
    }

    /// <summary>Right click on a rune: the same look message as for an item
    /// in the backpack. For that an object of the matching id is built - no real objects
    /// lie on the shelf, only the ownership state from the bit field.</summary>
    private void fLookAtRune(int piRune)
    {
        if (mOUi.mOInteraction == null)
            mOUi.mOInteraction = mOUi.GetComponent<Interaction>();

        if (mOUi.mOInteraction == null)
            return;

        // A stand-in from the factory, without a count and at full quality, so that no number
        // and no condition word slips into the message.
        UWObject lORune = UWObjectFactory.Create(UWPlayerData.FirstRuneObjectId + piRune,
            mOUi.mOUWData != null ? mOUi.mOUWData.CommonObjectProperties : null, 0, UWObjectIds.MaxQuality);

        string lsMessage = mOUi.mOInteraction.DescribeInventoryItem(lORune);

        if (!string.IsNullOrEmpty(lsMessage))
            mOUi.mOInteraction.AddMessage(lsMessage);
    }

    /// <summary>Draws the selected runes into the hollow. The pictures hang on the game frame,
    /// NOT on the rotation node - the hollow belongs to the main screen and does not rotate along.</summary>
    internal void fRefreshSelectedRunes()
    {
        if (mOUi.mGameFrame == null || mOUi.mOUWData == null)
            return;

        if (mSelectedRuneImages == null)
            mSelectedRuneImages = new RawImage[UWRuneShelfModel.Capacity];

        for (int liSlot = 0; liSlot < mSelectedRuneImages.Length; liSlot++)
        {
            if (mSelectedRuneImages[liSlot] == null)
            {
                GameObject lOObject = new GameObject("SelectedRune" + liSlot,
                    typeof(RectTransform), typeof(RawImage));
                lOObject.transform.SetParent(mOUi.mGameFrame, false);

                RectTransform lORect = (RectTransform)lOObject.transform;
                lORect.anchorMin = new Vector2(0f, 1f);
                lORect.anchorMax = new Vector2(0f, 1f);
                lORect.pivot = new Vector2(0f, 1f);
                lORect.anchoredPosition = new Vector2(
                    SelectedRuneLeft + (liSlot * SelectedRunePitch), -SelectedRuneTop);

                mSelectedRuneImages[liSlot] = lOObject.GetComponent<RawImage>();
                mSelectedRuneImages[liSlot].raycastTarget = false;

                // Below the dragons: the right dragon's head lies over the rune hollow (per user,
                // 2026-09-14). The runes are created later than the dragons, so they are moved in
                // front of them in the drawing order.
                if (mOUi.Classic.Dragons != null)
                    lOObject.transform.SetSiblingIndex(mOUi.Classic.Dragons.FirstSiblingIndex);
            }

            RawImage lOImage = mSelectedRuneImages[liSlot];

            if (liSlot >= mOShelf.Selected.Count)
            {
                lOImage.enabled = false;
                continue;
            }

            UWTexture lOSource = mOUi.mOUWData.Textures.GetTextureByType(
                UWTexture.TextureTypes.OBJECTS,
                UWPlayerData.FirstRuneObjectId + mOShelf.Selected[liSlot]);

            if (lOSource == null)
            {
                lOImage.enabled = false;
                continue;
            }

            UWIconPalette.Apply(lOImage);

            // Shared (UWIconCache): until 2026-10-19 every refresh made new textures that nothing
            // destroyed (B33).
            lOImage.texture = UWIconCache.Texture(lOSource, mOUi.TextureFilterMode);
            ((RectTransform)lOImage.transform).sizeDelta =
                new Vector2(lOSource.Width, lOSource.Height);
            lOImage.enabled = true;
        }
    }

    /// <summary>
    /// A left click into the hollow casts the selected runes - see fCastSelectedRunes. The
    /// recessed area itself is the hit area, not the runes in it: anywhere inside triggers,
    /// also on an empty slot and with an empty hollow (tested per user in the original,
    /// 2026-09-03); a right click does nothing. THE AREA IS THE ORIGINAL'S since 2026-09-26
    /// (UWClickRules.RuneShelf, x 176 to 222, rows 139 to 155); ours was drawn two or three
    /// pixels up and left of it.
    /// </summary>
    internal void fUpdateSpellCast()
    {
        // NOT WHILE THE VIEW ROAMS (per user, 2026-09-27: the prepared spell cannot be cast in
        // the original during Roaming Sight). Only the click; whether F8 is refused as well was
        // not tested.
        if (!UWPointer.HasMouse || !UWMouseButtons.LeftPressed
            || UWRoamingSight.IsAnyRunning)
            return;

        Vector2 lOPosition = UWPointer.Position;

        if (!mOUi.ClassicScreen.IsPointerInOriginalArea(lOPosition, UWClickRules.RuneShelf, out int _, out int _))
            return;

        mOUi.Actions.CastShelf();
    }

    /// <summary>
    /// The engine-free spell rules (UWSpellCasting and the class rules next to it, P3 of the
    /// engine separation, 2026-09-18) see the game through mOUi host - built per cast, because
    /// the level loader and the interaction can change between casts.
    /// </summary>
    private UWSpellHost fMakeSpellHost()
    {
        if (mOUi.mOInteraction == null)
            mOUi.mOInteraction = mOUi.GetComponent<Interaction>();

        mOUi.Map.fEnsureLevelLoader();

        return new UWSpellHost(mOUi.mCharacter, mOUi.mOInteraction, mOUi.Map.mOLevelLoader, mOUi.mOUWData, mOUi);
    }

    /// <summary>F9, the original's track key: the Detect Monsters search with the player's Track
    /// skill (UWMiscSpellRules.Track).</summary>
    internal void TrackByKey()
    {
        if (mOUi.mCharacter == null || mOUi.mOUWData == null)
            return;

        UWMiscSpellRules.Track(fMakeSpellHost(), mOUi.mCharacter.Vitals.GetSkill(UWPlayerData.Skill.Track));
    }

    /// <summary>Casts the selected runes - the rules (lookup, circle, mana, skill check,
    /// no-magic check, backfire, effect) are in UWSpellCasting.CastRunes.</summary>
    private void fCastSelectedRunes()
    {
        if (mOUi.mOInteraction == null)
            mOUi.mOInteraction = mOUi.GetComponent<Interaction>();

        if (mOUi.mOInteraction == null || mOUi.mOUWData == null || mOUi.mCharacter == null || fInAnotherInputMode())
            return;

        mOShelf.NoteCast();

        UWSpellCasting.CastRunes(mOShelf.RuneInSlot(0), mOShelf.RuneInSlot(1), mOShelf.RuneInSlot(2), fMakeSpellHost());
        fAfterModernCast();
    }

    /// <summary>
    /// Casts the spell of an item - a wand, for example. Without the rules of rune casting:
    /// no circle, no mana, no skill check (UWSpellCasting.CastFromObject).
    /// </summary>
    /// <param name="pbFireImmediately">For a projectile spell send it off immediately, instead of
    /// waiting for another click - the click that applied the wand already gives the
    /// direction.</param>
    /// <returns>True if mOUi spell exists and was cast.</returns>
    public bool CastSpellFromObject(int piSpellIndex, bool pbFireImmediately)
    {
        return UWSpellCasting.CastFromObject(piSpellIndex, pbFireImmediately, fMakeSpellHost());
    }

    /// <summary>Casts a spell via its classes instead of via its place in the spell list -
    /// for the a_spelltrap (UWSpellCasting.CastByClass).</summary>
    public bool CastSpellByClass(int piMajorClass, int piMinorClass)
    {
        return UWSpellCasting.CastByClass(piMajorClass, piMinorClass, fMakeSpellHost());
    }

    /// <summary>For the spell host: the three icons show the active effects anew.</summary>
    public void RefreshSpellIcons()
    {
        fRefreshSpellIcons();
    }

    /// <summary>Takes over the three spell slots from the save game (UWRuneShelfModel.Load); the
    /// pictures follow once the interface is built (UWGameUI.Init).</summary>
    internal void fLoadSelectedRunes()
    {
        mOShelf.Load(mOUi.mOUWData != null ? mOUi.mOUWData.Session.PlayerState.Record.CharacterUw1 : null);
    }

    /// <summary>
    /// The icons of the active spells, left of the compass.
    ///
    /// POSITION the original's (UWClassicLayout.ActiveSpells, PANELS.C spell_x): 86, 69 and 52,
    /// all at row 136, and behind the dragons.
    ///
    /// The FIRST spell lies on the right, further ones attach to the left.
    /// </summary>
    private const float SpellIconRight = UWClassicLayout.ActiveSpells.Right;

    private const float SpellIconTop = UWClassicLayout.ActiveSpells.Top;

    private const float SpellIconPitch = UWClassicLayout.ActiveSpells.Pitch;

    private RawImage[] mSpellIconImages;

    /// <summary>Redraws the icons when something has changed about the active spells.
    /// Needed because they also expire by themselves and not only on casting.</summary>
    internal void fRefreshSpellIconsIfChanged()
    {
        if (mOUi.mCharacter == null || miSpellIconVersion == mOUi.mCharacter.Vitals.ActiveSpellVersion)
            return;

        miSpellIconVersion = mOUi.mCharacter.Vitals.ActiveSpellVersion;

        fRefreshSpellIcons();
    }

    private int miSpellIconVersion = -1;

    private void fRefreshSpellIcons()
    {
        if (mOUi.mGameFrame == null || mOUi.mOUWData == null || mOUi.mCharacter == null)
            return;

        if (mSpellIconImages == null)
            mSpellIconImages = new RawImage[UWPlayerVitals.MaxActiveSpells];

        for (int liSlot = 0; liSlot < mSpellIconImages.Length; liSlot++)
        {
            if (mSpellIconImages[liSlot] == null)
            {
                GameObject lOObject = new GameObject("SpellIcon" + liSlot,
                    typeof(RectTransform), typeof(RawImage));
                lOObject.transform.SetParent(mOUi.mGameFrame, false);

                RectTransform lORect = (RectTransform)lOObject.transform;
                lORect.anchorMin = new Vector2(0f, 1f);
                lORect.anchorMax = new Vector2(0f, 1f);
                lORect.pivot = new Vector2(0f, 1f);
                lORect.anchoredPosition = new Vector2(
                    SpellIconRight - (liSlot * SpellIconPitch), -SpellIconTop);

                mSpellIconImages[liSlot] = lOObject.GetComponent<RawImage>();
                mSpellIconImages[liSlot].raycastTarget = false;

                // Below the dragons, as the original's sprites (per user 2026-11-14: the third icon lies
                // behind the left dragon there). Created later than the dragons, so moved in front of
                // them in the drawing order, as the selected runes.
                if (mOUi.Classic != null && mOUi.Classic.Dragons != null)
                    lOObject.transform.SetSiblingIndex(mOUi.Classic.Dragons.FirstSiblingIndex);
            }

            RawImage lOImage = mSpellIconImages[liSlot];

            if (liSlot >= mOUi.mCharacter.Vitals.ActiveSpells.Count)
            {
                lOImage.enabled = false;
                continue;
            }

            UWActiveSpellEffect lOSpell = mOUi.mCharacter.Vitals.ActiveSpells[liSlot];

            int liIcon = UWRunicMagic.GetIconIndex(lOSpell.MajorClass, lOSpell.MinorClass);

            UWTexture lOSource = liIcon >= UWRunicMagic.NoIcon
                ? null
                : mOUi.mOUWData.Textures.GetTextureByType(UWTexture.TextureTypes.SPELLS, liIcon);

            if (lOSource == null)
            {

                lOImage.enabled = false;
                continue;
            }

            // The torch icon of In Lor flickers like the torch itself - that is now done by
            // the shader via the rotation table, previously UWCycledIcon pre-baked the steps.
            UWIconPalette.Apply(lOImage);

            // Shared (UWIconCache): until 2026-10-19 every change of the active spells made new
            // textures that nothing destroyed (B33).
            lOImage.texture = UWIconCache.Texture(lOSource, mOUi.TextureFilterMode);
            ((RectTransform)lOImage.transform).sizeDelta =
                new Vector2(lOSource.Width, lOSource.Height);
            lOImage.enabled = true;
        }
    }

    /// <summary>The two flasks report their level. Both buttons do the same (per
    /// user on the original, 2026-09-04).</summary>
    private const int VitalityMessage = 90;

    private const int ManaMessage = 91;

    /// <summary>Between number and maximum there is simply mOUi word. No string entry
    /// exists for it - the reference hard-codes it the same way (msg.flask.out_of).</summary>
    private static string OutOfText => UWText.T("msg.flask.out_of");

    internal void fUpdateFlaskClicks()
    {
        if (mOUi.mCharacter == null || !UWPointer.HasMouse)
            return;

        if (!UWMouseButtons.LeftPressed
            && !UWMouseButtons.RightPressed)
            return;

        // THE ORIGINAL'S AREA since 2026-09-26 (UWClickRules.Flasks and FlaskAt): one area over
        // both flasks and the chain; the chain's part of it turns the panel like the chain's own
        // area (UWHudPanel), and the vitality comes after the poison line.
        Vector2 lOPosition = UWPointer.Position;

        if (!mOUi.ClassicScreen.IsPointerInOriginalArea(lOPosition, UWClickRules.Flasks, out int liX, out int liY))
            return;

        switch (UWClickRules.FlaskAt(liX, liY))
        {
            case UWClickRules.FlaskPart.Vitality:
                fDescribePoison(UWClickRules.PoisonDegree(mOUi.mCharacter.Vitals.Poison));
                fDescribeFlask(VitalityMessage, mOUi.mCharacter.Vitals.CurrentHP, mOUi.mCharacter.Vitals.MaxHP);
                break;

            case UWClickRules.FlaskPart.Mana:
                fDescribeFlask(ManaMessage, mOUi.mCharacter.Vitals.CurrentMana, mOUi.mCharacter.Vitals.MaxMana);
                break;

            case UWClickRules.FlaskPart.Chain:
                mOUi.Panel.TogglePanelSide();
                break;
        }
    }

    /// <summary>A flask's message, as a click on it in the classic frame gives (Classic Wide,
    /// UWModernClassicFrame): the poison first for the vitality.</summary>
    internal void DescribeFlask(UWClickRules.FlaskPart pePart)
    {
        if (mOUi.mCharacter == null)
            return;

        if (pePart == UWClickRules.FlaskPart.Vitality)
        {
            fDescribePoison(UWClickRules.PoisonDegree(mOUi.mCharacter.Vitals.Poison));
            fDescribeFlask(VitalityMessage, mOUi.mCharacter.Vitals.CurrentHP, mOUi.mCharacter.Vitals.MaxHP);
        }
        else if (pePart == UWClickRules.FlaskPart.Mana)
        {
            fDescribeFlask(ManaMessage, mOUi.mCharacter.Vitals.CurrentMana, mOUi.mCharacter.Vitals.MaxMana);
        }
    }

    /// <summary>"You are ", the degree, " poisoned." - block 1 in our numbering 92, 85 + degree
    /// and 93, before the vitality line while poisoned (PrintFlaskHealthManaMessage).</summary>
    private const int YouAreMessage = 92;

    private const int FirstPoisonDegreeMessage = 85;

    private const int PoisonedMessage = 93;

    private void fDescribePoison(int piDegree)
    {
        if (piDegree < 0 || mOUi.mOUWData == null)
            return;

        if (mOUi.mOInteraction == null)
            mOUi.mOInteraction = mOUi.GetComponent<Interaction>();

        if (mOUi.mOInteraction == null)
            return;

        try
        {
            mOUi.mOInteraction.AddMessage(
                mOUi.mOUWData.GetGeneralMessage(YouAreMessage).TrimEnd('\r', '\n')
                + mOUi.mOUWData.GetGeneralMessage(FirstPoisonDegreeMessage + piDegree).TrimEnd('\r', '\n')
                + mOUi.mOUWData.GetGeneralMessage(PoisonedMessage).TrimEnd('\r', '\n'));
        }
        catch
        {
            // A missing string entry is not an error - then no message comes.
        }
    }

    /// <summary>Assembles the message from the string start and the two numbers. The
    /// entry already ends with a space.</summary>
    private void fDescribeFlask(int piMessage, int piCurrent, int piMaximum)
    {
        if (mOUi.mOInteraction == null)
            mOUi.mOInteraction = mOUi.GetComponent<Interaction>();

        if (mOUi.mOInteraction == null || mOUi.mOUWData == null)
            return;

        try
        {
            string lsStart = mOUi.mOUWData.GetGeneralMessage(piMessage);

            if (string.IsNullOrEmpty(lsStart))
                return;

            mOUi.mOInteraction.AddMessage(string.Format("{0}{1}{2}{3}",
                lsStart.TrimEnd('\r', '\n'),
                piCurrent, OutOfText, piMaximum));
        }
        catch
        {
            // A missing string entry is not an error - then no message comes.
        }
    }

    /// <summary>Click on a spell icon: left ends the spell, right names it including
    /// its state.</summary>
    internal void fUpdateSpellIconClicks()
    {
        if (mSpellIconImages == null || mOUi.mCharacter == null
            || !UWPointer.HasMouse)
            return;

        bool lbLeft = UWMouseButtons.LeftPressed;
        bool lbRight = UWMouseButtons.RightPressed;

        if (!lbLeft && !lbRight)
            return;

        // THE ORIGINAL'S AREA since 2026-09-26 (UWClickRules.ActiveSpells and
        // ActiveSpellSlotAt): 16 columns per slot from the right, the first slot at x 84 to 99 -
        // the pictures sat one column right of that.
        Vector2 lOPosition = UWPointer.Position;

        if (!mOUi.ClassicScreen.IsPointerInOriginalArea(lOPosition, UWClickRules.ActiveSpells, out int liX, out int _))
            return;

        int liSlot = UWClickRules.ActiveSpellSlotAt(liX);

        if (liSlot < 0 || liSlot >= mOUi.mCharacter.Vitals.ActiveSpells.Count)
            return;

        if (fSpellIconsRest())
            return;

        if (lbLeft)
            mOUi.mCharacter.Vitals.CancelActiveSpell(liSlot);
        else
            fDescribeActiveSpell(liSlot);

        fRefreshSpellIcons();
    }

    /// <summary>Names the active spell and how stable it still is. The name comes by
    /// the ICON number from block 6, the state from block 1 from 138 on.</summary>
    private void fDescribeActiveSpell(int piSlot)
    {
        if (mOUi.mOInteraction == null)
            mOUi.mOInteraction = mOUi.GetComponent<Interaction>();

        string lsText = ActiveSpellText(piSlot);

        if (mOUi.mOInteraction != null && !string.IsNullOrEmpty(lsText))
            mOUi.mOInteraction.AddMessage(lsText);
    }

    /// <summary>GameInputMode 1 to 3, where try_clear returns (cleanup plan 2, U12, 2026-11-27; uw1 RUNES.C:165): a thing on
    /// the pointer or used on another, a target spell or a missile's aim waiting - the roaming view (8) lets it. The
    /// second game's UWGameScreenUw2.fClickActiveSpell asks the same, for the classic page and the modern row.</summary>
    private bool fSpellIconsRest()
    {
        return fHoldsInputMode() || (mOUi.mOInteraction != null && mOUi.mOInteraction.IsRangedTargeting);
    }

    /// <summary>For the modern HUD's active spells (UWModernHud): the left button names it in the
    /// messages, the right button ends it - the classic page's two the other way round.</summary>
    internal void DescribeActiveSpell(int piSlot)
    {
        if (!fSpellIconsRest())
            fDescribeActiveSpell(piSlot);
    }

    internal void CancelActiveSpell(int piSlot)
    {
        if (mOUi.mCharacter == null || piSlot < 0 || piSlot >= mOUi.mCharacter.Vitals.ActiveSpells.Count || fSpellIconsRest())
            return;

        mOUi.mCharacter.Vitals.CancelActiveSpell(piSlot);
        fRefreshSpellIcons();
    }

    /// <summary>The name of an active spell and how stable it still is ("Light is stable"), empty
    /// for none - the message of a click, and the modern HUD's hover text.</summary>
    internal string ActiveSpellText(int piSlot)
    {
        if (mOUi.mCharacter == null || piSlot < 0 || piSlot >= mOUi.mCharacter.Vitals.ActiveSpells.Count)
            return string.Empty;

        UWActiveSpellEffect lOSpell = mOUi.mCharacter.Vitals.ActiveSpells[piSlot];

        int liIcon = UWRunicMagic.GetIconIndex(lOSpell.MajorClass, lOSpell.MinorClass);

        string lsName = UWRunicMagic.GetEffectName(liIcon, mOUi.mOUWData.Strings);

        if (string.IsNullOrEmpty(lsName))
            return string.Empty;

        // 138 " is nearly done", 139 " is unstable", 140 " is stable": two or less is nearly
        // done, up to ten unstable (UnderworldExhumed RUNES.C try_clear). Until 2026-10-12 two
        // already counted as unstable.
        int liStateMessage = 138;

        if (lOSpell.Stability > 2)
            liStateMessage = lOSpell.Stability <= 0xA ? 139 : 140;

        string lsState = string.Empty;

        try
        {
            lsState = mOUi.mOUWData.GetGeneralMessage(liStateMessage).TrimEnd('\r', '\n');
        }
        catch
        {
            // Without state text the name stands alone.
        }

        return lsName + lsState;
    }

    /// <summary>Pointer while a projectile spell waits for its target - number 9, as in
    /// the reference.</summary>
    internal const int SpellTargetCursor = 9;

    /// <summary>The bluish cross with which you click the target of a class 7 spell
    /// (described per user, 2026-09-07). The reference uses the same
    /// pointer 10 for it (uimanager.mousecursor.SetCursorToCursor(10)).</summary>
    internal const int TargetSpellCursor = 10;
}

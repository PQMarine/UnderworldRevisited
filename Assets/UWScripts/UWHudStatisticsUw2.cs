using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S STATISTICS PAGE on the classic screen (cleanup plan 2 phase F step F-e5b: out of UWGameScreenUw2,
/// the code as it was; UW1's statistics are UWHudPanel's): PANELS.GR 2 and its lines, what they say from UWCharacterSheet
/// (F-c3, D71), followed while the page is open. The panel's window, its slide and the press that pages the skills
/// (fScrollSkills) stay the screen's; it asks PageSkills and UpdateSkillRows.
/// </summary>
internal sealed class UWHudStatisticsUw2
{
    internal UWHudStatisticsUw2(UWGameScreenUw2 pOScreen)
    {
        mOScreen = pOScreen;
    }

    private readonly UWGameScreenUw2 mOScreen;

    private static readonly UWSessionControllerUw2 msOSession = UWSessionControllerUw2.Current;

    /// <summary>The panel's statistics page, the group the lines are on.</summary>
    private RectTransform mOPage;

    private RawImage mOStatName;

    private RawImage mOStatClass;

    private RawImage mOStatLevel;

    private RawImage[] mOStatAttributes;

    private RawImage mOStatVitality;

    private RawImage mOStatMana;

    private RawImage mOStatExperience;

    private RawImage[] mOSkillNames;

    private RawImage[] mOSkillValues;

    /// <summary>The statistics page: PANELS.GR 2 and the places of its lines.</summary>
    internal void Build(RectTransform pOPage)
    {
        mOPage = pOPage;

        Sprite lOPage = UWGameScreenUw2.WholeSprite(mOScreen.Picture(UWTexture.TextureTypes.PANELS, 2, false));

        UWGameScreenUw2.ImageIn(mOPage, "StatisticsPicture", UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, UWGameScreenUw2.SpriteWidth(lOPage), UWGameScreenUw2.SpriteHeight(lOPage), lOPage);

        mOStatName = mOScreen.TextImage(mOPage, "StatName", UWClassicLayoutUw2.Statistics.Left, UWGameScreenUw2.Row(UWClassicLayoutUw2.Statistics.NameY));
        mOStatClass = mOScreen.TextImage(mOPage, "StatClass", UWClassicLayoutUw2.Statistics.Left, UWGameScreenUw2.Row(UWClassicLayoutUw2.Statistics.ClassY));
        mOStatLevel = mOScreen.TextImage(mOPage, "StatLevel", UWClassicLayoutUw2.Statistics.Right, UWGameScreenUw2.Row(UWClassicLayoutUw2.Statistics.ClassY));
        mOStatAttributes = new RawImage[3];

        for (int liAt = 0; liAt < mOStatAttributes.Length; liAt++)
        {
            mOStatAttributes[liAt] = mOScreen.TextImage(mOPage, "StatAttribute" + liAt, UWClassicLayoutUw2.Statistics.Right,
                UWGameScreenUw2.Row(((2 - liAt) * UWClassicLayoutUw2.Statistics.RowStep) + UWClassicLayoutUw2.Statistics.AttributeBaseY));
        }

        mOStatVitality = mOScreen.TextImage(mOPage, "StatVitality", UWClassicLayoutUw2.Statistics.Right, UWGameScreenUw2.Row(UWClassicLayoutUw2.Statistics.VitalityY));
        mOStatMana = mOScreen.TextImage(mOPage, "StatMana", UWClassicLayoutUw2.Statistics.Right, UWGameScreenUw2.Row(UWClassicLayoutUw2.Statistics.ManaY));
        mOStatExperience = mOScreen.TextImage(mOPage, "StatExperience", UWClassicLayoutUw2.Statistics.Right, UWGameScreenUw2.Row(UWClassicLayoutUw2.Statistics.ExperienceY));
        mOSkillNames = new RawImage[UWClassicLayoutUw2.Statistics.SkillRows];
        mOSkillValues = new RawImage[UWClassicLayoutUw2.Statistics.SkillRows];

        for (int liRow = 0; liRow < mOSkillNames.Length; liRow++)
        {
            float lfTop = UWGameScreenUw2.Row(UWClassicLayoutUw2.Statistics.SkillY - (liRow * UWClassicLayoutUw2.Statistics.RowStep));

            mOSkillNames[liRow] = mOScreen.TextImage(mOPage, "SkillName" + liRow, UWClassicLayoutUw2.Statistics.Left, lfTop);
            mOSkillValues[liRow] = mOScreen.TextImage(mOPage, "SkillValue" + liRow, UWClassicLayoutUw2.Statistics.Right, lfTop);
        }
    }

    /// <summary>What the statistics page shows of the numbers that move: experience, vitality, mana.</summary>
    private long mlStatsExperience = -1;

    private int miStatsVitals = -1;

    private int fStatsVitals => UWPlayerRecordUw2.Vitality(msOSession.Player) | (UWPlayerRecordUw2.Mana(msOSession.Player) << 8);

    /// <summary>The open page follows them (player_get_exp's redraw, panel_check_hpmp).</summary>
    internal void Follow()
    {
        if (msOSession.Player != null && mOPage.gameObject.activeSelf
            && (UWPlayerRecordUw2.Experience(msOSession.Player) != mlStatsExperience || fStatsVitals != miStatsVitals
                || fBindSheet(mOSheet).Signature != miSheetSignature))
            Update();
    }

    /// <summary>Every number the sheet showed last (UWCharacterSheet.Signature): the vitals' own, which the page reads.</summary>
    private int miSheetSignature;

    /// <summary>The statistics page's lines (RedispStat): FONT_5X6I, the header and numbers in 0xC4, the
    /// skill rows in 0xC9 - what they say from UWCharacterSheet (F-c3: the record's character, the live vitals, this
    /// game's list and words; until then read from the record here).</summary>
    internal void Update()
    {
        UWPlayerFile lOPlayer = msOSession.Player;
        int liHeader = UWClassicLayoutUw2.Statistics.HeaderColour;
        float lfRight = UWClassicLayoutUw2.Statistics.Right;
        UWFonts.FontType leFont = UWFonts.FontType.Italic;

        if (lOPlayer == null)
        {
            foreach (RawImage lOImage in mOPage.GetComponentsInChildren<RawImage>(true))
                UWTextLabel.Hide(lOImage);

            return;
        }

        UWCharacterSheet lOSheet = fBindSheet(mOSheet);

        mOScreen.SetText(mOStatName, leFont, lOSheet.Name, liHeader, UWGameScreenUw2.AlignEnum.Centre,
            UWClassicLayoutUw2.Statistics.Left + (UWClassicLayoutUw2.Statistics.NameWidth / 2));
        mOScreen.SetText(mOStatClass, leFont, lOSheet.ClassName, liHeader, UWGameScreenUw2.AlignEnum.Left, UWClassicLayoutUw2.Statistics.Left);
        mOScreen.SetText(mOStatLevel, leFont, lOSheet.LevelText, liHeader, UWGameScreenUw2.AlignEnum.Right, lfRight);
        mOScreen.SetText(mOStatAttributes[0], leFont, lOSheet.Value(0), liHeader, UWGameScreenUw2.AlignEnum.Right, lfRight);
        mOScreen.SetText(mOStatAttributes[1], leFont, lOSheet.Value(1), liHeader, UWGameScreenUw2.AlignEnum.Right, lfRight);
        mOScreen.SetText(mOStatAttributes[2], leFont, lOSheet.Value(2), liHeader, UWGameScreenUw2.AlignEnum.Right, lfRight);
        mOScreen.SetText(mOStatVitality, leFont, lOSheet.Value(3), liHeader, UWGameScreenUw2.AlignEnum.Right, lfRight);
        mOScreen.SetText(mOStatMana, leFont, lOSheet.Value(4), liHeader, UWGameScreenUw2.AlignEnum.Right, lfRight);
        mlStatsExperience = UWPlayerRecordUw2.Experience(lOPlayer);
        miStatsVitals = fStatsVitals;
        miSheetSignature = lOSheet.Signature;
        mOScreen.SetText(mOStatExperience, leFont, lOSheet.Value(5), liHeader, UWGameScreenUw2.AlignEnum.Right, lfRight);

        UpdateSkillRows();
    }

    /// <summary>The page's sheet: the original's spelling, this game's list (the points first), six rows.</summary>
    private readonly UWCharacterSheet mOSheet = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original, UWClassicLayoutUw2.Statistics.SkillRows);

    /// <summary>The sheet bound as the modern page binds it (UWModernSessionUw2.BindSheet): the record's character, the
    /// live vitals.</summary>
    private UWCharacterSheet fBindSheet(UWCharacterSheet pOSheet)
    {
        UWPlayerData lOCharacter = msOSession.Player != null && UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Record.Character : null;

        return pOSheet.Bind(mOScreen.Data != null ? mOScreen.Data.Strings : null, lOCharacter, UWSessionPlayer.CurrentVitals, UWGame.Uw2);
    }

    /// <summary>The six skill rows from skill_top (sp_skill, the sheet's offset): the skill points first at the top.</summary>
    internal void UpdateSkillRows()
    {
        if (msOSession.Player == null)
            return;

        UWCharacterSheet lOSheet = fBindSheet(mOSheet);

        for (int liRow = 0; liRow < mOSkillNames.Length; liRow++)
        {
            lOSheet.TryGetSkill(lOSheet.EntryAtRow(liRow), out string lsName, out string lsValue);
            mOScreen.SetText(mOSkillNames[liRow], UWFonts.FontType.Italic, lsName, UWClassicLayoutUw2.Statistics.SkillColour,
                UWGameScreenUw2.AlignEnum.Left, UWClassicLayoutUw2.Statistics.Left);
            mOScreen.SetText(mOSkillValues[liRow], UWFonts.FontType.Italic, lsValue, UWClassicLayoutUw2.Statistics.SkillColour,
                UWGameScreenUw2.AlignEnum.Right, UWClassicLayoutUw2.Statistics.Right);
        }
    }

    /// <summary>mvcheck: the skill rows paged one row up (-1) or down (1), the offset clamped (the sheet's
    /// MaxSkillOffset); true when it moved.</summary>
    internal bool PageSkills(int piStep)
    {
        return fBindSheet(mOSheet).PageSkills(piStep);
    }
}

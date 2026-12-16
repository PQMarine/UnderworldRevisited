using UWDataImport.UWData;

/// <summary>
/// THE PLAYER'S ONE WAY TO CAST, FOR BOTH GAMES (cleanup plan 2 phase E2 step E6d, 2026-12-10): the runes, a spell by its
/// number (an item's, the debug list's), a spell by its classes (the fountain, the spell trap's player classes, an item's
/// class spell), a spell on the player (the second game's inanimate_spell with the player as caster and target) and the
/// track - each through the player's one spell host (UWPlayerSpellHost, E6c) and then the host's icon refresh (the second
/// game's record write and the screen's runes, the first game's three icons). Until then the first game cast through
/// UWHudRunes and the second through UWGameScreenUw2, each with its own guards around the same rule calls; they keep the
/// buttons, the shelf and the shelf's notes and call this. Engine glue: the rules are UWSpellCasting's and
/// UWMiscSpellRules'.
/// </summary>
public static class UWPlayerCasting
{
    /// <summary>The running game's player host when its player is there to cast (the seat's IsReady: the first game's
    /// interaction, character and data, the second game's vitals, world and sleep), else null. Also for the rules that take
    /// the player as the one touched or the source without a cast of his (the rune touch, the weapon powers, the late
    /// triggers' runes).</summary>
    public static UWPlayerSpellHost Host
    {
        get
        {
            UWPlayerSpellHost lOHost = UWPlayerSpellHost.Current;

            return lOHost.IsReady ? lOHost : null;
        }
    }

    /// <summary>try_cast's guards (uw1 and uw2 RUNES.C): the player there and able to act (the second game's paralysis),
    /// no other input mode holding the runes (a waiting spell, a thing on the pointer or used on another, the roaming
    /// view). The callers ask before they note the cast on their shelf.</summary>
    public static bool CanCastRunes
    {
        get
        {
            UWPlayerSpellHost lOHost = Host;

            return lOHost != null && lOHost.CanAct && !lOHost.InAnotherInputMode;
        }
    }

    /// <summary>Three runes through the game's rule (UWSpellCasting.CastRunes: lookup, circle, mana, skill, backfire,
    /// effect). False when the guards refused; the rule's own outcome speaks for itself.</summary>
    public static bool Runes(int piFirst, int piSecond, int piThird)
    {
        if (!CanCastRunes)
            return false;

        UWPlayerSpellHost lOHost = Host;

        UWSpellCasting.CastRunes(piFirst, piSecond, piThird, lOHost);
        lOHost.RefreshSpellIcons();

        return true;
    }

    /// <summary>A spell by its place in the spell list, without the rules of rune casting (UWSpellCasting.CastFromObject):
    /// an item's rune spell, the debug list. A projectile flies at once with pbFireAtOnce. True when it was cast.</summary>
    public static bool FromObject(int piSpellIndex, bool pbFireAtOnce = false)
    {
        UWPlayerSpellHost lOHost = Host;

        if (lOHost == null)
            return false;

        bool lbCast = UWSpellCasting.CastFromObject(piSpellIndex, pbFireAtOnce, lOHost);

        lOHost.RefreshSpellIcons();

        return lbCast;
    }

    /// <summary>A spell by its classes (UWSpellCasting.CastByClass): the fountain, the spell trap's player classes, an
    /// item's class spell.</summary>
    public static bool ByClass(int piMajorClass, int piMinorClass)
    {
        UWPlayerSpellHost lOHost = Host;

        if (lOHost == null)
            return false;

        bool lbCast = UWSpellCasting.CastByClass(piMajorClass, piMinorClass, lOHost);

        lOHost.RefreshSpellIcons();

        return lbCast;
    }

    /// <summary>inanimate_spell with the player as caster and target (the second game's checkSpell): by class and minor for
    /// a major of 0 or more, by the spell's number for -1.</summary>
    public static bool OnPlayer(int piMajor, int piEffect)
    {
        return piMajor >= 0 ? ByClass(piMajor, piEffect) : FromObject(piEffect);
    }

    /// <summary>The track key: the Detect Monsters search with the player's Track skill (UWMiscSpellRules.Track).</summary>
    public static void Track()
    {
        UWPlayerSpellHost lOHost = Host;
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;

        if (lOHost != null && lOVitals != null)
            UWMiscSpellRules.Track(lOHost, lOVitals.GetSkill(UWPlayerData.Skill.Track));
    }
}

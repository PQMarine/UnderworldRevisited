using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The one owner of Time.timeScale. Until 2026-09-18 it was written at twenty places in eight
/// files: every screen set it to zero when it opened and to one when it closed, two of them
/// remembered "what it was before" so as not to trample another pause, and UWLevelLoader.Start
/// had to force it back to one because whoever left it at zero before a scene rebuild froze
/// the new scene (per user, 2026-09-11).
///
/// Now every pause is a named hold. The world stands still while any hold exists and runs
/// again when the last one is released - the paging hold ending under an open options panel
/// leaves the world frozen, as the remembered value did before. A scene start releases all
/// holds at once: the statics survive the scene reload, the screens that held them do not.
/// The screens run on the unscaled clock, as before.
/// </summary>
public static class UWGameClock
{
    public const string PagingHold = "paging";

    public const string OptionsHold = "options";

    public const string MainMenuHold = "main menu";

    public const string CharacterCreationHold = "character creation";

    public const string DeathHold = "death";

    /// <summary>The won game's end, in both games (the first game's victory, the second game's ending since E10b, which
    /// held DeathHold until then): the world is left (IsOutsideTheWorld).</summary>
    public const string VictoryHold = "victory";

    /// <summary>A conversation is a modal loop in the original: the game loop, and with it the
    /// palette cycling of the spell icons, the water, the creatures and the weapon, stands still
    /// until it returns (per user on the original, 2026-09-18).</summary>
    public const string ConversationHold = "conversation";

    /// <summary>Held from the scene start until a game is started - the player has no
    /// floor to stand on yet.</summary>
    public const string NoWorldHold = "no world";

    /// <summary>The first game's prompts in the scroll - "Move how many?", a yes or no question, a mantra: the
    /// original's wdialog and wyorn are blocking loops, the game stands still (cleanup plan 2, U16, 2026-11-27;
    /// uw1 SCROLLIO.C:505-675). Interaction holds it; the second game's prompts hold their own.</summary>
    public const string PromptHold = "prompt";

    /// <summary>The first game's full-screen map: the original's automap is a screen of its own whose dispatch row runs
    /// only AutoMap and automap_scr, not check_physics - no creature, door, flight or clock moves while it lies open
    /// (UnderworldExhumed uw1 game/UWEDIT.C:118-121; found in cleanup plan 2 W9, fixed on main 2026-12-02 per user). Ours
    /// locked only the input until then, and a creature could strike the player reading the map. The second game's map
    /// holds the clock since its screen was built (UWGameScreenUw2.fOpenMap).</summary>
    public const string MapHold = "map";

    /// <summary>The black of a move to another place (new_player_pos with NewPlyFade 3: fadeout3d, the move, fadein3d,
    /// all inside the one call - the world stands for it; cleanup plan 2 E8c, D44). The level loader holds it from the
    /// fade's start to its end (IUWTravelSeat.Black).</summary>
    public const string TravelHold = "travel";

    /// <summary>The night's black (UWViewBlack.Night): the original's dream waits 0x180 ticks in a busy loop when no dream
    /// comes, and fadeout3d and fadein3d block as well (uw1 game/SKILLS.C:482-484, 540, 618-621) - the world stands for
    /// the whole black (cleanup plan 2 E10f, D53; it ran on in the black until then).</summary>
    public const string NightHold = "night";

    private static readonly HashSet<string> msHolds = new HashSet<string>();

    public static bool IsHeld
    {
        get { return msHolds.Count > 0; }
    }

    /// <summary>Whether this hold stands (the smoke run asks for a prompt's own hold).</summary>
    internal static bool IsHeldBy(string psReason)
    {
        return msHolds.Contains(psReason);
    }

    /// <summary>Whether this hold and no other stands (the night's black lets a move it carries go on, UWLevelLoader).</summary>
    public static bool IsHeldOnlyBy(string psReason)
    {
        return msHolds.Count == 1 && msHolds.Contains(psReason);
    }

    /// <summary>The holds standing, for a report.</summary>
    internal static string HoldsText => string.Join(", ", msHolds);

    /// <summary>A screen outside the world is up - the main menu, the character creation, the victory, or no game yet:
    /// the world behind it stands, and what it keeps sounding (the water's rushing) goes quiet. The conversation, the
    /// options, a page and a prompt are modal loops inside the game and do not count.</summary>
    public static bool IsOutsideTheWorld
    {
        get
        {
            return msHolds.Contains(MainMenuHold) || msHolds.Contains(CharacterCreationHold) || msHolds.Contains(VictoryHold)
                || msHolds.Contains(NoWorldHold);
        }
    }

    public static void Hold(string psReason)
    {
        msHolds.Add(psReason);
        fApply();
    }

    public static void Release(string psReason)
    {
        msHolds.Remove(psReason);
        fApply();
    }

    /// <summary>A fresh start: the scene is rebuilt or a game begins, nothing from before
    /// may keep the world frozen.</summary>
    public static void ReleaseAll()
    {
        msHolds.Clear();
        fApply();
    }

    private static void fApply()
    {
        Time.timeScale = msHolds.Count > 0 ? 0f : 1f;
    }
}

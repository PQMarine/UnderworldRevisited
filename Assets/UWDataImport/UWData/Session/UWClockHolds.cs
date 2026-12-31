#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE WORLD'S HOLDS: the named reasons the game
    /// world stands still, one engine-free set for the whole program (the program run's, UWProgramRun.ClockHolds) - the main menu and the character
    /// creation hold before any session exists, and a scene start lets them all go (ReleaseAll). The engine's time scale follows it
    /// (Changed). The session's frame and tick, the night's gates and the audio read it
    /// here.
    ///
    /// Every pause is a named hold. The world stands while any hold exists and runs again when the last one is released -
    /// the paging hold ending under an open options panel leaves the world frozen.
    ///
    /// TALKING sits beside the holds: a conversation is a modal loop in the original (the game loop stands until it
    /// returns), and its screen being open is a gate of its own the tick asks for - set by the two
    /// games' conversation screens as they open and close.
    /// </summary>
    public sealed class UWClockHolds
    {
        public const string PagingHold = "paging";

        public const string OptionsHold = "options";

        public const string MainMenuHold = "main menu";

        public const string CharacterCreationHold = "character creation";

        public const string DeathHold = "death";

        /// <summary>The won game's end, in both games (the first game's victory, the second game's ending): the world is left (IsOutsideTheWorld).</summary>
        public const string VictoryHold = "victory";

        /// <summary>A conversation is a modal loop in the original: the game loop, and with it the palette cycling of the
        /// spell icons, the water, the creatures and the weapon, stands still until it returns.</summary>
        public const string ConversationHold = "conversation";

        /// <summary>Held from the scene start until a game is started - the player has no floor to stand on yet.</summary>
        public const string NoWorldHold = "no world";

        /// <summary>The session's questions (UWSessionPrompt): the yes or no question, "Move how many?" and the mantra -
        /// wyorn's and wdialog's blocking loops, in both
        /// games (uw1 SCROLLIO.C:505-675); it goes at the first frame after the answer and once the buttons that gave it
        /// are up.</summary>
        public const string QuestionHold = "question";

        /// <summary>The first game's full-screen map: the original's automap is a screen of its own whose dispatch row runs
        /// only AutoMap and automap_scr, not check_physics - no creature, door, flight or clock moves while it lies open
        /// (UnderworldExhumed uw1 game/UWEDIT.C:118-121).
        /// The second game's map holds the clock too.</summary>
        public const string MapHold = "map";

        /// <summary>The black of a move to another place (new_player_pos with NewPlyFade 3: fadeout3d, the move, fadein3d,
        /// all inside the one call - the world stands for it). Held from the fade's start to its
        /// end (IUWTravelSeat.Black).</summary>
        public const string TravelHold = "travel";

        /// <summary>The night's black: the original's dream waits 0x180 ticks in a busy loop when no dream comes, and
        /// fadeout3d and fadein3d block as well (uw1 game/SKILLS.C:482-484, 540, 618-621) - the world stands for the whole
        /// black. Held exactly while a night's black runs, so it is also the night's gate (a
        /// second sleep is refused in it).</summary>
        public const string NightHold = "night";

        private readonly HashSet<string> _holds = new HashSet<string>();

        /// <summary>Whether any hold stands: the world does not run.</summary>
        public bool IsHeld => _holds.Count > 0;

        /// <summary>Whether a conversation's screen is open (the tick's IsTalking).</summary>
        public bool IsTalking { get; private set; }

        /// <summary>Whether this hold stands.</summary>
        public bool IsHeldBy(string reason)
        {
            return _holds.Contains(reason);
        }

        /// <summary>Whether this hold and no other stands (the night's black lets a move it carries go on).</summary>
        public bool IsHeldOnlyBy(string reason)
        {
            return _holds.Count == 1 && _holds.Contains(reason);
        }

        /// <summary>The holds standing, for a report.</summary>
        public string HoldsText => string.Join(", ", _holds);

        /// <summary>A screen outside the world is up - the main menu, the character creation, the victory, or no game yet:
        /// the world behind it stands, and what it keeps sounding (the water's rushing) goes quiet. The conversation, the
        /// options, a page and a prompt are modal loops inside the game and do not count.</summary>
        public bool IsOutsideTheWorld => _holds.Contains(MainMenuHold) || _holds.Contains(CharacterCreationHold)
            || _holds.Contains(VictoryHold) || _holds.Contains(NoWorldHold);

        /// <summary>A hold was taken or let go: the engine's time scale follows (UWTimeScale). The session's black
        /// holds the night here itself.</summary>
        public event System.Action? Changed;

        public void Hold(string reason)
        {
            _holds.Add(reason);
            Changed?.Invoke();
        }

        public void Release(string reason)
        {
            _holds.Remove(reason);
            Changed?.Invoke();
        }

        /// <summary>A fresh start: nothing from before may keep the world frozen. The talking flag stays the screens'
        /// (they clear it as they close or go with the scene).</summary>
        public void ReleaseAll()
        {
            _holds.Clear();
            Changed?.Invoke();
        }

        /// <summary>A conversation's screen opens or closes.</summary>
        public void SetTalking(bool talking)
        {
            IsTalking = talking;
        }
    }
}

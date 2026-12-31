using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// WHAT THE MODERN INTERFACE ASKS OF THE WORLD AND THE GAME AROUND IT: what the crosshair is on, the screens that
    /// cover the view, the fight mode, a spell being aimed, the map, the compass's step, and the few things the
    /// windows start in the world.
    ///
    /// NOT HERE: walking, looking and striking with the mouse and the keys. That is both games' world input
    /// (UWModernWorldInput).
    /// </summary>
    public interface IUWModernWorld
    {
        // ------------------------------------------------- What covers the view

        /// <summary>The big map lies open.</summary>
        bool IsMapOpen { get; }

        /// <summary>A conversation runs.</summary>
        bool IsConversationOpen { get; }

        // ------------------------------------------------- The crosshair

        /// <summary>The name of what the crosshair is on, null for nothing.</summary>
        string TargetName { get; }

        /// <summary>The crosshair is on a locked door or chest; the key that opens it when the character carries it,
        /// -1 when not.</summary>
        bool TryGetTargetLock(out int keyId);

        /// <summary>What the pad's use button would do with the target, for its hint; null for none.</summary>
        string TargetPadVerb { get; }

        /// <summary>How far the held use key has come, 0 to 1; negative while it is not held.</summary>
        float UseHoldProgress { get; }

        // ------------------------------------------------- The fight mode and a spell's aim

        bool IsFightMode { get; }

        void ToggleFightMode();

        /// <summary>A spell waits for its target or its aim.</summary>
        bool IsSpellAiming { get; }

        void CancelSpellAim();

        // ------------------------------------------------- A thing in the world (the context menu's entries)

        // THE THING BY ITS RECORD: the windows hold the UWObject, the session finds the picture (UWWorldThings.PictureOf).
        // A thing no longer in the world does nothing.

        /// <summary>The thing still lies in the world (the menu and the split box close when it is gone).</summary>
        bool IsInWorld(UWObject obj);

        /// <summary>The game's use of a thing in the world, with the thing to take that lies behind it, if any.</summary>
        void UseThing(UWObject target, UWObject pickableBehind);

        /// <summary>The game's look at a thing in the world.</summary>
        void LookAt(UWObject target);

        /// <summary>The thing onto the pointer, the whole or count of a stack (the world menu's Split); the
        /// take's rules (reach, weight) as for the whole. True when something was taken.</summary>
        bool TakeToPointer(UWObject target, int count = UWSessionHand.WholeStack);

        // ------------------------------------------------- The map, the compass, the character's doings

        /// <summary>The character carries the map (the minimap shows only then).</summary>
        bool CarriesMap { get; }

        /// <summary>Opens the big map. False when the game refuses.</summary>
        bool OpenMap();

        /// <summary>The painted map of the level and the player's place on it, null before it is made.</summary>
        IUWMinimapPictures Automap { get; }

        /// <summary>The view's direction in the compass's sixteen steps.</summary>
        int CompassStep { get; }

        /// <summary>The gargoyle's eyes after a hit, as the heading strip shows them.</summary>
        UWModernFoeEyes FoeEyes { get; }

        void Track();

        void Camp();

        // ------------------------------------------------- The game menu and the pointer

        /// <summary>The system pointer shows (true) or the carried thing alone shows where one points (false).</summary>
        void ShowPointerForBags(bool show);

        // ------------------------------------------------- The pointer and the panels

        /// <summary>The mouse buttons act in the world now, not on a window of the interface.</summary>
        bool IsMouseInWorld { get; }

        /// <summary>The modern pointer is free (not locked to the view's middle).</summary>
        bool IsPointerFree { get; }

        /// <summary>The windows take no thing and open no menu now (the second game's mous_in_panel: paralysed, or
        /// asleep in the Void).</summary>
        bool HoldsPanels { get; }

        /// <summary>The character can make camp here and now.</summary>
        bool CanCamp { get; }
    }

    /// <summary>
    /// THE GARGOYLE'S EYES AFTER A HIT (IUWModernWorld.FoeEyes): lit while they show or fade, their picture now and how
    /// strongly, the foe's name and its condition (0 healthy to 2 critical).
    /// </summary>
    public struct UWModernFoeEyes
    {
        public bool IsLit;

        public UnityEngine.Texture2D Picture;

        public float Alpha;

        public string Name;

        public int Group;
    }

    /// <summary>
    /// THE MINIMAP'S PICTURES PER GAME (IUWModernWorld.Automap). A SECOND WAY BESIDE
    /// THE FIRST GAME'S, for a reason: the first game's map comes as the parchment, the discovered tiles apart on a clear
    /// ground and the notes (UWAutomapPictures, UWAutomapView), the second game paints the whole map screen at once in its
    /// own palette (UWMapScreenUw2.ComposeScreen, UWAutomapPainter) - its tiles are no picture of their own. So each game
    /// hands the minimap its pictures; the window (UWModernMinimap) is the first game's for both.
    /// </summary>
    public interface IUWMinimapPictures
    {
        /// <summary>The middle of the character's tile on the 320 x 200 map screen, from the top-left; false without a level.</summary>
        bool TryGetPlayerPixel(out UnityEngine.Vector2 pixel);

        /// <summary>The discovered tiles of the level the character stands on, freshly drawn; playerMark the game's own
        /// mark of where the character stands (the minimap leaves it out, its arrow says it).</summary>
        UnityEngine.Texture2D BuildTiles(bool playerMark);

        /// <summary>Where BuildTiles' picture lies on the map screen (pixels, from the top-left).</summary>
        UnityEngine.Rect TilesRect { get; }

        /// <summary>The blank map under the tiles, null where the tiles' picture is the whole screen.</summary>
        UnityEngine.Texture2D GetParchment();

        /// <summary>The notes of the level the character stands on, as the map shows them.</summary>
        System.Collections.Generic.List<UWAutomapPictures.Note> GetNotes();
    }
}

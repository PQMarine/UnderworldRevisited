using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// ONE TAB OF THE HELP WINDOW: each tab is a class of its own (UWHelpStatsTab, UWHelpMapTab,
    /// UWHelpNotesTab, UWHelpSpellsTab, UWHelpMantrasTab, UWHelpManualTab, UWHelpControlsTab), and the
    /// window keeps the frame around them: the tab row, the place in each scheme and preset, the
    /// scaling, the reading mode's state and the keys' hold; it draws the active tab into the area it
    /// laid out (UWHelpContext).
    ///
    /// ON THE KIT: each tab draws through DrawKit on the kit (UWKitRows, laid out by UWHelpKitFlow).
    /// The tabs that are lists (Stats, Spells, Mantras, Controls) say their list once (OnFlow,
    /// IUWHelpFlow); the map, the notes and the manual draw their pictures and text area themselves.
    /// </summary>
    public abstract class UWHelpTab
    {
        /// <summary>Room below each spell or mantra entry.</summary>
        protected const float EntrySpacing = 8f;

        /// <summary>The tab's saved number (settings.json HelpTab) - never renumbered.</summary>
        public abstract UWHelpTabId Id { get; }

        /// <summary>The tab button's text id ("help.tab.spells"); the window shows it through UWText.T.</summary>
        public abstract string TitleId { get; }

        /// <summary>Whether the tab has the keyboard right now and the game hears no keys: the
        /// notes while the player types, the manual while it is read large.</summary>
        public virtual bool CapturesKeys => false;

        /// <summary>Whether the tab row offers the tab (the combat log's only while it is switched on).</summary>
        public virtual bool IsOffered => true;

        /// <summary>Whether the window draws the tab inside the tab's scroll list. The notes, the map
        /// and the manual lay their space out themselves.</summary>
        public virtual bool Scrolls => true;

        /// <summary>The scroll position of the tab's list, back at the top whenever the tab is
        /// chosen (the window shared one position before, reset on every choice).</summary>
        public Vector2 Scroll { get; set; }

        /// <summary>The window this tab belongs to (UWHelpWindow.Awake).</summary>
        public UWHelpWindow Window { get; internal set; }

        /// <summary>The scene's objects, the window's.</summary>
        protected UWSceneObjects Scene => Window.Scene;

        /// <summary>The window's area of this pass, set before DrawKit.</summary>
        protected UWHelpContext _context;

        /// <summary>The height the tab's list took on the kit last frame - its scroll list's content
        /// (IMGUI's scroll view measured it in its layout pass).</summary>
        public float KitContentHeight { get; set; }

        /// <summary>The tab was chosen - by its button, from the save or by the minimap.</summary>
        public virtual void OnShown()
        {
            Scroll = Vector2.zero;
        }

        /// <summary>Draws the tab on the kit below the tab row; flow is started at the tab's room
        ///.</summary>
        public void DrawKit(UWHelpContext context, UWHelpKitFlow flow)
        {
            _context = context;
            OnDrawKit(flow);
        }

        /// <summary>The tab on the kit: by default its list (OnFlow).</summary>
        protected virtual void OnDrawKit(UWHelpKitFlow flow)
        {
            OnFlow(flow);
        }

        /// <summary>A list tab's content, said once (IUWHelpFlow; for both forms).</summary>
        protected virtual void OnFlow(IUWHelpFlow flow)
        {
        }

        /// <summary>The tab leaves the screen or the window closes: a text area lets go of the keys.</summary>
        public virtual void OnHidden()
        {
        }

        protected DataImport Data()
        {
            return Scene.Data;
        }
    }
}

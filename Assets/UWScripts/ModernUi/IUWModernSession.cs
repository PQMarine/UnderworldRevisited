using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE RUNNING GAME AS THE MODERN INTERFACE SEES IT: the one entry the modern windows ask through, so they name no
    /// game. It bundles narrow interfaces by domain; one class answers them for both games (UWModernSession, over what a game
    /// brings of its own, IUWModernGame). Made when a game starts and set on UWModernUi.Session.
    ///
    /// NOT UWGameSession: that is the engine-free state of a run (quests, variables, rules) for both games. UWModernSession
    /// reads it, a window may not.
    ///
    /// It holds the character's numbers, the active spells, the messages and the pictures that
    /// follow the character's state; the inventory; the game's data and filter for
    /// every window, the runes and the cast, the world.
    /// </summary>
    public interface IUWModernSession
    {
        /// <summary>The game's data: the textures, palettes, fonts and strings the windows draw from.</summary>
        DataImport Data { get; }

        /// <summary>How the game's pictures are filtered (the Remastered and Original looks), as the core says it
        /// (UWTextureFilter.ToUnity for a texture).</summary>
        UWTextureLook.FilterEnum Filter { get; }

        IUWModernCharacter Character { get; }

        IUWModernInventory Inventory { get; }

        IUWModernMagic Magic { get; }

        IUWModernMessages Messages { get; }

        IUWModernWorld World { get; }

        IUWModernArt Art { get; }
    }
}

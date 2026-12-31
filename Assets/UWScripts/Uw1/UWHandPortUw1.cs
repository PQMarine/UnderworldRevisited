using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>The first game's port of the player's hand (UWSessionHand): the classic drag's "Move how many?"
    /// (UWItemDrag).</summary>
    public sealed class UWHandPortUw1 : IUWHandPort
    {
        private readonly UWSceneObjects _scene;

        public UWHandPortUw1(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>Only the classic drag from the world asks (UWItemDrag.TryBeginWorldDrag); its answer comes back from the
        /// prompt (UWItemDrag.UpdateCountPrompt).</summary>
        public bool AskCount(UWObject obj, int maximum)
        {
            return _scene.ItemDrag != null && _scene.ItemDrag.BeginWorldCount(maximum);
        }

        /// <summary>The classic drag that held the thing ends with it, before a cutscene takes the pointer.</summary>
        public void PointerThingDropped()
        {
            if (_scene.ItemDrag != null)
                _scene.ItemDrag.EndEmptyDrag();
        }
    }
}

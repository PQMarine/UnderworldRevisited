using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The picture of an effect - blood, a splash, smoke, a flash (UWEffectPictures.Show) -
    /// holds a static slot of its level while it lives, as the original's put_effect takes one with
    /// CreateObj. It gives the slot back when the picture goes: its seconds ran out, the level was torn down, the scene
    /// was left. Giving it back twice does nothing (UWWorldEdit.ReleaseEffectSlot), so an effect of several nodes may
    /// carry one each.
    /// </summary>
    public class UWEffectLifetime : MonoBehaviour
    {
        private UWWorldEdit _edit;

        private int _token;

        /// <summary>The slot this picture holds: the token UWWorldEdit.TryTakeEffectSlot gave.</summary>
        public void Hold(UWWorldEdit edit, int token)
        {
            _edit = edit;
            _token = token;
        }

        private void OnDestroy()
        {
            if (_edit != null)
                _edit.ReleaseEffectSlot(_token);

            _edit = null;
        }
    }
}

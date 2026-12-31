using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Makes sure there is an AudioListener. Without one Unity is completely silent, without any
    /// error message - for example when the scene's only listener sits on the SpectatorCamera and
    /// that one is disabled.
    ///
    /// The disabled listener is left untouched - it belongs to a camera that is deliberately off.
    /// Instead the active camera gets its own. This is logged, because a component attaching itself
    /// to other scene objects should not happen silently. This is the one home of the listener
    /// check (UWNoclipCamera keeps a single listener of its own).
    /// </summary>
    public static class UWAudioListenerGuard
    {
        /// <summary>Adds a listener to the main camera when no active one exists, else to
        /// fallback (null: none - the sound engine's case, which has no object of its own to
        /// listen from).</summary>
        public static void Ensure(GameObject fallback)
        {
            foreach (AudioListener existing in Object.FindObjectsByType<AudioListener>())
            {
                if (existing.enabled && existing.gameObject.activeInHierarchy)
                    return;
            }

            Camera camera = Camera.main;
            GameObject target = camera != null ? camera.gameObject : fallback;

            if (target == null)
                return;

            target.AddComponent<AudioListener>();

            Debug.Log("UWAudioListenerGuard: no active AudioListener found - attached one to '"
                + target.name + "', otherwise everything stays silent.");
        }
    }
}

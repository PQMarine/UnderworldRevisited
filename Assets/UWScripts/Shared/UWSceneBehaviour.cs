using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Uw2;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A COMPONENT THAT KNOWS ITS SCENE: the scene's objects are handed to it (UWSceneObjects) when the scene is loaded, or
    /// when the component is added (UWSceneObjects.Add). There from Start on, NOT YET IN Awake AND OnEnable of a new component.
    /// The parts a component makes read it through their owner or get it handed.
    /// </summary>
    public abstract class UWSceneBehaviour : MonoBehaviour
    {
        /// <summary>The scene's objects; null until they are handed.</summary>
        public UWSceneObjects Scene { get; private set; }

        /// <summary>The modern interface: its windows, its layout, the running game as they see it.</summary>
        protected UWModernUi Modern => Scene.Modern;

        /// <summary>The input: the pointer, the buttons, the keys and the gamepad.</summary>
        protected UWInput Input => Scene.Input;

        /// <summary>What only the second game has in the scene.</summary>
        protected UWSceneUw2 Uw2 => Scene.Uw2;

        /// <summary>The player's settings.</summary>
        protected UWDataImport.UWData.UWUserSettings Settings => Scene.Settings;

        /// <summary>Called by UWSceneObjects only.</summary>
        public void Enter(UWSceneObjects scene)
        {
            Scene = scene;
            Entered();
        }

        /// <summary>
        /// The component takes its place in the scene's input layers, once, in Entered: isUp is asked whenever it matters who has
        /// the input. NEVER UP WHILE THE OBJECT IS SWITCHED OFF: in noclip the interface on the player's camera is, and a window
        /// left open there would keep every key.
        /// </summary>
        protected void JoinInput(UWDataImport.UWData.UWInputLayer layer, System.Func<bool> isUp)
        {
            Scene.InputLayers.Join(layer, () => this != null && gameObject.activeInHierarchy && isUp());
        }

        /// <summary>
        /// The component takes its place among what can lie under the pointer, once, in Entered: covers is asked for points of the
        /// screen (pixels from the bottom left). As for the input, nothing is covered while the object is switched off.
        /// </summary>
        protected void JoinPointer(UWDataImport.UWData.UWPointerLayer layer, System.Func<Vector2, bool> covers)
        {
            Scene.PointerLayers.Join(layer, (x, y) => this != null && gameObject.activeInHierarchy && covers(new Vector2(x, y)));
        }

        /// <summary>What a component makes from the scene's objects and needs before its Start: called once, after its Awake.
        /// </summary>
        protected virtual void Entered()
        {
        }
    }
}

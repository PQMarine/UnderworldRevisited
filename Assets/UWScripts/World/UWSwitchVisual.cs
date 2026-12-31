using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Original: switches/buttons (category Switches, 368-383) have two images of the same switch,
    /// offset by 8 in TMFLAT.GR (#0/#8, #1/#9, ... #7/#15). Lower half (0-7) = unpressed, upper half
    /// (8-15) = pressed.
    ///
    /// Every use flips the image, STARTING FROM THE ONE STORED IN THE LEVEL (the object ID), as the
    /// reference does it (button.ToggleItemID: pressed ids drop by 8, others rise by 8).
    ///
    /// A switch does not start logically unpressed. The middle button of the level 3 puzzle (5/7,
    /// id 377) changes its image on the first press in the original, and UW.EXE settles it: the
    /// switch case of the use routine (seg040_352B_1B35) writes (index + 8) &amp; 0xF into the
    /// stored id before the trigger runs.
    ///
    /// The state is the record's id (UWObjectMechanics.FlipButton); this only draws it.
    ///
    /// The logical state belongs to the switch alone and has NO relation to the state of the
    /// controlled object - whoever opens/closes the door by hand in between permanently
    /// desynchronises the two. Also faithful to the original.
    ///
    /// Sits next to the MeshFilter (see UWObjectSpawner.SpawnDecal). Initialise deliberately sets
    /// NO mesh - until the first use the image from the level state stays in place.
    /// </summary>
    public class UWSwitchVisual : MonoBehaviour
    {
        private MeshFilter _filter;
        private Mesh _unpressedMesh;
        private Mesh _pressedMesh;

        /// <summary>unpressedMesh = image from the lower TMFLAT half, pressedMesh = the one from
        /// the upper half. The caller decides which of them comes from the object ID. Until the first use
        /// the image from the level state stays in place.</summary>
        public void Initialise(MeshFilter filter, Mesh unpressedMesh, Mesh pressedMesh)
        {
            _filter = filter;
            _unpressedMesh = unpressedMesh;
            _pressedMesh = pressedMesh;
        }

        /// <summary>
        /// THE STATE IS THE RECORD'S: the core flips the id's bit 8 on a use
        /// (UWObjectMechanics.FlipButton) and calls IUWTrapHost.WallControlMoved; this shows the image the id names.
        /// So the first game's switch moves even without a drawn picture.
        /// </summary>
        public void ShowRecord()
        {
            UWEntityInfo info = GetComponent<UWEntityInfo>();

            if (info == null)
                info = GetComponentInParent<UWEntityInfo>();

            if (_filter == null || info == null || info.ObjectData == null)
                return;

            _filter.sharedMesh = (info.ObjectData.ID & 0x8) != 0 ? _pressedMesh : _unpressedMesh;
        }
    }
}

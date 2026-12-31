using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// A lever with EIGHT POSITIONS (a_lever, ID 353). Each use advances it by one position,
    /// wrapping around, and the image follows (TMOBJ_4..TMOBJ_11 - the lowest position
    /// shows TMOBJ_4).
    ///
    /// THE POSITION IS STORED IN THE OBJECT'S FLAGS FIELD, three bits. The three levers on level 5,
    /// tile 6/29 all carry zero in the original data, but 7, 2 and 6 in a solved save - exactly the
    /// solution of the counting puzzle there. The position lives in the flags field, where the original
    /// keeps it too, so it survives a level change, when the world is rebuilt from the tile data.
    ///
    /// TWO THINGS COUNT IN PARALLEL, and that is not an oversight of the original: the lever keeps
    /// its position in the flags field, and the trap behind it keeps its own value - for the
    /// puzzle levers a game variable (see UWGameSession.Variables), for the platform lever on level 1
    /// the height of the target tile. Both counters stay in sync because both hang off the same
    /// use.
    ///
    /// ADVANCING HAPPENS ON USE, not in a specific trap type: a lever that
    /// does not go through the a_do trap's "raise tile" branch, like the puzzle levers on level 5, must move as well.
    /// See UWTrapRules.TryFireTriggerChain.
    ///
    /// FOR THE PLATFORM LEVER (level 1, a_do trap with action 3) the following holds and is NOT to be
    /// accidentally "fixed": when the
    /// level is built, the target tile stays at its static height from the level data,
    /// which does NOT match the lever position. Only an actual use sets it to
    /// (trap z + position * 8) / 8 (see UWTrapRules.FireEightPositionSwitch).
    ///
    /// Sits next to the MeshFilter (see UWObjectSpawner.SpawnDecal, ID 353 in the
    /// PillarSomeDecals branch).
    /// </summary>
    public class UWHeightLever : MonoBehaviour
    {
        private MeshFilter _filter;
        private Mesh[] _positionMeshes;
        private UWObject _data;

        /// <summary>Three bits, so eight positions.</summary>
        private const int PositionMask = 0x7;

        /// <summary>The current position, 0 to 7 - it is stored in the object's flags field.</summary>
        public int Position
        {
            get { return _data == null ? 0 : _data.Flags & PositionMask; }
        }

        public void Initialise(MeshFilter filter, Mesh[] positionMeshes, UWObject data)
        {
            _filter = filter;
            _positionMeshes = positionMeshes;
            _data = data;
        }

        /// <summary>Shows the image of the position the record holds. The step is the core's
        /// (UWObjectMechanics.StepLever: UseRect's (flags + 1) &amp; 7, so bit 3 goes with the first use; the height
        /// trap reads the whole field, UWTrapRules.FireEightPositionSwitch).</summary>
        public void ShowRecord()
        {
            if (_data == null)
                return;

            if (_filter != null && _positionMeshes != null && Position < _positionMeshes.Length
                && _positionMeshes[Position] != null)
                _filter.sharedMesh = _positionMeshes[Position];
        }

    }
}

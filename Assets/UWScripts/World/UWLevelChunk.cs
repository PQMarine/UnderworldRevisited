using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Sits on a merged chunk mesh and restores the link from the hit
    /// triangle to the tile.
    ///
    /// Previously every face was its own GameObject with its own UWEntityInfo, so a
    /// ray returned the tile directly. After merging, the pick only returns
    /// a triangle's number within the chunk - this table translates it back.
    /// </summary>
    public sealed class UWLevelChunk : MonoBehaviour
    {
        [SerializeField]
        private int _levelIndex;

        [SerializeField]
        private int[] _triangleToTile;

        public int LevelIndex
        {
            get { return _levelIndex; }
        }

        public void Initialise(int levelIndex, int[] triangleToTile)
        {
            _levelIndex = levelIndex;
            _triangleToTile = triangleToTile;
        }

        /// <summary>
        /// Returns the tile index for the met triangle, or -1 if the index does not
        /// fit. The value comes from the pick (UWWorldPicker.Surface.Triangle).
        /// </summary>
        public int GetTileIndex(int triangleIndex)
        {
            if (_triangleToTile == null || triangleIndex < 0 || triangleIndex >= _triangleToTile.Length)
                return -1;

            return _triangleToTile[triangleIndex];
        }
    }
}

using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Takes a bridge's deck plane out of the painter's partition when the bridge's object goes
    /// (UWOwnTile.UnregisterBridge): the plate over the Wine of Compassion, level 6 27/50, is removed
    /// by a delete trap when it is lifted, and the bottle under it must show again.
    /// </summary>
    public class UWBridgePlane : MonoBehaviour
    {
        private int _tileX;
        private int _tileZ;
        private int _generation;

        public void Set(int tileX, int tileZ)
        {
            _tileX = tileX;
            _tileZ = tileZ;
            _generation = UWOwnTile.DoorPlanesGeneration;
        }

        private void OnDestroy()
        {
            UWOwnTile.UnregisterBridge(_tileX, _tileZ, _generation);
        }
    }
}

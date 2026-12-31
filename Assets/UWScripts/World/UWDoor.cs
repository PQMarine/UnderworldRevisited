using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE VIEW OF A DOOR: the door, portcullis or secret door's component, by which a ray, a look or a use finds the door
    /// behind the picture. The door itself - its object, the leaf's motion, the lock, the body, Toggle/Open/Close, the write
    /// into the data - is the core's UWDoorActor, which the level build makes with this view (UWObjectSpawner, Bind) and the
    /// session world keeps (UWDoorActors); callers ask it through Actor.
    /// </summary>
    public class UWDoor : MonoBehaviour
    {
        private static readonly List<UWDoor> s_all = new List<UWDoor>();

        /// <summary>Every door view that woke, in that order (a destroyed one leaves it in OnDestroy) - for the searches that
        /// measure in the scene (the creatures' door in reach, the smoke run). The rules ask the core's doors
        /// (IUWWorld.Doors).</summary>
        public static IReadOnlyList<UWDoor> All => s_all;

        /// <summary>Where the door stood when it woke - the leaf moves, this does not.</summary>
        public Vector3 Centre { get; private set; }

        private UWDamageable _damageable;

        /// <summary>The door this view shows; null until the level build binds it.</summary>
        public UWDoorActor Actor { get; private set; }

        private void Awake()
        {
            Centre = transform.position;
            s_all.Add(this);
        }

        private void OnDestroy()
        {
            s_all.Remove(this);
        }

        /// <summary>The level build hands the core's door in.</summary>
        public void Bind(UWDoorActor actor)
        {
            Actor = actor;
        }

        public UWDamageable Damageable
        {
            get
            {
                if (_damageable == null)
                    _damageable = GetComponent<UWDamageable>();

                return _damageable;
            }
        }
    }
}

using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Sits on everything the player can look at or use, and holds the link
    /// to the original data.
    /// </summary>
    public class UWEntityInfo : MonoBehaviour
    {
        // Runtime reference to the original data, not meant to be saved in the scene - without
        // NonSerialized the Unity analyzer reported UAC1001 on every start.
        [System.NonSerialized]
        public UWTile TileData;

        [System.NonSerialized]
        public UWObject ObjectData;

        /// <summary>The raw text the look names it by (a name of block 4, a texture's of block 10, a wall
        /// writing's finished wording). Read from the strings each time when the spawner gave it so
        /// (DescribeBy), so a language switched while the game runs names it anew;
        /// a text set here stays as it is.</summary>
        public string Description
        {
            get { return _descriptionSource != null ? _descriptionSource() : _description; }
            set
            {
                _description = value;
                _descriptionSource = null;
            }
        }

        /// <summary>The description read anew each time it is asked for (UWObjectSpawner's DescribeBy* methods).</summary>
        public void DescribeBy(System.Func<string> description)
        {
            _descriptionSource = description;
            _description = null;
        }

        [System.NonSerialized]
        private string _description;

        [System.NonSerialized]
        private System.Func<string> _descriptionSource;

        /// <summary>Description is a wall or floor name of block 10 standing for the thing (a bridge named after its floor,
        /// UWItemDescriptions.BridgeTextureDescription): the crosshair's label takes the same name (IUWGrammar.ChunkLabel).</summary>
        public bool NamedByTexture { get; set; }

        public bool IsDoor { get; set; }

        /// <summary>A creature, by its record.</summary>
        public bool IsCreature => ObjectData != null && UWObjectIds.IsCreature(ObjectData.ID);

        /// <summary>A 3D model (UWObjectSpawner.Spawn3DModel): aimed at by its triangles, not its
        /// collider box - see UWWorldPicker.</summary>
        public bool IsModel { get; set; }

        /// <summary>Description is already the finished display text and must NOT be embedded
        /// in "You see ..." - for wall inscriptions that in the original show their wording
        /// directly ("The writing reads: ..."), see UWObjectSpawner.SpawnDecal.</summary>
        public bool ShowDescriptionVerbatim { get; set; }

        /// <summary>Window onto the volcano's maw: looking at it shows a picture in the view window
        /// in addition to the text (cutscene CS400.N01), see UWGameUI.ShowWindowPicture.</summary>
        public bool IsWindow { get; set; }

        /// <summary>The object this piece belongs to - a door frame's door. In the original the
        /// frame is no object of its own but part of the door's collision, so a missile that hits
        /// the frame hits the door, and the flash shows at the door as if it had been struck.</summary>
        public UWEntityInfo PartOf
        {
            get
            {
                if (_partOf == null && _partOfOwner != null)
                    _partOf = _partOfOwner.GetComponent<UWEntityInfo>();

                return _partOf;
            }
            set { _partOf = value; }
        }

        /// <summary>The owner's component when its UWEntityInfo does not exist yet at build time -
        /// PartOf looks it up on first use.</summary>
        public Component PartOfOwner
        {
            set { _partOfOwner = value; }
        }

        private UWEntityInfo _partOf;

        private Component _partOfOwner;

        public bool CanBePickedUp { get; set; }
    }
}

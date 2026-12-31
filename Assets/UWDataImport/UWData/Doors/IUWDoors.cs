#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The doors of the current level: all of them, in the order
    /// they came into the scene, and the one of a door object.
    /// </summary>
    public interface IUWDoors
    {
        /// <summary>Every door of the level. A caller that changes doors while it walks them walks
        /// a copy: a door that moves writes into the data and may change the list.</summary>
        IReadOnlyList<UWLevelDoor> All { get; }

        /// <summary>The door of this door object in the level (the door trap's door, gronk_door's);
        /// null when it has none or there is no level.</summary>
        UWLevelDoor? Find(UWObject doorData);

        /// <summary>frames steps of the door clock at once (update_animobj(1) in a loop: the night's DoClosingDoors and the
        /// second game's free_converse run 8, the Arial trap 4), the pictures where the frames are afterwards.</summary>
        void RunFrames(int frames);

        /// <summary>quick_time: the second game's night and a conversation's end move its doors without a sound.</summary>
        bool Quiet { get; set; }
    }
}

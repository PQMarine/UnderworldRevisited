#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>Where a used piece leaves from when the rules use it up (UWItemUse.UseUp).</summary>
    public enum UWUsedFrom
    {
        /// <summary>Nothing carried is used up: a thing in the world, a spell cast on use.</summary>
        Nothing,

        /// <summary>From wherever it lies in the pack: used from the modern scheme, which remembers no click source.</summary>
        Pack,

        /// <summary>Off the pointer (the drop on the head): the piece hangs there and is not in the slot it came from, so
        /// taking it out of that slot would delete whatever moved there in the meantime.</summary>
        Pointer,

        /// <summary>Out of the slot the classic click hit, which the front end remembers (IUWUsePort.UseUpClicked).</summary>
        ClickedSlot
    }
}

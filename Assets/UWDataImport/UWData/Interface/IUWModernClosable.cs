#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Something of the modern scheme that Escape and the gamepad's B close before the game menu
    /// opens (UWModernUi's closable chain): a waiting spell, the bags' use
    /// mode, the bags, the character panel, the rune panel. The order is kept in one place, so the
    /// Escape routing and the gamepad's back button agree. It is in the core and names no Unity type.
    /// </summary>
    public interface IUWModernClosable
    {
        /// <summary>Whether there is something to close now.</summary>
        bool IsClosable { get; }

        /// <summary>Closes it - called only while IsClosable says so.</summary>
        void Close();
    }
}

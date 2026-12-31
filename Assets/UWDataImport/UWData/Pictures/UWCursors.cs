#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    public class UWCursors
    {
        public enum CursorEnum
        {
            Center,
            Forward,
            Backward,
            StrafeLeft,
            StrafeRight,
            TurnLeft,
            TurnRight,
            SlightLeft,
            SlightRight,
            Aim,
            Enchant,
            Use,
            Feather,
            Erase,
            FeatherWrite
        }

        private List<UWTexture> _cursorImages;

        public UWCursors(List<UWTexture> cursorImages)
        {
            _cursorImages = cursorImages;
        }

        public UWTexture GetCursor(CursorEnum cursor)
        {
            return _cursorImages[(int)cursor];
        }
    }
}

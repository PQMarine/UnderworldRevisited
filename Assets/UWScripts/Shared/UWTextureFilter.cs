using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE ONE DOOR BETWEEN THE CORE'S FILTER AND UNITY'S: the modern contracts
    /// (IUWModernSession.Filter, UWModernConversationHost.Filter) carry UWTextureLook.FilterEnum; whoever builds a Unity
    /// texture from them asks here. None is Point, Smooth is Bilinear. Back from Unity: Point is None, anything else
    /// Smooth - so a Trilinear set on UWGameUI.TextureFilterMode in the scene would come out Bilinear; the scene has Point
    /// (0) for both games' fields, and nothing sets it in code.
    /// </summary>
    public static class UWTextureFilter
    {
        public static FilterMode ToUnity(UWTextureLook.FilterEnum filter)
        {
            return filter == UWTextureLook.FilterEnum.Smooth ? FilterMode.Bilinear : FilterMode.Point;
        }

        public static UWTextureLook.FilterEnum FromUnity(FilterMode filter)
        {
            return filter == FilterMode.Point ? UWTextureLook.FilterEnum.None : UWTextureLook.FilterEnum.Smooth;
        }
    }
}

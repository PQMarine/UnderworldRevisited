using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Hands the engine-free log (UWLog) to Unity's console, once before the first scene loads.
    /// The rules write to UWLog, and only this host side knows about Debug.Log.
    /// </summary>
    public static class UWLogBridge
    {
        public static void Connect()
        {
            UWLog.InfoSink = Debug.Log;
            UWLog.WarningSink = Debug.LogWarning;
            UWLog.ErrorSink = Debug.LogError;

            // The trap log stamps its lines with the game time.
            UWTrapLog.Clock = () => Time.time;
        }
    }
}

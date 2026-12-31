using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>A presentation port that takes every call and shows nothing: the checks' recording ports override what they
        /// write down.</summary>
        private abstract class SilentPresentationPort : IUWPresentationPort
        {
            public virtual bool ShowsMessages => true;

            public virtual void AddMessage(string message) { }

            public virtual void AddGeneralMessage(int index) { }

            public virtual string GetGeneralMessage(int index) => "text " + index;

            public virtual void PlaySoundAtPlayer(int effect, int volume = 0) { }

            public virtual void ShowEffect(int effectObjectId, UWSpot at, float seconds, int startFrame = 0) { }

            public virtual void ShakeScreen(int duration) { }

            public virtual void ChangeMusicTheme(int theme) { }

            public virtual void StartMusicTheme(int theme) { }

            public virtual void PlayFightMusic(UWFightChange change) { }

            public virtual void ClearMessages() { }
        }

        /// <summary>Writes down how the fight mode changed.</summary>
        private sealed class FightMusicPort : SilentPresentationPort
        {
            public List<UWFightChange> Changes { get; } = new List<UWFightChange>();

            public int CountOf(UWFightChange change) => Changes.FindAll(heard => heard == change).Count;

            public override void PlayFightMusic(UWFightChange change) => Changes.Add(change);
        }
    }
}

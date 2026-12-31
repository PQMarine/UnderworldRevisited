#nullable enable

using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>The first game's save: PLAYER.DAT as UWPlayerRecordUw1 has it, the levels with DATA's LEV.ARK beside a save's
    /// for the creation-trap templates (UWSaveCodec.LoadLevels).</summary>
    public sealed class UWSaveVariantUw1 : IUWSaveVariant
    {
        public void Load(UWGameSession session, UWGameData data, string folder)
        {
            UWSessionWorld world = session.World;

            session.PlayerState.Record.Replace(UWPlayerRecordUw1.Load(folder));
            session.SaveCodec.LoadLevels(Path.Combine(folder, "LEV.ARK"), data.Textures, data.Profile.LevArk, false,
                world.IsSavegame ? Path.Combine(data.DataPath, "LEV.ARK") : null);
        }

        public string? Refusal(string target) => null;

        public string? Write(UWGameSession session, DataImport data, string target, UWSaveSpot spot, bool soundEnabled,
            bool musicEnabled, string description)
        {
            return data.Session.SaveCodec.Save(target, new UWSaveCodecUw1(new UWSavegameStore.Snapshot
            {
                LevelIndex = spot.Level,
                PositionX = spot.X & 0x3FFF,
                PositionY = spot.Y & 0x3FFF,
                PositionZ = spot.Z & 0x3FF,
                Heading = spot.Heading & 0xFFFF,
                SoundEnabled = soundEnabled,
                MusicEnabled = musicEnabled
            }), description);
        }

        public bool Start(UWGameSession session, DataImport data)
        {
            return session.Start.StartFirstGame(data);
        }

        /// <summary>This game's UWSaveFacts (uw1 game/GAMEWRAP.C, ui/INTERACT.C check_save).</summary>
        public static readonly UWSaveFacts Facts = new UWSaveFacts(
            betweenWorldsMessage: 0x9F + 1,
            partwayMessage: 0xA0 + 1,
            noSaveMessage: 0xA0 + 2,
            restoredMessage: 0xA0 + 3,
            failedMessage: 0xA0 + 5,
            succeededMessage: 0xA0 + 6,
            abortedMessage: 0xA0 + 5,
            restoringMessage: 0xA6 + 1,
            emptyDescription: string.Empty,
            noSaveStandsAlone: false);
    }
}

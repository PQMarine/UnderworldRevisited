using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE FIRST GAME'S PART OF A SAVE (one save path, step S1, 2026-12-15; until then the body of UWSavegameWriter.SaveTo):
/// the record's moment - the session's vitals and inventory and what the scene's components hold - handed to
/// UWSavegameStore with the place, which writes PLAYER.DAT, LEV.ARK, BGLOBALS.DAT and DESC (UWSaveCodec.Save).
/// </summary>
public sealed class UWSaveVariantUw1 : IUWSaveVariant
{
    public static readonly UWSaveVariantUw1 Instance = new UWSaveVariantUw1();

    public string CannotSave(UWLevelLoader pOLoader)
    {
        return pOLoader.UWDataImporter == null ? "No level loaded." : null;
    }

    /// <summary>The files themselves are written engine-free (UWSavegameStore, since 2026-09-17). The place masked as this
    /// record has it since stage 3: the tile's six bits and the fine byte, z's ten bits, the heading's sixteen.</summary>
    public string Write(UWLevelLoader pOLoader, string psSlot, string psDescription, UWSavePlace pOPlace)
    {
        DataImport lOData = pOLoader.UWDataImporter;

        return UWSavegameStore.Write(lOData, psSlot, new UWSavegameStore.Snapshot
        {
            LevelIndex = pOPlace.Level,
            PositionX = pOPlace.X & 0x3FFF,
            PositionY = pOPlace.Y & 0x3FFF,
            PositionZ = pOPlace.Z & 0x3FF,
            Heading = pOPlace.Heading & 0xFFFF,
            Moment = fGetMoment(lOData)
        }, psDescription);
    }

    /// <summary>The save's moment for the first game's record (phase E step E11a-5): the session's vitals and inventory and
    /// what the scene's components hold - the shelf, the swim counter, the sound options, the critter clock.</summary>
    private static UWSavedStateUw1.Moment fGetMoment(DataImport pOData)
    {
        UWCharacter lOCharacter = UWScene.Character;

        if (lOCharacter == null)
            return null;

        UWGameUI lOUi = UWScene.GameUi;
        UWInventory lOInventory = UWScene.Inventory;
        UWPlayerTerrain lOTerrain = UWScene.PlayerTerrain;

        return new UWSavedStateUw1.Moment
        {
            Vitals = lOCharacter.Vitals,
            Inventory = lOInventory != null ? lOInventory.Model : null,
            Properties = pOData.CommonObjectProperties,
            Scene = new UWSavedStateUw1.SceneParts
            {
                Shelf = lOUi != null ? lOUi.Runes.SelectedRunes : null,
                SwimCounter = lOTerrain != null ? lOTerrain.SwimCounter : -1,
                SoundEnabled = UWSoundOptions.SoundEnabled,
                MusicEnabled = UWSoundOptions.MusicEnabled,
                CritterClock = UWScene.CritterClock.Clock
            }
        };
    }
}

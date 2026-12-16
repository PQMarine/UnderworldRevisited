using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S PART OF A SAVE (one save path, step S2, 2026-12-15; until then UWWorldViewUw2.Save and SaveTo, phase
/// 2 step 6): the vitals written into the session's record, the inventory as it is now into its PLAYER.DAT (while a game
/// screen is there, phase 3 step 3 part D), then UWSaveCodec.Save with the second game's codec part (UWSaveCodecUw2, one save codec
/// C2) with the place and the sound options, which writes PLAYER.DAT, LEV.ARK, SCD.ARK, BGLOBALS.DAT and DESC. The place goes in as the motion gives it: the record takes the
/// words as they are (UWPlayerRecordUw2.WritePosition).
/// </summary>
public sealed class UWSaveVariantUw2 : IUWSaveVariant
{
    public static readonly UWSaveVariantUw2 Instance = new UWSaveVariantUw2();

    /// <summary>The session (the motion is the skeleton's to ask, UWSavegameWriter.fPlace).</summary>
    public string CannotSave(UWLevelLoader pOLoader)
    {
        return UWGameSession.Current == null ? UWSavegameWriter.NoGameMessage : null;
    }

    public string Write(UWLevelLoader pOLoader, string psSlot, string psDescription, UWSavePlace pOPlace)
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (psSlot == null)
            return "No savegame folder found.";

        if (UWVitalsUw2.Current != null)
            UWVitalsUw2.Current.WriteToRecord();

        // The inventory as it is now into the session's PLAYER.DAT (phase 3 step 3 part D).
        string lsInventoryError = UWGameScreenUw2.Current != null
            ? UWSessionControllerUw2.Current.WriteInventoryInto(lOSession.PlayerState.Record.FileUw2)
            : null;

        if (lsInventoryError != null)
            return lsInventoryError;

        return UWSaveCodec.Save(lOSession, psSlot, new UWSaveCodecUw2(pOPlace.Level, pOPlace.X, pOPlace.Y, pOPlace.Z,
            pOPlace.Heading, UWSoundOptions.SoundEnabled, UWSoundOptions.MusicEnabled), psDescription);
    }
}

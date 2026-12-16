/// <summary>
/// WHERE THE TWO GAMES' SAVES PART (one save path for both games, step S1, 2026-12-15; D90 (a)): the skeleton is
/// UWSavegameWriter.SaveTo - the level loader, the place from the motion, the world captured, the help's notes beside
/// the save, the log line -, and the game's part is this: whether it can save now, and bringing its record up to date and
/// writing the slot through its codec call. As the death (IUWDeathVariant) and the travel (IUWTravelSeat) have it.
/// </summary>
public interface IUWSaveVariant
{
    /// <summary>Null when the game can be saved now, else why not (checked before the place and the capture).</summary>
    string CannotSave(UWLevelLoader pOLoader);

    /// <summary>The record brought up to date and the slot written. Null, or what failed.</summary>
    string Write(UWLevelLoader pOLoader, string psSlot, string psDescription, UWSavePlace pOPlace);
}

/// <summary>Where the player is saved: the level (0-based) and PLAYER.DAT's words - x and y as tile * 256 + fine, z, the
/// heading in the full circle's 16 bits.</summary>
public struct UWSavePlace
{
    public int Level;

    public int X;

    public int Y;

    public int Z;

    public int Heading;

    public int TileX => (X >> 8) & 0x3F;

    public int TileY => (Y >> 8) & 0x3F;
}

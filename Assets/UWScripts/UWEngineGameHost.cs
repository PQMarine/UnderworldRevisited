using UWDataImport.UWData;

/// <summary>
/// THE RULES' HOST IN UNITY (cleanup plan 2, phase C step 6): answers IUWGameHost from the player's settings
/// (UWUserSettings, read live as the Funcs before it did) and the second game's armour from the session's player host
/// (UWSessionPlayer.Host; the vitals component, set when they started, until cleanup plan 2 G-f2). Put into UWProgramRun.Current.Host by UWUserSettings' static constructor.
/// </summary>
public sealed class UWEngineGameHost : IUWGameHost
{
    public static readonly UWEngineGameHost Instance = new UWEngineGameHost();

    public UWIceGripEnum IceGrip => UWUserSettings.IceGrip;

    public UWLizardWordsEnum LizardWords => UWUserSettings.LizardWords;

    public UWSkillRaiseEnum SkillRaises => UWUserSettings.SkillRaises;

    /// <summary>The running game's switch (per user 2026-12-01 one per game, every level).</summary>
    public bool PassPeaceful => UnderworldRevisited.UWSettings.Game != null && UnderworldRevisited.UWSettings.Game.Game == UWGame.Uw2
        ? UWUserSettings.PassPeaceful : UWUserSettings.PassPeacefulUw1;

    public int ArmourAt(int piPart)
    {
        UWPlayerHost lOHost = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Host : null;

        return lOHost != null ? lOHost.GetArmourAt(piPart) : 0;
    }
}

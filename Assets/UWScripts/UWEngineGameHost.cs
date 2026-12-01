using UWDataImport.UWData;

/// <summary>
/// THE RULES' HOST IN UNITY (cleanup plan 2, phase C step 6): answers IUWGameHost from the player's settings
/// (UWUserSettings, read live as the Funcs before it did) and the second game's armour from its vitals (UWVitalsUw2, set
/// when they start). Put into UWProgramRun.Current.Host by UWUserSettings' static constructor.
/// </summary>
public sealed class UWEngineGameHost : IUWGameHost
{
    public static readonly UWEngineGameHost Instance = new UWEngineGameHost();

    /// <summary>The second game's vitals, for the armour at a body part; null in the first game or before they start.</summary>
    public UWVitalsUw2 Vitals { get; set; }

    public UWIceGripEnum IceGrip => UWUserSettings.IceGrip;

    public UWLizardWordsEnum LizardWords => UWUserSettings.LizardWords;

    public UWSkillRaiseEnum SkillRaises => UWUserSettings.SkillRaises;

    /// <summary>The running game's switch (per user 2026-12-01 one per game, every level).</summary>
    public bool PassPeaceful => UnderworldRevisited.UWSettings.Game != null && UnderworldRevisited.UWSettings.Game.Game == UWGame.Uw2
        ? UWUserSettings.PassPeaceful : UWUserSettings.PassPeacefulUw1;

    public int ArmourAt(int piPart)
    {
        return Vitals != null ? Vitals.GetArmourAt(piPart) : 0;
    }
}

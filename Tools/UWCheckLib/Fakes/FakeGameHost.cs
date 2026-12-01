using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The rules' host for the checks (IUWGameHost, cleanup plan 2 phase C step 6): each choice as a field to set, the
    /// armour 0. A check puts one into UWProgramRun.Current.Host and the one before back afterwards.
    /// </summary>
    public static partial class SelfChecks
    {
        private sealed class FakeGameHost : IUWGameHost
        {
            public UWIceGripEnum IceGrip { get; set; }

            public UWLizardWordsEnum LizardWords { get; set; }

            public UWSkillRaiseEnum SkillRaises { get; set; }

            public bool PassPeaceful { get; set; }

            public int ArmourAt(int piPart) => 0;
        }
    }
}

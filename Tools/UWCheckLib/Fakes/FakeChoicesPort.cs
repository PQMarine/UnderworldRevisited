using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The player's choices for the checks (IUWChoicesPort), each a field to set. A check puts one into its session's program run (UWGameSession.Program) and the one before back afterwards.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private sealed class FakeChoicesPort : IUWChoicesPort
        {
            public UWIceGripEnum IceGrip { get; set; }

            public UWLizardWordsEnum LizardWords { get; set; }

            public UWSkillRaiseEnum SkillRaises { get; set; }

            public bool PassPeaceful { get; set; }

            public bool PassesPeaceful(UWGame game) => PassPeaceful;
        }
    }
}

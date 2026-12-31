using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE HELP'S COMBAT TAB: the combat log in both schemes, the same lines and filters as the
    /// modern window (UWCombatLogView), filling the tab's room. Offered only while the combat log is switched on
    /// (UWUserSettings.CombatLog); the tab row leaves it out otherwise.
    /// </summary>
    public sealed class UWHelpCombatTab : UWHelpTab
    {
        private readonly UWCombatLogView _view;

        public UWHelpCombatTab()
        {
            _view = new UWCombatLogView(() => Scene);
        }

        public override UWHelpTabId Id => UWHelpTabId.Combat;

        public override string TitleId => "help.tab.combat";

        public override bool IsOffered => Scene.Program.CombatLogOn;

        public override bool Scrolls => false;

        public override void OnShown()
        {
            base.OnShown();
            _view.OnShown();
        }

        protected override void OnDrawKit(UWHelpKitFlow flow)
        {
            _view.Draw(flow.Kit, flow.Rest(), Scene);
        }
    }
}

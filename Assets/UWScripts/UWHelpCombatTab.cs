using UWDataImport.UWData;

/// <summary>
/// THE HELP'S COMBAT TAB (Todo 11.11, WHERE (b); step L2): the combat log in both schemes, the same lines and filters as the
/// modern window (UWCombatLogView), filling the tab's room. Offered only while the combat log is switched on
/// (UWUserSettings.CombatLog); the tab row leaves it out otherwise.
/// </summary>
public sealed class UWHelpCombatTab : UWHelpTab
{
    private readonly UWCombatLogView mOView = new UWCombatLogView();

    public override UWHelpTabId Id => UWHelpTabId.Combat;

    public override string TitleId => "help.tab.combat";

    public override bool IsOffered => UWCombatLog.IsOn;

    public override bool Scrolls => false;

    public override void OnShown()
    {
        base.OnShown();
        mOView.OnShown();
    }

    protected override void OnDrawKit(UWHelpKitFlow pOFlow)
    {
        mOView.Draw(pOFlow.Kit, pOFlow.Rest());
    }
}

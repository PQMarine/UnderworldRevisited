using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>The help's CONTROLS tab: the controls of the scheme in force (UWHelpControls), with
    /// the gamepad's glyphs.</summary>
    public sealed class UWHelpControlsTab : UWHelpTab
    {
        public override UWHelpTabId Id => UWHelpTabId.Controls;

        public override string TitleId => "help.tab.controls";

        /// <summary>The controls of the scheme in force (UWHelpControls): per section a heading, a dim
        /// line and the keys in the accent colour beside what they do. In either form (IUWHelpFlow); the keys' column and the glyphs' size are UWHelpFlowText's.</summary>
        protected override void OnFlow(IUWHelpFlow flow)
        {
            UWControlScheme scheme = Scene.ControlScheme;
            bool modern = scheme != null && Scene.IsModernScheme;

            flow.Line(modern ? UWText.T("help.controls.modern.title") : UWText.T("help.controls.classic.title"), UWHelpLookEnum.Heading);

            foreach (UWHelpControls.Section section in new UWHelpControls(Scene.Input).Build(modern))
            {
                flow.Space(10f);
                flow.Line(section.Title, UWHelpLookEnum.SubHeading);

                if (!string.IsNullOrEmpty(section.Intro))
                    flow.Line(section.Intro, UWHelpLookEnum.Dim);

                foreach (UWHelpControls.Row row in section.Rows)
                {
                    // GAMEPAD GLYPHS in the keys' column (UWHelpControls.AddPad, UWGlyphs), glyphs and text
                    // centred on each other.
                    if (row.Glyphs != null)
                        flow.GlyphRow(row.Glyphs, row.Text);
                    else
                        flow.KeyRow(UWHelpFlowText.Keys(row.Keys), row.Text);

                    flow.Space(3f);
                }
            }
        }
    }
}

using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Helpers for testing, all for the workshop only.
    ///
    /// JUMP (Shift+F7): an input line into which "level,X,Y" is typed - "3,45,13" takes you
    /// to level 3, tile 45/13. While it is open, all game controls are
    /// disabled; otherwise the character would start walking while typing and the digits would end up in
    /// some actions.
    ///
    /// INVISIBLE OBJECTS: traps and triggers (objects 384 to 447) get no GameObject at all
    /// when the level is built - they are pure logic markers (see UWObjectSpawner). So you cannot
    /// tell where they lie. In FULL-BRIGHT mode they are shown as labels at their
    /// position - the same switch that also brightens the old render path
    /// (key B, see UWLighting.ToggleDebugBrightness).
    ///
    /// SPELL SELECTION (Shift+F10): a searchable list of all spells that casts one without circle,
    /// mana and check - see DrawTab.
    ///
    /// ON THE KIT: the jump line and the spell list are the TOOLS TAB of the
    /// debug panel (UWDebugPanel, beside the F1 report), with their fields on the kit's text field
    /// (UWKitRows on UWTextEntry and UWTypedKeys, so they type on Linux as well); Shift+F7 opens the tab
    /// with the jump line typing, Shift+F10 with the search, the same key again or Escape closes it. The
    /// labels in the world are uGUI texts and lines on a canvas of their own (UWDebugLabels) - no
    /// materials, no render path, nothing in the palette renderer's way.
    /// </summary>
    public class UWDebugTools : UWSceneBehaviour
    {
        /// <summary>Invisible objects up to this distance are still labelled.</summary>
        [SerializeField]
        private float _labelRange = 1500f;

        /// <summary>The tools' tab is open (one flag; the jump and the spell box had one
        /// each, and closing one released the hold the other still needed).</summary>
        private bool _open;

        /// <summary>The tools' tab is open (UWSceneObjects.IsDebugToolsOpen, the panel shows it).</summary>
        public bool IsOpen => _open;

        private enum FieldEnum
        {
            None,
            Jump,
            Search
        }

        /// <summary>The key that opened the tab (its second press closes it again), and the field that
        /// takes the keyboard when the tab is drawn next.</summary>
        private FieldEnum _openedFor;

        private FieldEnum _focusPending;

        private string _jumpText = string.Empty;

        /// <summary>What stands in the jump line.</summary>
        internal string JumpText => _jumpText;

        private const string JumpField = "UWJump";

        private const string SearchField = "UWSpellSearch";

        /// <summary>The jump line's length, as the IMGUI field's.</summary>
        private const int JumpMaxLength = 24;

        private UWDebugLabels _labels;

        protected override void Entered()
        {
            JoinInput(UWInputLayer.DebugTools, () => IsOpen);
        }

        private void Update()
        {
            if (Keyboard.current == null)
                return;

            // While typing in another input, Shift+F7 and Shift+F10 stay silent
            // (UWInput.IsTextEntryActive); they still close their own tab.
            // Shift+F7 and Shift+F10: plain F7 turns the panel and F10 makes camp,
            // as in the original. Read off the keys themselves - the debug map's actions fall silent
            // while the tab is open. The rows are UWHotkeys'; the keys in force are those of the
            // actions DebugJump and DebugSearch (the Controls window may change them).
            if (_keys == null)
                _keys = new ToolKeys(this);

            // The debug keys are switched off: the tab closes.
            if (_open && !Settings.DebugKeys)
                Close();

            UWHotkeys.Route(UWHotkeySite.DebugTools, _keys);

            if (_open && Scene.InputLayers.Takes(UWInputLayer.DebugTools))
                Close();
        }

        private ToolKeys _keys;

        /// <summary>The tools' hotkeys (UWHotkeys): Shift+F7 the jump, Shift+F10 the spell search.</summary>
        private sealed class ToolKeys : UWHotkeyPort
        {
            private readonly UWDebugTools _tools;

            public ToolKeys(UWDebugTools tools)
                : base(tools.Scene)
            {
                _tools = tools;
            }

            // Known in noclip too, where the scheme's object is switched off.
            protected override UWControls Controls => _tools.Scene.PlayerControls;

            public override bool Gate(UWHotkeyGate gate, UWHotkeyRow row)
            {
                return gate == UWHotkeyGate.OtherTyping && Input.IsTextEntryActive && !_tools._open;
            }

            public override bool Run(UWHotkeyHandler handler)
            {
                if (handler == UWHotkeyHandler.ToggleDebugJump)
                    _tools.ToggleJump();
                else if (handler == UWHotkeyHandler.ToggleDebugSearch)
                    _tools.Toggle(FieldEnum.Search);
                else
                    return false;

                return true;
            }
        }

        /// <summary>Shift+F7, and the smoke run's step 'debug jump'.</summary>
        internal void ToggleJump() => Toggle(FieldEnum.Jump);

        /// <summary>The tab's key: opens the tab with its field typing; pressed again it closes the tab,
        /// the other key's press moves the typing to its field ( Shift+F10 closed the jump
        /// box and opened the spells, Shift+F7 opened the jump box beside the spells).</summary>
        private void Toggle(FieldEnum field)
        {
            if (_open && _openedFor == field)
            {
                Close();

                return;
            }

            if (!_open)
                SetOpen(true);

            _openedFor = field;
            _focusPending = field;
        }

        /// <summary>Opens the tab without a field typing (the panel's Tools tab).</summary>
        public void Open()
        {
            if (_open)
                return;

            SetOpen(true);
            _openedFor = FieldEnum.None;
            _focusPending = FieldEnum.None;
        }

        /// <summary>Closes the tab (Escape, its key again, a jump, a cast, the panel's Report tab).</summary>
        public void Close()
        {
            if (_open)
                SetOpen(false);
        }

        /// <summary>
        /// Opens or closes the tab.
        ///
        /// All controls are switched off and on again in the process. Merely releasing the
        /// pointer is not enough: movement reads its actions directly, the character
        /// would keep walking while typing.
        /// </summary>
        private void SetOpen(bool open)
        {
            _open = open;
            _openedFor = FieldEnum.None;
            _focusPending = FieldEnum.None;

            if (open)
                _jumpText = string.Empty;

            UWControlScheme scheme = Scene.Scheme;

            if (scheme == null)
                return;

            scheme.SetUiModal("debug tools", open);

            if (open)
                scheme.Controls.Disable();
            else
                scheme.Controls.Enable();
        }

        private void LateUpdate()
        {
            bool labels = IsFullBright();

            if (_labels == null)
            {
                if (!labels)
                    return;

                _labels = new UWDebugLabels(transform);
            }

            _labels.Begin(labels);

            if (!labels)
                return;

            DrawInvisibleObjects();
            _labels.End();
        }

        // ------------------------------------------------- The tools' tab

        private Vector2 _spellScroll;

        private string _spellFilter = string.Empty;

        /// <summary>Each spell's line (DescribeSpell), made once: the search runs over them.</summary>
        private string[] _spellLabels;

        private readonly List<int> _shownSpells = new List<int>();

        private const float FieldHeight = 26f;

        private const float SpellRowHeight = 20f;

        /// <summary>
        /// The tools' tab in the debug panel's area (UWDebugPanel): the jump line, then the
        /// spell selection - the search field and the list.
        ///
        /// Casting goes through UWSessionCasting.CastFromObject (both games) - the same path a
        /// wand takes: WITHOUT spell circle, without mana and without skill check. The
        /// reference calls it CastRunicSpellWithoutRules.
        ///
        /// A projectile spell is NOT sent off immediately but, as with rune
        /// casting, waits for the click that gives the direction; a class 7 spell waits for
        /// its target. Otherwise neither could be tested.
        /// </summary>
        public void DrawTab(UWKitRows kit, Rect area)
        {
            if (Scene.Data == null)
                return;

            UWKitRows.HelpLook text = new UWKitRows.HelpLook { Size = UWDebugPanel.TextSize, Colour = UWGuiTheme.Plain.Text, Anchor = TextAnchor.MiddleLeft };
            UWKitRows.HelpLook dim = text;

            dim.Colour = UWGuiTheme.Plain.DimText;

            float x = area.x;
            float y = area.y;

            // The jump line: "level,X,Y" or "X,Y" on this level.
            string jump = "Jump:  level,X,Y";
            float label = kit.HelpTextWidth("Search:", text) + 12f;

            label = Mathf.Max(label, kit.HelpTextWidth(jump, text) + 12f);
            kit.HelpText(new Rect(x, y, label, FieldHeight), jump, text);

            if (_focusPending == FieldEnum.Jump)
                kit.FocusField(JumpField, _jumpText, JumpMaxLength);

            _jumpText = kit.TextField(new Rect(x + label, y, 160f, FieldHeight), JumpField, _jumpText, JumpMaxLength);

            bool go = kit.Action(new Rect(x + label + 168f, y, 50f, FieldHeight), "Go");

            kit.HelpText(new Rect(x + label + 228f, y, Mathf.Max(0f, area.width - label - 228f), FieldHeight), "[Enter] go   [Esc] cancel", dim);

            if (go || kit.EnterIn(JumpField))
            {
                Jump(_jumpText);

                return;
            }

            y += FieldHeight + 12f;

            // The spell selection.
            kit.HelpText(new Rect(x, y, area.width, 18f), "Cast spell - without circle, mana and check. [Esc] closes.", dim);
            y += 22f;

            kit.HelpText(new Rect(x, y, label, FieldHeight), "Search:", text);

            if (_focusPending == FieldEnum.Search)
                kit.FocusField(SearchField, _spellFilter);

            _focusPending = FieldEnum.None;
            _spellFilter = kit.TextField(new Rect(x + label, y, Mathf.Min(300f, area.width - label), FieldHeight), SearchField, _spellFilter);
            y += FieldHeight + 8f;

            FilterSpells();

            Rect view = new Rect(x, y, area.width, Mathf.Max(SpellRowHeight, area.yMax - y));
            float content = _shownSpells.Count * SpellRowHeight;
            float rowWidth = view.width - (content > view.height ? UWKitRows.ScrollBarRoom + 2f : 0f);
            int cast = -1;

            _spellScroll = kit.BeginScroll(view, _spellScroll, new Rect(0f, 0f, view.width, content));

            for (int row = 0; row < _shownSpells.Count; row++)
            {
                float rowY = row * SpellRowHeight;

                // Only the rows in sight are drawn.
                if (rowY + SpellRowHeight < _spellScroll.y || rowY > _spellScroll.y + view.height)
                    continue;

                if (DrawSpellRow(kit, new Rect(0f, rowY, rowWidth, SpellRowHeight - 1f), _shownSpells[row], text, dim))
                    cast = _shownSpells[row];
            }

            kit.EndScroll();

            if (cast < 0)
                return;

            Close();

            // Both games through the player's one way to cast.
            Scene.Session.Casting.CastFromObject(cast);
        }

        /// <summary>The spells whose line holds the search text (any case), in their order.</summary>
        private void FilterSpells()
        {
            if (_spellLabels == null || _spellLabels.Length != Scene.Session.RunicMagic.AllSpells.Count)
            {
                _spellLabels = new string[Scene.Session.RunicMagic.AllSpells.Count];

                for (int at = 0; at < _spellLabels.Length; at++)
                    _spellLabels[at] = DescribeSpell(at);
            }

            _shownSpells.Clear();

            for (int at = 0; at < _spellLabels.Length; at++)
            {
                if (!string.IsNullOrEmpty(_spellFilter)
                    && _spellLabels[at].IndexOf(_spellFilter, System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                _shownSpells.Add(at);
            }
        }

        /// <summary>A spell's row: lit under the pointer, cast on the release over it; its number, name,
        /// class, circle and runes in columns.</summary>
        private bool DrawSpellRow(UWKitRows kit, Rect rect, int spell, UWKitRows.HelpLook text, UWKitRows.HelpLook dim)
        {
            UWRunicMagic.Spell spellInfo = Scene.Session.RunicMagic.AllSpells[spell];
            bool clicked = kit.HelpButton(rect, string.Empty, text, new Color(0f, 0f, 0f, 0f), UWGuiTheme.Plain.Hover, UWGuiTheme.Plain.Text);
            float x = rect.x + 6f;

            kit.HelpText(new Rect(x, rect.y, 28f, rect.height), spell.ToString(), dim);
            kit.HelpText(new Rect(x + 30f, rect.y, 210f, rect.height), SpellName(spellInfo), text);
            kit.HelpText(new Rect(x + 244f, rect.y, 80f, rect.height),
                string.Format("Class {0}-{1:X}", spellInfo.MajorClass, spellInfo.MinorClass & 0xF), dim);
            kit.HelpText(new Rect(x + 326f, rect.y, 64f, rect.height), string.Format("Circle {0}", Scene.Session.RunicMagic.CircleOf(spellInfo)), dim);
            kit.HelpText(new Rect(x + 392f, rect.y, Mathf.Max(0f, rect.width - 398f), rect.height),
                UWRunicMagic.DescribeRunes(spellInfo.RuneSequence), text);

            return clicked;
        }

        private string SpellName(UWRunicMagic.Spell spell)
        {
            string name = UWRunicMagic.GetName(spell, Scene.Data.GameData.Strings);

            return string.IsNullOrWhiteSpace(name) ? "(no name)" : name;
        }

        /// <summary>Number, name, class and rune sequence - so the spell can be found again
        /// even when the name is missing.</summary>
        private string DescribeSpell(int index)
        {
            UWRunicMagic.Spell spell = Scene.Session.RunicMagic.AllSpells[index];

            return string.Format("{0,2}  {1,-28} Class {2}-{3:X}  Circle {4}  {5}",
                index, SpellName(spell), spell.MajorClass, spell.MinorClass & 0xF, Scene.Session.RunicMagic.CircleOf(spell),
                UWRunicMagic.DescribeRunes(spell.RuneSequence));
        }

        // ------------------------------------------------- Invisible objects

        private bool IsFullBright()
        {
            UWRenderPathHost paths = Scene.RenderPaths;

            return paths != null && paths.FullBright;
        }

        /// <summary>
        /// Labels every trap and trigger object of the level at its position.
        ///
        /// The position is the exact one: tile corner plus sub-tile position, height from ZPos - i.e.
        /// the point the motion core measures a trigger's reach from. For a move trigger you can see
        /// immediately that it does not sit in the tile centre.
        /// </summary>
        private void DrawInvisibleObjects()
        {
            if (Scene.Level == null || Scene.Level.TileData == null)
                return;

            // NOT Camera.main: in noclip mode the player camera is switched off, and
            // Camera.main then returns null - the labels would be missing exactly where you
            // need them most.
            Camera camera = GetActiveCamera();

            if (camera == null)
                return;

            foreach (UWTile tile in Scene.Level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject logicObject in tile.ObjectsInTile)
                {
                    if (logicObject == null || logicObject.ID < FirstLogicObjectId || logicObject.ID > LastLogicObjectId)
                        continue;

                    Vector3 world = UWViewpoint.SubTileToWorld(tile.X, tile.Z, logicObject);

                    if (Vector3.Distance(camera.transform.position, world) > _labelRange)
                        continue;

                    Vector3 screen = camera.WorldToScreenPoint(world);

                    // Behind the camera the point comes out mirrored.
                    if (screen.z <= 0f)
                        continue;

                    string text = string.Format("{0}\n{1}/{2}",
                        Scene.Session.TrapLog.GetName(logicObject.ID), tile.X, tile.Z);

                    Vector2 at = new Vector2(screen.x, screen.y);

                    DrawTargetLine(camera, logicObject, at);

                    _labels.Label(at, text);
                }
            }
        }

        /// <summary>Traps and triggers - major class 6.</summary>
        private const int FirstLogicObjectId = 384;

        private const int LastLogicObjectId = 447;

        /// <summary>From here on they are triggers, below that traps. Only triggers have a
        /// target tile.</summary>
        private const int FirstTriggerId = UWTrapRules.FirstTriggerId;

        /// <summary>
        /// Draws a line from the trigger to its TARGET TILE.
        ///
        /// With 189 move triggers on one level this is the fastest way to see what
        /// belongs to what - especially since trigger and trap almost always lie on different tiles.
        /// Without the line you would have to compare the label numbers by hand.
        ///
        /// Only for TRIGGERS: a trap has no target tile of its own, the trigger supplies it.
        /// </summary>
        private void DrawTargetLine(Camera camera, UWObject trigger, Vector2 from)
        {
            if (trigger.ID < FirstTriggerId)
                return;

            (int tileX, int tileY) = UWObjectMechanics.GetTriggerTargetTile(trigger);

            UWTile target = Scene.Level.GetTile(tileX, tileY);

            if (target == null)
                return;

            Vector3 world = new Vector3(
                UWUnits.TileCentreToWorldAxis(tileX),
                target.FloorHeight + UWWorldScale.TileHalfSize,
                UWUnits.TileCentreToWorldAxis(tileY));

            Vector3 screen = camera.WorldToScreenPoint(world);

            if (screen.z <= 0f)
                return;

            _labels.Line(from, new Vector2(screen.x, screen.y));
        }

        /// <summary>In noclip mode the player camera is switched off - then the spectator
        /// camera draws. Same approach as in UWDebugOverlay.</summary>
        private Camera GetActiveCamera()
        {
            return Scene.ActiveCamera;
        }

        // ------------------------------------------------- The jump

        /// <summary>
        /// "3,45,13" means level 3, tile 45/13. Two numbers without a level ("45,13") jump
        /// within the current level.
        ///
        /// Separators are comma, semicolon, slash and space - depending on how
        /// you happened to note down the tile.
        ///
        /// A level that is not there, or anything else that names no tile, does nothing.
        /// </summary>
        internal void Jump(string text)
        {
            Close();

            if (string.IsNullOrEmpty(text))
                return;

            string[] parts = text.Split(new char[] { ',', ';', '/', ' ' },
                System.StringSplitOptions.RemoveEmptyEntries);

            int level;
            int x;
            int y;

            if (parts.Length >= 3)
            {
                if (!int.TryParse(parts[0], out level) || !int.TryParse(parts[1], out x)
                    || !int.TryParse(parts[2], out y))
                    return;

                level--;
            }
            else if (parts.Length == 2)
            {
                if (!int.TryParse(parts[0], out x) || !int.TryParse(parts[1], out y))
                    return;

                level = Scene.LevelIndex;
            }
            else
            {
                return;
            }

            List<UWLevel> levels = Scene.Session.World.Levels;

            if (levels == null || level < 0 || level >= levels.Count
                || x < 0 || x >= UWWorldScale.TilesPerAxis
                || y < 0 || y >= UWWorldScale.TilesPerAxis || levels[level] == null)
            {
                Debug.LogWarning(string.Format("Jump: {0}/{1} on level {2} is not there.",
                    x, y, level + 1));

                return;
            }

            Debug.Log(string.Format("Jump to level {0}, tile {1}/{2}.", level + 1, x, y));

            UWTravelTarget target = UWTravelTarget.NowTo(level + 1, x, y);

            target.Unharmed = true;

            bool moved = Scene.Session.World.LevelWorld?.Travel(target) ?? false;
            DebugFunctions debug = GetComponent<DebugFunctions>();

            // Noclip is on already: its camera goes along.
            if (moved && debug != null && (debug.IsSpectating || !Scene.Session.Travel.HadRoom))
                EnterSpectator(debug, x, y);
        }

        /// <summary>
        /// The target tile is solid or has no room: noclip mode is switched on.
        ///
        /// Otherwise the character stands inside rock: it cannot move, and nothing can be
        /// seen either. But precisely when checking what is inside a wall - a secret door, say -
        /// that is exactly where you want to go.
        /// </summary>
        private void EnterSpectator(DebugFunctions debug, int tileX, int tileY)
        {
            UWTile tile = Scene.Level != null ? Scene.Level.GetTile(tileX, tileY) : null;

            if (tile == null)
                return;

            Debug.Log("Jump: noclip on the target tile.");

            debug.EnterSpectator(new Vector3(
                UWUnits.TileCentreToWorldAxis(tileX),
                tile.FloorHeight + UWWorldScale.TileHalfSize,
                UWUnits.TileCentreToWorldAxis(tileY)));
        }
    }
}

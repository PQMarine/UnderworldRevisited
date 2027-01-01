#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE LOOK: player_3dlook and inv_look of both games (uw1 ui/INTERACT.C:509 and
    /// :627, uw2 :416 and :530), in their order. In the world: the look's lines (the port's: the description from the
    /// thing's picture, a gravestone's or a window's picture), then - when the look searches (the look mode lit, or the
    /// modern scheme's deliberate look) - the trap search by the game (DetectedTrap with the Search skill) with the
    /// session's question, the disarm on yes (RemoveTrap with the Traps skill), and the look trigger once it is answered
    /// (checkTrap with mode 5); without a found trap the trigger at once. In the pack: the look trigger FIRST, then the
    /// description with the Lore roll and a book's text (the port's).
    /// </summary>
    public sealed class UWSessionLook
    {
        private readonly UWGameSession _session;

        public UWSessionLook(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The look at a thing in the world (player_3dlook); searches whether the trap search runs.</summary>
        public void LookAtWorld(UWObject obj, bool searches)
        {
            IUWUsePort? port = _session.Ports.Use;

            if (obj == null || port == null)
                return;

            port.SayLook(obj);

            if (searches && Search(obj))
                return;

            LookTrigger(obj);
        }

        /// <summary>The look at a carried thing (inv_look): its look trigger, then its description.</summary>
        public void LookAtCarried(UWObject obj)
        {
            IUWUsePort? port = _session.Ports.Use;

            if (port == null)
                return;

            LookTrigger(obj);
            port.SayCarriedLook(obj);
        }

        /// <summary>The text of a book or scroll, taken to be shown (string number of block 3, our numbering): what it says
        /// counts as seen - for what it teaches (GitHub issue 19) and for the quest log.</summary>
        public string ReadBook(int bookString)
        {
            string text = _session.Data?.GetBookText(bookString) ?? string.Empty;

            _session.SawLine(UWKnowledgeSources.BookBlock, bookString, null);

            return text;
        }

        /// <summary>A wall inscription, taken to be shown: lead-in ("The writing reads: ") plus the text, both from string block 8
        /// (UWObjectMechanics.GetWritingPrefixIndex, GetWritingTextIndex), which counts as seen as a book's does. Trailing line
        /// breaks are dropped, inner ones stay (some texts are multi-line). Empty for a number without a text.</summary>
        public string ReadWriting(int prefixIndex, int textIndex)
        {
            UWStrings? strings = _session.Data?.Strings;

            if (strings == null || !strings.TryGetString(UWKnowledgeSources.WritingBlock, prefixIndex, out string? prefix)
                || !strings.TryGetString(UWKnowledgeSources.WritingBlock, textIndex, out string? text))
                return string.Empty;

            _session.SawLine(UWKnowledgeSources.WritingBlock, textIndex, null);

            return ((prefix ?? string.Empty).TrimEnd('\r', '\n') + text).TrimEnd('\r', '\n');
        }

        /// <summary>
        /// RECTLOOK WITH LOOK -1, the use of a bridge, a gravestone or a plaque (UseRect's minor 2; uw1 obj/LOOK.C:262, uw2
        /// the same): the bridge is the core's - with its flags at 2 or more the floor texture they name ("You see ..."
        /// as look_nothing words it), else "You see a bridge." (the first game's 0xAB, the second's 0xBA); the gravestone and
        /// the plaque are the port's (the picture, the inscription).
        /// </summary>
        public void RectLook(UWObject obj)
        {
            IUWUsePort? port = _session.Ports.Use;

            if (port == null)
                return;

            if ((obj.ID & 0xF) != BridgeClass)
            {
                port.RectLook(obj);
                return;
            }

            string? floor = obj.Flags >= FirstTexturedBridgeFlags ? BridgeFloor(obj.Flags) : null;

            if (floor != null)
                _session.Presentation.AddMessage(_session.ItemDescriptions.DescribeChunk(floor));
            else if (obj.Flags < FirstTexturedBridgeFlags)
                _session.Presentation.AddGeneralMessage(_session.Game.Facts.Use.BridgeString);
        }

        /// <summary>The bridge's class among the decals (0x164).</summary>
        public const int BridgeClass = 4;

        /// <summary>From these flags on a bridge carries the floor texture it names (OBJ_FLAGS &gt;= 2).</summary>
        public const int FirstTexturedBridgeFlags = 2;

        /// <summary>The block 10 name of the floor texture the bridge's flags name (look_nothing: 0x1FE minus the texture,
        /// ours one higher), null without data.</summary>
        private string? BridgeFloor(int flags)
        {
            UWLevel? level = _session.World.CurrentLevel;
            DataImport? data = _session.World.Data;
            int slot = _session.Game.Use.BridgeTextureSlot(flags);

            if (level == null || data == null || level.TextureInfos == null || slot < 0 || slot >= level.TextureInfos.Length)
                return null;

            try
            {
                return data.GameData.GetTextureDescription(FloorNameBase - level.TextureInfos[slot]);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>look_nothing's floor: 0x1FE minus the texture, in our numbering one higher.</summary>
        private const int FloorNameBase = 0x1FE + 1;

        /// <summary>DetectedTrap and wyorn: a trap found in the thing's chain asks whether to disarm it; the disarm on yes,
        /// the look trigger after either answer. False when nothing was found (or a question stands).</summary>
        private bool Search(UWObject obj)
        {
            if (_session.Prompt.IsAsking || !_session.Game.Traps.DetectsTrap(_session, obj, SkillValue(UWSkill.Search)))
                return false;

            return _session.Prompt.Ask(_session.Game.Traps.TrapFoundQuestion(_session.Texts), yes =>
            {
                if (yes)
                    _session.Game.Traps.DisarmTrap(_session, obj, SkillValue(UWSkill.Traps));

                LookTrigger(obj);
            });
        }

        /// <summary>checkTrap with mode 5: the thing's look triggers, a hidden one only for the Search its z asks.</summary>
        private void LookTrigger(UWObject obj)
        {
            IUWTrapHosts? hosts = _session.World.Traps.Hosts;

            if (hosts != null)
                _session.Game.Traps.SetOff(_session, UWTriggerKind.Look, obj, -1, -1, UWTrapRules.Setter.Player,
                    SkillValue(UWSkill.Search), hosts);
        }

        private int SkillValue(UWSkill skill)
        {
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            return vitals != null ? vitals.Skills.GetSkill(skill) : 0;
        }
    }
}

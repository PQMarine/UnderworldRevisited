using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE RUNNING GAME BEHIND THE MODERN WINDOWS (IUWModernSession), one class for both games: the character, the inventory,
    /// the runes and the world answer from the session (UWGameSession), its controller and the modern world input. What a game
    /// brings of its own - its screen's map, compass and eyes, its pointer, its pictures - is its IUWModernGame.
    ///
    /// THE RUNES REST PARTWAY THROUGH AN ACTION (GameInputMode not 0: a thing on the pointer, a target or a missile spell
    /// waiting, a thing used on another, the roaming view), as mous_in_rune and try_cast do in both games
    /// (UWSessionController.IsPartway). In a conversation (mode 4) the runes, the cast, the active spells and the fight mode
    /// rest too.
    ///
    /// Made by the game's screen (UWGameUI.Start, UWGameScreenUw2.Init) and set on UWModernUi.Session.
    /// </summary>
    public sealed class UWModernSession : IUWModernSession, IUWModernCharacter, IUWModernInventory, IUWModernMagic, IUWModernWorld
    {
        private readonly UWSceneObjects _scene;

        public UWModernSession(UWSceneObjects scene, IUWModernGame game)
        {
            _scene = scene;
            Game = game;
            Messages = new UWModernMessages(scene);
        }

        /// <summary>What the running game brings of its own.</summary>
        public IUWModernGame Game { get; }

        private UWGameSession Session => _scene.Session;

        private UWSessionPlayer Player => Session.PlayerState;

        private UWSessionController Controller => _scene.Controller;

        private UWModernWorldInput WorldInput => _scene.WorldInput.Modern;

        private UWPendingSpell PendingSpell => UWPendingSpell.Of(Session);

        // ------------------------------------------------- IUWModernSession

        public DataImport Data => Game.Data;

        public UWTextureLook.FilterEnum Filter => Game.Art.Filter;

        public IUWModernCharacter Character => this;

        public IUWModernInventory Inventory => this;

        public IUWModernMagic Magic => this;

        public IUWModernMessages Messages { get; }

        public IUWModernWorld World => this;

        public IUWModernArt Art => Game.Art;

        // ------------------------------------------------- IUWModernCharacter

        /// <summary>The character's record, null without one.</summary>
        private UWPlayerFile Record => Player.Record.File;

        private UWPlayerVitals Vitals => Player.Vitals;

        public int HitPoints => Vitals != null ? Vitals.CurrentHP : 0;

        public int MaxHitPoints => Vitals != null ? Vitals.MaxHP : 0;

        public int Mana => Vitals != null ? Vitals.CurrentMana : 0;

        public int MaxMana => Vitals != null ? Vitals.MaxMana : 0;

        public void DescribeFlask(UWClickRules.FlaskPart part)
        {
            foreach (string line in Session.StatusReport.FlaskLines(part))
                _scene.Scroll.AddMessage(line);
        }

        public void ReportStatus()
        {
            Game.ReportStatus();
        }

        public bool IsLoaded => Record != null;

        public int MaxLoad => Record != null ? Record.MaxWeight : 0;

        public UWCharacterSheet BindSheet(UWCharacterSheet sheet)
        {
            return sheet.Bind(Session.Texts, Record, Vitals, Session.Game.Game);
        }

        // ------------------------------------------------- IUWModernInventory

        public UWInventoryModel Model => Player.Inventory;

        public bool CanUse => Model != null;

        /// <summary>The session's use (UWSessionUse.UseCarried): in a conversation only a container answers. A piece used up
        /// leaves from wherever it lies. The menu's Use says "You cannot use that." for a thing without a use.</summary>
        public void Use(UWObject item, UWModernUseFrom from)
        {
            if (item == null || !CanUse || HoldsPanels)
                return;

            if (from == UWModernUseFrom.ActionBar)
            {
                Game.UseFromActionBar(item);

                return;
            }

            UWUseOutcome outcome = UWPlayerUseOn.Of(Session).UseCarried(item, UWPlayerUseOn.FromEnum.Carried, true);

            if (outcome == UWUseOutcome.Plain && from == UWModernUseFrom.Menu)
                _scene.Scroll.AddGeneralMessage(Session.Game.Facts.Objects.NothingToUseString);
        }

        /// <summary>UseObj's tail after UseCont: checkTrap with mode 4 and checkSpell (UWSessionUse.CarriedTail) - the second
        /// game's box of Felix makes food when it is opened. In a conversation too: UseObj lets a container through there, its
        /// tail with it.</summary>
        public void ContainerOpened(UWObject container)
        {
            Session.Use.CarriedTail(container);
        }

        public bool TryConsumePointerItem()
        {
            return Game.TryConsumePointerItem();
        }

        public bool DropOrThrowPointerItem(Vector2 screenPoint)
        {
            return Game.DropOrThrowPointerItem(screenPoint);
        }

        public bool AskTradeCount(UWObject item, System.Action<int> taken)
        {
            return Game.AskTradeCount(item, taken);
        }

        public void SayLook(UWObject item)
        {
            if (item != null)
                Session.Look.LookAtCarried(item);
        }

        public bool IsItemSpellPending => PendingSpell.IsTargetSpellPending;

        public UWPendingSpellState.InventoryClickOutcome CastPendingSpellOn(UWObject item)
        {
            return PendingSpell.ResolveInInventory(item, UWPendingSpellState.InventoryPolicy.Modern);
        }

        // ------------------------------------------------- IUWModernMagic: the active spells

        /// <summary>The record's words folded into one number: it changes when a spell comes, goes or changes place.</summary>
        public int ActiveSpellVersion
        {
            get
            {
                UWPlayerFile record = Record;
                int version = ActiveSpellCount;

                for (int at = 0; at < ActiveSpellCount; at++)
                    version = (version * 31) + record.ActiveSpellWord(at) + 1;

                return version;
            }
        }

        public int ActiveSpellCount => Record != null ? Record.ActiveSpells.Count : 0;

        public int ActiveSpellPicture(int slot)
        {
            if (slot < 0 || slot >= ActiveSpellCount)
                return -1;

            UWActiveSpellEffect spell = Record.ActiveSpells[slot];

            return Session.Game.Magic.SpellPicture(spell.MajorClass, spell.MinorClass);
        }

        public string ActiveSpellText(int slot)
        {
            return Session.StatusReport.ActiveSpellLine(slot);
        }

        /// <summary>GameInputMode 1 to 3, where try_clear returns (uw1 RUNES.C:165, uw2 RUNES.C:142): a thing on the pointer or
        /// used on another, a target spell or a missile's aim waiting - a launcher's aim (4) and the roaming view (8) let it. In
        /// a conversation the icons take no click (uw2 ui/GAMESCR.C:141 registers them for the view alone).</summary>
        private bool ActiveSpellsRest => Vitals == null || Controller.HoldsInputMode || IsConversationOpen;

        public void DescribeActiveSpell(int slot)
        {
            if (ActiveSpellsRest || slot < 0 || slot >= ActiveSpellCount)
                return;

            string text = ActiveSpellText(slot);

            if (!string.IsNullOrEmpty(text))
                _scene.Scroll.AddMessage(text);
        }

        /// <summary>try_clear's dispel_spell.</summary>
        public void CancelActiveSpell(int slot)
        {
            if (ActiveSpellsRest || slot < 0 || slot >= ActiveSpellCount)
                return;

            Vitals.Spells.CancelActiveSpell(slot);
            ShowRunes();
        }

        /// <summary>The classic screen under the windows draws the bag, the shelf and the icons anew.</summary>
        private void ShowRunes()
        {
            Session.Ports.Cast?.ShowRunes();
        }

        // ------------------------------------------------- IUWModernMagic: the runes, the shelf and the cast

        public bool IsReady => Record != null;

        public bool IsHeldByAnotherInput => Controller.IsPartway;

        private bool RunesRest => !IsReady || IsHeldByAnotherInput || IsConversationOpen;

        public int RuneCount => UWPlayerFile.RuneCount;

        public int RuneObject(int rune)
        {
            return UWPlayerFile.FirstRuneObjectId + rune;
        }

        public bool HasRune(int rune)
        {
            return Record != null && Record.HasRune(rune);
        }

        public bool HasRunes(int sequence)
        {
            return Record != null && Record.HasRunes(sequence);
        }

        public int Circle => Vitals != null ? UWSpellCasting.CircleOf(Vitals.Skills.Level) : 0;

        public UWSpellCasting.CastCheckEnum CastCheck(int sequence)
        {
            if (Record == null || Vitals == null)
                return UWSpellCasting.CastCheckEnum.RuneMissing;

            return Session.SpellCasting.CanCast(sequence, Vitals.Skills.Level, Vitals.CurrentMana, Record);
        }

        public IReadOnlyList<int> Shelf => IsReady ? Player.RuneShelf.Selected : null;

        public void AddToShelf(int rune)
        {
            if (RunesRest || !HasRune(rune))
                return;

            Player.RuneShelf.Add(rune);
            ShowRunes();
        }

        public void PutOnShelf(IReadOnlyList<int> runes)
        {
            if (RunesRest)
                return;

            Player.RuneShelf.Put(runes);
            ShowRunes();
        }

        public void ClearShelf()
        {
            if (RunesRest)
                return;

            Player.RuneShelf.Clear();
            ShowRunes();
        }

        public void LookAtRune(int rune)
        {
            if (!RunesRest && HasRune(rune))
                _scene.Scroll.AddMessage(Session.ItemDescriptions.DescribeRune(rune));
        }

        public void CastShelf()
        {
            if (IsReady && !IsConversationOpen)
                Session.Casting.CastShelf();
        }

        public void CastSequence(int sequence)
        {
            if (IsReady && !IsConversationOpen)
                Session.Casting.CastSequence(sequence);
        }

        public UWTexture SpellPicture(int sequence)
        {
            if (Data == null || !Session.RunicMagic.TryGetPicture(sequence, out UWTexture.TextureTypes type, out int index))
                return null;

            List<UWTexture> pictures = Data.GameData.Textures.GetTexturesByType(type);

            return pictures != null && index < pictures.Count ? pictures[index] : null;
        }

        /// <summary>The hidden spells learned in the game (UWKnowledge, GitHub issue 19): all of them with "Show every mantra and
        /// spell", and in the second game, which hides none.</summary>
        public int ShownHiddenSpells
        {
            get
            {
                int[] hidden = UWKnowledgeSources.HiddenSpells;
                int all = (1 << hidden.Length) - 1;

                if (_scene.Settings.KnowledgeShowAll || Session.Game.Game != UWGame.Uw1)
                    return all;

                int shown = 0;

                for (int at = 0; at < hidden.Length; at++)
                {
                    if (Session.Knowledge.SpellState(hidden[at], Record, out UWKnowledge.Entry _) == UWKnowledge.SpellStateEnum.Known)
                        shown |= 1 << at;
                }

                return shown;
            }
        }

        // ------------------------------------------------- IUWModernWorld

        public bool IsMapOpen => Game.IsMapOpen;

        public bool IsConversationOpen => _scene.Screens.IsConversationOpen;

        public string TargetName => WorldInput.CrosshairTargetName();

        public bool TryGetTargetLock(out int keyId)
        {
            return WorldInput.TryGetCrosshairLock(out keyId);
        }

        public string TargetPadVerb => WorldInput.CrosshairPadVerb();

        public float UseHoldProgress => WorldInput.UseHoldProgress;

        public bool IsFightMode => Controller.IsFightMode;

        public void ToggleFightMode()
        {
            if (!IsConversationOpen)
                Controller.ToggleFight();
        }

        /// <summary>A thing used on another waits on the game's own pointer where the scheme changed meanwhile (the modern bags
        /// hold it otherwise, UWModernBags.CancelUse): Escape ends it too.</summary>
        public bool IsSpellAiming => PendingSpell.IsTargeting || UWPlayerUseOn.Of(Session).IsOnPointer;

        public void CancelSpellAim()
        {
            PendingSpell.Cancel();

            if (UWPlayerUseOn.Of(Session).IsOnPointer)
                UWPlayerUseOn.Of(Session).Cancel();
        }

        public bool IsInWorld(UWObject obj) => UWWorldThings.IsInWorld(_scene, obj);

        public void UseThing(UWObject target, UWObject pickableBehind)
        {
            WorldInput.UseThing(target, pickableBehind);
        }

        public void LookAt(UWObject target)
        {
            WorldInput.LookAt(target);
        }

        public bool TakeToPointer(UWObject target, int count = UWSessionHand.WholeStack)
        {
            return WorldInput.TakeToPointer(target, count);
        }

        public bool CarriesMap => Game.CarriesMap;

        public bool OpenMap()
        {
            return Game.OpenMap();
        }

        public IUWMinimapPictures Automap => Game.Automap;

        public int CompassStep => Game.CompassStep;

        public UWModernFoeEyes FoeEyes => Game.FoeEyes;

        public void Track()
        {
            Session.Casting.Track();
        }

        /// <summary>The button lies on the panel, which takes nothing while HoldsPanels.</summary>
        public bool CanCamp => Session.Use.CanCamp && !HoldsPanels;

        public void Camp()
        {
            if (CanCamp)
                Session.Use.Camp();
        }

        public void ShowPointerForBags(bool show)
        {
            Game.ShowPointerForBags(show);
        }

        public bool IsMouseInWorld => WorldInput.MouseInWorld();

        public bool IsPointerFree => _scene.Modern.Pointer.IsFree;

        /// <summary>Paralysed or asleep in the Void, the panel takes nothing (uw2 mous_in_panel); the first game knows neither.</summary>
        public bool HoldsPanels => Player.IsParalysedUw2 || Player.IsAsleepInVoidUw2;
    }
}

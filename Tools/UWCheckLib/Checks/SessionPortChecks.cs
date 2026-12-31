using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE FRONT END'S PORTS OF WHAT IS SHOWN, SAID AND TALKED, in both games: the session's presentation (the lines, the sounds
    /// and the theme to its port, the flash and the night's black to the session's black, nothing of either without a port), the
    /// player's rows on the screen (IUWPlayerPort), a critical hit's wear by the core with its line, the talk's port, a trap's
    /// pictures and talks (IUWTrapPort), and the player's numbers a conversation reads.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSessionPorts(CheckContext context)
        {
            Check.Group("Session ports (presentation, player's display, wear, talk, a conversation's player)");

            UWGameSession before = Session;

            try
            {
                CheckPresentationPort(UWGameProfiles.Uw1);
                CheckPresentationPort(UWGameProfiles.Uw2);
                CheckPlayerPort(BegunPlayerUw1(context.Data), "uw1");

                if (context.Uw2DataPath != null)
                    CheckPlayerPort(BegunPlayerUw2(context.Data), "uw2");

                CheckWearByTheCore(context.Data);
                CheckTalkPort(context.Data);
                CheckTrapPort(context.Data);
                CheckConversationPlayer(context.Data);

                UWGameSession first = BegunPlayerUw1(context.Data);

                CheckStateLines(first, "uw1", "You are barely poisoned.|Your current vitality is 35 out of 35", "Your current mana points are 4 out of 4");

                if (context.Uw2DataPath != null)
                {
                    DataImport secondData = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);
                    UWGameSession second = BegunPlayerUw2(secondData, new UWGameSession(secondData.GameData));

                    CheckStateLines(second, "uw2", "You are barely poisoned.|Your current vitality is 35 out of 35", "Your current mana points are 3 out of 3");
                }
            }
            finally
            {
                Session = before;
            }
        }

        private void CheckPresentationPort(IUWGameProfile game)
        {
            UWGameSession session = new UWGameSession(game, 1);
            UWSessionPresentation shown = session.Presentation;
            string name = game.Game.ToString().ToLowerInvariant();

            session.Ports.Black = new BlackPicture();
            Say(shown);

            string silent = shown.ShowsMessages + " '" + shown.GetGeneralMessage(5) + "' " + shown.PlayCutscene(3)
                + ", black " + session.Black.IsActive;

            Check.Str("ports: " + name + " without a presentation nothing is said and the view stays", silent, "False '' False, black False");

            List<string> log = new List<string>();

            session.Ports.Presentation = new LoggingPresentation(log);
            session.Ports.Sequence = new RecordingSequencePort(log);
            Say(shown);

            string answers = shown.ShowsMessages + " '" + shown.GetGeneralMessage(5) + "' " + shown.PlayCutscene(3)
                + ", night " + session.Black.IsNight;

            Check.Str("ports: " + name + " the lines, the sounds, the shake, the themes and the emptied scroll reach the port in "
                + "their order, the flash and the night the session's black, the cutscene its sequence", string.Join("; ", log) + " | " + answers,
                "message a line; general 7; sound 12 +4; shake 9; music 2; theme 4; fight music PutAway; clear; cutscene 3 | True 'text 5' True, night True");
            session.Black.Drop();
        }

        private static void Say(IUWPresentation shown)
        {
            shown.AddMessage("a line");
            shown.AddGeneralMessage(7);
            shown.PlaySoundAtPlayer(12, 4);
            shown.ShakeScreen(9);
            shown.ChangeMusicTheme(2);
            shown.StartMusicTheme(4);
            shown.PlayFightMusic(UWFightChange.PutAway);
            shown.ClearMessages();
            shown.FlashWindow(UWDamageRequest.CurseFlashColour, UWDamageRequest.CurseFlashSeconds);
            shown.ShowNightBlack(2f);
        }

        /// <summary>The player's rows: what his policy tells the port, the line through the presentation. The first game's
        /// spells are shown at once, the second game's at the next ticks.</summary>
        private void CheckPlayerPort(UWGameSession session, string name)
        {
            UWSessionPlayer player = session.PlayerState;
            UWPlayerPolicy policy = player.Policy;
            RecordingPlayerPort port = new RecordingPlayerPort();
            UWDamageOutcome harmless = new UWDamageOutcome(0, 0, 0, 0, true, false, false, -1);
            UWDamageOutcome deadly = new UWDamageOutcome(0, 0, 0, 0, true, false, true, -1);

            // Without a port nothing answers, and the core's part runs all the same.
            policy.OnKill(true);
            policy.OnDamaged(UWDamageRequest.CreatureMiss(), harmless);
            policy.OnCombatShake(1);

            session.Ports.Player = port;
            session.Ports.Presentation = new LoggingPresentation(port.Log);

            policy.OnCombatShake(2);
            policy.OnKill(true);
            policy.OnMessage("a level");
            Check.Str("ports: " + name + " a blow's shake, a kill and the level's line", string.Join("; ", port.Log),
                "shake 2; kill True; message a level");

            port.Log.Clear();
            player.Vitals.ApplyConversationValues(player.Vitals.Needs.Hunger, 32, player.Vitals.CurrentMana, player.Vitals.Poison);
            port.Log.RemoveAll(line => line == "vitals");
            policy.OnDamaged(UWDamageRequest.CreatureMiss(), harmless);
            policy.OnDamaged(UWDamageRequest.CreatureMiss(), deadly);
            policy.OnActiveSpellsChanged(false, true, false, false);
            policy.OnTicksRun(1);

            // A status the port cannot take yet comes again.
            port.TakesStatus = false;
            player.Host.RefreshStatus();

            bool stale = player.Host.IsStatusStale;

            port.TakesStatus = true;
            player.Host.RefreshStatusIfStale();
            Check.Str("ports: " + name + " the music of a blow that did not kill, Roaming Sight, the status until the port took it",
                string.Join("; ", port.Log) + " | " + stale + " " + player.Host.IsStatusStale,
                "music 32/35; spells True; status; status; status | True False");
            session.Ports.Player = null;
        }

        /// <summary>A critical hit reaches the worn piece from the player's defender without a front end's component, its line
        /// through the session's presentation.</summary>
        private void CheckWearByTheCore(DataImport data)
        {
            UWGameSession session = BegunPlayerUw1(data);
            UWSessionPlayer player = session.PlayerState;
            LoggingPresentation shown = new LoggingPresentation();

            Session = session;
            session.World.Data = data;
            player.MakeInventory(() => data, () => null);
            session.Ports.Presentation = shown;
            player.Inventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] = new UWObject(0x2C) { Quality = 40 };
            player.Inventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Chest] = new UWObject(0x20) { Quality = 40 };
            player.Inventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Gloves] = new UWObject(0x26) { Quality = 40 };
            player.Inventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Legs] = new UWObject(0x23) { Quality = 40 };
            player.Inventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Boots] = new UWObject(0x29) { Quality = 40 };

            for (int part = 0; part < 4; part++)
                player.Defender.WearOnCriticalHit(part);

            int worn = 0;

            foreach (UWObject piece in player.Inventory.EquipSlots)
                if (piece == null || piece.Quality < 40)
                    worn += piece != null ? 1 : 0;

            Check.Bool("ports: a critical hit wears the armour by the core alone (" + worn + " pieces, " + shown.Log.Count + " lines)",
                worn > 0, true);
        }

        /// <summary>The talk with a creature that answers opens through the port with its conversation; without a port no
        /// conversation opens.</summary>
        private void CheckTalkPort(DataImport data)
        {
            UWGameSession session = new UWGameSession(data.GameData);
            RecordingUsePort port = new RecordingUsePort();

            Session = session;
            session.World.Data = data;
            session.World.UseWorldForChecks(new FakeWorld(_context));

            UWNpc npc = new UWNpc(0x4C) { WhoAmI = 1, Attitude = 2 };
            bool without = session.Talk.TalkTo(npc);

            port.Register(session);

            bool nothing = session.Talk.TalkTo(null);
            string spoken = string.Join("; ", port.Log);

            port.Log.Clear();

            bool opened = session.Talk.TalkTo(npc);

            Check.Str("ports: a talk opens through the port only, a talk to nothing says its line",
                without + "; " + nothing + " " + spoken + "; " + opened + " " + string.Join("; ", port.Log),
                "False; False say 157; True talk 1");
        }

        /// <summary>What a firing shows reaches the traps' port, nothing without one; a trap's own talks open through the
        /// talk's port, not while a conversation runs.</summary>
        private void CheckTrapPort(DataImport data)
        {
            UWGameSession session = new UWGameSession(data.GameData);
            RecordingUsePort talk = new RecordingUsePort();
            TrapPortLog port = new TrapPortLog();
            UWObject lever = new UWObject(0x171);
            UWNpc npc = new UWNpc(0x4C) { WhoAmI = 1, Attitude = 2 };

            Session = session;
            session.World.Data = data;
            session.World.UseWorldForChecks(new FakeWorld(_context));

            UWSessionTrapHost host = new UWSessionTrapHost(session, new FakeWorld(_context), session.Presentation, true, null, 0, null);
            string without = Fire(host, lever) + " " + session.Talk.CanOpen + " " + session.Talk.TryBegin(4) + " " + session.Talk.TryTalkTo(npc);

            session.Ports.Traps = port;
            talk.Register(session);

            string with = Fire(host, lever) + " " + session.Talk.TryBegin(4) + " " + session.Talk.TryTalkTo(npc);

            talk.CanOpen = false;
            with += ", while one runs " + session.Talk.TryBegin(4) + " " + session.Talk.TryTalkTo(npc);
            Check.Str("ports: a trap's pictures, camera and talks through their ports, nothing without them",
                without + " | " + with + " | " + string.Join("; ", port.Log) + " | " + string.Join("; ", talk.Log),
                "False False False False False | True True True True, while one runs False False"
                + " | control 0x171; height 0x171 from 3; spawn 4/5; vision 6/7 | talk 4; talk 1");
            session.Ports.Traps = null;
        }

        private static string Fire(UWSessionTrapHost host, UWObject lever)
        {
            host.WallControlMoved(lever);
            host.OnObjectHeightChanged(lever, 3);
            host.SpawnPendingObjectsInTile(4, 5);

            return host.AlwaysFireCreateObjectTraps + " " + host.ShowVision(lever, 6, 7, null);
        }

        /// <summary>The traps' port that writes down what it was asked.</summary>
        private sealed class TrapPortLog : IUWTrapPort
        {
            public readonly List<string> Log = new List<string>();

            public bool AlwaysFireCreateObjectTraps => true;

            public void WallControlMoved(UWObject control) => Log.Add("control 0x" + control.ID.ToString("X"));

            public void RebuildGeometry() => Log.Add("geometry");

            public void ObjectHeightChanged(UWObject obj, int oldZPos) => Log.Add("height 0x" + obj.ID.ToString("X") + " from " + oldZPos);

            public void SpawnPendingObjectsInTile(int tileX, int tileY) => Log.Add("spawn " + tileX + "/" + tileY);

            public void MissileSound(UWObject from, UWTrapLaunch launch) => Log.Add("missile");

            public bool ShowVision(UWObject trap, int tileX, int tileY, System.Action ended)
            {
                Log.Add("vision " + tileX + "/" + tileY);

                return true;
            }

            public UWTilePos RoamingEyeTile => new UWTilePos(8, 9);
        }

        /// <summary>The player's numbers a conversation reads and writes are the session's vitals', none before they begin.</summary>
        private void CheckConversationPlayer(DataImport data)
        {
            UWConversationPlayer none = new UWConversationPlayer(new UWGameSession(data.GameData));
            UWGameSession session = BegunPlayerUw1(data);
            UWPlayerVitals vitals = session.PlayerState.Vitals;
            UWConversationPlayer player = new UWConversationPlayer(session);

            player.ApplyConversationValues(100, 12, 3, 2);

            Check.Str("ports: a conversation's player is the session's",
                none.IsThere + " " + none.HitPoints + " | " + player.IsThere + " " + player.HitPoints + "/" + player.MaxHitPoints + " hunger "
                + player.Hunger + " mana " + player.Mana + " poison " + player.Poison + " strength " + player.Strength + " | " + vitals.CurrentHP,
                "False 0 | True 12/35 hunger 100 mana 3 poison 2 strength 20 | 12");
        }

        private UWGameSession BegunPlayerUw1(DataImport data)
        {
            UWGameSession session = new UWGameSession(data.GameData);

            Session = session;
            session.PlayerState.Record.Replace(UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(session.Rules)
            {
                Name = "Selfcheck", Strength = 20, Dexterity = 18, Intelligence = 16, MaxVitality = 35, MaxMana = 4,
                Skills = new int[UWPlayerFile.SkillCount]
            }));
            session.PlayerState.BeginFirstGame(data).Initialise(UWPlayerVitals.StartValues.Default, session.PlayerState.Record.FileUw1);

            return session;
        }

        /// <summary>The flasks' and an active spell's lines (UWStatusReport), from the game's own strings.</summary>
        private static void CheckStateLines(UWGameSession session, string game, string poisoned, string mana)
        {
            UWStatusReport report = session.StatusReport;

            session.PlayerState.Record.File.Poison = 1;

            Check.Str("state lines " + game + ": the vitality, poisoned", string.Join("|", report.FlaskLines(UWClickRules.FlaskPart.Vitality)), poisoned);
            Check.Str("state lines " + game + ": the mana", string.Join("|", report.FlaskLines(UWClickRules.FlaskPart.Mana)), mana);
            Check.Str("state lines " + game + ": no spell in the slot", report.ActiveSpellLine(0), string.Empty);

            string said = string.Empty;

            // Light (class 0, subclass 3) at the steps' edges.
            foreach (int stability in new[] { 2, 3, 10, 11 })
            {
                session.PlayerState.Vitals.Spells.CancelActiveSpell(0);
                session.PlayerState.Vitals.Spells.TryAddActiveSpell(0, 3, stability);
                said += "|" + report.ActiveSpellLine(0);
            }

            Check.Str("state lines " + game + ": a spell by its stability", said, "|Light is nearly done|Light is unstable|Light is unstable|Light is stable");
        }

        private UWGameSession BegunPlayerUw2(DataImport data)
        {
            return BegunPlayerUw2(data, new UWGameSession(UWGameProfiles.Uw2, 1));
        }

        private UWGameSession BegunPlayerUw2(DataImport data, UWGameSession session)
        {
            Session = session;
            session.PlayerState.Record.Replace(UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(session.Rules)
            {
                Name = "Selfcheck", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 25, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, Skills = new int[UWPlayerFile.SkillCount], MaxVitality = 35, MaxMana = 3
            }));
            session.PlayerState.BeginSecondGame(data);

            return session;
        }

        /// <summary>The player's port that writes down what it is told.</summary>
        private sealed class RecordingPlayerPort : IUWPlayerPort
        {
            public readonly List<string> Log = new List<string>();

            /// <summary>What ShowStatus answers.</summary>
            public bool TakesStatus = true;

            public void ShowVitals() => Log.Add("vitals");

            public void TellMusicPlayerDamaged(int hitPoints, int maxHitPoints, bool ownMissile)
                => Log.Add("music " + hitPoints + "/" + maxHitPoints + (ownMissile ? " own" : string.Empty));

            public void ShowShake(int combatLevel) => Log.Add("shake " + combatLevel);

            public void ShowKill(bool rewarded) => Log.Add("kill " + rewarded);

            public void ShowSpells(bool roamingSight) => Log.Add("spells " + roamingSight);

            public bool ShowStatus(UWArmourProtection.Status status)
            {
                Log.Add("status");

                return TakesStatus;
            }
        }
    }
}

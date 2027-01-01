using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The shrine's two quest mantras and the special deaths run on the fake world (FakeWorld, WorldChecks.cs) and
    /// UWStoryFlags, without a scene.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckStory(DataImport data)
        {
            Check.Group("Shrine: the quest mantras on the world (cleanup step 3.6)");

            CheckQuestMantras(data);

            Check.Group("Special deaths on the world (cleanup step 3.6)");

            CheckSpecialDeaths();

            Check.Group("Conversation on the world (cleanup step 3.6)");

            CheckConversationWorld(data);
        }

        /// <summary>gronk_door over the world's doors (open, close, toggle, where the door is heading decides),
        /// remove_talker through World.Remove.</summary>
        private void CheckConversationWorld(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];
            UWTile tile = level.GetTile(1, 1);
            UWObject doorData = new UWObject(0x140) { TileX = 1, TileY = 1 };
            UWNpc npc = new UWNpc((ushort)UWObjectIds.FirstCreature);

            tile.ObjectsInTile.Add(doorData);

            try
            {
                FakeWorld world = new FakeWorld(_context) { Data = data, Level = level, LevelIndex = 0 };
                FakeDoor door = new FakeDoor(world.Log, doorData, true);
                UWConversationSession session = TalkIn(world, data, npc, 1);

                world.DoorList.Add(door);

                ExpectInt("gronk_door: a door on the tile answers 1",
                    CallTrade(session, "gronk_door", new[] { 1, 1, UWConversationSession.GronkDoorOpen }), 1);
                ExpectBool("gronk_door: open opens the shut door, by no one (a thing)",
                    world.Log.Contains("door 1/1 opens") && world.Log.Contains("door 1/1 moved by Thing"), true);

                world.Log.Clear();
                CallTrade(session, "gronk_door", new[] { 1, 1, UWConversationSession.GronkDoorOpen });
                ExpectBool("gronk_door: open on an open door does nothing", world.Log.Contains("door 1/1 opens"), false);

                CallTrade(session, "gronk_door", new[] { 1, 1, UWConversationSession.GronkDoorToggle });
                ExpectBool("gronk_door: toggle closes it", door.Closed, true);

                // The talking door closes itself and is told "open" while still swinging shut.
                door.Moving = true;
                CallTrade(session, "gronk_door", new[] { 1, 1, UWConversationSession.GronkDoorOpen });
                ExpectBool("gronk_door: open turns a door swinging shut round", door.Closed, false);

                ExpectInt("gronk_door: no door on the tile answers 0",
                    CallTrade(session, "gronk_door", new[] { 2, 2, UWConversationSession.GronkDoorOpen }), 0);

                world.Log.Clear();
                CallTrade(session, "remove_talker");
                ExpectBool("remove_talker: the partner leaves the world", world.Log.Contains("remove " + npc.ID), true);
            }
            finally
            {
                tile.ObjectsInTile.Remove(doorData);
            }
        }

        /// <summary>INSAHN (the Cup of Wonder) and FANLO (the Key of Truth) - UWShrineRules.Chant.</summary>
        private void CheckQuestMantras(DataImport data)
        {
            bool cupFound = Session.Story.CupOfWonderFound;
            bool keyGiven = Session.Story.KeyOfTruthGiven;

            try
            {
                Session.Story.CupOfWonderFound = false;
                Session.Story.KeyOfTruthGiven = false;

                // On the cup's own tile and level: "very near".
                FakeWorld world = NightWorld();
                List<string> lines = new List<string>();

                world.LevelIndex = UWShrineRules.CupLevel - 1;
                world.Body.Floor = new UWSpot(new UWTilePos(UWShrineRules.CupTileX, UWShrineRules.CupTileY), 3, 3, 16);

                Chant("INSAHN", data, world, lines);

                ExpectInt("cup mantra: one sentence", lines.Count, 1);
                ExpectBool("cup mantra: on its tile and level it is very near",
                    lines.Count == 1 && lines[0].EndsWith(UWShrineRules.VeryNearText + UWShrineRules.EndText), true);

                ExpectBool("cup mantra: the answer is noted for the quest log", Session.QuestLog.Notes.Has(UWQuestNotes.KindEnum.Event, UWShrineRules.CupMantraEvent), true);

                // Far away on level 1: a direction and the level phrase.
                world = NightWorld();
                lines.Clear();
                world.LevelIndex = 0;
                world.Body.Floor = new UWSpot(new UWTilePos(UWShrineRules.CupTileX + 20, UWShrineRules.CupTileY), 3, 3, 16);

                Chant("INSAHN", data, world, lines);

                ExpectBool("cup mantra: far away on another level, a direction and the level",
                    lines.Count == 1 && lines[0].Contains(UWShrineRules.AndText), true);

                // Found: the mantra says nothing.
                Session.Story.CupOfWonderFound = true;
                lines.Clear();
                Session.QuestLog.Clear();
                Chant("INSAHN", data, world, lines);
                ExpectInt("cup mantra: once the cup is found it says nothing", lines.Count, 0);
                ExpectBool("cup mantra: ... and the quest log notes no answer", Session.QuestLog.Notes.Has(UWQuestNotes.KindEnum.Event, UWShrineRules.CupMantraEvent), false);

                // Without a world the quest mantras do nothing.
                Session.Story.CupOfWonderFound = false;
                lines.Clear();
                Chant("INSAHN", data, null, lines);
                ExpectInt("cup mantra: without a world nothing", lines.Count, 0);

                // The key: given once, onto the hand, with the original's odd line.
                world = NightWorld();
                lines.Clear();
                Chant("FANLO", data, world, lines);

                ExpectBool("key mantra: the key goes to the hand",
                    world.Log.Contains("give " + UWShrineRules.KeyOfTruthObjectId + " to the hand"), true);
                ExpectBool("key mantra: \"None of your skills improved.\"", lines.Contains("general 31"), true);
                ExpectBool("key mantra: the key is marked as given", Session.Story.KeyOfTruthGiven, true);

                world = NightWorld();
                Chant("FANLO", data, world, lines);
                ExpectBool("key mantra: only once", world.Log.Exists(line => line.StartsWith("give")), false);

                // Nothing could be given: nothing is marked, it can be chanted again.
                Session.Story.KeyOfTruthGiven = false;
                world = NightWorld();
                world.HandTakes = false;
                lines.Clear();
                Chant("FANLO", data, world, lines);

                ExpectBool("key mantra: refused by the hand, nothing is marked", Session.Story.KeyOfTruthGiven, false);
                ExpectInt("key mantra: ... and nothing is said", lines.Count, 0);
            }
            finally
            {
                Session.Story.CupOfWonderFound = cupFound;
                Session.Story.KeyOfTruthGiven = keyGiven;
            }
        }

        /// <summary>Chants a mantra; the scroll's lines go to lines ("general n" or the
        /// sentence).</summary>
        private void Chant(string mantra, DataImport data, IUWWorld world, List<string> lines)
        {
            Session.ShrineRules.Chant(mantra, NewSleeper(), index => lines.Add("general " + index),
                line => lines.Add(line), world);
        }

        /// <summary>SpecialDeathCases with both modes - UWSpecialDeaths.Apply.</summary>
        private void CheckSpecialDeaths()
        {
            int dreams = Session.Quests.Get(UWPlayerRecordUw1.DreamQuestFlag);
            int prisonerFlag = Session.Quests.Get(6);
            bool talismans = Session.Story.TalismansDestroyable;

            try
            {
                // The nameless one talks instead of dying and gets sixty hit points back.
                FakeWorld world = NightWorld();
                UWCreatureRef talker = FakeCreature(1, 5, 5, 5, 5, whoami: UWSpecialDeaths.TalkerWhoami);

                ExpectBool("special death: the nameless one refuses his death",
                    Session.SpecialDeaths.Apply(UWSpecialDeaths.TalkerWhoami, UWSpecialDeaths.Stage.Dying, world, talker), false);
                ExpectBool("special death: ... and talks", world.Log.Contains("talk 65"), true);
                ExpectInt("special death: ... with sixty hit points", talker.Npc.HitPoints, 60);

                // The golem: 500 the first time, then he stands down and talks.
                world = NightWorld();
                world.LevelIndex = 5;
                world.Body.Numbers = NewSleeper();

                UWCreatureRef golem = FakeCreature(2, 5, 5, 5, 5, whoami: UWSpecialDeaths.MetalGolemWhoami);

                golem.Npc.Attacker = 1;
                golem.Npc.Frame = 3;

                int experience = world.Body.Numbers.Skills.Experience;

                ExpectBool("special death: the golem refuses his death",
                    Session.SpecialDeaths.Apply(UWSpecialDeaths.MetalGolemWhoami, UWSpecialDeaths.Stage.Dying, world, golem), false);

                int gained = world.Body.Numbers.Skills.Experience - experience;

                ExpectBool("special death: the golem's reward the first time (" + gained + ")", gained > 0, true);
                ExpectInt("special death: the golem's marker set", golem.Npc.TileState, 1);
                ExpectInt("special death: he stands down - no attacker", golem.Npc.Attacker, 0);
                ExpectInt("special death: ... standing", golem.Npc.Animation(Session.Game.Critter), UWCritterBrain.AnimStanding);
                ExpectInt("special death: ... frame 0", golem.Npc.Frame, 0);
                ExpectBool("special death: ... the player leaves combat mode", world.Body.CombatModeLeft, true);
                ExpectBool("special death: ... and he talks", world.Log.Contains("talk 66"), true);

                experience = world.Body.Numbers.Skills.Experience;
                Session.SpecialDeaths.Apply(UWSpecialDeaths.MetalGolemWhoami, UWSpecialDeaths.Stage.Dying, world, golem);
                ExpectInt("special death: the golem's reward only once", world.Body.Numbers.Skills.Experience, experience);

                // An ordinary named death goes ahead; its consequence comes when it is dead.
                world = NightWorld();
                Session.Quests.Set(6, 0);

                UWCreatureRef prisoner = FakeCreature(3, 5, 5, 5, 5, whoami: UWSpecialDeaths.PrisonerWhoami);

                ExpectBool("special death: the prisoner dies",
                    Session.SpecialDeaths.Apply(UWSpecialDeaths.PrisonerWhoami, UWSpecialDeaths.Stage.Dying, world, prisoner), true);
                ExpectInt("special death: ... and nothing happens while dying", Session.Quests.Get(6), 0);
                Session.SpecialDeaths.Apply(UWSpecialDeaths.PrisonerWhoami, UWSpecialDeaths.Stage.Dead, world, prisoner);
                ExpectInt("special death: the prisoner's quest flag 6 when dead", Session.Quests.Get(6), 1);

                // Garamon: the talismans can no longer be destroyed.
                Session.Story.TalismansDestroyable = true;
                Session.SpecialDeaths.Apply(UWSpecialDeaths.GaramonWhoami, UWSpecialDeaths.Stage.Dead, NightWorld(), default);
                ExpectBool("special death: Garamon's death makes the talismans indestructible", Session.Story.TalismansDestroyable, false);

                // Tyball: the cutscene, the dream bit, one ally per whoami, the prison's move triggers.
                world = NightWorld();
                Session.Quests.Set(UWPlayerRecordUw1.DreamQuestFlag, 0);

                world.CreatureList.Add(FakeCreature(4, 5, 5, 5, 5, dead: true, whoami: 0xD1, index: 10));
                world.CreatureList.Add(FakeCreature(5, 5, 5, 5, 5, whoami: 0xD1, index: 11));
                world.CreatureList.Add(FakeCreature(6, 5, 5, 5, 5, whoami: 0xD1, index: 12));
                world.CreatureList.Add(FakeCreature(7, 5, 5, 5, 5, whoami: 0xDE, index: 13));

                UWTile prison = world.Level.GetTile(UWQuestPlaces.TyballPrisonTileX, UWQuestPlaces.TyballPrisonTileY);

                prison.ObjectsInTile.Add(new UWObject(UWObjectMechanics.MoveTriggerId));
                prison.ObjectsInTile.Add(new UWObject(0x95));
                prison.ObjectsInTile.Add(new UWObject(UWObjectMechanics.MoveTriggerId));

                ExpectBool("special death: Tyball dies",
                    Session.SpecialDeaths.Apply(UWSpecialDeaths.TyballWhoami, UWSpecialDeaths.Stage.Dead, world, default), true);
                ExpectBool("special death: Tyball's cutscene", world.Shown.Log.Contains("cutscene 2"), true);
                ExpectInt("special death: Tyball's dream bit", Session.Quests.Get(UWPlayerRecordUw1.DreamQuestFlag) & 4, 4);
                ExpectInt("special death: one of the two living 0xD1 goes, the dead one is passed over",
                    world.Log.FindAll(line => line == "remove " + 0x45).Count
                    + world.Log.FindAll(line => line == "remove " + 0x46).Count, 1);
                ExpectBool("special death: ... the first in the list", world.Log.Contains("remove " + 0x45), true);
                ExpectBool("special death: 0xDE, the table's first entry, is not an ally", world.Log.Contains("remove " + 0x47), false);
                ExpectInt("special death: both move triggers of the prison go",
                    world.Log.FindAll(line => line == "remove " + UWObjectMechanics.MoveTriggerId).Count, 2);
                ExpectBool("special death: ... nothing else there", world.Log.Contains("remove " + 0x95), false);

                // Without a world nothing special happens.
                ExpectBool("special death: without a world the death goes ahead",
                    Session.SpecialDeaths.Apply(UWSpecialDeaths.TalkerWhoami, UWSpecialDeaths.Stage.Dying, null, talker), true);
            }
            finally
            {
                Session.Quests.Set(UWPlayerRecordUw1.DreamQuestFlag, dreams);
                Session.Quests.Set(6, prisonerFlag);
                Session.Story.TalismansDestroyable = talismans;
            }
        }
    }
}

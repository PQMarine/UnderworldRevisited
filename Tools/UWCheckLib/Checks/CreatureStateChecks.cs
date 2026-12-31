using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The creature's record as the one store of its state. Pinned:
    /// the body's health reads and writes byte 8 (UWHealth.KeepHitPointsIn), is destroyed only when
    /// the death is committed, not at 0 hit points; a refused death (the golem) leaves the record
    /// at 0 and the body alive, and the capture saves that 0 - and his script's 125 whole,
    /// past the body's maximum; a health without a store keeps its old rules. Every field of UWNpc
    /// is its bits of the record and nothing beside them.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckCreatureState()
        {
            Check.Group("Creature state in the record (B23)");

            CheckHealthInRecord();
            CheckRefusedDeathSaved();
            CheckFollowerJump();
            CheckRecordIsTheStore();
        }

        /// <summary>
        /// ONE STORE: whatever writes a creature's field changes exactly its bits of the nineteen bytes (the offsets of
        /// Docs/AI/creature-ai.md 2.1, spelled out here on purpose), all others stay; the copy of a creature has bytes of
        /// its own; the animation slots go through both games' ways of holding them and come back.
        /// </summary>
        private void CheckRecordIsTheStore()
        {
            CheckField("hit points", 0, 0xFF, npc => npc.HitPoints = 0x5A, 0x5A);
            CheckField("fine heading", 1, 0xFF, npc => npc.FineHeading = 0x5A, 0x5A);
            CheckField("due slot", 2, 0x0F, npc => npc.DueSlot = 9, 9);
            CheckField("tile state", 2, 0x70, npc => npc.TileState = 5, 0x50);
            CheckField("loner", 2, 0x80, npc => npc.AttitudeLocked = true, 0x80);
            CheckField("goal", 3, 0x000F, npc => npc.Goal = 9, 9);
            CheckField("target", 3, 0x0FF0, npc => npc.GTarg = 0xA5, 0x0A50);
            CheckField("frame", 3, 0xF000, npc => npc.Frame = 3, 0x3000);
            CheckField("backup goal", 5, 0x000F, npc => npc.BackupGoal = 4, 4);
            CheckField("destination height", 5, 0x00F0, npc => npc.DestinationHeight = 7, 0x70);
            CheckField("temporary", 5, 0x0100, npc => npc.IsTemporary = true, 0x0100);
            CheckField("no healing", 5, 0x0200, npc => npc.NoLevelExitHealing = true, 0x0200);
            CheckField("strong", 5, 0x0400, npc => npc.IsStrong = true, 0x0400);
            CheckField("loot rolled", 5, 0x1000, npc => npc.LootSpawned = true, 0x1000);
            CheckField("talked to", 5, 0x2000, npc => npc.TalkedTo = true, 0x2000);
            CheckField("attitude", 5, 0xC000, npc => npc.Attitude = 2, 0x8000);
            CheckField("destination x", 7, 0x003F, npc => npc.DestinationX = 42, 42);
            CheckField("destination y", 7, 0x0FC0, npc => npc.DestinationY = 21, 21 << 6);
            CheckField("charge", 7, 0xF000, npc => npc.ChargeIndex = 6, 0x6000);
            CheckField("damage taken", 9, 0xFF, npc => npc.DamageTaken = 0x33, 0x33);
            CheckField("attacker", 10, 0xFF, npc => npc.Attacker = 0x44, 0x44);
            CheckField("speed", 11, 0x7F, npc => npc.Speed = 0x15, 0x15);
            CheckField("gravity", 11, 0x80, npc => npc.Gravity = true, 0x80);
            CheckField("interval", 12, 0x07, npc => npc.Interval = 6, 6);
            CheckField("pitch", 12, 0xF8, npc => npc.Pitch = 16, 0x80);
            CheckField("sequence", 13, 0x3F, npc => npc.Sequence = 0x2C, 0x2C);
            CheckField("standing", 13, 0x40, npc => npc.IsStanding = true, 0x40);
            CheckField("path", 13, 0x80, npc => npc.HasPath = true, 0x80);
            CheckField("path slot", 14, 0x000F, npc => npc.PathSlot = 11, 11);
            CheckField("tile y", 14, 0x03F0, npc => npc.RecordTileY = 37, 37 << 4);
            CheckField("tile x", 14, 0xFC00, npc => npc.RecordTileX = 22, 22 << 10);
            CheckField("facing residual", 16, 0x1F, npc => npc.FacingResidual = 0x0A, 0x0A);
            CheckField("target confirmed", 17, 0x01, npc => npc.TargetConfirmed = true, 0x01);
            CheckField("spell slot", 17, 0x0C, npc => npc.SpellSlot = 2, 0x08);
            CheckField("ally", 17, 0x40, npc => npc.IsAlly = true, 0x40);
            CheckField("fed", 17, 0x80, npc => npc.Fed = true, 0x80);
            CheckField("whoami", 18, 0xFF, npc => npc.WhoAmI = 0xE7, 0xE7);

            UWNpc first = MakeRecord(5, 6, 5, 0);
            UWNpc copy = (UWNpc)UWObject.Clone(first);

            copy.Attitude = 3;
            copy.WhoAmI = 77;
            copy.RecordTileX = 9;
            ExpectBool("record: a copy's changes stay its own",
                first.Attitude == 0 && first.WhoAmI == 0 && first.RecordTileX == 5 && copy.RecordTileY == 6 && copy.Goal == 5, true);

            foreach (IUWCritterVariant game in new IUWCritterVariant[] { new UWCritterVariantUw1(), new UWCritterVariantUw2() })
            {
                foreach (int slot in new[] { UWCritterBrain.AnimStanding, UWCritterBrain.AnimWalking, UWCritterBrain.AnimCombatIdle,
                    UWCritterBrain.AnimMissile, UWCritterBrain.AnimDying })
                {
                    first.SpellSlot = 0;
                    first.SetAnimation(game, slot);
                    ExpectInt("record: animation slot " + slot + " comes back (" + game.GetType().Name + ")", first.Animation(game), slot);
                }
            }
        }

        /// <summary>One field on a record of zeros and on one of ones: its bits hold the value, every other bit stays.</summary>
        private void CheckField(string name, int at, int mask, Action<UWNpc> write, int expected)
        {
            foreach (byte fill in new byte[] { 0x00, 0xFF })
            {
                UWNpc npc = new UWNpc(0x43);
                byte[] wanted = new byte[UWNpcRecordCodec.ByteCount];

                Array.Fill(npc.RawNpcBytes, fill);
                Array.Fill(wanted, fill);
                write(npc);

                wanted[at] = (byte)((wanted[at] & ~mask) | expected);

                if (mask > 0xFF)
                    wanted[at + 1] = (byte)((wanted[at + 1] & ~(mask >> 8)) | (expected >> 8));

                byte[] saved = new byte[UWNpcRecordCodec.ByteCount];

                UWNpcRecordCodec.Write(saved, 0, npc);
                Check.Str("record: " + name + " over 0x" + fill.ToString("X2"), BitConverter.ToString(saved), BitConverter.ToString(wanted));
            }
        }

        /// <summary>
        /// A TALK THAT SETS NOTHING LEAVES THE RECORD: every talker of level 1 is greeted and left at once; the write-back
        /// carries the imported values home, so beside the talked-to and the loot bit no bit of the nineteen bytes changes.
        /// </summary>
        private void CheckTalkKeepsRecord(CheckContext context)
        {
            Check.Group("A conversation writes the creature's record");

            UWLevel level = context.Level(0);
            int talks = 0;
            List<string> changed = new List<string>();

            foreach (UWNpc original in ActiveCritters(level))
            {
                if (original.WhoAmI == 0)
                    continue;

                UWNpc npc = (UWNpc)UWObject.Clone(original, level.Masterlist);
                byte[] before = (byte[])npc.RawNpcBytes.Clone();
                UWConversationSession talk = TalkOn(level, context.Data, npc, npc.WhoAmI);

                if (!string.IsNullOrEmpty(talk.Error))
                    continue;

                talk.Abort();
                talks++;

                if (!npc.TalkedTo)
                    changed.Add(npc.WhoAmI + " not talked to");

                before[6] |= 0x30;
                npc.TalkedTo = true;
                npc.LootSpawned = true;

                if (!SameBytes(before, npc.RawNpcBytes, out _))
                    changed.Add(npc.WhoAmI + ": " + BitConverter.ToString(before) + " to " + BitConverter.ToString(npc.RawNpcBytes));
            }

            Check.Bool("talk: talkers greeted on level 1 (" + talks + ")", talks > 5, true);
            Check.Str("talk: nothing but the talked-to and the loot bit changes", string.Join("; ", changed), "");
        }

        /// <summary>Goal 3 beyond eight tiles: the brain asks the host to put the follower four
        /// tiles short of the target (seg007_1798_3E4) and writes nothing itself - the host's one
        /// write (the fake host writes none, so the record stays).</summary>
        private void CheckFollowerJump()
        {
            FakeCritterHost host = new FakeCritterHost { ClockValue = 1000 };
            UWNpc npc = MakeRecord(5, 5, 3, 2);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            npc.ZPos = 24;
            host.PlacePlayer((14 << 3) + 4, (5 << 3) + 4);
            brain.Update(host);

            ExpectBool("follower: jumps to 10/5, four tiles short of the target", host.HasEvent("teleport 10/5"), true);
            ExpectBool("follower: the brain leaves the record to the host",
                npc.RecordTileX == 5 && npc.RecordTileY == 5 && npc.ZPos == 24, true);
        }

        private void CheckHealthInRecord()
        {
            UWNpc npc = MakeRecord(5, 5, 0, 2, -1, -1, 15);
            UWHealth health = new UWHealth(Session);

            health.Initialise(20, 0, 0, 0, 0, 15);
            health.KeepHitPointsIn(npc);

            ExpectInt("store: the health reads byte 8", health.CurrentHealth, 15);

            npc.HitPoints = 7;
            ExpectInt("store: a write to the record is the health's", health.CurrentHealth, 7);

            health.SetCurrentHealth(9);
            ExpectInt("store: the health writes byte 8", npc.RawNpcBytes[0], 9);

            npc.HitPoints = 125;
            ExpectInt("store: a script's 125 stays 125 past the maximum of 20", health.CurrentHealth, 125);

            npc.HitPoints = 0;
            ExpectBool("store: 0 hit points is not destroyed", health.IsDestroyed, false);

            health.MarkDestroyed();
            ExpectBool("store: destroyed once the death is committed", health.IsDestroyed, true);

            UWHealth plain = new UWHealth(Session);

            plain.Initialise(40, 0, 0);
            ExpectBool("no store: a blow to 0 destroys", plain.TakeScaledDamage(45) && plain.IsDestroyed
                && plain.CurrentHealth == 0, true);

            UWHealth marked = new UWHealth(Session);

            marked.Initialise(40, 0, 0);
            marked.MarkDestroyed();
            ExpectBool("no store: marked destroyed is 0 hit points", marked.IsDestroyed && marked.CurrentHealth == 0, true);
        }

        /// <summary>The golem's case: the blow takes the record to 0, his whoami refuses the death,
        /// he lives on at 0 - and is saved so.</summary>
        private void CheckRefusedDeathSaved()
        {
            UWNpc npc = MakeRecord(5, 5, 5, 0, -1, -1, 10);

            npc.WhoAmI = UWSpecialDeaths.MetalGolemWhoami;

            UWHealth health = new UWHealth(Session);

            health.Initialise(20, 0, 0, 0, 0, 10);
            health.KeepHitPointsIn(npc);

            FakeCritterHost host = new FakeCritterHost { Vetoes = true, ClockValue = 1000 };
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            host.PlacePlayer((6 << 3) + 4, 44);
            brain.OnDamaged(host, UWCritterBrain.PlayerIndex, 12);

            ExpectInt("refused death: the record holds 0", npc.HitPoints, 0);
            ExpectBool("refused death: no death started", host.HasEvent("death"), false);
            ExpectBool("refused death: the body lives on at 0", !health.IsDestroyed && health.CurrentHealth == 0, true);

            Session.WorldCapture.CaptureCritter(new UWTileQueries(null, null, Session), npc, health.IsDestroyed, false);
            ExpectInt("refused death: saved with 0, not 1 (B23)", npc.HitPoints, 0);

            // His script sets 125 into the record (the conversation's npc_hp), which the body reads.
            npc.HitPoints = 125;

            Session.WorldCapture.CaptureCritter(new UWTileQueries(null, null, Session), npc, health.IsDestroyed, false);
            ExpectInt("script's 125: saved whole, past the body's maximum of 20", npc.HitPoints, 125);
        }
    }
}

using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The creatures the checks make: a brain on FakeCritterHost with its table row and record,
    /// a walking body for the motion checks, a creature reference for FakeWorld. Every record starts from
    /// zero bytes, its fields set one by one.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A brain on the fake's services, own height and velocities, its goal changes into
        /// the fake's events.</summary>
        private UWCritterBrain MakeBrain(UWNpc npc, UWObjectClassProperties.Critter row, int index,
            FakeCritterHost host)
        {
            UWCritterBrain brain = new UWCritterBrain(npc, Session.Game.Critter, row, index, host, host.OwnObjectHeight,
                host.MissileVelocities);

            brain.GoalChanged += host.OnGoalChanged;

            return brain;
        }

        /// <summary>A creature of a made-up kind with the table values the checks need.</summary>
        private static UWObjectClassProperties.Critter MakeRow(int kind = 3, int vitality = 20, int morale = 5,
            int noise = 8, int sight = 8, int initiative = 15, int restlessness = 5, int travelRange = 3)
        {
            return new UWObjectClassProperties.Critter
            {
                Row = new byte[48],
                Vitality = (byte)vitality,
                Morale = (byte)morale,
                NoiseRange = (byte)noise,
                SightRange = (byte)sight,
                Initiative = (byte)initiative,
                Restlessness = (byte)restlessness,
                TravelRange = (byte)travelRange,
                WanderSpeed = 6,
                MovementSpeed = 8,
                Dexterity = 0,
                GeneralType = (byte)kind,
                Attacks = new[]
                {
                    new UWObjectClassProperties.CritterAttack { ToHit = 10, Damage = 4, Probability = 100 },
                    new UWObjectClassProperties.CritterAttack(),
                    new UWObjectClassProperties.CritterAttack()
                },
                Spell3 = -1
            };
        }

        /// <summary>A creature record at a tile (fine position 4/4, floor 0), with a home post.</summary>
        private UWNpc MakeRecord(int tileX, int tileY, int goal, int attitude,
            int homeX = -1, int homeY = -1, int hitPoints = 20)
        {
            UWNpc npc = new UWNpc(0x43)
            {
                XPos = 4,
                YPos = 4,
                ZPos = 0,
                Heading = 0,
                Quality = (ushort)(homeX < 0 ? tileX : homeX),
                Owner = (ushort)(homeY < 0 ? tileY : homeY)
            };

            npc.RecordTileX = tileX;
            npc.RecordTileY = tileY;
            npc.Goal = goal;
            npc.GTarg = 1;
            npc.Attitude = attitude;
            npc.HitPoints = hitPoints;
            npc.Interval = 4;

            return npc;
        }

        /// <summary>A creature record of a kind at a tile, eighth and height, walking: heading
        /// 0 (+y), interval 4, pitch level, animation 0x2C.</summary>
        private UWNpc MakeCreature(int kind, int tileX, int tileY, int fineX, int fineY,
            int zPos, int heading, int speed)
        {
            UWNpc npc = new UWNpc((ushort)kind);

            npc.TileX = tileX;
            npc.TileY = tileY;
            npc.RecordTileX = tileX;
            npc.RecordTileY = tileY;
            npc.FineX = fineX;
            npc.FineY = fineY;
            npc.ZPos = zPos;
            npc.FineHeading = heading;
            npc.Speed = speed;
            npc.Interval = UWCritterRules.IntervalWalking;
            npc.Pitch = UWCritterRules.FlierPitchLevel;
            npc.SetAnimation(Session.Game.Critter, UWCritterBrain.AnimWalking);
            npc.IsStanding = false;

            return npc;
        }

        /// <summary>A creature for the fake world: its object (id 0x40 + kind), its record at the
        /// record tile, and a body tile of its own.</summary>
        private UWCreatureRef FakeCreature(int kind, int recordX, int recordY, int bodyX, int bodyY,
            bool dead = false, bool spawned = false, bool withRecord = true, bool withObject = true,
            int whoami = 0, int index = 0)
        {
            UWNpc npc = new UWNpc((ushort)(0x40 + kind)) { WhoAmI = (byte)whoami };

            npc.RecordTileX = recordX;
            npc.RecordTileY = recordY;

            if (spawned)
                npc.MarkSpawned();

            return new UWCreatureRef(withObject ? npc : null, withRecord ? npc : null,
                new UWTilePos(bodyX, bodyY), dead, index);
        }
    }
}

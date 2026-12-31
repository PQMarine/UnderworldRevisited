using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S CONVERSATION EFFECTS ON THE TALKER: babl_hack 5's loner bit, set_sequence, transform_creature and
    /// teleport_critter (uw2 conv/BABLHACK.C, event/WORLDEV.C:1775, critter/CRITTIME.C:374). The rules know no game, so they
    /// run on the first level's creatures here, which are put back afterwards.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckUw2TalkerEffects(CheckContext context)
        {
            Check.Group("UW2 conversation effects on the talker: the loner bit, set_sequence, transform, teleport");

            DataImport data = context.Data;
            UWLevel level = context.Level(0);
            List<UWNpc> critters = level != null && level.ActiveMobiles != null ? ActiveCritters(level) : new List<UWNpc>();

            if (critters.Count == 0)
            {
                Check.Fail("talker effects", "no creature on the level");

                return;
            }

            UWNpc npc = critters[0];
            byte[] raw = (byte[])npc.RawNpcBytes.Clone();
            ushort id = npc.ID;
            int who = npc.WhoAmI;

            try
            {
                // The loner bit and the sequence for the first creature with that whoami; none for an unknown whoami.
                npc.AttitudeLocked = false;
                bool loner = Session.ConversationRulesUw2.MakeLoner(level, who);
                bool sequence = Session.ConversationRulesUw2.SetSequence(level, who, 7, 0x0B);
                Check.Str("babl_hack 5 and set_sequence: the loner bit, sequence 7 at frame 11 & 7, nothing for whoami 250",
                    loner + ":" + npc.AttitudeLocked + " " + sequence + ":" + npc.Sequence + "/" + npc.Frame + " "
                    + Session.ConversationRulesUw2.MakeLoner(level, 250), "True:True True:7/3 False");

                // transform_creature: creature 8 (0x48), whoami 27, powerful, terrain 5; the height kept while can_place refuses.
                FakeWorld world = new FakeWorld(_context) { Level = level, CreaturesFit = false };
                int z = npc.ZPos;
                Session.ConversationRulesUw2.TransformCreature(npc, 8, 27, 1, 5, data.GameData.ObjectClassProperties, world);
                Check.Str("transform_talker: id 0x48, whoami 27, powerful, terrain 5, the height kept",
                    "0x" + npc.ID.ToString("X2") + " " + npc.WhoAmI + " " + npc.IsStrong + " " + npc.TileState
                    + " " + (npc.ZPos == z), "0x48 27 True 5 True");

                // -1 keeps each value.
                Session.ConversationRulesUw2.TransformCreature(npc, -1, -1, -1, -1, data.GameData.ObjectClassProperties, world);
                Check.Str("transform_talker: -1 keeps the kind, the whoami, the powerful bit and the terrain",
                    "0x" + npc.ID.ToString("X2") + " " + npc.WhoAmI + " " + npc.IsStrong + " " + npc.TileState, "0x48 27 True 5");

                // teleport_critter: its own tile asks nothing; an open tile 4/4 on the floor, a flier half way to 0x80; a solid
                // tile or no room refuses.
                UWTilePos open = OpenTileNear(level, npc.RecordTileX, npc.RecordTileY);
                UWTilePos solidTile = SolidTileNear(level, npc.RecordTileX, npc.RecordTileY);
                int floor = (level.GetTile(open.X, open.Y).FloorHeight >> 4) << 3;

                world.CreaturesFit = true;
                world.Log.Clear();
                bool own = Session.ConversationRulesUw2.TeleportCritter(world, npc, npc.RecordTileX, npc.RecordTileY, false);
                bool walker = Session.ConversationRulesUw2.TeleportCritter(world, npc, open.X, open.Y, false);
                bool flier = Session.ConversationRulesUw2.TeleportCritter(world, npc, open.X, open.Y, true);
                bool solid = Session.ConversationRulesUw2.TeleportCritter(world, npc, solidTile.X, solidTile.Y, false);
                world.CreaturesFit = false;
                bool noRoom = Session.ConversationRulesUw2.TeleportCritter(world, npc, open.X, open.Y, false);

                string expected = "True True True False False | teleport 72 to " + open.X + "/" + open.Y + " at 4/4 z " + floor
                    + " ; teleport 72 to " + open.X + "/" + open.Y + " at 4/4 z " + ((floor + 0x80) >> 1);
                Check.Str("teleport_talker: its own tile, an open tile on the floor, a flier half way up, a solid tile, no room",
                    own + " " + walker + " " + flier + " " + solid + " " + noRoom + " | " + string.Join(" ; ", world.Log), expected);
            }
            finally
            {
                System.Array.Copy(raw, npc.RawNpcBytes, raw.Length);
                npc.ID = id;
            }
        }

        /// <summary>The nearest open tile to a spot that is not the spot itself.</summary>
        private static UWTilePos OpenTileNear(UWLevel level, int x, int y)
        {
            return TileNear(level, x, y, UWTile.TileTypeEnum.open);
        }

        private static UWTilePos SolidTileNear(UWLevel level, int x, int y)
        {
            return TileNear(level, x, y, UWTile.TileTypeEnum.solid);
        }

        private static UWTilePos TileNear(UWLevel level, int x, int y, UWTile.TileTypeEnum type)
        {
            for (int range = 1; range < 64; range++)
                for (int tileY = y - range; tileY <= y + range; tileY++)
                    for (int tileX = x - range; tileX <= x + range; tileX++)
                    {
                        UWTile tile = tileX > 0 && tileY > 0 && tileX < 63 && tileY < 63 ? level.GetTile(tileX, tileY) : null;

                        if (tile != null && tile.TileType == type && (tileX != x || tileY != y))
                            return new UWTilePos(tileX, tileY);
                    }

            return new UWTilePos(x, y);
        }
    }
}

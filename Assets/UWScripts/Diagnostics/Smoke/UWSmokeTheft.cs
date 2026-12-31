using System.Collections;
using System.Collections.Generic;
using UnderworldRevisited.World;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// A THEFT and who saw it.
    /// </summary>
    internal sealed class UWSmokeTheft : UWSmokeStep
    {
        public UWSmokeTheft(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// A THEFT SEEN: a thing in the world that can have an owner, owned for the step by the race of a creature that sees
        /// its spot (not hostile, its attitude not locked), reported as grabbed through the game's own entry
        /// (UWTheftRules.ThingGrabbed, as the pickup does): the witness loses one step of goodwill and the owner is cleared
        /// (the race is within both games' limits, 0x1B and 0x1D). The second game also its player_did_bad: a creature that
        /// sees the player's spot, angered by its race as the owner. Everything is set back afterwards (the owner, every
        /// creature's attitude), so the steps after it meet the level as it was.
        /// </summary>
        internal IEnumerator Theft()
        {
            UWDataImport.DataImport data = Scene.Data;

            if (data == null || data.GameData.CommonObjectProperties == null || data.GameData.ObjectClassProperties == null)
            {
                Skip("theft", "no world");
                yield break;
            }

            UWObject obj = null;
            UWCritter witness = null;
            int race = 0;

            foreach (UWEntityInfo entity in Scene.LevelPicture.GetWorldEntities())
            {
                UWObject item = entity != null ? entity.ObjectData : null;

                if (item == null || !entity.CanBePickedUp
                    || !data.GameData.CommonObjectProperties.TryGet(item.ID, out UWCommonObjectProperties.Entry entry) || !entry.CanHaveOwner)
                    continue;

                witness = TheftWitness(data, (item.TileX << 3) + item.XPos, (item.TileY << 3) + item.YPos,
                    UWCritterRules.GetTheftSightZ(item.ZPos, entry.Height), out race);

                if (witness != null)
                {
                    obj = item;
                    break;
                }
            }

            if (obj == null)
            {
                Skip("theft", "no ownable thing that a creature sees");
                yield break;
            }

            Dictionary<UWCritter, int> attitudes = Attitudes();
            int ownerBefore = obj.Owner;
            int witnessBefore = witness.Actor.Attitude;

            obj.Owner = (ushort)race;
            Scene.Session.TheftRules.ThingGrabbed(obj, Scene.Session.Presentation.AddMessage);
            yield return null;

            int witnessAfter = witness.Actor.Attitude;
            int ownerAfter = obj.Owner;
            int lowered = Lowered(attitudes);

            obj.Owner = (ushort)ownerBefore;
            SetAttitudes(attitudes);

            string theft = "id 0x" + obj.ID.ToString("X") + " at " + obj.TileX + "/" + obj.TileY + " owned by race " + race
                + ", seen by a creature at " + witness.Npc.RecordTileX + "/" + witness.Npc.RecordTileY + ": its attitude " + witnessBefore + " to "
                + witnessAfter + ", " + lowered + " angered, the owner afterwards " + ownerAfter;

            if (witnessAfter != witnessBefore - 1 || ownerAfter != 0)
            {
                Fail("theft", theft);
                yield break;
            }

            if (!IsUw2)
            {
                Ok("theft", theft);
                yield break;
            }

            // player_did_bad: the player is the stolen thing, seen at his spot.
            UWSpot player = Scene.World != null ? Scene.Session.World.LevelWorld.Player.FloorSpot : UWSpot.Nowhere;
            UWCommonObjectProperties.Entry adventurer;
            int playerHeight = data.GameData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out adventurer) ? adventurer.Height : 0;
            int playerRace = 0;
            UWCritter seesPlayer = player.IsOnMap
                ? TheftWitness(data, player.EighthsX, player.EighthsY, UWCritterRules.GetTheftSightZ(player.ZPos, playerHeight), out playerRace)
                : null;

            if (seesPlayer == null)
            {
                Ok("theft", theft + "; player_did_bad not tried, no creature sees the player");
                yield break;
            }

            attitudes = Attitudes();
            witnessBefore = seesPlayer.Actor.Attitude;
            Scene.Session.TheftRules.PlayerDidBad(playerRace, Scene.Scroll.AddMessage);
            yield return null;
            witnessAfter = seesPlayer.Actor.Attitude;
            lowered = Lowered(attitudes);
            SetAttitudes(attitudes);

            string bad = "; player_did_bad by race " + playerRace + ": a creature at " + seesPlayer.Npc.RecordTileX + "/" + seesPlayer.Npc.RecordTileY
                + " from " + witnessBefore + " to " + witnessAfter + ", " + lowered + " angered";

            if (witnessAfter == witnessBefore - 1)
                Ok("theft", theft + bad);
            else
                Fail("theft", theft + bad);
        }

        /// <summary>A creature that would mind a theft of its race at the spot and sees it: alive, not hostile, its attitude not
        /// locked, a race an owner can name (not the first game's knights, who forgive the player one of theirs).</summary>
        private UWCritter TheftWitness(UWDataImport.DataImport data, int x8, int y8, int z, out int race)
        {
            race = 0;

            foreach (UWCritter critter in Scene.World.Critters)
            {
                UWCreatureActor actor = critter != null ? critter.Actor : null;
                UWEntityInfo info = critter != null ? critter.GetComponent<UWEntityInfo>() : null;

                if (actor == null || actor.IsDead || actor.IsAttitudeLocked || actor.Attitude == 0 || info == null || info.ObjectData == null
                    || !data.GameData.ObjectClassProperties.TryGetCritter(info.ObjectData.ID, out UWObjectClassProperties.Critter kind))
                    continue;

                int witnessRace = kind.GenericNameIndex;

                if (witnessRace <= 0 || witnessRace > UWCritterRules.TheftOwnerRaceMask || (!IsUw2 && witnessRace == UWCritterRules.TheftKnightOwner)
                    || !actor.CanSeeTheftAt(x8, y8, z))
                    continue;

                race = witnessRace;

                return critter;
            }

            return null;
        }

        private Dictionary<UWCritter, int> Attitudes()
        {
            Dictionary<UWCritter, int> attitudes = new Dictionary<UWCritter, int>();

            foreach (UWCritter critter in Scene.World.Critters)
                if (critter != null && critter.Actor != null && critter.Npc != null)
                    attitudes[critter] = critter.Npc.Attitude;

            return attitudes;
        }

        private static int Lowered(Dictionary<UWCritter, int> before)
        {
            int lowered = 0;

            foreach (KeyValuePair<UWCritter, int> pair in before)
                if (pair.Key != null && pair.Key.Npc != null && pair.Key.Npc.Attitude < pair.Value)
                    lowered++;

            return lowered;
        }

        private static void SetAttitudes(Dictionary<UWCritter, int> attitudes)
        {
            foreach (KeyValuePair<UWCritter, int> pair in attitudes)
                if (pair.Key != null && pair.Key.Npc != null && pair.Key.Npc.Attitude != pair.Value)
                    pair.Key.Npc.Attitude = pair.Value;
        }
    }
}

using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The motion world of a REAL level (the motor plan's test bench, M0, 2026-10-27): the tiles,
    /// the objects lying in them and the creatures standing in them, as the game's motion host
    /// (UWMotionHost) hands them to the core - the type, the floor nibble and the floor's terrain
    /// class of a tile; the lying things by their master-list index; a creature by its own record's
    /// place. Nothing moves but the mover under test: the creatures stand, a pushed object stays,
    /// a move trigger is only written down (Triggers), so a run can be compared with another.
    ///
    /// THE OBJECT MOTION'S HOST TOO (cleanup plan 2, phase D step W0, 2026-12-01): a flight on the real level asks
    /// it what the game's UWMotionHost answers - here every call is only written down in Log (a hit, a push, a
    /// sound, the damage, the splash, the detonation, the removal, the rest) and changes nothing, so the golden
    /// flight trace pins the core's motion alone. The game's answers (a hit that lands, a thing knocked loose) join it
    /// when phase D brings them into the core.
    /// </summary>
    public sealed class LevelMotionWorld : IUWMotionWorld, IUWMobileObjectHost
    {
            public IUWModernMotor CreateModernMotor(UWCommonObjectProperties pOProperties) => new UWCharacterMotor(this, pOProperties);

        private readonly UWLevel mOLevel;

        private readonly UWTerrain mOTerrain;

        private readonly Dictionary<UWObject, int> mOIndex = new Dictionary<UWObject, int>();

        private UWOriginalRandom mORandom;

        /// <summary>The move triggers met since the last Reset, by master-list index, in order.</summary>
        public readonly List<int> Triggers = new List<int>();

        /// <summary>Called on every report of a move trigger (not only the first), by master-list index - a check that
        /// plays the trap's effect and the host's pacer.</summary>
        public System.Action<int> OnTrigger;

        public LevelMotionWorld(UWLevel pOLevel, UWTerrain pOTerrain, int piSeed)
        {
            mOLevel = pOLevel;
            mOTerrain = pOTerrain;
            mORandom = new UWOriginalRandom(piSeed);

            List<UWObject> lOMaster = pOLevel != null ? pOLevel.Masterlist : null;

            if (lOMaster == null)
                return;

            for (int liAt = 0; liAt < lOMaster.Count; liAt++)
            {
                if (lOMaster[liAt] != null && !mOIndex.ContainsKey(lOMaster[liAt]))
                    mOIndex[lOMaster[liAt]] = liAt;
            }
        }

        public UWLevel Level => mOLevel;

        /// <summary>A master-list index whose body the tiles no longer report - a lying thing knocked loose, which the
        /// game takes out of its tile first (UWMotionHost.PushObject); -1 for none.</summary>
        public int HiddenIndex = -1;

        /// <summary>The master-list index of a lying object, -1 when it has none.</summary>
        public int IndexOf(UWObject pOObject)
        {
            int liIndex;

            return pOObject != null && mOIndex.TryGetValue(pOObject, out liIndex) ? liIndex : -1;
        }

        /// <summary>A new run: the trigger list emptied, the generator seeded anew.</summary>
        public void Reset(int piSeed)
        {
            Triggers.Clear();
            mORandom = new UWOriginalRandom(piSeed);
        }

        public bool TryGetTile(int piTileX, int piTileY, out int piType, out int piFloorNibble, out int piTerrain)
        {
            piType = 0;
            piFloorNibble = 0;
            piTerrain = 0;

            UWTile lOTile = mOLevel != null ? mOLevel.GetTile(piTileX, piTileY) : null;

            if (lOTile == null)
                return false;

            piType = (int)lOTile.TileType & 0xF;
            piFloorNibble = (lOTile.FloorHeight >> 4) & 0xF;

            // As the game's host (UWSessionMotion.TryGetTile): the second game's floor class itself, ice as 3.
            if (mOTerrain != null && mOTerrain.Uw2 != null)
                piTerrain = mOTerrain.Uw2.Class(lOTile.TextureFloor);
            else if (mOTerrain != null)
                piTerrain = ((int)mOTerrain.GetFloorTerrain(lOTile.TextureFloor) & 0xFF) >> 4;

            return true;
        }

        public void GetBodiesInTile(int piTileX, int piTileY, List<UWMotionBody> pOInto)
        {
            UWTile lOTile = mOLevel != null ? mOLevel.GetTile(piTileX, piTileY) : null;

            if (lOTile == null || lOTile.ObjectsInTile == null)
                return;

            foreach (UWObject lOObject in lOTile.ObjectsInTile)
            {
                if (lOObject == null)
                    continue;

                int liIndex;

                if (!mOIndex.TryGetValue(lOObject, out liIndex))
                    liIndex = 0;

                if (HiddenIndex >= 0 && liIndex == HiddenIndex)
                    continue;

                bool lbCreature = lOObject is UWNpc;

                pOInto.Add(new UWMotionBody
                {
                    Index = liIndex,
                    ItemId = lOObject.ID,
                    XPos = lOObject.XPos,
                    YPos = lOObject.YPos,
                    ZPos = lOObject.ZPos,
                    IsMobile = lbCreature,
                    IsCreature = lbCreature,
                    Direction = lOObject.Heading & 7
                });
            }
        }

        public int Random()
        {
            return mORandom.Next();
        }

        public UWGameSession Session => UWGameSession.Current;

        public void UseOnMover(int piOtherIndex, int piMoverIndex, int piHitTileX, int piHitTileY)
        {
        }

        public int TriggerMove(int piMoverIndex, int piOtherIndex, int piHitTileX, int piHitTileY)
        {
            List<UWObject> lOMaster = mOLevel != null ? mOLevel.Masterlist : null;
            UWObject lOTrigger = lOMaster != null && piOtherIndex > 0 && piOtherIndex < lOMaster.Count ? lOMaster[piOtherIndex] : null;

            if (lOTrigger != null && lOTrigger.ID == UWObjectMechanics.MoveTriggerId && !Triggers.Contains(piOtherIndex))
                Triggers.Add(piOtherIndex);

            if (lOTrigger != null && lOTrigger.ID == UWObjectMechanics.MoveTriggerId && OnTrigger != null)
                OnTrigger(piOtherIndex);

            return 2;
        }

        public bool MissileHits(int piMoverIndex, int piOtherIndex, int piMoverTileX, int piMoverTileY)
        {
            Log.Add("hit " + piMoverIndex + " on " + piOtherIndex);

            return false;
        }

        public void PushObject(int piOtherIndex, int piHeading, int piSpeed, int piVz, int piHitTileX, int piHitTileY)
        {
            Log.Add("push " + piOtherIndex + " heading " + piHeading + " speed " + piSpeed + " vz " + piVz);
        }

        public void PlaySoundAt(int piSound, int piX8, int piY8, int piVolume)
        {
            Log.Add("sound " + piSound + " at " + piX8 + "/" + piY8 + " volume " + piVolume);
        }

        // ------------------------------------------------- IUWMobileObjectHost (written down only)

        /// <summary>What the motion asked of the host since the last ClearLog, in order.</summary>
        public readonly List<string> Log = new List<string>();

        /// <summary>The flight came to rest (PlaceAtRest) or left the world (Remove) since the last ClearLog.</summary>
        public bool Rested;

        public bool Removed;

        /// <summary>The dungeon level the host reports (1-based).</summary>
        public int Dungeon = 1;

        /// <summary>The clock phase the host reports; a check keeps it at its clock's.</summary>
        public int Phase;

        public void ClearLog()
        {
            Log.Clear();
            Rested = false;
            Removed = false;
        }

        public int DungeonLevel => Dungeon;

        public int ClockPhase => Phase;

        public void MoveToTile(UWMobileRecord pORecord, int piOldTileX, int piOldTileY, int piNewTileX, int piNewTileY)
        {
            Log.Add("tile " + piNewTileX + "/" + piNewTileY);
        }

        public bool DamageSelf(UWMobileRecord pORecord, int piDamage, int piType)
        {
            Log.Add("damage " + piDamage + " type " + piType);

            return false;
        }

        public void PlaySoundAtObject(int piSound, UWMobileRecord pORecord, int piVolume)
        {
            Log.Add("sound " + piSound + " volume " + piVolume);
        }

        public void Splash(UWMobileRecord pORecord)
        {
            Log.Add("splash");
        }

        public bool TalismanBurns(UWMobileRecord pORecord, int piTileX, int piTileY)
        {
            return false;
        }

        public void OnDemoted(UWMobileRecord pORecord)
        {
            Log.Add("demoted");
        }

        public int Detonate(UWMobileRecord pORecord, int piTileX, int piTileY, int piOwner)
        {
            Log.Add("detonate at " + piTileX + "/" + piTileY + " owner " + piOwner);

            return 0;
        }

        public void Remove(UWMobileRecord pORecord)
        {
            Removed = true;
            Log.Add("removed");
        }

        public void PlaceAtRest(UWMobileRecord pORecord, int piOctant, int piQuality)
        {
            Rested = true;
            Log.Add("rest " + pORecord.TileX + "/" + pORecord.TileY + " eighth " + pORecord.XPos + "/" + pORecord.YPos + " z" + pORecord.ZPos
                + " octant " + piOctant + " quality " + piQuality);
        }

        public void ShowEffectAtObject(int piEffectObjectId, UWMobileRecord pORecord, int piFrames)
        {
            Log.Add("effect " + piEffectObjectId + " frames " + piFrames);
        }

        public bool TryGetSourceSpot(int piIndex, out int piX8, out int piY8, out int piZ)
        {
            piX8 = 0;
            piY8 = 0;
            piZ = 0;

            return false;
        }
    }
}

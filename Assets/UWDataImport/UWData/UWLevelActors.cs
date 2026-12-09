using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE CREATURES IN THE GAME, THE CORE'S LIST (cleanup plan 2, phase D step W2, 2026-12-01): every creature actor
	/// that takes part in the world, in the order the creatures' tick walks them, and by master-list index - the list the
	/// scene kept as UWCritter.Active and UWCritter.AtIndex until then (static fields of a MonoBehaviour).
	///
	/// THE ORDER IS TODAY'S (decision D7): an actor joins at the end when its view comes into the world (enabled with its
	/// actor made), leaves when the view goes (disabled or destroyed), and joins at the end again when it comes back - the
	/// spawn order, as the scene's list had it. The creatures' tick walks the level's ActiveMobiles order since phase E step
	/// E4b-2 (D7 decided anew) and this list only for a creature without a place there; other readers still walk this
	/// order. The index table keeps the
	/// newest actor of an index: when a slot is taken again while its former creature is still being destroyed, the new one
	/// answers, and the former's leaving does not take the new one out (UWCritter.AtIndex's rule, cleanup step 4.8).
	///
	/// One list per session (UWSessionWorld.Actors), as the scene's statics were one per program run; who joins keeps the
	/// list it joined, so a leaving actor finds it after the session changed.
	/// </summary>
	public sealed class UWLevelActors
	{
		/// <summary>The player's master-list index - never a creature of this list.</summary>
		public const int PlayerIndex = 1;

		private readonly List<UWCreatureActor> mOActive = new List<UWCreatureActor>();

		/// <summary>The same actors for the walk's question (IsInWorld), without a search of the list.</summary>
		private readonly HashSet<UWCreatureActor> mOInWorld = new HashSet<UWCreatureActor>();

		private readonly Dictionary<int, UWCreatureActor> mOByIndex = new Dictionary<int, UWCreatureActor>();

		/// <summary>The creatures in the world, in the tick's order.</summary>
		public IReadOnlyList<UWCreatureActor> Active => mOActive;

		/// <summary>How many there are.</summary>
		public int Count => mOActive.Count;

		/// <summary>Is this actor in the list?</summary>
		public bool Contains(UWCreatureActor pOActor)
		{
			return pOActor != null && mOInWorld.Contains(pOActor);
		}

		/// <summary>Still in the world (the creatures' walk asks it of its copy: a creature may leave in an earlier one's
		/// update; phase E step E4-4).</summary>
		public bool IsInWorld(UWCreatureActor pOActor)
		{
			return pOActor != null && mOInWorld.Contains(pOActor);
		}

		/// <summary>The actor comes into the world: at the end of the list (once), and the newest of its index.</summary>
		public void Join(UWCreatureActor pOActor)
		{
			if (pOActor == null)
				return;

			if (mOInWorld.Add(pOActor))
				mOActive.Add(pOActor);

			if (pOActor.Index > PlayerIndex)
				mOByIndex[pOActor.Index] = pOActor;
		}

		/// <summary>The actor leaves the world: out of the list, and out of the index table only while it is that index's.</summary>
		public void Leave(UWCreatureActor pOActor)
		{
			if (pOActor == null)
				return;

			if (mOInWorld.Remove(pOActor))
				mOActive.Remove(pOActor);

			UWCreatureActor lOAtIndex;

			if (pOActor.Index > PlayerIndex && mOByIndex.TryGetValue(pOActor.Index, out lOAtIndex) && lOAtIndex == pOActor)
				mOByIndex.Remove(pOActor.Index);
		}

		/// <summary>
		/// The creatures in the area that pass the filter (UWCreatureSearch.Matches on each one's SearchRef), in the list's
		/// order, into pOInto (cleared first); how many. IUWWorld.FindCreatures (phase D step W3; the scene's walk until then).
		/// </summary>
		public int FindCreatures(UWTileArea pOArea, UWCreatureFilter peFilter, List<UWCreatureRef> pOInto)
		{
			pOInto.Clear();

			for (int liAt = 0; liAt < mOActive.Count; liAt++)
			{
				UWCreatureRef lOCreature = mOActive[liAt].SearchRef;

				if (UWCreatureSearch.Matches(lOCreature, pOArea, peFilter))
					pOInto.Add(lOCreature);
			}

			return pOInto.Count;
		}

		/// <summary>The actors in the area that pass the filter, in the list's order, into pOInto (cleared first) - for the
		/// hosts that act on the creature itself; a snapshot, so a caller may remove one while it walks the result.</summary>
		public int FindActors(UWTileArea pOArea, UWCreatureFilter peFilter, List<UWCreatureActor> pOInto)
		{
			pOInto.Clear();

			for (int liAt = 0; liAt < mOActive.Count; liAt++)
				if (UWCreatureSearch.Matches(mOActive[liAt].SearchRef, pOArea, peFilter))
					pOInto.Add(mOActive[liAt]);

			return pOInto.Count;
		}

		/// <summary>The actor in the world whose object this is, or null (an object that is no creature in the world): the first
		/// in the list's order. ICreatureWorld.ActorOf (phase D step W3; the object's entity and its component until then).</summary>
		public UWCreatureActor ActorOf(UWObject pOObject)
		{
			if (pOObject == null)
				return null;

			for (int liAt = 0; liAt < mOActive.Count; liAt++)
				if (mOActive[liAt].HasOwnData && mOActive[liAt].Npc == pOObject)
					return mOActive[liAt];

			return null;
		}

		// ------------------------------------------------- Made from the level data (phase D step W4)

		private readonly Dictionary<UWObject, UWCreatureActor> mOPrepared = new Dictionary<UWObject, UWCreatureActor>();

		/// <summary>
		/// THE LEVEL BUILD MAKES THE ACTORS (cleanup plan 2, phase D step W4b, 2026-12-01): every creature of the level that gets
		/// a body and a brain (UWCreatureMaking.TryGetRow) in the build's order - the tiles row by row, the solid ones left out,
		/// each tile's list in order - made before the pictures, waiting for its view (TakePrepared). They join the list when the
		/// view comes into the world, as before (decision D7), and one whose picture the build leaves out never joins
		/// (DiscardPrepared, decision D8). A creature whose making fails is not prepared; the view's side makes it again, as it
		/// did. Returns how many were made.
		/// </summary>
		public int PrepareFrom(UWLevel pOLevel, UWObjectClassProperties pOClasses, UWCommonObjectProperties pOCommon, UWGame peGame,
			ICreatureWorld pIWorld, ICritterServices pIServices)
		{
			mOPrepared.Clear();

			if (pOLevel == null)
				return 0;

			for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
			{
				for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
				{
					UWTile lOTile = pOLevel.GetTile(liX, liY);

					if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid || lOTile.ObjectsInTile == null)
						continue;

					foreach (UWObject lOObject in lOTile.ObjectsInTile)
					{
						if (lOObject == null || !UWObjectIds.IsCreature(lOObject.ID) || mOPrepared.ContainsKey(lOObject)
							|| !UWCreatureMaking.TryGetRow(pOClasses, lOObject.ID, out UWObjectClassProperties.Critter lORow))
							continue;

						try
						{
							mOPrepared[lOObject] = UWCreatureMaking.Make(lOObject.ID, lOObject as UWNpc, lORow, pOCommon, peGame, pIWorld,
								pIServices);
						}
						catch (Exception)
						{
							// Left to the view's side, which made it under its own guard (the second game's spawner).
						}
					}
				}
			}

			return mOPrepared.Count;
		}

		/// <summary>The actor the level build made for this object, taken out of the waiting ones; null when none waits.</summary>
		public UWCreatureActor TakePrepared(UWObject pOObject)
		{
			if (pOObject == null || !mOPrepared.TryGetValue(pOObject, out UWCreatureActor lOActor))
				return null;

			mOPrepared.Remove(pOObject);

			return lOActor;
		}

		/// <summary>The made actors no view took (their pictures left out by the build, decision D8): dropped. How many.</summary>
		public int DiscardPrepared()
		{
			int liCount = mOPrepared.Count;

			mOPrepared.Clear();

			return liCount;
		}

		/// <summary>The actor in the world with this master-list index, or null (0 and the player's 1 included).</summary>
		public UWCreatureActor AtIndex(int piIndex)
		{
			UWCreatureActor lOActor;

			return piIndex > PlayerIndex && mOByIndex.TryGetValue(piIndex, out lOActor) ? lOActor : null;
		}
	}
}

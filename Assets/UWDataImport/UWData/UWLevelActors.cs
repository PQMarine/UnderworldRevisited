using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE CREATURES IN THE GAME, THE CORE'S LIST (cleanup plan 2, phase D step W2, 2026-12-01): every creature actor
	/// that takes part in the world, in the order the creatures' tick walks them, and by master-list index - the list the
	/// scene kept as UWCritter.Active and UWCritter.AtIndex until then (static fields of a MonoBehaviour).
	///
	/// THE ORDER IS THE DATA'S (decision D7; phase G step G-f1a, 2026-12-18): the level build joins every creature in the
	/// build's walk (BuildFrom), a creature placed later joins at the end (Arrive), and an actor leaves when its death is
	/// complete, its object leaves the lists or the level goes - never with its picture (a hidden creature stays, decision
	/// D138). Until G-f1a an actor joined when its view came into the world, left when the view went (disabled or destroyed)
	/// and joined at the end again when it came back. The creatures' tick walks the level's ActiveMobiles order since phase E step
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

			pOActor.Joined = this;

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

			if (pOActor.Joined == this)
				pOActor.Joined = null;

			if (pOActor.HasOwnData && mOOfObject.TryGetValue(pOActor.Npc, out UWCreatureActor lOOfObject) && lOOfObject == pOActor)
				mOOfObject.Remove(pOActor.Npc);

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

		// ------------------------------------------------- Made from the level data (phase D step W4, phase G step G-f1a)

		/// <summary>The actor made from each creature object of the level in the list (the views find theirs here).</summary>
		private readonly Dictionary<UWObject, UWCreatureActor> mOOfObject = new Dictionary<UWObject, UWCreatureActor>();

		private UWObjectClassProperties mOClasses;
		private UWCommonObjectProperties mOCommon;
		private UWGame meGame;
		private ICreatureWorld mIWorld;
		private ICritterServices mIServices;

		/// <summary>
		/// THE LEVEL BUILD MAKES THE ACTORS AND THEY JOIN (cleanup plan 2, phase G step G-f1a, 2026-12-18): the list is emptied
		/// and every creature of the level that gets a body and a brain (UWCreatureMaking.TryGetRow) is made and joins, in the
		/// build's order - the tiles row by row, the solid ones left out, each tile's list in order (the order the spawner drew
		/// them and the views joined until then, decision D7). Before any picture, and whether a picture comes or not: a
		/// creature without one keeps the core's view (UWCreatureNoView). Until G-f1a they waited for their view
		/// (TakePrepared), joined when it came into the world, left when it went (a hidden one too) and were dropped when
		/// the build drew none (DiscardPrepared, decision D8). A creature whose making fails is left out (the view's side makes
		/// it, JoinMade). The making's world and services are kept for the creatures placed later (Arrive). Returns how many
		/// joined.
		/// </summary>
		public int BuildFrom(UWLevel pOLevel, UWObjectClassProperties pOClasses, UWCommonObjectProperties pOCommon, UWGame peGame,
			ICreatureWorld pIWorld, ICritterServices pIServices)
		{
			Clear();

			mOClasses = pOClasses;
			mOCommon = pOCommon;
			meGame = peGame;
			mIWorld = pIWorld;
			mIServices = pIServices;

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
						Arrive(lOObject);
				}
			}

			return mOActive.Count;
		}

		/// <summary>
		/// A creature object came into the level (the build, UWWorldEdit's placing - a creation trap, a summoning): its actor
		/// is made and joins at the end of the list, before its picture (UWWorldEdit.ObjectPlaced). Null for an object that is
		/// no creature with a table row, one that has its actor already, or one whose making fails.
		/// </summary>
		public UWCreatureActor Arrive(UWObject pOObject)
		{
			if (pOObject == null || !UWObjectIds.IsCreature(pOObject.ID) || mOOfObject.ContainsKey(pOObject)
				|| !UWCreatureMaking.TryGetRow(mOClasses, pOObject.ID, out UWObjectClassProperties.Critter lORow))
				return null;

			UWCreatureActor lOActor;

			try
			{
				lOActor = UWCreatureMaking.Make(pOObject.ID, pOObject as UWNpc, lORow, mOCommon, meGame, mIWorld, mIServices);
			}
			catch (Exception)
			{
				// Left to the view's side, which makes it under its own guard (the second game's spawner) and joins it (JoinMade).
				return null;
			}

			JoinMade(pOObject, lOActor);

			return lOActor;
		}

		/// <summary>An actor made for this object outside the list (the view's side, when the core's making failed) joins.</summary>
		public void JoinMade(UWObject pOObject, UWCreatureActor pOActor)
		{
			if (pOObject == null || pOActor == null)
				return;

			mOOfObject[pOObject] = pOActor;
			Join(pOActor);
		}

		/// <summary>The actor made for this creature object and still in the list - the one its picture shows; null when none.</summary>
		public UWCreatureActor MadeFor(UWObject pOObject)
		{
			return pOObject != null && mOOfObject.TryGetValue(pOObject, out UWCreatureActor lOActor) ? lOActor : null;
		}

		/// <summary>The creature object left the level's lists (UWWorldEdit.Remove): its actor leaves.</summary>
		public void LeaveObject(UWObject pOObject)
		{
			Leave(MadeFor(pOObject));
		}

		/// <summary>Every actor leaves (every object wiped, Armageddon; a new level built).</summary>
		public void Clear()
		{
			foreach (UWCreatureActor lOActor in mOActive)
				if (lOActor.Joined == this)
					lOActor.Joined = null;

			mOActive.Clear();
			mOInWorld.Clear();
			mOByIndex.Clear();
			mOOfObject.Clear();
		}

		/// <summary>The actor in the world with this master-list index, or null (0 and the player's 1 included).</summary>
		public UWCreatureActor AtIndex(int piIndex)
		{
			UWCreatureActor lOActor;

			return piIndex > PlayerIndex && mOByIndex.TryGetValue(piIndex, out lOActor) ? lOActor : null;
		}
	}
}

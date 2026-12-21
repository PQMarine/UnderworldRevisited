using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// A CREATURE WITHOUT A PICTURE (cleanup plan 2, phase G step G-f1b, 2026-12-18): the core's own view of an actor that
	/// no picture shows - before its picture comes, after it went, or never (a level built without Unity, a creature the
	/// build drew none for). It decides nothing and shows nothing: the creature is found by its record (Ref), a blow lands
	/// on the actor's body (DamageTarget), a committed death marks that body, and the end of a death leaves the remains by
	/// the core's rule (UWCreatureRemains.Leave, what UWCritterRemains does with a picture). The pictures' members (the
	/// body's glide, the animation, the sounds, the effects, the trace) do nothing.
	///
	/// WHY: UWCreatureActor asked its view 21 times without a test; a creature could not exist without a UWCritter, so
	/// the level build dropped those it drew no picture for, and a hidden one left the world with its picture (D138).
	/// </summary>
	public sealed class UWCreatureNoView : ICreatureView
	{
		private readonly UWCreatureActor mOActor;

		public UWCreatureNoView(UWCreatureActor pOActor)
		{
			mOActor = pOActor;
		}

		/// <summary>The actor's body by its index (UWWorld.TargetOf with the creature's own body).</summary>
		public UWDamageTarget DamageTarget => UWDamageTarget.Creature(mOActor.Index, mOActor.Body);

		/// <summary>The creature as the record has it: its object, record, the record's tile, dead or not, index.</summary>
		public UWCreatureRef Ref => new UWCreatureRef(mOActor.Npc, mOActor.Record,
			new UWTilePos(mOActor.Record.TileX, mOActor.Record.TileY), mOActor.IsDead, mOActor.Index);

		/// <summary>The actor's own body counts as destroyed (what the view's UWDamageable does).</summary>
		public void MarkDestroyed()
		{
			if (mOActor.Health != null && !mOActor.Health.IsDestroyed)
				mOActor.Health.MarkDestroyed();
		}

		/// <summary>The remains by the core's rule, at the record's spot (UWCreatureRemains.Leave) - for a creature with its
		/// own data in the level built (UWSessionWorld.Placement).</summary>
		public void CompleteDeath()
		{
			UWSessionWorld lOWorld = UWGameSession.Current != null ? UWGameSession.Current.World : null;
			UWWorldPlacement lOPlacement = lOWorld != null && lOWorld.IsLevelBuilt ? lOWorld.Placement : null;

			if (lOPlacement == null || !mOActor.HasOwnData)
				return;

			UWCreatureRemains.Leave(lOPlacement, lOPlacement.Edit.Queries.Data, mOActor.Npc, mOActor.Record,
				mOActor.HasStats ? mOActor.Stats : (UWObjectClassProperties.Critter?)null, lOWorld.Unseen);
		}

		public void PlaceBody(int piInterval)
		{
		}

		public void SetBodyNow()
		{
		}

		public void FollowFloor(int piOldZPos, int piNewZPos)
		{
		}

		public void ShowMotion(UWCritterBrain.Motion pOMotion)
		{
		}

		public void PlaySound(int piSound)
		{
		}

		public void PlayMissSound()
		{
		}

		public void PlayStruckSound(in UWAttackOutcome pOOutcome)
		{
		}

		public void ShowHitEffect(int piPart, int piDamage, int piMissileZ)
		{
		}

		public void ShowDrowning()
		{
		}

		public void Trace(string psFormat, params object[] pOArguments)
		{
		}

		public void Event(string psFormat, params object[] pOArguments)
		{
		}
	}
}

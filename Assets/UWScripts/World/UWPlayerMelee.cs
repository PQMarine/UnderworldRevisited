using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PLAYER'S BLOW AT ITS HIT FRAME - THE SHOW. The rules are the
    /// core's (UWPlayerStrikeRules: the probe and the target by the level data, the hit, the wear, Altara's dagger, a result
    /// for the show). Here the result is shown: the miss sound, the wall's spark, the blocked and the hit sound at the struck
    /// body, blood or flash at the original's height (hitz), the second splat of a bleeding critical, the eyes. The special
    /// weapon's power is the core's (UWWeaponPowersUw2). The pictures are UWHitFeedback's; what the release kept (charge, kind, ninth) is UWPlayerAttackState's.
    /// Both games strike here (UWAttackPort).
    /// </summary>
    public sealed class UWPlayerMelee
    {
        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        private readonly UWHitFeedback _feedback;

        public UWPlayerMelee(UWGameSession session, UWSceneObjects scene, UWHitFeedback feedback)
        {
            _session = session;
            _scene = scene;
            _feedback = feedback;
        }

        /// <summary>The blow at its hit frame: the session's attack decides (UWSessionAttack, UWPlayerStrikeRules.Strike), this
        /// shows it.</summary>
        public void Show(UWStrikeResult result)
        {
            Log(result);
            ShowFeedback(result);
        }

        private void Log(UWStrikeResult result)
        {
            if (_scene.Tuning == null || !_scene.Tuning.LogAttacks)
                return;

            UWStrikeProbe probe = result.Probe;

            Debug.Log(string.Format("[Attack] probe at eighths {0}/{1}, z {2}, radius {3}, height {4}: {5}, target {6}, check {7}, damage {8} ({9} before armour).",
                probe.At.X, probe.At.Y, probe.BottomZ, probe.Radius + 1, probe.HeightZ, result.Kind,
                result.Target != null ? result.Target.ID : -1, result.Numbers.Check, result.Numbers.Damage, result.Numbers.DamageBeforeArmour));
        }

        private void ShowFeedback(UWStrikeResult result)
        {
            switch (result.Kind)
            {
                case UWStrikeKind.Wall:
                    // find_wall_coll's spark where the walk entered the wall, its sound, and the delayed picture.
                    _feedback.ShowWallImpact(new Vector3(UWUnits.EighthsToWorldAxis(result.WallX8), UWUnits.ZPosToWorld(result.WallZ),
                        UWUnits.EighthsToWorldAxis(result.WallY8)), result.WallSound);
                    break;

                case UWStrikeKind.Blocked:
                case UWStrikeKind.Hit:
                    ShowAtTarget(result);
                    break;
            }

            // A SWING INTO THE AIR still makes the miss sound (effect 0x0A; do_miss), at a wall by the game.
            if (result.MissSound)
                _scene.Audio.PlayEffect(UWSoundEffectId.Miss);
        }

        /// <summary>
        /// The blocked or the hit at the struck body: the sound on the body's bounds nearest the probe's centre, then for a hit
        /// that did damage the picture at the original's height (hitz: the probe's bottom plus a sixth of the attacker's height;
        /// a creature's at the height of the part hit), a bleeding critical's second splat and the eyes of a
        /// creature.
        /// </summary>
        private void ShowAtTarget(UWStrikeResult result)
        {
            UWEntityInfo entity = EntityOf(result, out UWPickTarget shape);
            UWStrikeProbe probe = result.Probe;
            UWPlayerMotion motion = _session.PlayerState.Motion;
            float feetY = motion != null ? UWPlayerMovement.FeetPointOf(motion).y + UWPlayerMovement.BottomAboveFeet : 0f;
            float bottom = feetY + (probe.OffsetExact * UWWorldScale.ZPosStep);
            float height = probe.HeightZ * UWWorldScale.ZPosStep;
            Vector3 centre = new Vector3(UWUnits.EighthsToWorldAxis(probe.At.X), bottom + (height * 0.5f), UWUnits.EighthsToWorldAxis(probe.At.Y));
            Vector3 point = shape != null ? shape.WorldBounds.ClosestPoint(centre) : centre;

            if (result.Kind == UWStrikeKind.Blocked)
            {
                _scene.Audio.PlayEffectAt(result.BlockedSound, point);
                return;
            }

            _scene.Audio.PlayEffectAt(result.HitSound, point, result.HitVolume);

            // Armour that swallows the whole blow leaves no visible trace (AttackerAppliesFinalDamage skips blood, flash and
            // eyes when the damage after armour is 0).
            if (result.Damage != 0 && entity != null)
            {
                Vector3 flashPoint = new Vector3(point.x, bottom + (probe.HitAboveBottom * UWWorldScale.ZPosStep), point.z);

                _feedback.ShowHitEffect(entity, flashPoint, 0f, result.Part);

                // A CRITICAL THAT DRAWS BLOOD SPLASHES TWICE (do_damage): the second splat 2 below or 3 above the first.
                if (result.Critical && result.Bleeds)
                    _feedback.ShowHitEffect(entity, flashPoint, _feedback.SecondSplatOffset(entity), result.Part);

                // The eyes show the condition of the CREATURE just hit - not of a door, a chest or a barrel.
                _feedback.ShowEyes(entity, entity.GetComponentInParent<UWDamageable>());
            }
        }

        /// <summary>The struck thing's picture and its shape: a creature's through its actor's view, a thing's through the
        /// scene (PictureOf); null when it has none.</summary>
        private UWEntityInfo EntityOf(UWStrikeResult result, out UWPickTarget shape)
        {
            shape = null;

            UWCritter critter = result.Actor != null ? result.Actor.View as UWCritter : null;
            UWEntityInfo entity = critter == null ? _scene.PictureOf(result.Target) : null;

            if (critter != null)
            {
                entity = critter.GetComponentInParent<UWEntityInfo>();
                shape = UWPickTarget.ShapeOf(critter);
            }
            else if (entity != null)
            {
                if (entity.PartOf != null)
                    entity = entity.PartOf;

                shape = UWPickTarget.ShapeOf(entity);
            }

            return entity;
        }
    }
}

using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// WHAT A HIT LOOKS LIKE: the blood or the flash at the struck thing - where it sits, how
    /// it is sorted, when it appears -, the second splat of a critical, the wall's impact picture and
    /// sound, and the eyes at the top edge for a creature the player hit, by blow (UWPlayerMelee) or
    /// by missile (UWMotionPort through ReportSpellHit). One per session, its attack port's (UWAttackPort). The pictures wait
    /// for the swing on a coroutine of the level's picture.
    /// </summary>
    public sealed class UWHitFeedback
    {
        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        public UWHitFeedback(UWGameSession session, UWSceneObjects scene)
        {
            _session = session;
            _scene = scene;
        }

        private UWDataImport.DataImport Data()
        {
            return _session.World.Data;
        }

        /// <summary>The picture after the swing's delay; nothing without a level.</summary>
        private void ShowDelayed(int objectId, Vector3 at, float delay, float seconds, float depthBias = 0f)
        {
            if (_scene.LevelPicture != null)
                _scene.LevelPicture.StartCoroutine(ShowHitEffectDelayed(objectId, at, delay, seconds, depthBias));
        }

        /// <summary>The blow that met a wall (UWPlayerMelee): the game's sound at the spot and,
        /// after the swing's delay, the impact picture 0x1CB there.</summary>
        public void ShowWallImpact(Vector3 at, int sound)
        {
            _scene.Audio.PlayEffectAt(sound, at);

            UWSettings settings = _scene.Tuning;

            ShowDelayed(UWObjectMechanics.FlashEffectObjectId, at,
                settings != null ? settings.HitEffectDelaySeconds : 0.2f,
                settings != null ? settings.HitEffectSeconds : 0.6f);
        }

        /// <summary>do_damage's second splat on a player critical: (rand &amp; 1) * 5 - 2 more steps of
        /// put_effect's height unit, the creature's height &gt;&gt; 3 (at least 1), in world units.</summary>
        public float SecondSplatOffset(UWEntityInfo target)
        {
            int height = 0;

            if (target != null && target.ObjectData != null && Data() != null && Data().GameData.CommonObjectProperties != null
                && Data().GameData.CommonObjectProperties.TryGet(target.ObjectData.ID, out UWCommonObjectProperties.Entry entry))
                height = entry.Height;

            int unit = Mathf.Max(1, height >> 3);
            int steps = (_session.PresentationRandom.Next(0, 2) * 5) - 2;

            return steps * unit * UWWorldScale.ZPosStep;
        }

        /// <summary>
        /// The visible hit: a blood splatter, or an impact for bloodless beings. What
        /// the creature leaves behind is in its table (see
        /// UWObjectMechanics.GetHitEffectObjectId); everything else gets the flash.
        /// extraHeight raises it (world units) - the second splat of a critical.
        /// </summary>
        public void ShowHitEffect(UWEntityInfo target, Vector3 hitPoint, float extraHeight = 0f, int part = -1)
        {
            if (target == null || target.ObjectData == null
                || Data() == null || Data().GameData.ObjectClassProperties == null)
                return;

            // A CREATURE bleeds or dusts according to its table entry; EVERYTHING ELSE - door,
            // chest, barrel - gets the flash (animation object 448 + 0x0B, the reference calls it
            // "a flash" and spawns it for object hits, combat.cs).
            UWObjectClassProperties.Critter critter;

            bool isCritter = Data().GameData.ObjectClassProperties.TryGetCritter(target.ObjectData.ID, out critter)
                && critter.Vitality != 0;

            int effectId = isCritter
                ? UWObjectMechanics.GetHitEffectObjectId(critter.BloodAndRemains)
                : UWObjectMechanics.FlashEffectObjectId;

            UWSettings settings = _scene.Tuning;

            float seconds = settings != null ? settings.HitEffectSeconds : 0.6f;
            float delay = settings != null ? settings.HitEffectDelaySeconds : 0.2f;

            float variation = settings != null ? settings.HitEffectHeightVariation : 8f;

            float depthBias = 0f;
            Vector3 at = isCritter
                ? VaryHitHeight(target, hitPoint, variation)
                : GetObjectFlash(target, GetDoorFlashPoint(target, hitPoint), out depthBias);

            // A BLOW WITH A KNOWN PART bleeds at that part's height (do_damage's hitz_tab): the
            // variation seen on the original is the random part.
            UWCritter struck = isCritter && part >= 0 ? target.GetComponentInParent<UWCritter>() : null;

            if (struck != null)
                at.y = struck.BodyPosition.y + struck.GetHitEffectHeight(part);

            at.y += extraHeight;

            ShowDelayed(effectId, at, delay, seconds, depthBias);
        }

        /// <summary>
        /// WHERE A STRUCK DOOR FLASHES (AttackerAppliesFinalDamage_seg022_8A5, the branch for class
        /// 0x14): at the DOOR OBJECT'S OWN SPOT, not where the blow or the missile met it, at the
        /// height of the attack but at least two above the door's zpos. In the original a Magic
        /// Missile still left of and above the door sets it off, and the flash sits at the top of
        /// the leaf. Anything else keeps the hit point.
        /// </summary>
        private static Vector3 GetDoorFlashPoint(UWEntityInfo target, Vector3 hitPoint)
        {
            if (target == null || !target.IsDoor || target.ObjectData == null)
                return hitPoint;

            UWObject door = target.ObjectData;
            Vector3 spot = UWViewpoint.SubTileToWorld(door.TileX, door.TileY, door);
            float lowest = spot.y + (DoorFlashAbove * UWWorldScale.ZPosStep);

            return new Vector3(spot.x, Mathf.Max(hitPoint.y, lowest), spot.z);
        }

        /// <summary>The flash sits at least this many zpos above the door's own - see GetDoorFlashPoint.</summary>
        private const int DoorFlashAbove = 2;

        /// <summary>The flash on a struck sprite (a sack, a box) is sorted this many world units
        /// nearer than the sprite: two billboards on one spot would fight for the pixel.</summary>
        private const float SpriteFlashDepthBias = 4f;

        /// <summary>The flash on a struck model is sorted this far in front of the model's front
        /// towards the camera, in world units: enough that its own width clears a barrel's curve.</summary>
        private const float ModelFlashClearance = 4f;

        /// <summary>
        /// Where the flash appears when an OBJECT is struck - chest, barrel, sack, door - and how
        /// it is sorted.
        ///
        /// THE ORIGINAL puts it at the object's own spot: put_effect (EFFECT.C) copies the
        /// defender's fine position into the effect, AttackerAppliesFinalDamage gives the height
        /// of the blow (COMBAT.C hitz: the attacker's z plus a sixth of his height, a door at
        /// least two above its own z), and the flash, added behind the object in the tile's list,
        /// is drawn over it - over a chest's model too.
        ///
        /// So the flash stands AT THE OBJECT'S SPOT (a sprite's data position, a model's collider
        /// middle) at the height of the blow, and is SORTED IN FRONT of the object by the billboard
        /// shaders' depth bias (UWEffectPictures.Show): a sprite by a hair, a model by its
        /// extent towards the camera plus ModelFlashClearance, so the mesh does not hide it.
        /// </summary>
        private Vector3 GetObjectFlash(UWEntityInfo target, Vector3 hitPoint, out float depthBias)
        {
            depthBias = SpriteFlashDepthBias;

            if (target == null || target.ObjectData == null)
                return hitPoint;

            UWCommonObjectProperties.Entry entry;
            bool model = target.IsDoor
                || Data() == null || Data().GameData.CommonObjectProperties == null
                || !Data().GameData.CommonObjectProperties.TryGet(target.ObjectData.ID, out entry)
                || entry.Is3DModel;

            if (!model)
            {
                UWObject targetData = target.ObjectData;
                Vector3 spot = UWObjectSpawner.GetObjectWorldPosition(targetData.TileX, targetData.TileY, targetData);

                return new Vector3(spot.x, hitPoint.y, spot.z);
            }

            UWPickTarget shape = UWPickTarget.ShapeOf(target);

            if (shape == null)
                return hitPoint;

            Bounds bounds = shape.WorldBounds;
            Vector3 toCamera = Camera.main != null ? Camera.main.transform.position - bounds.center : Vector3.forward;

            toCamera.y = 0f;

            if (toCamera.sqrMagnitude < 0.0001f)
                toCamera = Vector3.forward;

            toCamera.Normalize();

            // The body's extent along the line to the camera: the model's front lies that far
            // before its middle.
            float alongX = Mathf.Abs(toCamera.x) > 0.0001f ? bounds.extents.x / Mathf.Abs(toCamera.x) : float.MaxValue;
            float alongZ = Mathf.Abs(toCamera.z) > 0.0001f ? bounds.extents.z / Mathf.Abs(toCamera.z) : float.MaxValue;

            depthBias = Mathf.Min(alongX, alongZ) + ModelFlashClearance;

            return new Vector3(bounds.center.x, hitPoint.y, bounds.center.z);
        }

        /// <summary>
        /// The spot where the hit effect appears on a CREATURE.
        ///
        /// HORIZONTALLY the figure itself, NOT the point where the ray hit:
        /// a creature's body is square in plan and thus for a
        /// goblin 68 units deep, so its ray hit lies half a tile in front of the
        /// figure. The splatter would float in front of the enemy and look too big up close.
        ///
        /// VERTICALLY scattered: in the original the effect sits sometimes higher, sometimes lower, but always
        /// visibly on the enemy - so the random value is then clamped back into the extent of the
        /// target. A splatter next to the figure would no longer be randomness, but a
        /// bug.
        /// </summary>
        private Vector3 VaryHitHeight(UWEntityInfo target, Vector3 hitPoint, float variation)
        {
            Vector3 point = hitPoint;

            if (target != null)
            {
                point.x = target.transform.position.x;
                point.z = target.transform.position.z;
            }

            UWSettings settings = _scene.Tuning;
            UWPickTarget shape = UWPickTarget.ShapeOf(target);
            Bounds bounds = shape != null ? shape.WorldBounds : default(Bounds);

            // The starting point is the enemy's BODY CENTRE, not the ray hit. That lies
            // at the player's eye height and thus moves with distance and view angle; the
            // centre does not.
            if (shape != null)
                point.y = bounds.center.y;

            point.y += settings != null ? settings.HitEffectHeightOffset : 0f;

            if (variation > 0f)
                point.y += Random.Range(-variation, variation);

            if (shape != null)
            {
                // A little away from the edge, so the effect does not stick halfway out of the figure.
                float margin = bounds.size.y * 0.15f;

                point.y = Mathf.Clamp(point.y,
                    bounds.min.y + margin, bounds.max.y - margin);
            }

            return point;
        }

        /// <summary>
        /// The effect only appears when the strike visually lands - in the original the
        /// blood appears as soon as the weapon animation has reached the screen centre, not already on
        /// releasing the button. The damage is still applied
        /// immediately; only the picture waits.
        /// </summary>
        private System.Collections.IEnumerator ShowHitEffectDelayed(int objectId, Vector3 hitPoint,
            float delay, float seconds, float depthBias = 0f)
        {
            if (delay <= 0f)
            {
                _scene.Effects.Show(objectId, hitPoint, seconds, depthBias);

                yield break;
            }

            // THE SLOT AT THE BLOW: put_effect takes its object as the blow lands, only the picture waits - none free,
            // no effect, whatever frees up during the swing.
            if (!_scene.Effects.TryTakeSlot(out int token))
                yield break;

            yield return new WaitForSeconds(delay);

            _scene.Effects.ShowInSlot(token, objectId, hitPoint, seconds, depthBias);
        }
        /// <summary>The player's missile has hit: an object's flash, a creature's eyes at the top
        /// edge as in melee. A CREATURE'S BLOOD comes from UWCritter.ShowMissileHitEffect alone, which the
        /// missile calls first: do_damage (UnderworldExhumed COMBAT.C) puts it once, a second only for
        /// a critical blow, which a missile never is.</summary>
        public void ReportSpellHit(UWEntityInfo target, UWDamageable damageable, Vector3 point)
        {
            if (target != null && !target.IsCreature)
                ShowHitEffect(target, point);

            ShowEyes(target, damageable);
        }

        /// <summary>The eyes for a creature the player hit: its hit points left against its table
        /// average (UWGargoyleEyes). Nothing for a door, a chest or a barrel.</summary>
        public void ShowEyes(UWEntityInfo target, UWDamageable damageable)
        {
            if (damageable == null || target == null || !target.IsCreature)
                return;

            UWCritter critter = target.GetComponentInParent<UWCritter>();

            _session.Eyes.Show(damageable.CurrentHealth,
                critter != null && critter.Actor != null ? critter.Actor.TableVitality : damageable.MaxHealth, FoeName(target));
        }

        /// <summary>The bare name of a creature hit, capitalised - for the modern heading strip
        /// (UWModernHud), as the crosshair names it.</summary>
        private string FoeName(UWEntityInfo target)
        {
            if (target == null || target.ObjectData == null)
                return null;

            return UWText.Capitalised(_session.Texts.ObjectName(target.ObjectData.ID, false, false, null));
        }
    }
}

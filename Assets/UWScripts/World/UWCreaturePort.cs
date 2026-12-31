using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE CREATURES (IUWCreaturePort), the same in both games: the pictures and sounds of a creature's
    /// blow, the eye of a remote camera and the music. Everything of the scene is looked up at the call: the port outlives a
    /// scene.
    /// </summary>
    public sealed class UWCreaturePort : IUWCreaturePort
    {
        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        public UWCreaturePort(UWGameSession session, UWSceneObjects scene)
        {
            _session = session;
            _scene = scene;
        }

        // ------------------------------------------------- Constants

        /// <summary>An open door object stands this much above its floor, in zpos (UWWorldCapture,
        /// the original's data).</summary>
        private const int OpenDoorRaiseZ = UWDoorRecord.OpenRaise;

        /// <summary>The impact on a door sits this much above the door object, in zpos.</summary>
        private const int DoorImpactAboveZ = 2;

        /// <summary>World units the impact on an object is moved towards the viewer.</summary>
        private const float ObjectImpactSetback = 2f;

        // ------------------------------------------------- The remote eye

        public bool TryGetRemoteEyeTile(out UWTilePos tile)
        {
            UWRemoteCamera remote = _scene.RemoteCamera;

            if (remote != null && remote.IsActive && remote.ViewCamera != null)
            {
                Vector3 eye = remote.ViewCamera.transform.position;

                tile = UWTileQueries.WorldToTile(eye.x, eye.z);

                return true;
            }

            tile = default;

            return false;
        }

        // ------------------------------------------------- The blows' pictures

        /// <summary>
        /// The point of a contact in world units: the data's (UWContactPoint), and for a struck thing the point
        /// nearest the attacker on its drawn bounds - the picture's only part.
        /// </summary>
        private Vector3 PointOf(UWContactPoint point, UWCritter attacker)
        {
            Vector3 at = new Vector3(UWUnits.EighthsToWorldAxis(point.X8), UWUnits.ZPosToWorld(point.ZPos),
                UWUnits.EighthsToWorldAxis(point.Y8));
            UWEntityInfo entity = _scene.PictureOf(point.Object);

            if (entity == null)
                return at;

            UWPickTarget shape = UWPickTarget.ShapeOf(entity);

            return shape != null && attacker != null ? shape.WorldBounds.ClosestPoint(attacker.BodyPosition) : at;
        }

        public void ShowBlowOnPlayer(in UWAttackOutcome outcome)
        {
            if (outcome.Hit)
            {
                _scene.Audio.PlayEffect(UWSoundEffectId.HitPlayer, outcome.HitVolume);

                return;
            }

            UWSessionPlayer player = _session.PlayerState;
            UWPlayerMotion motion = player != null && player.Vitals != null ? player.Motion : null;

            if (motion != null)
                _scene.Audio.PlayEffectAt(outcome.BlockedSound, UWPlayerMovement.FeetPointOf(motion));
        }

        public void ShowBlowOnObject(UWCreatureActor attacker, UWContactPoint point, int volume)
        {
            UWCritter attackerView = attacker != null ? attacker.View as UWCritter : null;

            if (point == null || attackerView == null)
                return;

            Vector3 place = PointOf(point, attackerView);
            Vector3 eye = attackerView.EyePosition;
            Vector3 at = new Vector3(place.x, eye.y, place.z);

            // A DOOR lifts the impact to its own height + 2 (AttackerAppliesFinalDamage, door
            // branch before the impact): an open door object stands 24 above its floor, so the flash
            // shows at the underside of the lintel.
            UWEntityInfo entity = _scene.PictureOf(point.Object);
            UWDoor door = entity != null ? entity.GetComponentInParent<UWDoor>() : null;

            if (door != null)
            {
                int doorZ = (!door.Actor.IsClosed ? OpenDoorRaiseZ : 0) + DoorImpactAboveZ;

                at.y = Mathf.Max(at.y, _scene.Session.World.Queries.FloorHeightAt(place.x, place.z) + (doorZ * UWWorldScale.ZPosStep));
            }

            // TOWARDS THE VIEWER, not the attacker (in the original the
            // impact on a door is always seen, even with the goblin on the far side of the lintel -
            // as if the player had struck the door himself). Moved to the attacker's side it would hide
            // behind the leaf and the lintel.
            Camera camera = Camera.main;
            Vector3 viewer = camera != null ? camera.transform.position : eye;
            Vector3 towards = new Vector3(viewer.x - at.x, 0f, viewer.z - at.z);

            if (towards.sqrMagnitude > 0.01f)
                at += towards.normalized * Mathf.Min(ObjectImpactSetback, towards.magnitude);

            _scene.Effects.Show(UWObjectMechanics.FlashEffectObjectId, at, UWCritter.BlowEffectSeconds);

            // do_damage on a thing: the second game asks the player's last swing (OtherHitSound).
            _scene.Audio.PlayEffectAt(_session.Game.Combat.OtherHitSound(_session.PlayerState.LastWeaponKind), at, volume);
        }

        public void ShowBlowOnWorld(UWCreatureActor attacker, UWContactPoint point)
        {
            UWCritter attackerView = attacker != null ? attacker.View as UWCritter : null;

            // The spark's eighth and z from find_wall_coll, or the point on a struck object without hit points.
            if (attackerView == null || point == null)
                return;

            _scene.Effects.Show(UWObjectMechanics.FlashEffectObjectId, PointOf(point, attackerView), UWCritter.BlowEffectSeconds);

            // NO SOUND OF ITS OWN: attack_hit plays the wall's sound only for the
            // player's blow (fromwho == 1; uw1 combat/COMBAT.C:213, uw2 :206) - a creature's blow on a wall is the miss alone,
            // which the attacker plays.
        }

        // ------------------------------------------------- The music

        public int MusicTheme => _scene.Audio.CurrentTheme;

        public void MarkCombatMusic()
        {
            _scene.Audio.Music.MarkCombat();
        }
    }
}

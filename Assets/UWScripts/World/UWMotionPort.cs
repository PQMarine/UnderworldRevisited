using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE MOTION (IUWMotionPort), the same in both games: the flights' pictures (UWProjectileFlight) and
    /// their step time, the sounds and effects of a launch, an impact, a landing, a hit and a splash, the talismans' flames, the
    /// hit reports to the shooter, and the engine's modern motor (UWCharacterMotor). The motion cores are the session's
    /// (UWSessionMotion). Everything of the scene is looked up at the call: the port outlives a scene.
    /// </summary>
    public sealed class UWMotionPort : IUWMotionPort
    {
        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        public UWMotionPort(UWGameSession session, UWSceneObjects scene)
        {
            _session = session;
            _scene = scene;
        }

        /// <summary>The world point of a record's fine position - its bottom.</summary>
        public static Vector3 WorldPosition(UWMobileRecord record)
        {
            return UWViewpoint.OriginalToWorld(record.FineX, record.FineY, record.FineZ);
        }

        /// <summary>A flight's picture, null when it has none or it is destroyed (Unity's null).</summary>
        private static UWProjectileFlight ViewOf(UWFlight flight)
        {
            UWProjectileFlight view = flight != null ? flight.View as UWProjectileFlight : null;

            return view != null ? view : null;
        }

        // ------------------------------------------------- The flights

        public void FlightStepped(UWFlight flight)
        {
            UWProjectileFlight view = ViewOf(flight);

            if (view != null)
                view.OnStepped(_session.PlayerHasSpeed);
        }

        public void EndView(UWFlight flight)
        {
            UWProjectileFlight view = ViewOf(flight);

            if (view != null)
                view.End();
        }

        /// <summary>The flight's picture (the flight exists in the core without one).</summary>
        public void ShowFlight(UWFlight flight)
        {
            GameObject spawned = _scene.Effects.ShowFlying(flight.Record.ItemId, WorldPosition(flight.Record),
                UWViewpoint.HeadingByteToDirection(flight.Record.HeadingByte));

            if (spawned != null)
                _scene.Add<UWProjectileFlight>(spawned).Begin(flight);
        }

        public void PlayLaunchSound(UWFlight flight, int sound, int volume, bool follows)
        {
            UWProjectileFlight view = ViewOf(flight);

            _scene.Audio.PlayEffectAt(sound, WorldPosition(flight.Record), volume,
                follows && view != null ? view.transform : null);
        }

        /// <summary>The flight's place: its record's, or where its picture is (gliding between the steps).</summary>
        private static Vector3 PlaceOf(UWFlight flight, bool atRecord)
        {
            UWProjectileFlight view = atRecord ? null : ViewOf(flight);

            return view != null ? view.transform.position : WorldPosition(flight.Record);
        }

        public void ShowImpact(UWFlight flight, int effectObjectId, float seconds, bool atRecord)
        {
            _scene.Effects.Show(effectObjectId, PlaceOf(flight, atRecord) + (Vector3.up * 2f), seconds);
        }

        public void PlaySoundAtFlight(UWFlight flight, int sound, bool atRecord)
        {
            _scene.Audio.PlayEffectAt(sound, PlaceOf(flight, atRecord));
        }

        public void ShowSmoke(UWMobileRecord record, int effectObjectId, float seconds)
        {
            _scene.Effects.Show(effectObjectId, WorldPosition(record) + new Vector3(0f, UWObjectSpawner.AnimatedHeightOffset(_scene.Tuning), 0f),
                seconds);
        }

        // ------------------------------------------------- A creature or an object struck

        private static UWCritter CritterOf(UWCreatureActor actor)
        {
            UWCritter critter = actor != null ? actor.View as UWCritter : null;

            return critter != null ? critter : null;
        }

        public void PlaySoundAtCreature(UWCreatureActor actor, int sound, int volume)
        {
            UWCritter critter = CritterOf(actor);

            if (critter != null)
                _scene.Audio.PlayEffectAt(sound, critter.BodyPosition, volume);
        }

        public void ShowCreatureHit(UWCreatureActor actor, int part, int damage, int missileZ)
        {
            UWCritter critter = CritterOf(actor);

            if (critter != null)
                critter.ShowMissileHitEffect(part, damage, missileZ);
        }

        public void ReportCreatureHit(UWFlight flight, UWCreatureActor actor)
        {
            UWCritter critter = CritterOf(actor);

            if (critter != null)
                UWAttackPort.Of(_session).Feedback.ReportSpellHit(critter.GetComponentInParent<UWEntityInfo>(), critter.GetComponent<UWDamageable>(),
                    critter.BodyPosition);
        }

        public void ReportObjectHit(UWFlight flight, UWObject obj, int hitZ)
        {
            UWEntityInfo entity = _scene.PictureOf(obj);

            if (entity == null)
                return;

            Vector3 point = entity.transform.position;

            UWAttackPort.Of(_session).Feedback.ReportSpellHit(entity, null, new Vector3(point.x, UWUnits.ZPosToWorld(hitZ), point.z));
        }

        public void PlaySoundAtObject(UWFlight flight, UWObject obj, int sound, int volume)
        {
            UWEntityInfo entity = _scene.PictureOf(obj);

            _scene.Audio.PlayEffectAt(sound, entity != null ? entity.transform.position : PlaceOf(flight, false), volume);
        }

        // ------------------------------------------------- The motion's sounds and effects

        public void PlaySoundAt(int sound, int x8, int y8, int volume)
        {
            Vector3 at = UWViewpoint.OriginalToWorld((x8 << 5) + 16, (y8 << 5) + 16, 0);

            at.y = _scene.Session.World.Queries.FloorHeightAt(at.x, at.z);

            // The volume argument is the original's offset on the effect's loudness (a landing is louder for a heavier thing,
            // see UWMobileObjectMotion).
            _scene.Audio.PlayEffectAt(sound, at, volume);
        }

        public void PlaySoundAtRecord(int sound, UWMobileRecord record, int volume)
        {
            _scene.Audio.PlayEffectAt(sound, WorldPosition(record), volume);
        }

        /// <summary>The homing dart's trail (UWHomingDartRules): the picture at the record's place for its length.</summary>
        public void ShowEffectAtRecord(int effectObjectId, UWMobileRecord record, int frames)
        {
            _scene.Effects.Show(effectObjectId, WorldPosition(record), UWExplosionRules.LengthToSeconds(frames));
        }

        /// <summary>The splash's picture AT THE SPOT OF THIS STEP (a deviation): the record's fine position is
        /// still the step before when the object comes to rest, and after a bounce off a wall that step is higher, so the splash
        /// would hang in the air - in the original too, a little lower. The tile, eighth and height written for this step are the
        /// water's surface, as for an object put down there (IUWWorldPort.ShowSplash).</summary>
        public void ShowSplash(UWMobileRecord record)
        {
            _scene.Effects.Show(UWObjectMechanics.SplashEffectObjectId, UWViewpoint.OriginalToWorld(
                (record.TileX << 8) + (record.XPos << 5) + 0xF, (record.TileY << 8) + (record.YPos << 5) + 0xF,
                record.ZPos << 3), UWEffectPictures.SplashSeconds);
        }

        /// <summary>The flames where the talisman went. Whether a talisman in the lava burns, the count, the line and the
        /// victory check are the core's (UWEndgameRules.TalismanInLava).</summary>
        public void ShowTalismanFlames(UWMobileRecord record, int remaining)
        {
            ShowFlames(WorldPosition(record), remaining);
        }

        /// <summary>The flame sprite a destroyed talisman turns into (reference 0x1C2).</summary>
        private const int TalismanFlameObjectId = 0x1C2;

        /// <summary>How long an explosion stays.</summary>
        private const float TalismanFlameSeconds = 1.5f;

        /// <summary>
        /// The talisman turns into an explosion (0x1C2), plus explosion groups - the more talismans
        /// are already destroyed, the more (UW.EXE ObjectHitsFloorTileDestroyTalismans_seg029_C6F):
        /// for si from 8 downwards, as long as the remaining count is at most si, one group. Each
        /// group lies on a random neighbouring tile (-1 to +1) and rises 4 to 11
        /// height steps above the previous one; SpawnMultipleAnimoCopies_seg044_794 places two to four
        /// explosions there (id plus 1 or 2) with some scatter.
        ///
        /// IN UW.EXE THIS DOES NO DAMAGE: DamageObjectsInTile is only called by the flame wind
        /// (FlameWind_seg038_3307_6FB), not by this path. The explosions look the same, though.
        /// </summary>
        private void ShowFlames(Vector3 landing, int remaining)
        {
            _scene.Effects.Show(TalismanFlameObjectId, landing, TalismanFlameSeconds);

            UWSessionRandom random = _session.PresentationRandom;
            float tile = UWWorldScale.TileSize;
            float step = UWWorldScale.ZPosStep;
            float height = 0f;

            for (int counter = 8; remaining <= counter; counter--)
            {
                height += (4 + random.Next(0, 8)) * step;

                Vector3 burst = landing + new Vector3(random.Next(-1, 2) * tile, height, random.Next(-1, 2) * tile);
                int copies = 2 + random.Next(0, 3);

                for (int copy = 0; copy < copies; copy++)
                {
                    Vector3 scatter = new Vector3(random.Next(-2, 3) * tile / 8f, random.Next(-8, 7) * step,
                        random.Next(-2, 3) * tile / 8f);

                    _scene.Effects.Show(TalismanFlameObjectId + 1 + random.Next(0, 2), burst + scatter, TalismanFlameSeconds);
                }
            }
        }

        public IUWModernMotor NewModernMotor(IUWMotionWorld world, UWCommonObjectProperties properties)
        {
            return new UWCharacterMotor(world, properties);
        }
    }
}

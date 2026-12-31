#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE DEATH'S SEAT OF THE SESSION (IUWDeathSeat): the rows of player_is_dead the death's flow (UWDeathFlow) asks for, for
    /// both games - the music, the fight ended (the first game's command and attack, the second game's attack), the pointer's
    /// thing dropped, the bones put down at the player's feet, the clock's death hold, the cutscene as the session's sequence
    /// (waited for until it ends), the view's black, the move through the travel seat, what follows the return, the second
    /// game's jail and the Void's punt_void, the main menu. What of it is a picture, a sound or the menu goes through the
    /// session's ports.
    ///
    /// Not rebuilt: the first game's palette effect before the cutscene (stub114_48). The death cutscenes are in normal
    /// colours in the original, not red, and play inside the viewport.
    /// </summary>
    public sealed class UWSessionDeathSeat : IUWDeathSeat
    {
        private readonly UWGameSession _session;

        private UWDeathSituation? _facts;

        public UWSessionDeathSeat(UWGameSession session)
        {
            _session = session;
        }

        private UWDeathFacts Facts => _session.Game.Facts.Death;

        public void Dying(UWDeathSituation facts)
        {
            _facts = facts;
            UWLog.Info("[Session] The player dies on level " + facts.Level + ".");
        }

        /// <summary>
        /// put_player_in_jail (uw2 event/WORLDEV.C:2283): set_new_music(10) first, as the original asks for it before the rest
        /// (a drawn weapon's punt_fightmode then picks the walking music over it), then FixBagArea - the classic panel's open
        /// bag closes, the backpack's rows come back; the modern scheme's bag windows are a convenience and stay as they are -,
        /// then the rules (UWDeathRulesUw2.PutInJail).
        /// </summary>
        public void PutInJail(UWDeathSituation facts)
        {
            _session.Presentation.ChangeMusicTheme(Facts.ReturnTheme);

            if (_session.Ports.Use == null || !_session.Ports.Use.PicksUpIntoBags)
                _session.PlayerState.Inventory?.CloseAllContainers();

            _session.DeathRulesUw2.PutInJail(facts.Vitals, facts.Level);
        }

        public void WakeFromVoid()
        {
            _session.World.SleepSeat.WakeFromVoid();
        }

        /// <summary>The death theme at once (load_new_music(MUSIC_DEATH), uw2 SKILLS.C:843).</summary>
        public void DeathMusic()
        {
            _session.Presentation.StartMusicTheme(Facts.DeathTheme);
        }

        /// <summary>clear_fight_state: the first game's weapon put away with its attack reset, the second game's attack
        /// cleared.</summary>
        public void EndFight()
        {
            if (_session.Game.Facts.Combat.StepAttack)
            {
                _session.Attack.Clear();
                return;
            }

            _session.Command.LeaveFight(null);
        }

        public void DropCursorThing()
        {
            _session.Hand.DropPointerThing();
        }

        /// <summary>player_is_dead's bones (uw1 SKILLS.C:852-859): put_at the player's place (drop_around_place's Obj_AddEnd,
        /// the tail of the tile's list), then the player object's height, owner 0x3F and the player's fine place; obj_deal then
        /// lets the bones of a player who died in the air fall. Where no flight can be made they lie on the floor.</summary>
        public void LeaveBones(int objectId)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;
            UWSessionWorld world = _session.World;

            if (motion == null || world.CurrentLevel == null || !world.IsLevelBuilt)
                return;

            int x8 = motion.Params.X >> 5;
            int y8 = motion.Params.Y >> 5;
            bool rests = world.Placement.RestsAtPlayer(objectId, x8, y8, motion.FeetZPos);

            if (!rests)
            {
                UWObject? falling = world.Placement.PrepareNew(objectId, motion.TileX, motion.TileY, 0, -1, null);

                if (falling == null)
                    return;

                falling.TileX = motion.TileX;
                falling.TileY = motion.TileY;
                MarkBones(falling, x8, y8, motion.FeetZPos);

                if (world.OwnWorld.Objects.DropThing(falling, motion.TileX, motion.TileY, true))
                    return;
            }

            UWObject? bones = PutDown(objectId, UWUnits.OriginalToWorldAxis(motion.Params.X), UWUnits.OriginalToWorldAxis(motion.Params.Y), -1, -1);

            if (bones == null)
                return;

            MarkBones(bones, x8, y8, rests ? motion.FeetZPos : bones.ZPos);
            world.OwnWorld.Objects.Redraw(bones);
        }

        private static void MarkBones(UWObject bones, int x8, int y8, int zPos)
        {
            bones.Owner = (ushort)UWEndgameRules.BonesOwner;
            bones.XPos = (ushort)(x8 & 7);
            bones.YPos = (ushort)(y8 & 7);
            bones.ZPos = zPos;
        }

        public void HoldClock()
        {
            _session.Program.ClockHolds.Hold(UWClockHolds.DeathHold);
        }

        public void ReleaseClock()
        {
            _session.Program.ClockHolds.Release(UWClockHolds.DeathHold);
        }

        /// <summary>The cutscene as the session's sequence: then at its end, in that frame; not when another sequence takes its
        /// place.</summary>
        public void PlayCutscene(int cutscene, Action then)
        {
            _session.Sequence.Play(cutscene, then);
        }

        public bool Black(Action atBlack)
        {
            return _session.Black.Blink(atBlack, null);
        }

        public void Travel(UWTravelTarget place)
        {
            _session.World.LevelWorld?.Travel(place);
        }

        /// <summary>The first game, the rest of the resurrection (UWDeathRules): the flasks fill again, theme 4. The second game, the
        /// rest of do_gem (uw2 SKILLS.C:696-709): a blood stain in an open square at its floor height and do_gem's fine place,
        /// the automap on, set_new_music(10) after the level's walking choice, the line on an empty scroll.</summary>
        public void AfterReturn(UWTravelTarget place)
        {
            if (!Facts.ReturnMarksStain)
            {
                _session.PlayerState.Flasks.StartFill();
                _session.Presentation.ChangeMusicTheme(Facts.ReturnTheme);

                return;
            }

            UWLevel? level = _session.World.CurrentLevel;
            UWTile? tile = level != null ? level.GetTile(place.TileX, place.TileY) : null;

            if (tile != null && tile.TileType == UWTile.TileTypeEnum.open)
            {
                UWObject? stain = PutDown(UWDeathRulesUw2.WakingStain, UWUnits.TileCentreToWorldAxis(place.TileX),
                    UWUnits.TileCentreToWorldAxis(place.TileY), place.TileX, place.TileY);

                if (stain != null && _facts != null)
                {
                    stain.ZPos = tile.FloorHeight / 2;
                    stain.XPos = (ushort)_facts.StainFineX;
                    stain.YPos = (ushort)_facts.StainFineY;
                    _session.World.OwnWorld.Objects.Redraw(stain);
                }
            }

            _session.PlayerState.Record.FileUw2?.Automap.TurnOn();

            _session.Presentation.ChangeMusicTheme(Facts.ReturnTheme);
            _session.Presentation.ClearMessages();
            _session.Presentation.AddMessage(_session.Texts.Block(1, UWDeathRulesUw2.RegainString + 1, string.Empty));
        }

        public bool LeaveToMenu()
        {
            return _session.Ports.End != null && _session.Ports.End.LeaveToMenu();
        }

        /// <summary>A new object put down at a world point: in the
        /// tile under the point (or the tile given), the eighth nearest to it, the floor's height there.</summary>
        private UWObject? PutDown(int objectId, float worldX, float worldZ, int tileX, int tileY)
        {
            UWSessionWorld world = _session.World;

            if (world.CurrentLevel == null || !world.IsLevelBuilt)
                return null;

            UWWorldPlacement placement = world.Placement;

            if (tileX < 0)
            {
                UWTilePos at = UWTileQueries.WorldToTile(worldX, worldZ);

                tileX = at.X;
                tileY = at.Y;
            }

            UWObject? created = placement.PrepareNew(objectId, tileX, tileY, 0, -1, null);

            if (created == null)
                return null;

            bool placed = placement.PlaceAtFloor(created, tileX, tileY, UWTileQueries.WorldToSubTile(worldX, tileX),
                UWTileQueries.WorldToSubTile(worldZ, tileY), placement.FloorZPosAtPoint(tileX, tileY, worldX, worldZ),
                UWWorldEdit.Arrival.PutDown, false, true, -1, -1);

            return placed ? created : null;
        }
    }
}

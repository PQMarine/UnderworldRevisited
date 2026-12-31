#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S TRAP STEPS: the fishing bite and the door trap's lock, from Underworld
    /// Exhumed's uw2 sources.
    /// </summary>
    public sealed class UWTrapVariantUw2 : IUWTrapVariant
    {
        /// <summary>go_fish (WORLDEV.C:538): no luck when rand() % 5 is above (Track + 7) / 8.</summary>
        public bool Bites(UWGameSession session, int trackSkill)
        {
            return session.Random.Next(5) <= (trackSkill + 7) / 8;
        }

        /// <summary>TRAP_DOOR (TRIGGER.C:594): the lock is swapped only when the trap's owner is set.</summary>
        public bool SwapsLock(int trapOwner)
        {
            return trapOwner != 0;
        }

        /// <summary>do_objhit (OBJPHYS.C:179): every trigger class (0x1A0-0x1BF) is handed UseTrigger with mode 0, so the
        /// hidden move trigger 0x1B0 too; its own setter test decides (a thing needs id bit 9).</summary>
        public bool IsMoveTrigger(int objectId)
        {
            return UWTrapRulesUw2.IsTrigger(objectId) && UWTrapRulesUw2.ModeOf(objectId) == UWTrapRulesUw2.MoveMode;
        }

        public bool MaySetOff(UWObject trigger, UWTrapRules.Setter setter)
        {
            return UWTrapRulesUw2.MaySetOff(trigger, setter);
        }

        public int DoorTriggerMode(bool opening)
        {
            return opening ? UWTrapRulesUw2.OpenMode : UWTrapRulesUw2.CloseMode;
        }

        /// <summary>checkTrap with the use mode, the lines as by the player.</summary>
        public void FireTriggersOfDestroyed(UWGameSession session, UWObject obj, int tileX, int tileY, IUWTrapHosts hosts)
        {
            SetOff(session, UWTriggerKind.Use, obj, tileX, tileY, UWTrapRules.Setter.Player, 0, hosts);
        }

        /// <summary>The player at work, the lines in the scroll; a fumbled one sets the trigger off.</summary>
        public void DisarmTrap(UWGameSession session, UWObject obj, int skill)
        {
            IUWTrapHost? host = obj != null ? session.World.Traps.IntoScroll(null, 0) : null;

            if (obj != null && host != null)
                session.TrapRulesUw2.RemoveTrap(obj, skill, host);
        }

        public bool FireTrapInTile(UWGameSession session, UWObject trap, int tileX, int tileY, IUWTrapHost? host)
        {
            return session.TrapRulesUw2.FireWanderingTrap(trap, tileX, tileY, host);
        }

        public bool IsTimerTrigger(int objectId)
        {
            return UWTrapRulesUw2.ModeOf(objectId) == UWTrapRulesUw2.TimerMode;
        }

        public bool SpellTrapCastsOnPlayer(int majorClass)
        {
            return majorClass == UWSpecialSpellRulesUw2.MajorClass;
        }

        /// <summary>The second game's checkTrap with the kind's mode into its scroll as by the setter; the move trigger and
        /// Reveal's look through UseTrigger.</summary>
        public bool SetOff(UWGameSession session, UWTriggerKind kind, UWObject obj, int tileX, int tileY, UWTrapRules.Setter setter,
            int searchSkill, IUWTrapHosts hosts)
        {
            IUWTrapHost? host = hosts.IntoScroll(setter);

            if (host == null)
                return false;

            if (tileX < 0)
            {
                tileX = obj.TileX;
                tileY = obj.TileY;
            }

            switch (kind)
            {
                case UWTriggerKind.Move:
                    return FireMoveTrigger(session, obj, host);
                case UWTriggerKind.RevealLook:
                    return session.TrapRulesUw2.RevealLook(obj, host, searchSkill);
            }

            session.TrapRulesUw2.CheckTrap(obj, ModeOf(kind), tileX, tileY, host, searchSkill);

            return true;
        }

        /// <summary>checkTrap's mode of a kind (TRIGGER.C).</summary>
        public static int ModeOf(UWTriggerKind kind)
        {
            switch (kind)
            {
                case UWTriggerKind.CarriedUse:
                case UWTriggerKind.Use:
                    return UWTrapRulesUw2.UseMode;
                case UWTriggerKind.Look:
                    return UWTrapRulesUw2.LookMode;
                case UWTriggerKind.PickUp:
                    return UWTrapRulesUw2.PickUpMode;
                case UWTriggerKind.Open:
                    return UWTrapRulesUw2.OpenMode;
                case UWTriggerKind.Close:
                    return UWTrapRulesUw2.CloseMode;
                case UWTriggerKind.Unlock:
                    return UWTrapRulesUw2.UnlockMode;
                default:
                    return UWTrapRulesUw2.MoveMode;
            }
        }

        /// <summary>The kind of a door's mode (DoorTriggerMode): open or close.</summary>
        public static UWTriggerKind KindOfDoorMode(int mode)
        {
            return mode == UWTrapRulesUw2.CloseMode ? UWTriggerKind.Close : UWTriggerKind.Open;
        }
    
        public bool DetectsTrap(UWGameSession session, UWObject obj, int searchSkill)
        {
            UWLevel? level = session.World.CurrentLevel;
            UWSkillCheck.ResultEnum? found = level != null
                ? session.TrapRulesUw2.DetectTrap(obj, level.Masterlist, searchSkill, level.LevelNumber) : null;

            return found.HasValue && UWSkillCheck.IsSuccess(found.Value);
        }

        public string TrapFoundQuestion(UWGameTexts texts)
        {
            return texts.General(UWTrapRulesUw2.TrapFoundString);
        }

        public bool FireMoveTrigger(UWGameSession session, UWObject trigger, IUWTrapHost? host)
        {
            return session.TrapRulesUw2.UseTrigger(null, trigger, UWTrapRulesUw2.MoveMode, host);
        }

        /// <summary>The plates of the movers' changes of square and the timers (IUWTrapVariant.StepPlatesAndTimers; the
        /// player's floor tile and Roaming Sight's eye the places to be near).</summary>
        public void StepPlatesAndTimers(UWMobileWorld mobile, IUWWorld world, UWLevel level, IUWLateTriggerHost triggers,
            long now, bool timeFrozen, ref UWLateTriggerReport report)
        {
            report.Plates = true;
            mobile.FollowPlates(world.Player.FeetSpot,
                (was, spotNow, actor) =>
                {
                    UWTile? from = level.GetTile(was.Tile.X, was.Tile.Y);
                    UWTile? to = level.GetTile(spotNow.Tile.X, spotNow.Tile.Y);

                    if (from == null || to == null)
                        return;

                    IUWTrapHost? trap = actor != null ? triggers.ByCreature(actor) : null;

                    world.Session.TrapRulesUw2.MoverMoved(from, was.ZPos, to, spotNow.ZPos, trap ?? triggers.ByPlayer());
                },
                was =>
                {
                    UWTile? from = level.GetTile(was.Tile.X, was.Tile.Y);

                    if (from != null)
                        world.Session.TrapRulesUw2.PlayerSetUp(from, was.ZPos, triggers.ByPlayer());
                });

            report.TimerSteps = mobile.TimerStepsDue(now);

            if (report.TimerSteps > 0 && !timeFrozen)
            {
                report.TimersRan = true;
                mobile.TimerTick = world.Session.TrapRulesUw2.TickTimers(mobile.TimerTick, System.Math.Min(report.TimerSteps, 8),
                    world.Player.FloorSpot.Tile, triggers.RoamingEyeTile, triggers.ByPlayer());
            }
        }

        /// <summary>This game's UWTrapFacts.</summary>
        public static readonly UWTrapFacts Facts = new UWTrapFacts(
            restingThingPlateMode: UWTrapRulesUw2.EnterMode,
            chainTriggerIdMask: 0x1E0,
            arrowSound: 0xA,
            crystalBallBlindSearch: 45,
            openTriggerOnDoorOpen: false,
            nightDoorsQuiet: true,
            runesOnContact: true,
            moverLinesToScroll: true);
    }
}

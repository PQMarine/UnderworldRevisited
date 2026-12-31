#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S TRAP STEPS: the steps of the trap code in which the two games differ (IUWTrapVariant), as the
    /// first game does them - the fishing bite, the door trap's lock, the trigger rules.
    /// </summary>
    public sealed class UWTrapVariantUw1 : IUWTrapVariant
    {
        /// <summary>A bite when a roll of 0 to 4 gives 0; the tracking skill plays no part.</summary>
        public const int BiteOneIn = 5;

        public bool Bites(UWGameSession session, int trackSkill)
        {
            return session.Random.Next(BiteOneIn) == 0;
        }

        public bool SwapsLock(int trapOwner)
        {
            return true;
        }

        /// <summary>The move trigger alone.</summary>
        public bool IsMoveTrigger(int objectId)
        {
            return objectId == UWObjectMechanics.MoveTriggerId;
        }

        public bool MaySetOff(UWObject trigger, UWTrapRules.Setter setter)
        {
            return UWTrapRules.MaySetOff(trigger, setter);
        }

        /// <summary>None: the first game's doors set off no trigger of their own.</summary>
        public int DoorTriggerMode(bool opening)
        {
            return -1;
        }

        /// <summary>Every use trigger of the thing's chain through the interaction.</summary>
        public void FireTriggersOfDestroyed(UWGameSession session, UWObject obj, int tileX, int tileY, IUWTrapHosts hosts)
        {
            foreach (UWObject trigger in session.SpillRules.UseTriggers(obj.Contents))
                session.TrapRules.FireTraps(trigger, obj, hosts.ThroughInteraction());
        }

        /// <summary>The line through the interaction; a critical failure sets the trap off on the thing's tile.</summary>
        public void DisarmTrap(UWGameSession session, UWObject obj, int skill)
        {
            UWLevel? level = session.World.CurrentLevel;

            if (obj == null || level == null)
                return;

            UWTrapDisarming.Result result = session.TrapDisarming.Disarm(obj, level, skill);
            IUWTrapHost? host = session.World.Traps.ThroughChannel();

            if (host == null)
                return;

            if (!string.IsNullOrEmpty(result.Message))
                host.World.Presentation.AddMessage(result.Message);

            if (result.TrapToFire != null)
                session.TrapRules.SetOffDisarmableTrap(result.TrapToFire, result.TriggerToFire, obj, obj.TileX, obj.TileY, host);
        }

        public bool FireTrapInTile(UWGameSession session, UWObject trap, int tileX, int tileY, IUWTrapHost? host)
        {
            return session.TrapRules.FireTrapInTile(trap, tileX, tileY, host);
        }

        public bool IsTimerTrigger(int objectId)
        {
            return false;
        }

        public bool SpellTrapCastsOnPlayer(int majorClass)
        {
            return majorClass == UWTrapRules.HealSpellClass || majorClass == UWTrapRules.SpecialSpellClass;
        }

        /// <summary>The first game's own trigger walks through the interaction; no close or unlock triggers.</summary>
        public bool SetOff(UWGameSession session, UWTriggerKind kind, UWObject obj, int tileX, int tileY, UWTrapRules.Setter setter,
            int searchSkill, IUWTrapHosts hosts)
        {
            IUWTrapHost? host = hosts.ThroughInteraction();

            switch (kind)
            {
                case UWTriggerKind.Use:
                    return session.TrapRules.TryFireSwitch(obj, host);
                case UWTriggerKind.CarriedUse:
                    return session.TrapRules.TryFireCarriedUseTrigger(obj, host);
                case UWTriggerKind.Look:
                    return session.TrapRules.TryFireLookTrigger(obj, host, searchSkill);
                case UWTriggerKind.RevealLook:
                    return session.TrapRules.TryFireLookTriggerInChain(obj, host, searchSkill);
                case UWTriggerKind.PickUp:
                    return session.TrapRules.TryFirePickUpTrigger(obj, host);
                case UWTriggerKind.Open:
                    return session.TrapRules.TryFireOpenTrigger(obj, host, setter);
                case UWTriggerKind.Move:
                    return FireMoveTrigger(session, obj, host);
                default:
                    return false;
            }
        }
    
        public bool DetectsTrap(UWGameSession session, UWObject obj, int searchSkill)
        {
            UWLevel? level = session.World.CurrentLevel;

            return level != null && session.TrapDisarming.Detect(obj, level.Masterlist, searchSkill);
        }

        public string TrapFoundQuestion(UWGameTexts texts)
        {
            return texts.General(UWTrapDisarming.TrapFoundMessage) + " ";
        }

        public bool FireMoveTrigger(UWGameSession session, UWObject trigger, IUWTrapHost? host)
        {
            return session.TrapRules.TryFireMoveTrigger(trigger, host);
        }

        /// <summary>The first game has neither plates nor timers.</summary>
        public void StepPlatesAndTimers(UWMobileWorld mobile, IUWWorld world, UWLevel level, IUWLateTriggerHost triggers,
            long now, bool timeFrozen, ref UWLateTriggerReport report)
        {
        }

        /// <summary>This game's UWTrapFacts.</summary>
        public static readonly UWTrapFacts Facts = new UWTrapFacts(
            restingThingPlateMode: -1,
            chainTriggerIdMask: 0x1F0,
            arrowSound: -1,
            crystalBallBlindSearch: -1,
            openTriggerOnDoorOpen: true,
            nightDoorsQuiet: false,
            runesOnContact: false,
            moverLinesToScroll: false);
    }
}

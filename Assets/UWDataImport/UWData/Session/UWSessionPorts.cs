#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FRONT END'S PORTS AT A SESSION, in one place: one per subsystem that asks something only the picture, the sound or
    /// the devices can answer. The core defines each (IUWAttackPort, IUWPresentationPort and the others below), each game's front
    /// end implements it, and they are registered once, when the front end takes the session up. A subsystem without its port
    /// runs its rules on: nothing is shown or asked.
    /// </summary>
    public sealed class UWSessionPorts
    {
        /// <summary>The player's attack: the devices, the holds, the blow's show, the shot's aim (UWSessionAttack).</summary>
        public IUWAttackPort? Attack { get; set; }

        /// <summary>What the rules show and play: every line of the game, the sounds at the player, effects, the shake, a
        /// cutscene, a theme (UWSessionPresentation).</summary>
        public IUWPresentationPort? Presentation { get; set; }

        /// <summary>The view's black: where it is drawn and the input's hold (UWSessionBlack).</summary>
        public IUWBlackPort? Black { get; set; }

        /// <summary>The player as the screen shows him: the flasks, the music of a hit, the shake's drawer, the spells' view
        /// (UWPlayerPolicy).</summary>
        public IUWPlayerPort? Player { get; set; }

        /// <summary>The talk's screen: it opens, and shows a look at a traded thing (UWSessionTalk,
        /// UWConversationSession).</summary>
        public IUWTalkPort? Talk { get; set; }

        /// <summary>The player's hand: a stack's count (UWSessionHand).</summary>
        public IUWHandPort? Hand { get; set; }

        /// <summary>The use and the look: what they open and show (UWSessionUse, UWSessionLook).</summary>
        public IUWUsePort? Use { get; set; }

        /// <summary>The player's cast: the runes' pictures, the waiting spell's prompt and aim (UWSessionCasting).</summary>
        public IUWCastPort? Cast { get; set; }

        /// <summary>The level's pictures: its build, the player drawn in his new place, its music (UWLevelBuild,
        /// UWSessionTravelSeat).</summary>
        public IUWLevelPort? Level { get; set; }

        /// <summary>The things' pictures in the world: hidden, drawn again, their effects, a blast's (UWLevelWorld and its
        /// parts, UWThingDestruction).</summary>
        public IUWWorldPort? World { get; set; }

        /// <summary>The creatures' blows as they are seen and heard, a remote camera's eye, the fight's music
        /// (UWLevelCreatures).</summary>
        public IUWCreaturePort? Creatures { get; set; }

        /// <summary>The motion's pictures and sounds, and the engine's modern motor (UWSessionMotion).</summary>
        public IUWMotionPort? Motion { get; set; }

        /// <summary>The traps' pictures and sounds (UWSessionTraps).</summary>
        public IUWTrapPort? Traps { get; set; }

        /// <summary>The cutscene's picture (UWSessionSequence).</summary>
        public IUWSequencePort? Sequence { get; set; }

        /// <summary>The won game's end screens and the main menu (UWEndFlow, UWSessionDeathSeat).</summary>
        public IUWEndPort? End { get; set; }

        /// <summary>The view the flight into the moongate takes over (UWEndgameSequence).</summary>
        public IUWMoongatePort? Moongate { get; set; }

        /// <summary>The Ethereal Void as the screen shows it: the compass (UWGameSession.StepVoid).</summary>
        public IUWVoidPort? Void { get; set; }

        /// <summary>The engine's loops at the stages of the game tick (UWGameSession.Tick, LateTick).</summary>
        public IUWStagesPort? Stages { get; set; }
    }
}

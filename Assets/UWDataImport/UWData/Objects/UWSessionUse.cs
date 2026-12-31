#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>What a use in the world came to.</summary>
    public enum UWUseOutcome
    {
        /// <summary>Out of the hand's reach (player_3duse's line, or silence for the texture map objects).</summary>
        Refused,

        /// <summary>UseObj ran.</summary>
        Used,

        /// <summary>A carried thing with no handler of its own: only UseObj's tail ran (the callers' leftovers follow -
        /// the modern menu's "You cannot use that.").</summary>
        Plain
    }

    /// <summary>What a use of a carried thing does (UseObj with how 1).</summary>
    public enum UWCarriedBranch
    {
        /// <summary>No handler of its own: only the tail.</summary>
        Nothing,

        /// <summary>UseCont: the bag opens in the pack's rows.</summary>
        Container,

        /// <summary>UseCont on the rune bag (class 0xF): the runes are shown.</summary>
        RuneBag,

        /// <summary>UseLight: lit into a hand or put out.</summary>
        Light,

        /// <summary>UseWand: its spell, one charge (no tail).</summary>
        Wand,

        /// <summary>UseFood: eaten or drunk.</summary>
        Food,

        /// <summary>UseThing: "Use ... on what?", the thing waits for its target (key, lockpick, pole, anvil, oil, bones ...).</summary>
        UseOn,

        /// <summary>UseUnique's burning incense: its vision, debris after.</summary>
        Incense,

        /// <summary>The first game's exploding book.</summary>
        ExplodingBook,

        /// <summary>UseMagic's bedroll: the night in it.</summary>
        Bedroll,

        /// <summary>The mandolin or the flute played.</summary>
        Instrument,

        /// <summary>The leeches.</summary>
        Leeches,

        /// <summary>The first game's silver seed planted.</summary>
        Seed,

        /// <summary>The fishing pole.</summary>
        FishingPole,

        /// <summary>UseBook's map.</summary>
        Map,

        /// <summary>The second game's bit of a map.</summary>
        MapScrap,

        /// <summary>UseBook: read, an enchanted scroll cast (no tail).</summary>
        Read,

        /// <summary>The second game's pocketwatch.</summary>
        Watch,

        /// <summary>The second game's storage crystal.</summary>
        Crystal,

        /// <summary>The second game's stoppered bottle.</summary>
        Bottle,

        /// <summary>The second game's horn.</summary>
        Horn
    }

    /// <summary>What UseObj's dispatch does with a thing used from the world (how 0).</summary>
    public enum UWUseBranch
    {
        /// <summary>No handler of its own: only the tail (the use trigger and the thing's spell), unless the class has none.</summary>
        Nothing,

        /// <summary>UseRect's minor 0 and the moving door: opened or closed, a locked one says so.</summary>
        Door,

        /// <summary>UseCont: a locked one says so, else it is emptied onto the floor (DumpTheBag).</summary>
        Container,

        /// <summary>UseRect's minor 1 barrel or chest: emptied as a container (the second game counts its owner).</summary>
        BarrelOrChest,

        /// <summary>UseLight with how 0: "Lights may only be used if equipped."</summary>
        LightLine,

        /// <summary>UseUtil's anvil and pole: the use-on mode asks for their target.</summary>
        UseOn,

        /// <summary>UseUnique's burning incense: its vision, and it becomes debris.</summary>
        Incense,

        /// <summary>UseMagic's fountain, or the animation over it: its spell and its line.</summary>
        Fountain,

        /// <summary>The first game's glowing rock joins the carried one.</summary>
        GlowingRock,

        /// <summary>The first game's cauldron: "The cauldron is empty."</summary>
        Cauldron,

        /// <summary>The first game's shrine: the mantra.</summary>
        Shrine,

        /// <summary>A lever, a switch picture or a button moves.</summary>
        WallControl,

        /// <summary>The second game's bed: the night.</summary>
        Bed,

        /// <summary>RectLook with look -1: a bridge, a gravestone or a plaque speaks.</summary>
        RectLook,

        /// <summary>The second game's flam or tym rune.</summary>
        Rune,

        /// <summary>The first game's silver tree, taken back as a seed.</summary>
        SilverTree,

        /// <summary>The second game's stoppered bottle and horn: UseUnique works them from the world as from the pack (the
        /// tool's body).</summary>
        Tool
    }

    /// <summary>
    /// THE PORT OF A USE IN THE WORLD: the core decides what a use does, the
    /// port shows what it opens - the use-on mode, a picture's look text, the incense's vision - and reaches what is the front
    /// end's (the door's key and lock, the container's dump). Each game's port answers every member: a member the other game's
    /// dispatch never reaches (the incense) does what that game's own path would do.
    /// </summary>
    public interface IUWUsePort
    {
        /// <summary>A sound at the thing.</summary>
        void PlaySoundAt(int effect, UWObject? obj);

        /// <summary>Whether a carried key that fits unlocks a door by itself (the modern scheme's convenience and the
        /// player's switch for it, UWDoorUse).</summary>
        bool KeyUsedAutomatically { get; }

        /// <summary>The use-on mode of a thing lying in the world (the anvil, the pole).</summary>
        void BeginUseOn(UWObject tool);

        /// <summary>The look text of a bridge, a gravestone or a plaque (RectLook with look -1).</summary>
        void RectLook(UWObject picture);

        /// <summary>Whether what the hand picks up goes into the bags first (the modern scheme) instead of onto the
        /// pointer.</summary>
        bool PicksUpIntoBags { get; }

        // ------------------------------------------------- The carried use

        /// <summary>UseCont from the pack: the bag opens in the pack's rows (the classic panel).</summary>
        void OpenContainer(UWObject bag);

        /// <summary>The rune bag: the runes shown (the classic panel turns, the modern rune panel opens).</summary>
        void OpenRuneBag(UWObject runeBag);

        /// <summary>UseThing from the pack: the thing waits for its target (the port knows from where the use came).</summary>
        void BeginUseOnCarried(UWObject tool);

        /// <summary>Where the piece of the carried use at hand leaves from when it is used up: the classic click's source
        /// slot, or wherever it lies (the first game's bodies, UWItemUse).</summary>
        UWUsedFrom UsedFrom { get; }

        /// <summary>A piece is used up out of the slot the classic click hit - one of a stack.</summary>
        void UseUpClicked(UWObject item);

        /// <summary>The map screen.</summary>
        void OpenMap();

        /// <summary>The first game's read of a book or scroll without a spell (the text, the cutscene, the recipe); false when
        /// it is nothing to read.</summary>
        bool ReadBook(UWObject book);

        /// <summary>The second game's read: the text, the header or the cutscene (UWReadRulesUw2).</summary>
        void ShowReading(UWObject book, UWReadRulesUw2.Reading read);

        /// <summary>A tool of the front end's: the instruments in both games, the second game's bottle, its horn and its things
        /// that ask for a target. False when nothing came of it (an instrument is played already).</summary>
        bool UseTool(UWObject tool);

        // ------------------------------------------------- Look and talk

        /// <summary>The look's lines at a thing lying in the world: its description from its picture, a gravestone's or a
        /// window's picture, SpecialLook's line (UWSessionLook.LookAtWorld).</summary>
        void SayLook(UWObject obj);

        /// <summary>The look's lines at a carried thing: its description with the Lore roll, a book's text
        /// (UWSessionLook.LookAtCarried); Name Enchantment's at a thing it has identified, wherever it lies
        /// (UWMiscSpellRules.NameEnchantment).</summary>
        void SayCarriedLook(UWObject obj);

        /// <summary>Name Enchantment's look at a thing that cannot be identified: its sentence and SpecialLook's line, without
        /// the look's triggers and pictures.</summary>
        void SayPlainLook(UWObject obj, bool carried);

        // ------------------------------------------------- Use-on

        /// <summary>The two-object use ended before its second half acts (unforce_mouse_cursor): the classic pointer lets
        /// go; the modern bag windows let go after the second half, which their caller sees.</summary>
        void UseOnEnded();
    }

    /// <summary>
    /// USEOBJ'S DISPATCH (uw1 obj/USEITEMS.C:79, uw2 obj/OBJUSE.C:48, IDA ObjectUse_seg040 with the door's and container's
    /// UseDoorOrContainer_seg040_352B_2494): one switch over the
    /// thing's major and minor class for both games, the handlers' differences from the game's IUWUseVariant. The tail -
    /// checkTrap with mode 4 and checkSpell - runs after every handler but the wand's, food's and book's (UseObj's trap flag),
    /// and the second game's potions (UseReag).
    /// </summary>
    public sealed class UWUseDispatch
    {
        /// <summary>The barrel (UseRect's minor 1, class 0xB).</summary>
        public const int BarrelId = 0x15B;

        /// <summary>The chest (class 0xD).</summary>
        public const int ChestId = 0x15D;

        /// <summary>The texture map objects, 0x16E and 0x16F: player_3duse says nothing when they are out of reach.</summary>
        public const int TextureMapObjectId = 0x16E;

        /// <summary>UseRect's minor 2 classes 1 and 2: the lever and the switch picture.</summary>
        private const int FirstLeverClass = 1;
        private const int LastLeverClass = 2;

        /// <summary>UseRect's minor 2 class 7: the bed.</summary>
        private const int BedClass = 7;

        /// <summary>RectLook's classes that speak with look -1: the bridge 4, the gravestone 5, the plaque 6.</summary>
        private const int FirstSpeakingClass = 4;
        private const int LastSpeakingClass = 6;

        /// <summary>The moving door (major 7, class 0xF).</summary>
        private const int MovingDoorClass = 0xF;

        /// <summary>The fountain's animation (major 7, class 9).</summary>
        private const int FountainAnimationClass = 9;

        private readonly IUWGameProfile _game;

        /// <summary>The dispatch of one game.</summary>
        public UWUseDispatch(IUWGameProfile game)
        {
            _game = game;
        }

        /// <summary>A barrel or chest not marked as a quantity (UseRect's minor 1, both games).</summary>
        public static bool IsBarrelOrChest(UWObject obj)
        {
            return (obj.ID == BarrelId || obj.ID == ChestId) && !obj.HasQuantity;
        }

        /// <summary>What a use of obj from the world does; tail whether the use trigger and the spell follow.</summary>
        public UWUseBranch Classify(UWObject obj, out bool tail)
        {
            IUWUseVariant variant = _game.Use;

            tail = true;

            if (obj == null)
                return UWUseBranch.Nothing;

            int id = obj.ID;
            int minor = UWObjectIds.Minor(id);
            int inClass = id & 0xF;

            switch (UWObjectIds.Major(id))
            {
                // MAJOR_MISC: the container, the light (a wand from class 8, without the tail), food (without the tail).
                case 2:
                    if (minor == 0)
                        return UWUseBranch.Container;

                    if (minor == 1)
                    {
                        if (inClass < 8)
                            return UWUseBranch.LightLine;

                        tail = false;

                        return UWUseBranch.Nothing;
                    }

                    if (minor == 3)
                        tail = false;

                    return UWUseBranch.Nothing;

                // MAJOR_STUFF: UseUtil's anvil and pole; the second game's UseReag.
                case 3:
                    if (minor <= 1)
                        return id == UWObjectMechanics.AnvilObjectId || id == UWObjectMechanics.PoleObjectId ? UWUseBranch.UseOn : UWUseBranch.Nothing;

                    if (minor == 2 && variant.SkipsTail(id))
                        tail = false;

                    return UWUseBranch.Nothing;

                // MAJOR_SPEC: keys do nothing from the world, UseUnique, UseMagic, the book (without the tail).
                case 4:
                    switch (minor)
                    {
                        case 1:
                            return variant.Unique(id);

                        case 2:
                            return variant.Magic(id);

                        case 3:
                            tail = false;

                            return UWUseBranch.Nothing;

                        default:
                            return UWUseBranch.Nothing;
                    }

                // MAJOR_RECT: UseRect.
                case 5:
                    switch (minor)
                    {
                        case 0:
                            return UWUseBranch.Door;

                        case 1:
                            return variant.Furniture(obj);

                        case 2:
                            if (inClass >= FirstLeverClass && inClass <= LastLeverClass)
                                return UWUseBranch.WallControl;

                            if (inClass == BedClass && _game.Facts.Use.BedSleeps)
                                return UWUseBranch.Bed;

                            return inClass >= FirstSpeakingClass && inClass <= LastSpeakingClass ? UWUseBranch.RectLook : UWUseBranch.Nothing;

                        default:
                            return UWUseBranch.WallControl;
                    }

                // MAJOR_TRAP: the second game's runes.
                case 6:
                    return variant.IsRune(id) ? UWUseBranch.Rune : UWUseBranch.Nothing;

                // MAJOR_ANIMOBJ: the moving door, the first game's silver tree, the fountain's animation.
                case 7:
                    if (inClass == MovingDoorClass)
                        return UWUseBranch.Door;

                    if (variant.IsSilverTree(id))
                        return UWUseBranch.SilverTree;

                    return inClass == FountainAnimationClass ? UWUseBranch.Fountain : UWUseBranch.Nothing;

                default:
                    return UWUseBranch.Nothing;
            }
        }

        /// <summary>The rune bag's class among the containers (0x8F, both games).</summary>
        private const int RuneBagClass = 0xF;

        /// <summary>UseWand acts on classes 8 to 0xB; the broken wands, 0xC to 0xF, do nothing.</summary>
        private const int FirstBrokenWandClass = 0xC;

        /// <summary>
        /// USEOBJ WITH HOW 1, the carried use (uw1 inv/BAGS.C:104 and obj/USEITEMS.C:79,
        /// uw2 inv/BAGS.C:99 and obj/OBJUSE.C:48): the same switch as the world's over the thing's major and minor class, the
        /// handlers' how 1 branches - the container (the rune bag shows its runes), the light, the wand (without the tail),
        /// food (without the tail), UseKey's two-object use; UseUtil, UseReag, UseUnique, UseMagic and UseBook per game
        /// (IUWUseVariant.Carried). tail whether the use trigger and the spell follow.
        /// </summary>
        public UWCarriedBranch ClassifyCarried(UWObject obj, out bool tail)
        {
            tail = true;

            if (obj == null)
                return UWCarriedBranch.Nothing;

            int id = obj.ID;
            int major = UWObjectIds.Major(id);
            int minor = UWObjectIds.Minor(id);
            int inClass = id & 0xF;

            if (major == 2)
            {
                switch (minor)
                {
                    case 0:
                        return inClass == RuneBagClass ? UWCarriedBranch.RuneBag : UWCarriedBranch.Container;

                    case 1:
                        if (inClass < 8)
                            return UWCarriedBranch.Light;

                        tail = false;

                        return inClass < FirstBrokenWandClass ? UWCarriedBranch.Wand : UWCarriedBranch.Nothing;

                    case 3:
                        tail = false;

                        return UWCarriedBranch.Food;
                }
            }

            // UseKey: a key or the lockpick waits for its lock; the lock itself does nothing.
            if (major == 4 && minor == 0)
                return id == UWObjectMechanics.LockpickObjectId || id < UWObjectMechanics.LockObjectId ? UWCarriedBranch.UseOn : UWCarriedBranch.Nothing;

            // UseBook: no tail after a read or a scroll's cast.
            if (major == 4 && minor == 3)
                tail = false;

            if (major == 3 || major == 4 || (major == 2 && minor == 2))
                return _game.Use.Carried(obj, ref tail);

            return UWCarriedBranch.Nothing;
        }
    }

    /// <summary>
    /// THE PLAYER'S USE IN THE WORLD: player_3duse and
    /// UseObj(player, thing, 0) for both games on the session (uw1 and uw2 ui/INTERACT.C, obj/USEITEMS.C, obj/OBJUSE.C).
    /// The reach first (InPickRange and BlockingTerrain from the record: the game's line, silence for the texture map
    /// objects); then the dispatch (UWUseDispatch) and its handler; then the tail - the use trigger (checkTrap mode 4) on the
    /// session's traps and the thing's spell. The picture picks the target and hands it over, the core carries it out at
    /// once. A creature is the caller's to talk to.
    /// </summary>
    public sealed class UWSessionUse
    {
        private readonly UWGameSession _session;

        private readonly UWUseDispatch _dispatch;

        public UWSessionUse(UWGameSession session)
        {
            _session = session;
            _dispatch = new UWUseDispatch(session.Game);
        }

        /// <summary>The front end's port; null without one (the rules run, nothing is shown).</summary>
        private IUWUsePort? Port => _session.Ports.Use;

        /// <summary>The longest mantra (mantra_advance hands wdialog 0x0A).</summary>
        public const int MantraLength = 10;

        /// <summary>
        /// MANTRA_ADVANCE (uw1 game/SKILLS.C:274): "Chant the mantra: " asked as the session's text question
        /// (UWSessionPrompt.AskText, ten letters), and the answer chanted (UWShrineRules.Chant). False when a question
        /// stands. The shrine's use and its talk ask here.
        /// </summary>
        public bool AskMantra()
        {
            return _session.Prompt.AskText(UWShrineRules.Prompt, MantraLength, Chant);
        }

        private void Chant(string mantra)
        {
            UWSessionPresentation shown = _session.Presentation;
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            if (vitals != null)
                _session.ShrineRules.Chant(mantra, vitals, shown.AddGeneralMessage, shown.AddMessage, _session.World.LevelWorld);
        }

        /// <summary>Whether camp can be made by key or button: a character is there and not paralysed (the second game).</summary>
        public bool CanCamp => _session.PlayerState?.Inventory != null && !_session.PlayerState.IsParalysedUw2;

        /// <summary>
        /// PLAYER_KEY_SLEEP (both games' game/SKILLS.C): making camp by key or button - a bedroll carried anywhere
        /// (FindObj) sleeps in it, else on the ground; the night is the session's (UWSessionSleep.Night). Refused while a night is
        /// shown already. False when nothing happened.
        /// </summary>
        public bool Camp()
        {
            if (_session.Program.ClockHolds.IsHeldBy(UWClockHolds.NightHold))
                return false;

            UWInventoryModel? inventory = _session.PlayerState != null ? _session.PlayerState.Inventory : null;

            _session.Sleep.Night(false, inventory != null
                && inventory.FindCarried(item => item.ID == UWSleepRules.BedrollObjectId) != null, false);

            return true;
        }

        // ------------------------------------------------- Use-on

        /// <summary>UseThing's ObjectActing: the thing waiting for what it is used on; null while none waits. The front end
        /// shows it (the classic pointer, the modern bag windows) and picks the target.</summary>
        public UWObject? Waiting { get; private set; }

        /// <summary>
        /// UseThing (obj/OBJUSE.C in both originals): "Use &lt;name&gt; on what?" and the thing waits for its target (input
        /// mode 2). Another thing waiting gives way.
        /// </summary>
        public void BeginUseOn(UWObject obj)
        {
            // UseUtil: taking up the pole is UsingPole and a status pass (FixPlayerEquips), where a worn curse strikes
            // (both games).
            PoleStatusPass(obj);

            Waiting = obj;
            SayLine(_session.Texts.Items.UseOnWhat(obj.ID));
        }

        /// <summary>
        /// The click in the view (mous_in_3d, GIM_TARGET): a thing picked there gets the second half when in reach
        /// (InPickRange and BlockingTerrain from the record, the pole's reach doubled), else "You cannot reach that." - for
        /// every waiting thing, the anvil and oil too (D170 (a)); nothing picked, nothing said. The mode ends in any case.
        /// </summary>
        public void ApplyOnWorld(UWObject target)
        {
            UWObject? obj = Waiting;

            if (obj == null)
                return;

            EndWait();
            ActOnWorld(obj, target);
        }

        /// <summary>The thing's second half on a thing in the world without a wait before (the modern action bar's tool on
        /// the crosshair's target): UseUtil's status pass for the pole, the reach, then the
        /// game's second half; nothing picked, nothing happens.</summary>
        public void UseOnWorld(UWObject obj, UWObject target)
        {
            PoleStatusPass(obj);
            ActOnWorld(obj, target);
        }

        private void ActOnWorld(UWObject obj, UWObject target)
        {
            if (target == null || Port == null)
                return;

            if (_session.PlayerReach.ForUse(target, obj.ID == UWObjectMechanics.PoleObjectId) != UWPlayerReach.Result.Reached)
            {
                Say(_session.Game.Facts.Objects.CannotReachToTakeString);

                return;
            }

            _session.Game.Use.ActOn(_session, Port, obj, target, false);
        }

        /// <summary>
        /// The click in the pack (mous_in_inv, GIM_TARGET): a thing gets the second half, which ends the mode itself - but the
        /// pole's (UsePoleOn clears neither the pointer nor the input mode, in both games, D170 (a)); an empty place (null)
        /// ends it.
        /// </summary>
        public void ApplyOnCarried(UWObject target)
        {
            UWObject? obj = Waiting;

            if (obj == null)
                return;

            if (target == null || obj.ID != UWObjectMechanics.PoleObjectId)
                EndWait();

            if (target != null && Port != null)
                _session.Game.Use.ActOn(_session, Port, obj, target, true);
        }

        /// <summary>The mode ends without a target (the right button, Escape, the scheme left): the thing stays where it is.</summary>
        public void CancelUseOn()
        {
            EndWait();
        }

        private void PoleStatusPass(UWObject obj)
        {
            if (obj.ID == UWObjectMechanics.PoleObjectId)
                _session.PlayerState.Host?.RequestStatusPass();
        }

        private void EndWait()
        {
            if (Waiting == null)
                return;

            Waiting = null;
            Port?.UseOnEnded();
        }

        /// <summary>
        /// Uses obj lying in the world: by the player's hand (the reach measured) or, byHand false, by a rule that works
        /// it from afar (the second game's pole on a switch).
        /// </summary>
        public UWUseOutcome Use(UWObject obj, bool byHand = true)
        {
            if (obj == null)
                return UWUseOutcome.Refused;

            IUWUseVariant use = _session.Game.Use;
            UWUseFacts useFacts = _session.Game.Facts.Use;

            // player_3duse: InPickRange and BlockingTerrain, else the line - but for the texture map objects.
            if (byHand && _session.PlayerReach.ForUse(obj, false) != UWPlayerReach.Result.Reached)
            {
                if ((obj.ID & 0x1FE) != UWUseDispatch.TextureMapObjectId)
                    Say(useFacts.UnableToUseString);

                return UWUseOutcome.Refused;
            }

            UWUseBranch branch = _dispatch.Classify(obj, out bool tail);
            bool triggered = false;

            switch (branch)
            {
                case UWUseBranch.Door:
                    _session.DoorUse.Use(obj, Port);
                    break;

                case UWUseBranch.Container:
                    _session.ContainerUse.Use(obj, true, SayLine);
                    break;

                // The second game's owner counts it once more (player_did_bad after DumpTheBag's own; a locked one too).
                case UWUseBranch.BarrelOrChest:
                    _session.ContainerUse.Use(obj, true, SayLine);

                    if (useFacts.BarrelOwnerCounts && CanHaveOwner(obj) && _session.World.LevelWorld != null)
                        _session.TheftRules.PlayerDidBad(obj.Owner, SayLine);

                    break;

                case UWUseBranch.LightLine:
                    Say(useFacts.LightsOnlyEquippedString);
                    break;

                case UWUseBranch.UseOn:
                    Port?.BeginUseOn(obj);
                    break;

                case UWUseBranch.Incense:
                    BurnIncense(obj);
                    break;

                case UWUseBranch.Fountain:
                    UseFountain(obj, use);
                    break;

                case UWUseBranch.GlowingRock:
                    GatherGlowingRock(obj);
                    break;

                case UWUseBranch.Cauldron:
                    Say(UWObjectMechanics.CauldronMessageIndex);
                    break;

                case UWUseBranch.Shrine:
                    AskMantra();
                    break;

                case UWUseBranch.WallControl:
                    triggered = Port != null && use.MoveWallControl(_session, obj, Port);
                    break;

                case UWUseBranch.Bed:
                    _session.Sleep.Night(false, true, true);
                    break;

                case UWUseBranch.RectLook:
                    _session.Look.RectLook(obj);
                    break;

                case UWUseBranch.Tool:
                    Port?.UseTool(obj);
                    break;

                // The rune is gone when it has worked (UseRune); nothing follows it.
                case UWUseBranch.Rune:
                    if (_session.Casting.Caster is UWPlayerCaster toucher)
                        _session.RuneRulesUw2.Touch(obj, null, toucher);

                    return UWUseOutcome.Used;

                // using_punt took it: UseObj returns at once, without the tail.
                case UWUseBranch.SilverTree:
                    if (_session.SilverTreeRules.Take(obj, Port != null && Port.PicksUpIntoBags))
                        return UWUseOutcome.Used;

                    break;
            }

            if (tail)
            {
                IUWTrapHosts? hosts = _session.World.Traps.Hosts;

                if (!triggered && hosts != null)
                    _session.Game.Traps.SetOff(_session, UWTriggerKind.Use, obj, -1, -1, UWTrapRules.Setter.Player, 0, hosts);

                use.CheckSpell(_session, obj);
            }

            return UWUseOutcome.Used;
        }

        /// <summary>
        /// USES A CARRIED THING (UseObj with how 1): in a conversation only a container
        /// answers (UseObj's inplist->mode 4; the rune bag neither, as in the original); then the dispatch
        /// (UWUseDispatch.ClassifyCarried), the handler - the container, the rune bag, the light, the two-object use through
        /// the port, the rest the game's bodies (IUWUseVariant.UseCarried) - and the tail. A weapon in the weapon hand is
        /// the caller's to toggle before (inv/BAGS.C's case 8 and 9). Plain when the thing has no handler of its own.
        /// </summary>
        public UWUseOutcome UseCarried(UWObject obj)
        {
            if (obj == null)
                return UWUseOutcome.Refused;

            IUWUseVariant use = _session.Game.Use;
            UWUseFacts useFacts = _session.Game.Facts.Use;
            UWCarriedBranch branch = _dispatch.ClassifyCarried(obj, out bool tail);

            if (_session.Program.ClockHolds.IsTalking && branch != UWCarriedBranch.Container)
                return UWUseOutcome.Refused;

            bool own = true;

            switch (branch)
            {
                case UWCarriedBranch.Nothing:
                    own = false;
                    break;

                case UWCarriedBranch.Container:
                    Port?.OpenContainer(obj);
                    break;

                case UWCarriedBranch.RuneBag:
                    Port?.OpenRuneBag(obj);
                    break;

                case UWCarriedBranch.Light:
                    ToggleLight(obj);
                    break;

                case UWCarriedBranch.UseOn:
                    Port?.BeginUseOnCarried(obj);
                    break;

                default:
                    own = Port != null && use.UseCarried(_session, Port, obj, branch);
                    break;
            }

            // A spell cast on use (a ring's) counts as the thing's own: the modern menu then says nothing.
            if (tail && CarriedTail(obj))
                own = true;

            return own ? UWUseOutcome.Used : UWUseOutcome.Plain;
        }

        /// <summary>A CARRIED LIGHT IS LIT OR PUT OUT (UseLight of both originals; the rule is UWItemUse.ToggleLight): lit into a
        /// free hand or shoulder, the game's line where it cannot, the game's sound after the lighting.</summary>
        public bool ToggleLight(UWObject light)
        {
            int sound = _session.Game.Facts.Use.LightSound;

            return _session.ItemUse.ToggleLight(light, _session.World.Data, _session.PlayerState.Inventory, Say, () =>
            {
                if (sound >= 0)
                    Port?.PlaySoundAt(sound, null);
            });
        }

        /// <summary>UseObj's tail after a carried use: checkTrap with mode 4 (the player's search skill) on the session's
        /// traps, then checkSpell with how 1 (IUWUseVariant.CheckCarriedSpell). The modern bags call it after opening a bag themselves. True
        /// when a spell was cast.</summary>
        public bool CarriedTail(UWObject obj)
        {
            CarriedTrap(obj);

            return Port != null && _session.Game.Use.CheckCarriedSpell(_session, Port, obj);
        }

        /// <summary>checkTrap with mode 4 on a carried thing: its use trigger, with the player's search skill, on the session's
        /// traps.</summary>
        public void CarriedTrap(UWObject obj)
        {
            IUWTrapHosts? hosts = _session.World.Traps.Hosts;
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            if (hosts != null && vitals != null)
                _session.Game.Traps.SetOff(_session, UWTriggerKind.CarriedUse, obj, -1, -1, UWTrapRules.Setter.Player,
                    vitals.Skills.GetSkill(UWSkill.Search), hosts);
        }

        /// <summary>Burning incense on the floor: the vision plays and the block becomes debris where it lies (UWItemUse.
        /// BurnIncense) - the record keeps its place, its picture is put down anew, and its place in the tile's list too
        /// (UseUnique's SET_ITEM; UWWorldEdit.Arrival.InPlace). The second game's dispatch never comes here
        /// (IUWUseVariant.Unique).</summary>
        private void BurnIncense(UWObject incense)
        {
            UWSessionWorld world = _session.World;
            int tileX = incense.TileX;
            int tileY = incense.TileY;
            int listIndex = world.Edit.ListIndexOf(incense);

            _session.ItemUse.BurnIncense(incense, world.Data, null);

            if (world.OwnWorld.Objects.Remove(incense))
                world.BuiltPlacement?.PlaceResting(incense, tileX, tileY, UWWorldEdit.Arrival.InPlace, listIndex);
        }

        /// <summary>UseMagic's fountain: its spell on the player (inanimate_spell), then its line.</summary>
        private void UseFountain(UWObject obj, IUWUseVariant use)
        {
            List<UWObject?>? master = _session.World.CurrentLevel != null ? _session.World.CurrentLevel.Masterlist : null;
            int line = use.FountainLine(_session, obj, master, out bool cast, out int major, out int minor);

            if (line < 0)
                return;

            if (cast)
                _session.Casting.CastByClass(major, minor);

            Say(line);
        }

        /// <summary>The first game's glowing rock joins the carried one (UseMagic with how 0, the touch's branch) and leaves
        /// its tile; nothing when none is carried.</summary>
        private void GatherGlowingRock(UWObject rock)
        {
            UWInventoryModel? inventory = _session.PlayerState.Inventory;
            UWSessionWorld world = _session.World;

            if (inventory == null || world.CurrentLevel == null || !_session.GlowingRockRules.TryGather(rock, world.CurrentLevel))
                return;

            world.OwnWorld.Objects.Remove(rock);
            inventory.NotifyChanged();
        }

        private bool CanHaveOwner(UWObject obj)
        {
            UWCommonObjectProperties? props = _session.Data != null ? _session.Data.CommonObjectProperties : null;

            return props != null && props.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry) && entry.CanHaveOwner;
        }

        private void Say(int generalString)
        {
            _session.Presentation.AddGeneralMessage(generalString);
        }

        private void SayLine(string line)
        {
            _session.Presentation.AddMessage(line);
        }
    }
}

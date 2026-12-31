#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE STEPS OF TAKING AND PUTTING DOWN WHERE THE GAMES PART:
    /// player_3dget and ReturnObject are the same routine in both originals (ui/INTERACT.C, combat/MISSILE.C) but for these
    /// lines - the strings and the sound without room, the window the pointer throws from, the second game's guarded book
    /// and pressure plates, each game's moonstone. The one path is UWSessionHand.
    /// </summary>
    public interface IUWHandVariant
    {
        /// <summary>player_3dget before player_grabbed: the second game's guarded book, then the moonstone leaves the
        /// player's record of where it lies. say gives the owners' lines.</summary>
        void BeforeGrabbed(UWGameSession session, UWObject obj, Action<string> say);

        /// <summary>After ReturnObject (the first game's DropOrThrowByPlayer, the second game's DoSpecialActions 0x17): a
        /// moonstone put into the world, or what holds one, is noted on this level.</summary>
        void OnPutIntoWorld(UWGameSession session, UWObject obj);
    }

    /// <summary>
    /// The hand's facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWHandVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWHandFacts
    {
        public UWHandFacts(int noSpaceToDropString, int noSpaceSound, int noSpaceVolume, int throwRow, int aimCentreX, int aimCentreY, bool checksPlates)
        {
            NoSpaceToDropString = noSpaceToDropString;
            NoSpaceSound = noSpaceSound;
            NoSpaceVolume = noSpaceVolume;
            ThrowRow = throwRow;
            AimCentreX = aimCentreX;
            AimCentreY = aimCentreY;
            ChecksPlates = checksPlates;
        }

        /// <summary>"There is no space to drop that." in the game's block 1, the port's numbering (ReturnObject's
        /// game_sprint: 0xFD in the first game, 0x10D in the second).</summary>
        public int NoSpaceToDropString { get; }

        /// <summary>ReturnObject's sound without room: play_effect_here(0xF, 0x40, -10) in the first game (uw1
        /// combat/MISSILE.C), (0x2D, 0x40, 0) in the second.</summary>
        public int NoSpaceSound { get; }

        /// <summary>The volume NoSpaceSound plays at, added to the effect's own.</summary>
        public int NoSpaceVolume { get; }

        /// <summary>player_settr's last test: from this row of the view window up (Y from its bottom) a thing on the
        /// pointer is thrown, below it is dropped.</summary>
        public int ThrowRow { get; }

        /// <summary>The view window's centre the throw's aim is measured from (player_settr; UWPlayerRangedRules).</summary>
        public int AimCentreX { get; }

        /// <summary>The window centre's row.</summary>
        public int AimCentreY { get; }

        /// <summary>The second game's check_pplate after a take (release, 0xF) and a drop (enter, 7).</summary>
        public bool ChecksPlates { get; }
    }

    /// <summary>The first game's steps (uw1 ui/INTERACT.C, combat/MISSILE.C).</summary>
    public sealed class UWHandVariantUw1 : IUWHandVariant
    {
        /// <summary>The view window's row a throw starts from (UWPlayerThrow's threshold 0x25).</summary>
        public const int ThrowWindowRow = 0x25;

        /// <summary>0xFD in the original's block 1.</summary>
        public const int NoSpaceString = 0xFD + 1;

        /// <summary>play_effect_here(0xF, 0x40, -10) (uw1 combat/MISSILE.C:229).</summary>
        public const int NoSpaceSoundVolume = -10;

        public void BeforeGrabbed(UWGameSession session, UWObject obj, Action<string> say)
        {
            session.MoonstoneRules.OnTakenFromWorld(obj);
        }

        public void OnPutIntoWorld(UWGameSession session, UWObject obj)
        {
            session.MoonstoneRules.OnPutIntoWorld(obj, session.World.LevelIndex + 1);
        }

        /// <summary>This game's UWHandFacts.</summary>
        public static readonly UWHandFacts Facts = new UWHandFacts(
            noSpaceToDropString: NoSpaceString,
            noSpaceSound: UWSoundEffectId.Landing,
            noSpaceVolume: NoSpaceSoundVolume,
            throwRow: ThrowWindowRow,
            aimCentreX: UWPlayerRangedRules.ViewCentreX,
            aimCentreY: UWPlayerRangedRules.ViewCentreY,
            checksPlates: false);
    }

    /// <summary>The second game's steps (uw2 ui/INTERACT.C, combat/MISSILE.C); its classic layout's MissileAim refers
    /// to the window's numbers here.</summary>
    public sealed class UWHandVariantUw2 : IUWHandVariant
    {
        /// <summary>uw2 combat/MISSILE.C:71 return y &gt;= 0x2A.</summary>
        public const int ThrowWindowRow = 0x2A;

        /// <summary>uw2 combat/MISSILE.C:68 (x - 0x68) * 5 / 0xD + 1.</summary>
        public const int AimWindowCentreX = 0x68;

        /// <summary>uw2 combat/MISSILE.C:70 (y - 0x40) / 6.</summary>
        public const int AimWindowCentreY = 0x40;

        /// <summary>0x10D in the original's block 1 (MISSILE.C ReturnObject).</summary>
        public const int NoSpaceString = 0x10D + 1;

        /// <summary>player_3dget's book: 0x138 with its door bit (quests[26] bit 2, player_did_bad(0x1C)).</summary>
        public const int GuardedBookId = 0x138;

        public const int GuardedBookQuest = 106;

        public const int GuardedBookOwner = 0x1C;

        public void BeforeGrabbed(UWGameSession session, UWObject obj, Action<string> say)
        {
            UWPlayerRecordUw2? file = session.PlayerState.Record.FileUw2;

            if (obj.ID == GuardedBookId && obj.DoorDirection && file != null)
            {
                file.SetQuest(GuardedBookQuest, 1);
                session.TheftRules.PlayerDidBad(GuardedBookOwner, say);
            }

            file?.Moonstones.OnTakenFromWorld(obj, session.World.LevelIndex + 1);
        }

        public void OnPutIntoWorld(UWGameSession session, UWObject obj)
        {
            session.PlayerState.Record.FileUw2?.Moonstones.OnPutIntoWorld(obj, session.World.LevelIndex + 1);
        }

        /// <summary>This game's UWHandFacts.</summary>
        public static readonly UWHandFacts Facts = new UWHandFacts(
            noSpaceToDropString: NoSpaceString,
            noSpaceSound: UWCombatVariantUw2.Facts.NoRoomSound,
            noSpaceVolume: 0,
            throwRow: ThrowWindowRow,
            aimCentreX: AimWindowCentreX,
            aimCentreY: AimWindowCentreY,
            checksPlates: true);
    }
}

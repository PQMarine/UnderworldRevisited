using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cleanup step 2.7 (2026-10-14): the game session. Two sessions share nothing (no store, no
    /// holder, no list is the same object, and what one session's statics write the other does not
    /// read), and starting a game - New Game, Load, New Game again - resets every session-owned
    /// value, the three B21 leaks (lava quirk, cast pause, light colours) included. Every value is
    /// read back through the old static facades, so the check also proves they forward.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckSession(CheckContext pOContext)
        {
            Check.Group("Game session (UWGameSession: two sessions share nothing, a start resets everything)");

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                fCheckSessionsShareNothing(pOContext);
                fCheckSessionStartResets(pOContext);
                fCheckSessionPlayer(pOContext);
                fCheckLightAsStatus();
                fCheckSessionAvatar(pOContext);
                fCheckPlayerHostAttach(pOContext);
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static void fCheckSessionsShareNothing(CheckContext pOContext)
        {
            DataImport lOData = pOContext.Data;
            UWGameSession lOFirst = new UWGameSession(lOData.GameData);
            UWGameSession lOSecond = new UWGameSession(lOData.GameData);

            // Structurally: every store, holder and list of one session is its own object.
            List<string> lsShared = new List<string>();

            fCollectShared(lOFirst, lOSecond, "session", lsShared, 0);

            Check.Bool("session: two sessions share no object (" + string.Join(", ", lsShared) + ")", lsShared.Count == 0, true);
            Check.Bool("session: both run on the same installation", ReferenceEquals(lOFirst.Data, lOSecond.Data), true);

            // Behaviourally: what the statics write into one is not read from the other.
            UWGameSession.MakeCurrent(lOFirst);

            string lsEmpty = fDescribeSession();

            fDirtySession(pOContext);

            string lsDirty = fDescribeSession();

            Check.Bool("session: the statics write into the current session", lsDirty != lsEmpty, true);

            UWGameSession.MakeCurrent(lOSecond);
            Check.Str("session: the second session still reads empty", fDescribeSession(), lsEmpty);

            UWGameSession.MakeCurrent(lOFirst);
            Check.Str("session: the first session kept its values", fDescribeSession(), lsDirty);
        }

        /// <summary>
        /// Cleanup plan 2 phase E step E2a (2026-12-04): the session's player. A new session has none; what one is
        /// handed the other does not hold; a cleared one answers nothing. And the player's light, whose rule moved
        /// from UWLighting into the core with this step: the larger of the carried and the cast brightness, the remote
        /// views' 6, the place's minimum where it counts, the cap at SHADES.DAT's eight entries.
        /// </summary>
        private static void fCheckSessionPlayer(CheckContext pOContext)
        {
            DataImport lOData = pOContext.Data;
            UWGameSession lOFirst = new UWGameSession(lOData.GameData);
            UWGameSession lOSecond = new UWGameSession(lOData.GameData);
            UWSessionPlayer lOPlayer = lOFirst.PlayerState;

            Check.Bool("session player: a new session has no vitals, status, inventory or motion",
                lOPlayer.Vitals == null && lOPlayer.Status == null && lOPlayer.Inventory == null && lOPlayer.Motion == null, true);

            // The light is the session player's own from the start (G-f2), with the data's light sources.
            UWPlayerLight lOLight = lOPlayer.Light;

            Check.Bool("session player: a new session makes its own light, with OBJECTS.DAT's sources",
                lOLight != null && !ReferenceEquals(lOLight, lOSecond.PlayerState.Light)
                && ReferenceEquals(lOLight.ObjectProperties, lOData.ObjectProperties), true);

            UWPlayerVitals lOVitals = new UWPlayerVitals(null);
            UWArmourProtection.Status lOStatus = new UWArmourProtection.Status();
            UWInventoryModel lOInventory = new UWInventoryModel(() => lOData, () => null);

            lOPlayer.TakeVitals(lOVitals, lOStatus);
            lOPlayer.TakeInventory(lOInventory);

            Check.Bool("session player: it holds the very objects it was handed",
                ReferenceEquals(lOPlayer.Vitals, lOVitals) && ReferenceEquals(lOPlayer.Status, lOStatus) && ReferenceEquals(lOPlayer.Inventory, lOInventory)
                && ReferenceEquals(lOPlayer.Light, lOLight), true);
            Check.Bool("session player: the other session holds none of them",
                lOSecond.PlayerState.Vitals == null && lOSecond.PlayerState.Status == null && lOSecond.PlayerState.Inventory == null, true);

            // The inventory's carried light reaches the session's light (G-f2; UWLighting heard it until then).
            lOInventory.ApplyCarriedLight();
            Check.Int("session player: an inventory with no burning light leaves the light dark", lOLight.CarriedLightObjectId, 0);
            Check.Bool("session player: each session has its own", ReferenceEquals(lOFirst.PlayerState, lOSecond.PlayerState), false);

            // The view's pitch (step E2c): straight ahead in a new session, each session's own, straight again once cleared.
            Check.Int("session player: a new session looks straight ahead", lOPlayer.ViewPitch, 0);
            lOPlayer.Pitch.Take(-0x400);
            Check.Int("session player: it holds the view's pitch it was handed", lOPlayer.ViewPitch, -0x400);
            Check.Int("session player: the other session's view is not tilted with it", lOSecond.PlayerState.ViewPitch, 0);

            lOPlayer.Clear();
            Check.Bool("session player: cleared, it answers nothing and its light is a fresh one",
                lOPlayer.Vitals == null && lOPlayer.Status == null && lOPlayer.Inventory == null && lOPlayer.Motion == null
                && lOPlayer.Light != null && !ReferenceEquals(lOPlayer.Light, lOLight)
                && ReferenceEquals(lOPlayer.Light.ObjectProperties, lOData.ObjectProperties) && lOPlayer.ViewPitch == 0, true);

            // The light's rule.
            const int liLitTorch = 0x95;
            int liTorch = lOData.ObjectProperties != null ? lOData.ObjectProperties.GetLightBrightness(liLitTorch) : 0;
            UWPlayerLight lOSeen = new UWPlayerLight();

            Check.Int("player light: nothing carried, nothing cast is level 0", lOSeen.RuleLevel, 0);

            lOSeen.CarriedLightObjectId = liLitTorch;
            Check.Int("player light: a carried source is dark without the data", lOSeen.RuleLevel, 0);

            lOSeen.ObjectProperties = lOData.ObjectProperties;
            Check.Int("player light: the carried source's brightness is OBJECTS.DAT's", lOSeen.CarriedBrightness, liTorch);
            Check.Int("player light: and the level with it", lOSeen.RuleLevel, liTorch);

            lOSeen.MagicBrightness = 5;
            Check.Int("player light: the larger of carried and cast, not their sum", lOSeen.RuleLevel, Math.Max(liTorch, 5));

            lOSeen.CarriedLightObjectId = 0;
            lOSeen.MagicBrightness = 3;
            lOSeen.LevelMinimum = 4;
            Check.Int("player light: the place's minimum lifts the rules' level", lOSeen.RuleLevel, 4);
            Check.Int("player light: a picture that draws it as ambient leaves it out", lOSeen.Level(false), 3);

            lOSeen.RoamingSight = true;
            Check.Int("player light: Roaming Sight sees by level 6", lOSeen.RuleLevel, UWMiscSpellRules.RemoteViewLightLevel);

            lOSeen.RoamingSight = false;
            lOSeen.CrystalBallViews = 1;
            Check.Int("player light: a crystal ball's vision too", lOSeen.RuleLevel, UWMiscSpellRules.RemoteViewLightLevel);

            lOSeen.LevelMinimum = 7;
            Check.Int("player light: a minimum above the remote view's 6 wins", lOSeen.RuleLevel, 7);

            lOSeen.CrystalBallViews = 0;
            lOSeen.LevelMinimum = UWDarknessUw2.NoMinimum;
            lOSeen.MagicBrightness = 12;
            Check.Int("player light: capped at SHADES.DAT's last entry", lOSeen.RuleLevel, UWShades.EntryCount - 1);
            Check.Int("player light: the brightness itself is not capped", lOSeen.Brightness(true), 12);

            lOSeen.MagicBrightness = 0;
            Check.Int("player light: no minimum is not a negative level", lOSeen.RuleLevel, 0);

            lOSeen.FullBrightness = true;
            Check.Int("player light: the debug's full brightness is the last entry", lOSeen.RuleLevel, UWShades.EntryCount - 1);
        }

        /// <summary>
        /// THE LIGHT AS THE PLAYER'S STATUS (cleanup plan 2 phase E step E3g, 2026-12-05): the session's player writes the
        /// status's brightness on every refresh and Roaming Sight from the vitals' active spells into its light, in both
        /// games - each game's component wrote them into UWLighting before. Whichever of host, vitals and light comes last
        /// brings the light up to date; a change is told once, none for the same value; after the scene nothing is heard.
        /// </summary>
        private static void fCheckLightAsStatus()
        {
            UWSessionPlayer lOPlayer = new UWSessionPlayer();
            UWPlayerHost lOHost = new UWPlayerHost(false, 1);
            UWPlayerLight lOLight = lOPlayer.Light;
            int liTold = 0;

            lOLight.Changed += () => liTold++;
            lOHost.Status.Brightness = 3;
            lOPlayer.TakeHost(lOHost);
            Check.Str("light as status: the player's light takes a host's status's brightness at once, told once",
                lOLight.MagicBrightness + " " + liTold, "3 1");

            lOHost.Status.Brightness = 5;
            lOHost.RefreshStatus();
            Check.Str("light as status: a refresh of the status brings its brightness", lOLight.MagicBrightness + " " + liTold, "5 2");

            lOHost.RefreshStatus();
            Check.Int("light as status: the same brightness again is not told", liTold, 2);

            UWPlayerVitals lOVitals = new UWPlayerVitals(new FakeVitalsHost());

            lOPlayer.TakeVitals(lOVitals, lOHost.Status);
            Check.Bool("light as status: vitals without Roaming Sight leave the light at the status's",
                !lOLight.RoamingSight && lOLight.RuleLevel == 5, true);

            lOVitals.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, 3);
            Check.Str("light as status: Roaming Sight cast lights the view at level 6 at once",
                lOLight.RoamingSight + " " + lOLight.RuleLevel + " " + liTold, "True " + UWMiscSpellRules.RemoteViewLightLevel + " 3");

            lOVitals.EndAllSpells();
            Check.Str("light as status: its end takes it away", lOLight.RoamingSight + " " + lOLight.RuleLevel, "False 5");

            // New vitals that hold the spell already (the second game's load): the light takes it when they are handed.
            UWPlayerVitals lOLoaded = new UWPlayerVitals(new FakeVitalsHost());

            lOLoaded.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, 3);
            lOPlayer.TakeVitals(lOLoaded, lOHost.Status);
            Check.Bool("light as status: vitals handed with Roaming Sight running light the view", lOLight.RoamingSight, true);

            lOVitals.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, 3);
            lOVitals.EndAllSpells();
            Check.Bool("light as status: the vitals handed before are no longer heard", lOLight.RoamingSight, true);

            lOPlayer.Clear();
            lOHost.Status.Brightness = 1;
            lOHost.RefreshStatus();
            lOLoaded.EndAllSpells();
            Check.Str("light as status: after the scene neither host nor vitals reach the light",
                lOLight.MagicBrightness + " " + lOLight.RoamingSight, "5 True");
        }

        /// <summary>
        /// Cleanup plan 2 phase E step E2b (2026-12-04): the core's avatar, IUWPlayerAvatar from the session's player
        /// with no scene. Without a motion core there is no body and every answer is the empty one; with one the
        /// spots are the core's tile and cell at the floor's and the feet's height, the place and the heading the
        /// core's, and the vitals, the inventory and the immunities the session's player's.
        /// </summary>
        /// <summary>
        /// ONE PLAYER HOST, STEP H2 (2026-12-15): UWPlayerHost.Attach hands the vitals and itself to the session with the
        /// game's wear, and wires the shared events - here the five-minute block, which the session trace's 90 seconds do
        /// not reach: once in 24 player ticks it asks the game's world (UWPlayerHostRules.FiveMinuteBlock), and the swim
        /// check runs on every tick with the game's row after it.
        /// </summary>
        private static void fCheckPlayerHostAttach(CheckContext pOContext)
        {
            UWGameSession lOSession = new UWGameSession(pOContext.Data.GameData);
            UWGameSession.MakeCurrent(lOSession);

            HostPolicyStub lOPolicy = new HostPolicyStub { Data = pOContext.Data };
            UWPlayerHost lOHost = new UWPlayerHost(true, UWPlayerTick.PitTicks);

            lOHost.Use(lOPolicy);

            UWPlayerVitals lOVitals = fWoundedVitals(lOHost);

            lOPolicy.Vitals = lOVitals;

            // The world's questions of the host's block counted between a listener before the host's and one after it
            // (an event calls its listeners in order); the vitals' own questions (the mana's level) fall outside.
            int liMark = 0;
            int liByBlock = 0;
            int liBlocks = 0;

            lOVitals.FiveMinuteBlockDue += () => liMark = lOPolicy.WorldAsked;
            lOHost.Attach(lOSession.PlayerState, lOVitals);
            lOVitals.FiveMinuteBlockDue += () =>
            {
                liBlocks++;
                liByBlock += lOPolicy.WorldAsked - liMark;
            };

            lOSession.PlayerState.Defender.WearOnCriticalHit(3);
            Check.Str("one player host: the vitals and the host to the session, the wear the game's",
                (lOSession.PlayerState.Vitals == lOVitals) + " " + (lOSession.PlayerState.Host == lOHost) + " "
                + string.Join(",", lOPolicy.Calls), "True True wear 3");

            const int Ticks = 60;

            for (int liTick = 0; liTick < Ticks; liTick++)
                lOVitals.RunGameTick(0);

            Check.Str("one player host: 60 player ticks - each five-minute block asks the game's world once, the swim check runs every tick",
                (liBlocks > 0) + " " + (liByBlock == liBlocks) + " " + lOPolicy.SwimChecks, "True True " + Ticks);
        }

        private static void fCheckSessionAvatar(CheckContext pOContext)
        {
            DataImport lOData = pOContext.Data;
            UWGameSession lOSession = new UWGameSession(lOData.GameData);
            int liLeft = 0;
            UWSessionAvatar lOAvatar = new UWSessionAvatar(lOSession, () => liLeft++);

            UWGameSession.MakeCurrent(lOSession);

            Check.Bool("core avatar: no body without a motion core", lOAvatar.HasBody, false);
            Check.Bool("core avatar: ... its spots are nowhere", !lOAvatar.FloorSpot.IsOnMap && !lOAvatar.FeetSpot.IsOnMap, true);
            Check.Bool("core avatar: ... on the ground, not swimming, not on lava", lOAvatar.IsOnGround && !lOAvatar.IsSwimming && !lOAvatar.IsOnLava, true);
            Check.Bool("core avatar: ... a jump does nothing", lOAvatar.Jump(4, false, 0), false);

            lOAvatar.BounceUp(3);
            lOAvatar.FollowFloor(1, 2, true);
            Check.Bool("core avatar: ... no vitals, no inventory, no immunities",
                lOAvatar.Vitals == null && lOAvatar.Inventory == null && lOAvatar.DamageTypeProof == 0, true);
            Check.Near("core avatar: ... heading 0", lOAvatar.ViewYawDegrees, 0f, 0.0);

            UWLevel lOLevel = lOData.Levels != null && lOData.Levels.Count > 0 ? lOData.Levels[0] : null;

            if (lOLevel == null)
            {
                Check.Bool("core avatar: a level to stand on", false, true);

                return;
            }

            // A flat open tile with a floor above 0, and a slope to the north.
            int liFlatX = -1;
            int liFlatY = -1;
            int liSlopeX = -1;
            int liSlopeY = -1;

            for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
            {
                for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                {
                    UWTile lOAt = lOLevel.GetTile(liX, liY);

                    if (lOAt == null)
                        continue;

                    if (liFlatX < 0 && lOAt.TileType == UWTile.TileTypeEnum.open && lOAt.FloorHeight > 0)
                    {
                        liFlatX = liX;
                        liFlatY = liY;
                    }

                    if (liSlopeX < 0 && lOAt.TileType == UWTile.TileTypeEnum.slope_n && lOAt.Slope >= 2 * UWWorldScale.ZPosStep)
                    {
                        liSlopeX = liX;
                        liSlopeY = liY;
                    }
                }
            }

            Check.Bool("core avatar: the first level has a flat tile and a slope to stand on", liFlatX >= 0 && liSlopeX >= 0, true);

            if (liFlatX < 0 || liSlopeX < 0)
                return;

            lOSession.World.CurrentLevel = lOLevel;

            UWTile lOFlat = lOLevel.GetTile(liFlatX, liFlatY);
            int liFloor = UWMath.Clamp(UWUnits.WorldToZPos(lOFlat.FloorHeight), 0, 127);
            UWPlayerMotion lOMotion = new UWPlayerMotion(new FakeMotionWorld(), lOData.CommonObjectProperties);

            // In the second eighth towards the east and the last towards the north, feet two zpos above the floor.
            lOMotion.PlaceAt((liFlatX << 8) + 0x25, (liFlatY << 8) + 0xE1, (liFloor + 2) << 3, 0x4000);
            lOSession.PlayerState.TakeMotion(lOMotion);

            UWSpot lOFloorSpot = lOAvatar.FloorSpot;
            UWSpot lOFeetSpot = lOAvatar.FeetSpot;

            Check.Bool("core avatar: a body with a motion core", lOAvatar.HasBody, true);
            Check.Str("core avatar: the floor spot is the core's tile and cell at the floor's zpos",
                lOFloorSpot.Tile.X + "/" + lOFloorSpot.Tile.Y + " " + lOFloorSpot.FineX + "/" + lOFloorSpot.FineY + " at " + lOFloorSpot.ZPos,
                liFlatX + "/" + liFlatY + " 1/7 at " + liFloor);
            Check.Str("core avatar: the feet spot is the same cell at the feet's zpos",
                lOFeetSpot.Tile.X + "/" + lOFeetSpot.Tile.Y + " " + lOFeetSpot.FineX + "/" + lOFeetSpot.FineY + " at " + lOFeetSpot.ZPos,
                liFlatX + "/" + liFlatY + " 1/7 at " + (liFloor + 2));

            lOAvatar.GetEyePosition(out float lfX, out float lfZ);
            Check.Near("core avatar: the place towards the east, in the world's units", lfX,
                (((liFlatX << 8) + 0x25) * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize, 0.0);
            Check.Near("core avatar: ... and towards the north", lfZ,
                (((liFlatY << 8) + 0xE1) * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize, 0.0);
            Check.Near("core avatar: the heading east is 90 degrees", lOAvatar.ViewYawDegrees, 90f, 0.0);

            // A slope to the north: the floor under the low edge and under the high edge.
            UWTile lOSlope = lOLevel.GetTile(liSlopeX, liSlopeY);
            int liLow = UWMath.Clamp(UWUnits.WorldToZPos(lOSlope.FloorHeight), 0, 127);
            int liHigh = UWMath.Clamp(UWUnits.WorldToZPos(lOSlope.FloorHeight + (lOSlope.Slope * (0xFF / 256f))), 0, 127);

            lOMotion.PlaceAt((liSlopeX << 8) + 0x80, liSlopeY << 8, liLow << 3, 0);
            Check.Int("core avatar: on a slope the floor's zpos at the low edge", lOAvatar.FloorSpot.ZPos, liLow);

            lOMotion.PlaceAt((liSlopeX << 8) + 0x80, (liSlopeY << 8) + 0xFF, liHigh << 3, 0);
            Check.Int("core avatar: ... and at the high edge", lOAvatar.FloorSpot.ZPos, liHigh);
            Check.Bool("core avatar: ... which is higher", liHigh > liLow, true);

            // The session's player's numbers.
            UWPlayerVitals lOVitals = new UWPlayerVitals(null);
            UWArmourProtection.Status lOStatus = new UWArmourProtection.Status { DamageTypeProof = 5 };
            UWInventoryModel lOInventory = new UWInventoryModel(() => lOData, () => lOLevel);

            lOSession.PlayerState.TakeVitals(lOVitals, lOStatus);
            lOSession.PlayerState.TakeInventory(lOInventory);

            Check.Bool("core avatar: the vitals and the inventory are the session's player's",
                ReferenceEquals(lOAvatar.Vitals, lOVitals) && ReferenceEquals(lOAvatar.Inventory, lOInventory), true);
            Check.Int("core avatar: the immunities are the worn status's", lOAvatar.DamageTypeProof, 5);

            lOAvatar.LeaveCombatMode();
            Check.Int("core avatar: leaving the combat mode is the game's around it", liLeft, 1);

            Check.Bool("core avatar: on the ground is the core's not airborne, not hovering, not in water",
                lOAvatar.IsOnGround == (!lOMotion.IsAirborne && !lOMotion.IsInWater
                    && lOMotion.CurrentState != UWPlayerMotion.State.Levitating && lOMotion.CurrentState != UWPlayerMotion.State.Flying), true);

            // THE PLAYER AS A BLOW'S DEFENDER (UWPlayerDefender, step E3a): one for the session, over its player's vitals,
            // worn status and inventory - what UWPlayerCombatant and the second game's nested class answered, each over
            // its own component.
            UWPlayerDefender lODefender = lOSession.PlayerState.Defender;
            int liWorn = 0;

            lOVitals.SetSkillByNumber(UWPlayerVitals.DefenceSkillNumber, 9);
            lOVitals.SetSkillByNumber(UWPlayerVitals.FirstNamedSkillNumber + (int)UWPlayerData.Skill.Axe, 7);
            lOStatus.WeaponSkill = UWPlayerData.Skill.Axe;
            lOStatus.Armour[UWArmourProtection.PartBody] = 6;
            lOStatus.Protection[UWArmourProtection.PartLegs] = 3;
            lODefender.WearOnCriticalHit = piPart => liWorn += 10 + piPart;

            Check.Bool("defender: the session's player has one, the player's kind",
                ReferenceEquals(lODefender, lOSession.PlayerState.Defender) && lODefender.DefenderKind == UWDefenderKind.Player, true);
            Check.Int("defender: the check value is Defence and half the skill of the weapon in hand", lODefender.Defence, 9 + (7 / 2));
            Check.Str("defender: the armour and the protection of a part are the worn status's",
                lODefender.ArmourAt(UWArmourProtection.PartBody) + " " + lODefender.ArmourAt(UWArmourProtection.PartLegs) + " "
                + lODefender.ProtectionAt(UWArmourProtection.PartLegs) + " " + lODefender.ProtectionAt(UWArmourProtection.PartBody), "6 0 3 0");
            Check.Str("defender: no part, no armour and no protection", lODefender.ArmourAt(-1) + " " + lODefender.ProtectionAt(99), "0 0");
            Check.Bool("defender: an empty slot is no metal", lODefender.IsArmourMetalAt(UWArmourProtection.PartBody), false);

            lOInventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Chest] = new UWObject(0x20);
            Check.Bool("defender: leather on the part is no metal", lODefender.IsArmourMetalAt(UWArmourProtection.PartBody), false);
            lOInventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Chest] = new UWObject(0x21);
            Check.Bool("defender: mail on the part is metal", lODefender.IsArmourMetalAt(UWArmourProtection.PartBody), true);
            Check.Bool("defender: ... and only on that part", lODefender.IsArmourMetalAt(UWArmourProtection.PartLegs), false);
            lOInventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Chest] = null;

            lODefender.OnCriticalHit(2);
            Check.Int("defender: a critical hit wears the part's piece the game's way", liWorn, 12);

            lOSession.PlayerState.Clear();
            lODefender.OnCriticalHit(2);
            Check.Str("defender: the scene gone - no wear, no defence, no armour",
                liWorn + " " + lODefender.Defence + " " + lODefender.ArmourAt(UWArmourProtection.PartBody), "12 0 0");
            lOSession.PlayerState.TakeVitals(lOVitals, lOStatus);
            lOSession.PlayerState.TakeInventory(lOInventory);

            fCheckPlayerHostRules(lOData, lOLevel);

            // Another session's avatar knows nothing of this player.
            UWSessionAvatar lOOther = new UWSessionAvatar(new UWGameSession(lOData.GameData), null);

            Check.Bool("core avatar: another session's has no body", lOOther.HasBody, false);
            lOOther.LeaveCombatMode();
        }

        /// <summary>
        /// THE PLAYER HOST'S RULES BOTH GAMES' HOSTS CALL (UWPlayerHostRules, cleanup plan 2, phase E step E3b): the status
        /// made anew with its stealth onto the vitals, the worn curse's strike of the status pass, and the loop of the
        /// player ticks that came due with the carried lights burning on each. Until that step each host had these lines
        /// of its own (UWCharacter, UWVitalsUw2). Runs inside a current session (the lights' last quality is the game's).
        /// </summary>
        private static void fCheckPlayerHostRules(DataImport pOData, UWLevel pOLevel)
        {
            UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());
            UWArmourProtection.Status lOStatus = new UWArmourProtection.Status();

            // THE STATUS: class 3 minor 2 is the first of the stealth spells, bit 2 of the bonus.
            lOVitals.TryAddActiveSpell(3, 2, 3);
            lOStatus.Armour[UWArmourProtection.PartBody] = 6;
            UWPlayerHostRules.ComputeStatus(lOVitals, null, pOData, lOStatus);
            Check.Str("host rules: the status is made anew from what is cast, its stealth on the vitals at once",
                lOStatus.Armour[UWArmourProtection.PartBody] + " " + lOStatus.StealthBonus + " " + lOVitals.StealthBonus, "0 2 2");

            lOStatus.Armour[UWArmourProtection.PartBody] = 6;
            UWPlayerHostRules.ComputeStatus(null, null, pOData, lOStatus);
            Check.Int("host rules: without vitals the status stays as it is", lOStatus.Armour[UWArmourProtection.PartBody], 6);

            // THE TICKS: each counts one and wears the spell by one.
            int liCycle = lOVitals.TickInCycle;

            UWPlayerHostRules.RunPlayerTicks(2, lOVitals, lOStatus, null);
            Check.Str("host rules: two ticks count two and wear the spell by two",
                (lOVitals.TickInCycle - liCycle) + " " + lOVitals.ActiveSpells.Count + " " + lOVitals.ActiveSpells[0].Stability, "2 1 1");

            UWPlayerHostRules.RunPlayerTicks(1, lOVitals, lOStatus, null);
            Check.Int("host rules: the third tick ends the spell", lOVitals.ActiveSpells.Count, 0);

            UWPlayerHostRules.RunPlayerTicks(0, lOVitals, lOStatus, null);
            UWPlayerHostRules.RunPlayerTicks(3, null, lOStatus, null);
            UWPlayerHostRules.RunPlayerTicks(3, lOVitals, null, null);
            Check.Int("host rules: no ticks, no vitals or no status - nothing runs", lOVitals.TickInCycle - liCycle, 3);

            // THE LIGHTS BURN ON EACH TICK AND ITS COUNTER: a lit light in a hand through the loop loses what the same
            // light loses on the same ticks one by one.
            int liLit = -1;

            for (int liId = UWObjectMechanics.FirstUnlitLightId + UWObjectMechanics.LitLightOffset;
                liId <= UWObjectMechanics.LastUnlitLightId + UWObjectMechanics.LitLightOffset && liLit < 0; liId++)
            {
                if (pOData.ObjectProperties != null && pOData.ObjectProperties.GetLightDuration(liId) > 0)
                    liLit = liId;
            }

            UWInventoryModel lOByLoop = new UWInventoryModel(() => pOData, () => pOLevel);
            UWInventoryModel lOByHand = new UWInventoryModel(() => pOData, () => pOLevel);
            UWPlayerVitals lOLoopVitals = fWoundedVitals(new FakeVitalsHost());
            UWPlayerVitals lOHandVitals = fWoundedVitals(new FakeVitalsHost());
            UWObject lOLoopLight = new UWObject((ushort)Math.Max(0, liLit)) { Quality = 60 };
            UWObject lOHandLight = new UWObject((ushort)Math.Max(0, liLit)) { Quality = 60 };

            lOByLoop.EquipSlots[(int)UWArmorItemMap.BodySlot.RightHandSlot] = lOLoopLight;
            lOByHand.EquipSlots[(int)UWArmorItemMap.BodySlot.RightHandSlot] = lOHandLight;

            UWPlayerHostRules.RunPlayerTicks(24, lOLoopVitals, lOStatus, lOByLoop);

            for (int liTick = 0; liTick < 24; liTick++)
            {
                lOHandVitals.RunGameTick(lOStatus.DamageTypeProof);
                lOByHand.BurnTick(1, lOHandVitals.TickInCycle);
            }

            Check.Bool("host rules: a lit light in the hand burns over a cycle of ticks (quality " + lOLoopLight.Quality + " of 60)",
                liLit >= 0 && lOLoopLight.Quality < 60, true);
            Check.Int("host rules: ... as on the same ticks one by one", lOLoopLight.Quality, lOHandLight.Quality);

            // THE WORN CURSE: no dice is no roll and no strike (the first game's host asked every pass, the second's only
            // with dice - the same), with dice the backfire's rule.
            RecordingRandom lORolls = new RecordingRandom(1, 1);

            UWRandom.Use(lORolls);

            try
            {
                int liBefore = lOVitals.CurrentHP;

                lOStatus.CurseDice = 0;
                UWPlayerHostRules.StrikeWornCurse(lOVitals, lOStatus);
                Check.Str("host rules: no worn curse - no dice rolled, nothing struck",
                    lORolls.Ranges.Count + " " + (liBefore - lOVitals.CurrentHP), "0 0");

                lOStatus.CurseDice = 2;
                UWPlayerHostRules.StrikeWornCurse(lOVitals, lOStatus);
                Check.Bool("host rules: a worn curse of two dice rolls two and strikes (" + liBefore + " to " + lOVitals.CurrentHP + ")",
                    lORolls.Ranges.Count == 2 && lOVitals.CurrentHP < liBefore && lOVitals.CurrentHP >= 3, true);

                UWPlayerHostRules.StrikeWornCurse(null, lOStatus);
                UWPlayerHostRules.StrikeWornCurse(lOVitals, null);
                Check.Int("host rules: no vitals or no status - no curse", lORolls.Ranges.Count, 2);
            }
            finally
            {
                UWRandom.Use(null);
            }

            fCheckPlayerHost(pOData);
            fCheckPlayerStoreUw2();
        }

        /// <summary>
        /// THE SECOND GAME'S PLAYER STORE (UWPlayerStore, cleanup plan 2 phase E step E3e): one announcement for another
        /// record, none for the same one; the character read once for a record and anew after a replacement; the session's
        /// old property is the store's; the record outlives the scene's end.
        /// </summary>
        private static void fCheckPlayerStoreUw2()
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw2);
            UWPlayerStore lOStore = lOSession.PlayerState.Record;
            UWPlayerFile lOFirst = UWPlayerRecordUw2.NewWithoutSave();
            UWPlayerFile lOSecond = UWPlayerRecordUw2.NewWithoutSave();
            int liReplaced = 0;

            lOStore.Replaced += () => liReplaced++;

            UWPlayerData lOEmpty = lOStore.Character;

            lOStore.Replace(lOFirst);
            lOStore.Replace(lOFirst);

            UWPlayerData lOCharacter = lOStore.Character;

            Check.Str("store: one announcement for a new record, none for the same again; the character read once for it",
                liReplaced + " " + (lOStore.File == lOFirst) + " " + (lOCharacter != lOEmpty) + " " + (lOStore.Character == lOCharacter)
                + " " + (lOStore.ReadCharacter() != lOCharacter), "1 True True True True");

            lOStore.Replace(lOSecond);
            Check.Str("store: another record - another announcement, the character anew",
                liReplaced + " " + (lOStore.File == lOSecond) + " " + (lOStore.Character != lOCharacter), "2 True True");

            // THE DRAWN WEAPON IS THE RECORD'S BIT (E5e): bit 0 of the state word 0x60, the poison above it untouched.
            lOSecond.Record[UWPlayerRecordUw2.StateWordOffset] = (byte)(5 << 1);

            int liStateBefore = lOSecond.Record[UWPlayerRecordUw2.StateWordOffset];

            lOSession.PlayerState.DrawWeapon(true);

            bool lbDrawn = lOSession.PlayerState.IsWeaponDrawn && lOSecond.Record[UWPlayerRecordUw2.StateWordOffset] == (liStateBefore | 1)
                && UWPlayerRecordUw2.Poison(lOSecond) == 5;

            lOSession.PlayerState.DrawWeapon(false);
            Check.Str("store: the drawn weapon is bit 0 of the record's state word, the poison kept",
                lbDrawn + " " + lOSession.PlayerState.IsWeaponDrawn + " " + (lOSecond.Record[UWPlayerRecordUw2.StateWordOffset] == (liStateBefore & ~1)),
                "True False True");

            // A load puts a drawn weapon away and remembers it for the music (punt_fightmode after a restore); not again.
            lOSession.PlayerState.DrawWeapon(true);
            lOSession.PlayerState.PutWeaponAwayOnLoad();

            string lsFirst = lOSession.PlayerState.WeaponPutAwayOnLoad + " " + lOSession.PlayerState.IsWeaponDrawn;

            lOSession.PlayerState.PutWeaponAwayOnLoad();
            Check.Str("store: a load puts a drawn weapon away and says so, a sheathed one not",
                lsFirst + " " + lOSession.PlayerState.WeaponPutAwayOnLoad, "True False False");

            lOSession.PlayerState.Clear();
            Check.Bool("store: the scene's end leaves the record", lOStore.File == lOSecond, true);

            lOStore.Replace(null);
            Check.Str("store: no record - announced, an empty character", liReplaced + " " + (lOStore.File == null) + " "
                + (lOStore.Character != null), "3 True True");
        }

        /// <summary>The game's side of the player's host for the check: fixed objects, a fixed frame time, and its parts
        /// written down in the order the host calls them.</summary>
        private sealed class HostPolicyStub : IUWPlayerHostPolicy
        {
            public UWPlayerVitals Vitals { get; set; }

            public UWInventoryModel WornInventory { get; set; }

            public DataImport Data { get; set; }

            public int WorldAsked;

            public IUWWorld World
            {
                get
                {
                    WorldAsked++;
                    return null;
                }
            }

            public UWPlayerFile Record => null;

            public int SwimChecks;

            public void WearOnCriticalHit(int piPart) => Calls.Add("wear " + piPart);

            public void OnVitalsChanged()
            {
            }

            public void OnSwimCheckRun() => SwimChecks++;

            public void OnIdentificationReset()
            {
            }

            public void OnDamaged(UWDamageRequest pORequest, UWDamageOutcome pOOutcome)
            {
            }

            public void OnCombatShake(int piLevel)
            {
            }

            public void OnUnsteadyShake(int piDuration)
            {
            }

            public void OnMessage(string psMessage)
            {
            }

            public void OnKill(bool pbRewarded)
            {
            }

            public void OnActiveSpellsChanged(bool pbHastened, bool pbRoamingSight, bool pbTimeFrozen, bool pbTelekinesis)
            {
            }

            public int FrameTicks;

            public readonly List<string> Calls = new List<string>();

            public int TakeFrameTicks(UWSessionClock pOClock)
            {
                Calls.Add("time");

                return FrameTicks;
            }

            public void OnFrameStart() => Calls.Add("start");

            public void OnClockAdvanced(int piFrameTicks) => Calls.Add("clock " + piFrameTicks + " at " + Vitals.ClockValue);

            public void OnTicksCounted(int piTicks) => Calls.Add("counted " + piTicks);

            public void OnTicksRun(int piTicks) => Calls.Add("ran " + piTicks + " spell " + Vitals.ActiveSpells.Count);
        }

        /// <summary>
        /// THE PLAYER'S HOST (UWPlayerHost, cleanup plan 2, phase E step E3c): the status made anew and told, the stale
        /// mark and the status pass's due mark as both games' components kept them, the curse once per pass.
        /// </summary>
        private static void fCheckPlayerHost(DataImport pOData)
        {
            HostPolicyStub lOPolicy = new HostPolicyStub { Vitals = fWoundedVitals(new FakeVitalsHost()), Data = pOData };
            UWPlayerHost lOFirst = new UWPlayerHost(true, UWPlayerTick.PitTicks);
            UWPlayerHost lOSecond = new UWPlayerHost(false, UWPlayerVariantUw2.TickPitTicks);
            int liTold = 0;
            bool lbListenerReady = false;

            lOFirst.Use(lOPolicy);
            lOFirst.StatusRefreshed += pOStatus =>
            {
                liTold++;

                // A listener that is not there yet keeps the status stale, as the first game's light, movement and loader.
                if (!lbListenerReady)
                    lOFirst.MarkStatusStale();
            };

            Check.Str("host: the first game's starts stale, the second game's not, neither with a pass due",
                lOFirst.IsStatusStale + " " + lOSecond.IsStatusStale + " " + lOFirst.IsStatusPassDue, "True False False");

            lOPolicy.Vitals.TryAddActiveSpell(3, 2, 3);
            lOFirst.RefreshStatusIfStale();
            Check.Str("host: a stale status is made anew and told, its stealth on the vitals",
                liTold + " " + lOFirst.Status.StealthBonus + " " + lOPolicy.Vitals.StealthBonus, "1 2 2");
            Check.Bool("host: ... and stays stale while a listener could not take it", lOFirst.IsStatusStale, true);

            lbListenerReady = true;
            lOFirst.RefreshStatusIfStale();
            lOFirst.RefreshStatusIfStale();
            Check.Str("host: once every listener took it, it is no longer stale - no third refresh", liTold + " " + lOFirst.IsStatusStale, "2 False");

            lOFirst.MarkStatusStale();
            lOFirst.RefreshStatusIfStale();
            Check.Int("host: marked stale, the next look makes it anew", liTold, 3);

            RecordingRandom lORolls = new RecordingRandom(1, 1, 1, 1);

            UWRandom.Use(lORolls);

            try
            {
                lOFirst.RunStatusPass();
                Check.Str("host: no pass due - no refresh, no roll", liTold + " " + lORolls.Ranges.Count, "3 0");

                lOFirst.Status.CurseDice = 9;
                lOFirst.RequestStatusPass();
                lOFirst.RequestStatusPass();
                lOFirst.RunStatusPass();
                Check.Str("host: a pass asked twice runs once - made anew (no curse worn), no dice", liTold + " " + lORolls.Ranges.Count + " "
                    + lOFirst.IsStatusPassDue, "4 0 False");

                lOFirst.RunStatusPass();
                Check.Int("host: ... and not again", liTold, 4);
            }
            finally
            {
                UWRandom.Use(null);
            }

            lOSecond.RefreshStatus();
            Check.Str("host: without a game nothing is computed and the status stays empty",
                lOSecond.Status.StealthBonus + " " + lOSecond.IsStatusStale, "0 False");

            // THE FRAME'S ORDER (RunFrame): the game's start, the stale status, the time onto the vitals' clock, the game's
            // after the clock, the count, the game's after the count, the ticks (a spell of stability 1 ends on the first),
            // the status pass the ending asked for, the game's after the ticks.
            HostPolicyStub lOGame = new HostPolicyStub { Vitals = fWoundedVitals(new FakeVitalsHost()), Data = pOData };
            UWPlayerHost lOHost = new UWPlayerHost(true, UWPlayerTick.PitTicks);
            int liRefreshed = 0;

            lOHost.Use(lOGame);
            lOHost.StatusRefreshed += pOStatus => lOGame.Calls.Add("status");
            lOHost.StatusRefreshed += pOStatus => liRefreshed++;
            lOGame.Vitals.StatusPassDue += lOHost.RequestStatusPass;
            lOGame.Vitals.TryAddActiveSpell(3, 2, 1);
            lOGame.Calls.Clear();

            int liClock = lOGame.Vitals.ClockValue;

            lOGame.FrameTicks = UWPlayerTick.PitTicks - 1;
            lOHost.RunFrame(null);
            Check.Str("host frame: a frame short of a tick - the stale status first, the pass the new spell asked for after the count",
                string.Join(", ", lOGame.Calls), "start, status, time, clock " + (UWPlayerTick.PitTicks - 1) + " at " + (liClock + UWPlayerTick.PitTicks - 1)
                + ", counted 0, status, ran 0 spell 1");

            lOGame.Calls.Clear();
            lOGame.FrameTicks = 1;
            lOHost.RunFrame(null);
            Check.Str("host frame: the frame the tick comes due - the spell ends, the pass makes the status anew after the ticks",
                string.Join(", ", lOGame.Calls), "start, time, clock 1 at " + (liClock + UWPlayerTick.PitTicks) + ", counted 1, status, ran 1 spell 0");
            Check.Str("host frame: the count handed on, nothing stale left", lOHost.TicksFed + " " + lOHost.IsStatusStale + " " + lOHost.IsStatusPassDue,
                UWPlayerTick.PitTicks + " False False");

            lOGame.Calls.Clear();
            lOGame.FrameTicks = 0;
            lOHost.PreloadTicks(UWPlayerTick.PitTicks);
            lOHost.RunFrame(null);
            lOGame.FrameTicks = 1;
            lOHost.RunFrame(null);
            Check.Str("host frame: a whole tick preloaded - a held frame counts nothing, the next frame's time brings the tick",
                string.Join(", ", lOGame.Calls), "start, time, clock 0 at " + (liClock + UWPlayerTick.PitTicks) + ", counted 0, ran 0 spell 0, start, time, clock 1 at "
                + (liClock + UWPlayerTick.PitTicks + 1) + ", counted 1, ran 1 spell 0");

            UWPlayerHost lOIdle = new UWPlayerHost(true, UWPlayerTick.PitTicks);

            lOIdle.RunFrame(null);
            Check.Str("host frame: without a game nothing runs", lOIdle.TicksFed + " " + lOIdle.IsStatusStale, "0 True");

            fCheckPlayerHostNoise(pOData);
        }

        /// <summary>
        /// THE HOST'S NOISE (step E3c; its own call at the terrain's stage since E5e, UWPlayerHost.TickNoise): the clock's
        /// running frames since the last call go to the vitals' noise rule - held frames bring none, a new clock (a new or loaded game) none either. A reference fed by hand
        /// with the same ticks shows the same noise.
        /// </summary>
        private static void fCheckPlayerHostNoise(DataImport pOData)
        {
            NoiseHost lONoise = new NoiseHost { IsMoving = true, MovementFraction = 1f };
            UWPlayerVitals lOVitals = new UWPlayerVitals(lONoise);
            UWPlayerVitals lOReference = new UWPlayerVitals(lONoise);
            UWPlayerHost lOHost = new UWPlayerHost(false, UWPlayerTick.PitTicks);
            UWSessionClock lOClock = new UWSessionClock();
            const int FrameTicks = 8;

            lOVitals.Initialise(null, UWPlayerVitals.StartValues.Default);
            lOReference.Initialise(null, UWPlayerVitals.StartValues.Default);
            lOHost.Use(new HostPolicyStub { Vitals = lOVitals, Data = pOData });

            lOHost.TickNoise(null);

            int liWithoutClock = lOVitals.Quietness;

            // A quarter second of walking, frame by frame.
            for (int liFrame = 0; liFrame < 4; liFrame++)
            {
                lOClock.BeginFrameTicks(FrameTicks, true);
                lOHost.TickNoise(lOClock);
            }

            lOReference.TickQuietness(4 * FrameTicks);

            int liWalked = lOVitals.Quietness;

            // Standing: forty held frames, then forty running ones.
            lONoise.IsMoving = false;

            for (int liFrame = 0; liFrame < 40; liFrame++)
            {
                lOClock.BeginFrameTicks(FrameTicks, false);
                lOHost.TickNoise(lOClock);
            }

            int liHeld = lOVitals.Quietness;

            lOReference.TickQuietness(0);

            for (int liFrame = 0; liFrame < 40; liFrame++)
            {
                lOClock.BeginFrameTicks(FrameTicks, true);
                lOHost.TickNoise(lOClock);
            }

            lOReference.TickQuietness(40 * FrameTicks);

            int liStood = lOVitals.Quietness;

            // A new clock starts below the last count: no time has passed.
            UWSessionClock lONewClock = new UWSessionClock();

            lONewClock.BeginFrameTicks(FrameTicks * 40, true);
            lOHost.TickNoise(lONewClock);

            Check.Str("host noise: no clock, walking, held, standing, a new clock",
                liWithoutClock + " " + (liWalked > 0) + " " + (liHeld == liWalked) + " " + (liStood < liWalked) + " " + (lOVitals.Quietness == liStood),
                "0 True True True True");
            Check.Int("host noise: the same as the noise rule fed the clock's running ticks by hand", lOVitals.Quietness, lOReference.Quietness);

            // The player's frame leaves the noise alone (E5e): the attack's noise after the noise call is the frame's last.
            lOVitals.MakeNoise(UWPlayerVitals.ChargingNoise);
            lONewClock.BeginFrameTicks(FrameTicks * 40, true);
            lOHost.RunFrame(lONewClock);
            Check.Int("host noise: the player's frame does not run the noise", lOVitals.Quietness, UWPlayerVitals.ChargingNoise);
        }

        private static void fCheckSessionStartResets(CheckContext pOContext)
        {
            DataImport lOData = pOContext.Data;

            UWGameSession.Begin(lOData.GameData);

            string lsEmpty = fDescribeSession();

            // NEW GAME: everything of the previous game is gone, with a new character seeded.
            fDirtySession(pOContext);
            UWGameSession.Begin(lOData.GameData);
            Check.Str("session: New Game starts with every session value reset", fDescribeSession(), lsEmpty);

            UWPlayerData lONewCharacter = UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(new UWPlayerData.NewCharacter()));

            UWGameSession.Current.SeedFrom(lONewCharacter);
            fExpectSeeded("session: New Game", lONewCharacter);

            // LOAD: the same, seeded from each save game.
            List<string> lsSaves = new List<string>();

            if (!string.IsNullOrEmpty(pOContext.SavesPath) && Directory.Exists(pOContext.SavesPath))
                foreach (string lsSave in Directory.GetDirectories(pOContext.SavesPath).OrderBy(psPath => psPath, StringComparer.Ordinal))
                    if (File.Exists(Path.Combine(lsSave, "PLAYER.DAT")))
                        lsSaves.Add(lsSave);

            foreach (string lsSave in lsSaves)
            {
                UWPlayerData lOPlayer = new UWPlayerData(lsSave);
                string lsName = Path.GetFileName(lsSave);

                fDirtySession(pOContext);
                UWGameSession.Begin(lOData.GameData);
                Check.Str("session: Load " + lsName + " starts with every session value reset", fDescribeSession(), lsEmpty);

                UWGameSession.Current.SeedFrom(lOPlayer);
                fExpectSeeded("session: Load " + lsName, lOPlayer);
            }

            if (lsSaves.Count == 0)
                Check.Pass("session: Load", "no saves given (--saves <folder>)");

            // AND A NEW GAME AFTER THE LOAD: nothing of the loaded game survives.
            fDirtySession(pOContext);
            UWGameSession.Begin(lOData.GameData);
            Check.Str("session: New Game after Load starts with every session value reset", fDescribeSession(), lsEmpty);
        }

        /// <summary>The seeded stores hold exactly what PLAYER.DAT holds; nothing else was set.</summary>
        private static void fExpectSeeded(string psName, UWPlayerData pOPlayer)
        {
            bool lbQuests = UWQuestFlags.All.Count == Enumerable.Range(0, pOPlayer.QuestFlags).Count(piAt => pOPlayer.GetQuestFlag(piAt) != 0);
            bool lbVariables = UWGameVariables.All.Count == Enumerable.Range(0, pOPlayer.GameVariables).Count(piAt => pOPlayer.GetGameVariable(piAt) != 0);

            for (int liAt = 0; liAt < pOPlayer.QuestFlags; liAt++)
                lbQuests &= UWQuestFlags.Get(liAt) == pOPlayer.GetQuestFlag(liAt);

            for (int liAt = 0; liAt < pOPlayer.GameVariables; liAt++)
                lbVariables &= UWGameVariables.Get(liAt) == (pOPlayer.GetGameVariable(liAt) & UWGameVariables.ValueMask);

            Check.Bool(psName + ": the quest flags are the save game's", lbQuests, true);
            Check.Bool(psName + ": the game variables are the save game's", lbVariables, true);
            Check.Bool(psName + ": the story flags are the save game's",
                UWGameFlags.TalismansDestroyable == pOPlayer.TalismansDestroyable
                && UWGameFlags.GaramonBuried == pOPlayer.GaramonBuried
                && UWGameFlags.CupOfWonderFound == pOPlayer.CupOfWonderFound
                && UWGameFlags.KeyOfTruthGiven == pOPlayer.KeyOfTruthGiven
                && UWGameFlags.OrbDestroyed == pOPlayer.OrbDestroyed
                && UWGameFlags.OrbManaBackup == pOPlayer.OrbManaBackup
                && UWGameFlags.SilverTreeLevel == pOPlayer.SilverTreeLevel
                && UWGameFlags.MoonstoneLevel == pOPlayer.MoonstoneLevel, true);
        }

        /// <summary>Gives every session-owned value something other than its start value, through
        /// the statics the game uses (the quirks without a static writer directly).</summary>
        private static void fDirtySession(CheckContext pOContext)
        {
            DataImport lOData = pOContext.Data;

            UWQuestFlags.Set(5, 3);
            UWGameVariables.Set(31, 7);
            UWGameFlags.TalismansDestroyable = true;
            UWGameFlags.GaramonBuried = true;
            UWGameFlags.CupOfWonderFound = true;
            UWGameFlags.KeyOfTruthGiven = true;
            UWGameFlags.OrbDestroyed = true;
            UWGameFlags.OrbManaBackup = 42;
            UWGameFlags.SilverTreeLevel = 4;
            UWGameFlags.MoonstoneLevel = 2;
            UWCarriedSlots.Level = pOContext.Level(0);
            UWArmourProtection.ResistBlowsAddsArmour = true;

            UWSessionQuirks lOQuirks = UWGameSession.Current.Quirks;

            for (int liKind = 0; liKind < lOQuirks.LavaFlagKept.Length; liKind++)
                lOQuirks.LavaFlagKept[liKind] = true;

            lOQuirks.LastCastTicks = 3200;
            lOQuirks.CastDelayTicks = 64;

            UWObjectLightColour.TryGet(lOData, UWObjectIds.FirstCreature - 1, out _, out _, out _);

            UWTrapLog.Detail = "dirty";
            UWTrapLog.Record(new UWObject(0x180), null, lOData, true);
            UWLevelWriter.Warnings.Add("dirty");

            UWGameSession.Current.CritterClock.Advance(64, false);
            UWGameSession.Current.CritterAlarm.Kind = 3;
            UWGameSession.Current.CritterAlarm.Index = 7;
        }

        /// <summary>Every session-owned value, read through the statics where there is one.</summary>
        private static string fDescribeSession()
        {
            UWGameSession lOSession = UWGameSession.Current;
            StringBuilder lOText = new StringBuilder();

            lOText.Append("quests ").Append(string.Join(",", UWQuestFlags.All.OrderBy(pO => pO.Key).Select(pO => pO.Key + "=" + pO.Value)));
            lOText.Append("; variables ").Append(string.Join(",", UWGameVariables.All.OrderBy(pO => pO.Key).Select(pO => pO.Key + "=" + pO.Value)));
            lOText.Append("; story ").Append(UWGameFlags.TalismansDestroyable).Append(UWGameFlags.GaramonBuried)
                .Append(UWGameFlags.CupOfWonderFound).Append(UWGameFlags.KeyOfTruthGiven).Append(UWGameFlags.OrbDestroyed)
                .Append(' ').Append(UWGameFlags.OrbManaBackup).Append(' ').Append(UWGameFlags.SilverTreeLevel)
                .Append(' ').Append(UWGameFlags.MoonstoneLevel).Append(' ').Append(UWSilverTreeRules.TreeLevel);
            lOText.Append("; carried level ").Append(UWCarriedSlots.Level != null);
            lOText.Append("; resist blows ").Append(UWArmourProtection.ResistBlowsAddsArmour);
            lOText.Append("; lava ").Append(UWCreatureMotion.LavaFlagKept(UWCreatureMotion.Kind.Land))
                .Append(UWCreatureMotion.LavaFlagKept(UWCreatureMotion.Kind.Flier))
                .Append(UWCreatureMotion.LavaFlagKept(UWCreatureMotion.Kind.Swimmer));
            lOText.Append("; cast pause ").Append(lOSession.Quirks.LastCastTicks).Append('+').Append(lOSession.Quirks.CastDelayTicks);
            lOText.Append("; light colours ").Append(lOSession.LightColours.Count);
            lOText.Append("; trap log ").Append(UWTrapLog.Entries.Count).Append(' ').Append(UWTrapLog.Detail ?? "-");
            lOText.Append("; writer warnings ").Append(UWLevelWriter.Warnings.Count);
            lOText.Append("; critter clock ").Append(lOSession.CritterClock.Clock).Append('/').Append(lOSession.CritterClock.Phase);
            lOText.Append("; alarm ").Append(lOSession.CritterAlarm.Kind).Append('/').Append(lOSession.CritterAlarm.Index);

            return lOText.ToString();
        }

        /// <summary>
        /// Cleanup step 2.8 (2026-10-14): the session's generator is the original's rand
        /// (UWOriginalRandom) with the original's way of taking a range (rand() % n), every call one
        /// roll; the same seed repeats the sequence, two sessions draw independently, a scripted
        /// source sits in front without moving the generator, and UWRandom forwards to the current
        /// session.
        /// </summary>
        private static void fCheckSessionRandom()
        {
            Check.Group("Session random (UWSessionRandom: the original's rand, one per session)");

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                UWSessionRandom lORandom = new UWSessionRandom(1);

                Check.Seq("session rng: seed 1 rolls the original's 346, 130, 10982",
                    new[] { lORandom.Next(UWOriginalRandom.Range), lORandom.Next(UWOriginalRandom.Range), lORandom.Next(UWOriginalRandom.Range) },
                    new[] { 346, 130, 10982 });

                // Every way of drawing is one roll of the original's generator, taken as it takes it.
                UWSessionRandom lOSession = new UWSessionRandom(0x4D2);
                UWOriginalRandom lOOriginal = new UWOriginalRandom(0x4D2);
                bool lbSame = true;

                for (int liAt = 0; liAt < 200; liAt++)
                {
                    lbSame &= lOSession.Next(7) == lOOriginal.Next() % 7;
                    lbSame &= lOSession.Next(8) == (lOOriginal.Next() & 7);
                    lbSame &= lOSession.Next(-3, 4) == -3 + (lOOriginal.Next() % 7);
                    lbSame &= lOSession.Next(1) == 0 && lOOriginal.Next() >= 0;
                }

                Check.Bool("session rng: Next(n) is rand() % n, Next(a, b) a + rand() % (b - a), one roll each", lbSame, true);

                int liWide = new UWSessionRandom(5).Next(1 << 20);
                UWOriginalRandom lOWide = new UWOriginalRandom(5);
                int liExpected = (int)((((long)lOWide.Next() << 15) | (long)lOWide.Next()) % (1 << 20));

                Check.Int("session rng: a range beyond 0x8000 takes two rolls", liWide, liExpected);

                // The seed: the same seed repeats, the lower word counts (InitRNG), Reseed restarts.
                int[] liFirst = fDraw(new UWSessionRandom(77), 12);

                Check.Seq("session rng: the same seed draws the same sequence", fDraw(new UWSessionRandom(77), 12), liFirst);
                Check.Seq("session rng: only the seed's lower word counts, as InitRNG takes it", fDraw(new UWSessionRandom(77 + 0x10000), 12), liFirst);

                UWSessionRandom lOAgain = new UWSessionRandom(3);

                fDraw(lOAgain, 5);
                lOAgain.Reseed(77);
                Check.Seq("session rng: Reseed starts the sequence again", fDraw(lOAgain, 12), liFirst);

                // A scripted source in front; taken away, the generator continues where it was.
                UWSessionRandom lOScripted = new UWSessionRandom(77);
                int[] liHead = fDraw(lOScripted, 4);

                lOScripted.Use(new ConstantRandom(5));
                Check.Seq("session rng: a scripted source answers while it is in front", fDraw(lOScripted, 3), new[] { 5, 5, 5 });

                lOScripted.Use(null);
                Check.Seq("session rng: without it the generator continues where it was",
                    liHead.Concat(fDraw(lOScripted, 8)).ToArray(), liFirst);

                // Two sessions: each its own generator, the statics draw from the current one.
                UWGameSession lOA = new UWGameSession(UWGameProfiles.Uw1, 77);
                UWGameSession lOB = new UWGameSession(UWGameProfiles.Uw1, 77);

                UWGameSession.MakeCurrent(lOA);
                int[] liFromStatics = new int[6];

                for (int liAt = 0; liAt < liFromStatics.Length; liAt++)
                    liFromStatics[liAt] = UWRandom.Next(UWOriginalRandom.Range);

                Check.Seq("session rng: UWRandom draws from the current session's generator", liFromStatics, liFirst.Take(6).ToArray());
                Check.Seq("session rng: the other session's generator did not move", fDraw(lOB.Random, 12), liFirst);
                Check.Bool("session rng: UWRandom.Source is the current session's generator", ReferenceEquals(UWRandom.Source, lOA.Random), true);

                UWRandom.UseSeed(77);
                Check.Seq("session rng: UWRandom.UseSeed reseeds the current session", fDraw(lOA.Random, 12), liFirst);

                // THE DRAWING'S OWN GENERATOR (cleanup plan 2, section 2 item 2, 2026-11-28): pictures rolled between two
                // rule draws leave the rules' sequence as it was.
                UWGameSession lOC = new UWGameSession(UWGameProfiles.Uw1, 77);
                UWGameSession lOD = new UWGameSession(UWGameProfiles.Uw1, 77);
                int[] liPlain = fDraw(lOC.Random, 6);
                int[] liWithPictures = new int[6];

                UWGameSession.MakeCurrent(lOD);

                for (int liAt = 0; liAt < liWithPictures.Length; liAt++)
                {
                    for (int liPicture = 0; liPicture < liAt + 3; liPicture++)
                        UWPresentationRandom.Next(0, 8);

                    liWithPictures[liAt] = UWRandom.Next(UWOriginalRandom.Range);
                }

                Check.Seq("presentation rng: pictures drawn between the rules' rolls leave them as they were", liWithPictures, liPlain);
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>
        /// THE LIZARD WORDS' ANSWERS follow the menu (GitHub issue 20, user test 2026-11-08): the VM clears and
        /// refills one list for every menu, and the shown answers were cached by that list and its count - so
        /// Sseetharee's second menu, four answers as the first, showed the first's, and 4 chosen there was
        /// "Why not?". Her conversation is run with All through its first menus: the shown answers are always
        /// the pending ones with their meanings.
        /// </summary>
        private static void fCheckLizardChoices(CheckContext pOContext)
        {
            Check.Group("Lizard words: the answers shown are the menu's (Sseetharee, slot 15)");

            UWLevel lOLevel = pOContext.Level(0);
            IUWGameHost lOOld = UWProgramRun.Current.Host;

            if (lOLevel == null)
            {
                Check.Fail("lizard answers", "no level");

                return;
            }

            UWProgramRun.Current.Host = new FakeGameHost { LizardWords = UWLizardWordsEnum.All };

            try
            {
                UWNpc lONpc = new UWNpc((ushort)UWObjectIds.FirstCreature) { NPCwhoami = 15 };
                UWConversationSession lOConversation = new UWConversationSession(pOContext.Data, lONpc, 15,
                    ConversationHostStub.Create(lOLevel), UWGameSession.Current);
                List<string> lsMenus = new List<string>();
                int liStale = 0;

                lOConversation.Advance();

                for (int liMenu = 0; liMenu < 3 && !lOConversation.IsFinished && lOConversation.Choices.Count > 0; liMenu++)
                {
                    // Asked twice, as the views ask every frame: the second answer comes from the cache.
                    IReadOnlyList<string> lsFirst = lOConversation.Choices;
                    string lsShown = string.Join(" | ", lOConversation.Choices);
                    string lsWanted = string.Join(" | ", lOConversation.RawChoices.Select(psChoice =>
                        UWLizardWords.Shown(psChoice, UWGameSession.Current.Knowledge)));

                    if (lsShown != lsWanted)
                        liStale++;

                    lsMenus.Add(lsShown);
                    lOConversation.Choose(lsFirst.Count);
                }

                Check.Bool("lizard answers: at least two menus run (" + string.Join(" / ", lsMenus) + ")", lsMenus.Count >= 2, true);
                Check.Int("lizard answers: menus whose shown answers were not the pending ones", liStale, 0);
            }
            finally
            {
                UWProgramRun.Current.Host = lOOld;
            }
        }

        /// <summary>
        /// A CALL TO 65535 ENDS THE CONVERSATION (per user in DOSBox, 2026-11-08): Sseetharee's answer
        /// "Why not?" calls the jump target the data never got; the original ends the conversation, ours
        /// stopped with "Instruction pointer 65535 lies outside the program". Every answer path of her
        /// conversation (to eight answers deep) is run: none may end in an error, and "Why not?" ends it.
        /// </summary>
        private static void fCheckConversationNoTarget(CheckContext pOContext)
        {
            Check.Group("A conversation's CALL 65535 ends it (Sseetharee, slot 15)");

            UWLevel lOLevel = pOContext.Level(0);

            if (lOLevel == null)
            {
                Check.Fail("call 65535", "no level");

                return;
            }

            Queue<List<int>> lOPaths = new Queue<List<int>>();
            List<string> lsErrors = new List<string>();
            int liRuns = 0;
            int liEndedOnWhyNot = 0;

            lOPaths.Enqueue(new List<int>());

            while (lOPaths.Count > 0 && liRuns < 3000)
            {
                List<int> liPath = lOPaths.Dequeue();
                UWNpc lONpc = new UWNpc((ushort)UWObjectIds.FirstCreature) { NPCwhoami = 15 };
                UWConversationSession lOConversation = new UWConversationSession(pOContext.Data, lONpc, 15,
                    ConversationHostStub.Create(lOLevel), UWGameSession.Current);

                liRuns++;
                lOConversation.Advance();

                foreach (int liPick in liPath)
                {
                    if (!lOConversation.IsFinished)
                        lOConversation.Choose(liPick);
                }

                if (!string.IsNullOrEmpty(lOConversation.Error))
                {
                    lsErrors.Add(string.Join(",", liPath) + ": " + lOConversation.Error);

                    continue;
                }

                if (lOConversation.IsFinished)
                {
                    if (lOConversation.Lines.Count > 0 && lOConversation.Lines[lOConversation.Lines.Count - 1].Text == "Why not?")
                        liEndedOnWhyNot++;

                    continue;
                }

                if (liPath.Count >= 8)
                    continue;

                for (int k = 1; k <= lOConversation.RawChoices.Count; k++)
                    lOPaths.Enqueue(new List<int>(liPath) { k });
            }

            Check.Str("call 65535: no answer path ends in an error (" + liRuns + " runs)", string.Join(" / ", lsErrors), string.Empty);
            Check.Bool("call 65535: \"Why not?\" ends the conversation (" + liEndedOnWhyNot + " paths)", liEndedOnWhyNot > 0, true);
        }

        /// <summary>
        /// MURGO'S LESSONS TEACH THE WORDS (GitHub issue 20, user test 2026-11-08): his mimes come by print, not
        /// say, and only say reported what was seen - so nothing was learned. His conversation is run until the
        /// lesson menu, "What does "sseth" mean?" is chosen, and then "Other..." with "Urgo" typed: both words
        /// must be known afterwards, in a knowledge of its own.
        /// </summary>
        private static void fCheckLizardLessons(CheckContext pOContext)
        {
            Check.Group("Lizard words: Murgo's lessons teach them (slot 24)");

            UWLevel lOLevel = pOContext.Level(0);
            UWKnowledge lOOld = UWGameSession.Current.Knowledge;

            if (lOLevel == null)
            {
                Check.Fail("lizard lessons", "no level");

                return;
            }

            try
            {
                Queue<List<int>> lOPaths = new Queue<List<int>>();
                string lsFound = null;
                int liRuns = 0;

                lOPaths.Enqueue(new List<int>());

                while (lOPaths.Count > 0 && liRuns < 5000 && lsFound == null)
                {
                    List<int> liPath = lOPaths.Dequeue();

                    UWGameSession.Current.Knowledge = new UWKnowledge();

                    UWNpc lONpc = new UWNpc((ushort)UWObjectIds.FirstCreature) { NPCwhoami = 24 };
                    UWConversationSession lOConversation = new UWConversationSession(pOContext.Data, lONpc, 24,
                        ConversationHostStub.Create(lOLevel), UWGameSession.Current);

                    liRuns++;
                    lOConversation.Advance();

                    foreach (int liPick in liPath)
                    {
                        if (!lOConversation.IsFinished && !lOConversation.IsAskingText)
                            lOConversation.Choose(liPick);
                    }

                    if (lOConversation.IsFinished || lOConversation.IsAskingText)
                        continue;

                    int liSseth = -1;
                    int liOther = -1;

                    for (int k = 0; k < lOConversation.RawChoices.Count; k++)
                    {
                        if (lOConversation.RawChoices[k].Contains("\"sseth\""))
                            liSseth = k + 1;
                        else if (lOConversation.RawChoices[k].StartsWith("Other"))
                            liOther = k + 1;
                    }

                    if (liSseth > 0 && liOther > 0)
                    {
                        lOConversation.Choose(liSseth);

                        for (int k = 0; k < lOConversation.RawChoices.Count; k++)
                        {
                            if (lOConversation.RawChoices[k].StartsWith("Other"))
                                liOther = k + 1;
                        }

                        lOConversation.Choose(liOther);

                        if (lOConversation.IsAskingText)
                            lOConversation.SupplyText("Urgo");

                        lsFound = "sseth " + UWGameSession.Current.Knowledge.HasFlag(UWLizardWords.Find("sseth").Flag)
                            + ", urgo " + UWGameSession.Current.Knowledge.HasFlag(UWLizardWords.Find("urgo").Flag)
                            + ", bica " + UWGameSession.Current.Knowledge.HasFlag(UWLizardWords.Find("bica").Flag);
                        continue;
                    }

                    if (liPath.Count >= 9)
                        continue;

                    for (int k = 1; k <= lOConversation.RawChoices.Count; k++)
                        lOPaths.Enqueue(new List<int>(liPath) { k });
                }

                Check.Str("lizard lessons: the menu reached (" + liRuns + " runs) and the words learned", lsFound,
                    "sseth True, urgo True, bica False");

                // His name guessed right ("Murgo" typed at "Thy name is ...") teaches urgo as well (per user).
                string lsName = null;
                string lsWrong = null;

                lOPaths.Clear();
                lOPaths.Enqueue(new List<int>());
                liRuns = 0;

                while (lOPaths.Count > 0 && liRuns < 5000 && (lsName == null || lsWrong == null))
                {
                    List<int> liPath = lOPaths.Dequeue();

                    liRuns++;

                    foreach (string lsTyped in new[] { "Murgo", "Gurgo" })
                    {
                        UWGameSession.Current.Knowledge = new UWKnowledge();

                        UWNpc lONpc = new UWNpc((ushort)UWObjectIds.FirstCreature) { NPCwhoami = 24 };
                        UWConversationSession lOConversation = new UWConversationSession(pOContext.Data, lONpc, 24,
                            ConversationHostStub.Create(lOLevel), UWGameSession.Current);

                        lOConversation.Advance();

                        foreach (int liPick in liPath)
                        {
                            if (!lOConversation.IsFinished && !lOConversation.IsAskingText)
                                lOConversation.Choose(liPick);
                        }

                        if (!lOConversation.IsAskingText || !lOConversation.Lines[lOConversation.Lines.Count - 1].Text.StartsWith("I have it."))
                        {
                            if (lsTyped == "Murgo" && !lOConversation.IsFinished && !lOConversation.IsAskingText && liPath.Count < 6)
                            {
                                for (int k = 1; k <= lOConversation.RawChoices.Count; k++)
                                    lOPaths.Enqueue(new List<int>(liPath) { k });
                            }

                            break;
                        }

                        lOConversation.SupplyText(lsTyped);

                        string lsKnown = "urgo " + UWGameSession.Current.Knowledge.HasFlag(UWLizardWords.FlagPrefix + UWLizardWords.NameWord);

                        if (lsTyped == "Murgo")
                            lsName = lsKnown;
                        else
                            lsWrong = lsKnown;
                    }
                }

                Check.Str("lizard lessons: his name guessed right teaches urgo, a wrong guess not",
                    lsName + " / " + lsWrong, "urgo True / urgo False");
            }
            finally
            {
                UWGameSession.Current.Knowledge = lOOld;
            }
        }

        /// <summary>
        /// Cleanup step 2.8 (2026-10-14), the barter's global draw: once the four slots are full,
        /// setup_to_barter (BARTER.C) passes over an item when the global rand masked to three bits
        /// is below five - five in eight, from the session's generator (ours rolled 0..6, five in
        /// seven, from the static). A scripted source answers 4, 5 and 7 for the three items after
        /// the first four: the first is passed over, the other two take slots 0 and 1.
        /// </summary>
        private static void fCheckBarterOverflow(CheckContext pOContext)
        {
            Check.Group("Barter overflow (setup_to_barter: five in eight from the session's generator)");

            DataImport lOData = pOContext.Data;
            UWLevel lOLevel = pOContext.Level(0);
            List<int> liValuable = new List<int>();
            UWCommonObjectProperties.Entry lOEntry;

            // Valuable things of a minor class other than 0 (the first of minor class 0 is kept back).
            for (int liId = 0x80; liId < 0x140 && liValuable.Count < 7; liId++)
                if (((liId >> 4) & 3) != 0 && lOData.CommonObjectProperties.TryGet(liId, out lOEntry) && lOEntry.Value > 0)
                    liValuable.Add(liId);

            if (lOLevel == null || liValuable.Count < 7)
            {
                Check.Fail("barter overflow", "no level or fewer than seven valuable objects");

                return;
            }

            UWNpc lONpc = new UWNpc((ushort)UWObjectIds.FirstCreature) { NPCLootSpawned = true };

            lONpc.EnsureContentsLoaded(null);

            foreach (int liId in liValuable)
                lONpc.Contents.Add(new UWObject((ushort)liId));

            // Any conversation will do: the function is called the way the machine calls it, by name.
            UWConversationSession lOConversation = new UWConversationSession(lOData, lONpc, 1, ConversationHostStub.Create(lOLevel),
                UWGameSession.Current);
            UWConversationTrade lOTrade = lOConversation.Trade;
            RecordingRandom lOScript = new RecordingRandom(4, 5, 7);

            if (lOTrade == null)
            {
                Check.Fail("barter overflow", "no trade: " + lOConversation.Error);

                return;
            }

            UWRandom.Use(lOScript);

            try
            {
                lOConversation.CallUnknown("setup_to_barter", 0, Array.Empty<int>(), Array.Empty<int>(), null);
            }
            finally
            {
                UWRandom.Use(null);
            }

            Check.Str("barter overflow: three rolls, each one of eight", string.Join(" ", lOScript.Ranges), "8 8 8");
            Check.Seq("barter overflow: the slots hold items 6, 7, 3 and 4 (item 5 rolled 4, passed over)",
                lOTrade.NpcItems.Select(pOItem => pOItem == null ? -1 : liValuable.IndexOf(pOItem.ID) + 1).ToArray(),
                new[] { 6, 7, 3, 4 });
        }

        private static int[] fDraw(UWSessionRandom pORandom, int piCount)
        {
            int[] liRolls = new int[piCount];

            for (int liAt = 0; liAt < piCount; liAt++)
                liRolls[liAt] = pORandom.Next(UWOriginalRandom.Range);

            return liRolls;
        }

        /// <summary>Walks the public properties and fields of two sessions side by side and lists
        /// every reference both hold (the installation's data excepted - that one is shared on
        /// purpose). Holders of the engine-free layer are walked one level further.</summary>
        private static void fCollectShared(object pOFirst, object pOSecond, string psPath, List<string> psShared, int piDepth)
        {
            if (pOFirst == null || pOSecond == null || piDepth > 2)
                return;

            Type lOType = pOFirst.GetType();
            List<(string Name, object First, object Second)> lOMembers = new List<(string, object, object)>();

            foreach (PropertyInfo lOProperty in lOType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (lOProperty.GetIndexParameters().Length == 0)
                    lOMembers.Add((lOProperty.Name, lOProperty.GetValue(pOFirst), lOProperty.GetValue(pOSecond)));

            foreach (FieldInfo lOField in lOType.GetFields(BindingFlags.Public | BindingFlags.Instance))
                lOMembers.Add((lOField.Name, lOField.GetValue(pOFirst), lOField.GetValue(pOSecond)));

            foreach ((string lsName, object lOA, object lOB) in lOMembers)
            {
                // The installation's data and the game's profile are shared by design: read once,
                // never changed (the profile one instance per game, UW2 plan phase 0); OBJECTS.DAT's table among them,
                // which the player's light reads (G-f2); the installation's pictures too, which the weapon hand shows (its
                // frames and the power gem, G-f3d-2).
                if (lOA == null || lOB == null || lOA is string || lOA.GetType().IsValueType || lOA is UWGameData || lOA is IUWGameProfile
                    || lOA is UWObjectProperties || lOA is UWTexture)
                    continue;

                if (ReferenceEquals(lOA, lOB))
                    psShared.Add(psPath + "." + lsName);
                else if (lOA.GetType().Namespace == typeof(UWGameSession).Namespace)
                    fCollectShared(lOA, lOB, psPath + "." + lsName, psShared, piDepth + 1);
            }
        }

        /// <summary>UWOriginalRandom (2026-09-29): RNG_seg005_DE7 is Borland's rand, InitRNG sets
        /// the seed. The Gray Goblin #234 of level 1 seeds its barter with its object number: its
        /// threshold nibble 9 gives 54, moved by -2 percent to 53.</summary>
        private static void fCheckOriginalRandom()
        {
            Check.Group("Original random generator");

            UWOriginalRandom lORandom = new UWOriginalRandom(1);

            fExpectInt("rng: seed 1, first roll", lORandom.Next(), 346);
            fExpectInt("rng: seed 1, second roll", lORandom.Next(), 130);
            fExpectInt("rng: seed 1, third roll", lORandom.Next(), 10982);

            fExpectInt("rng: goblin #234 threshold 9 * 6 with noise -25 to 25",
                new UWOriginalRandom(234).Noise(54, -25, 25), 53);
        }
    }
}

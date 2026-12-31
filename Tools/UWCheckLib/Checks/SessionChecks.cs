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
    /// The game session. Two sessions share nothing (no store, no
    /// holder, no list is the same object, and what one session's statics write the other does not
    /// read), and starting a game - New Game, Load, New Game again - resets every session-owned
    /// value, the lava quirk, the cast pause and the light colours included. Every value is
    /// read back through the static facades, so the check also proves they forward.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSession(CheckContext context)
        {
            Check.Group("Game session (UWGameSession: two sessions share nothing, a start resets everything)");

            UWGameSession before = Session;

            try
            {
                CheckSessionsShareNothing(context);
                CheckSessionStartResets(context);
                CheckSessionPlayer(context);
                CheckLightAsStatus();
                CheckSessionAvatar(context);
                CheckPlayerHostAttach(context);
            }
            finally
            {
                Session = before;
            }
        }

        private void CheckSessionsShareNothing(CheckContext context)
        {
            DataImport data = context.Data;
            UWGameSession first = new UWGameSession(data.GameData);
            UWGameSession second = new UWGameSession(data.GameData);

            // Structurally: every store, holder and list of one session is its own object.
            List<string> shared = new List<string>();

            CollectShared(first, second, "session", shared, 0);

            Check.Bool("session: two sessions share no object (" + string.Join(", ", shared) + ")", shared.Count == 0, true);
            Check.Bool("session: both run on the same installation", ReferenceEquals(first.Data, second.Data), true);

            // Behaviourally: what is written into one is not read from the other.
            Session = first;

            string empty = DescribeSession();

            DirtySession(context);

            string dirty = DescribeSession();

            Check.Bool("session: the values are written into the session at hand", dirty != empty, true);

            Session = second;
            Check.Str("session: the second session still reads empty", DescribeSession(), empty);

            Session = first;
            Check.Str("session: the first session kept its values", DescribeSession(), dirty);
        }

        /// <summary>
        /// The session's player. A new session has none; what one is
        /// handed the other does not hold; a cleared one answers nothing. And the player's light, whose rule is in
        /// the core: the larger of the carried and the cast brightness, the remote
        /// views' 6, the place's minimum where it counts, the cap at SHADES.DAT's eight entries.
        /// </summary>
        private void CheckSessionPlayer(CheckContext context)
        {
            DataImport data = context.Data;
            UWGameSession first = new UWGameSession(data.GameData);
            UWGameSession second = new UWGameSession(data.GameData);
            UWSessionPlayer player = first.PlayerState;

            Check.Bool("session player: a new session has no vitals, status, inventory or motion",
                player.Vitals == null && player.Status == null && player.Inventory == null && player.Motion == null, true);

            // The light is the session player's own from the start, with the data's light sources.
            UWPlayerLight light = player.Light;

            Check.Bool("session player: a new session makes its own light, with OBJECTS.DAT's sources",
                light != null && !ReferenceEquals(light, second.PlayerState.Light)
                && ReferenceEquals(light.ObjectProperties, data.GameData.ObjectProperties), true);

            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);
            UWArmourProtection.Status status = new UWArmourProtection.Status();
            UWInventoryModel inventory = new UWInventoryModel(() => data, () => null, Session);

            player.TakeVitals(vitals, status);
            player.TakeInventory(inventory);

            Check.Bool("session player: it holds the very objects it was handed",
                ReferenceEquals(player.Vitals, vitals) && ReferenceEquals(player.Status, status) && ReferenceEquals(player.Inventory, inventory)
                && ReferenceEquals(player.Light, light), true);
            Check.Bool("session player: the other session holds none of them",
                second.PlayerState.Vitals == null && second.PlayerState.Status == null && second.PlayerState.Inventory == null, true);

            // The inventory's carried light reaches the session's light.
            inventory.ApplyCarriedLight();
            Check.Int("session player: an inventory with no burning light leaves the light dark", light.CarriedLightObjectId, 0);
            Check.Bool("session player: each session has its own", ReferenceEquals(first.PlayerState, second.PlayerState), false);

            // The view's pitch: straight ahead in a new session, each session's own, straight again once cleared.
            Check.Int("session player: a new session looks straight ahead", player.ViewPitch, 0);
            player.Pitch.Take(-0x400);
            Check.Int("session player: it holds the view's pitch it was handed", player.ViewPitch, -0x400);
            Check.Int("session player: the other session's view is not tilted with it", second.PlayerState.ViewPitch, 0);

            player.Clear();
            Check.Bool("session player: cleared, it answers nothing and its light is a fresh one",
                player.Vitals == null && player.Status == null && player.Inventory == null && player.Motion == null
                && player.Light != null && !ReferenceEquals(player.Light, light)
                && ReferenceEquals(player.Light.ObjectProperties, data.GameData.ObjectProperties) && player.ViewPitch == 0, true);

            // The light's rule.
            const int LitTorch = 0x95;
            int torch = data.GameData.ObjectProperties != null ? data.GameData.ObjectProperties.GetLightBrightness(LitTorch) : 0;
            UWPlayerLight seen = new UWPlayerLight();

            Check.Int("player light: nothing carried, nothing cast is level 0", seen.RuleLevel, 0);

            seen.CarriedLightObjectId = LitTorch;
            Check.Int("player light: a carried source is dark without the data", seen.RuleLevel, 0);

            seen.ObjectProperties = data.GameData.ObjectProperties;
            Check.Int("player light: the carried source's brightness is OBJECTS.DAT's", seen.CarriedBrightness, torch);
            Check.Int("player light: and the level with it", seen.RuleLevel, torch);

            seen.MagicBrightness = 5;
            Check.Int("player light: the larger of carried and cast, not their sum", seen.RuleLevel, Math.Max(torch, 5));

            seen.CarriedLightObjectId = 0;
            seen.MagicBrightness = 3;
            seen.LevelMinimum = 4;
            Check.Int("player light: the place's minimum lifts the rules' level", seen.RuleLevel, 4);
            Check.Int("player light: a picture that draws it as ambient leaves it out", seen.Level(false), 3);

            seen.RoamingSight = true;
            Check.Int("player light: Roaming Sight sees by level 6", seen.RuleLevel, UWMiscSpellRules.RemoteViewLightLevel);

            seen.RoamingSight = false;
            seen.CrystalBallViews = 1;
            Check.Int("player light: a crystal ball's vision too", seen.RuleLevel, UWMiscSpellRules.RemoteViewLightLevel);

            seen.LevelMinimum = 7;
            Check.Int("player light: a minimum above the remote view's 6 wins", seen.RuleLevel, 7);

            seen.CrystalBallViews = 0;
            seen.LevelMinimum = UWDarknessUw2.NoMinimum;
            seen.MagicBrightness = 12;
            Check.Int("player light: capped at SHADES.DAT's last entry", seen.RuleLevel, UWShades.EntryCount - 1);
            Check.Int("player light: the brightness itself is not capped", seen.Brightness(true), 12);

            seen.MagicBrightness = 0;
            Check.Int("player light: no minimum is not a negative level", seen.RuleLevel, 0);

            seen.FullBrightness = true;
            Check.Int("player light: the debug's full brightness is the last entry", seen.RuleLevel, UWShades.EntryCount - 1);
        }

        /// <summary>
        /// THE LIGHT AS THE PLAYER'S STATUS: the session's player writes the
        /// status's brightness on every refresh and Roaming Sight from the vitals' active spells into its light, in both
        /// games. Whichever of host, vitals and light comes last
        /// brings the light up to date; a change is told once, none for the same value; after the scene nothing is heard.
        /// </summary>
        private void CheckLightAsStatus()
        {
            UWSessionPlayer player = new UWSessionPlayer(Session);
            UWPlayerHost host = new UWPlayerHost(Session, false, 1);
            UWPlayerLight light = player.Light;
            int told = 0;

            light.Changed += () => told++;
            host.Status.Brightness = 3;
            player.TakeHost(host);
            Check.Str("light as status: the player's light takes a host's status's brightness at once, told once",
                light.MagicBrightness + " " + told, "3 1");

            host.Status.Brightness = 5;
            host.RefreshStatus();
            Check.Str("light as status: a refresh of the status brings its brightness", light.MagicBrightness + " " + told, "5 2");

            host.RefreshStatus();
            Check.Int("light as status: the same brightness again is not told", told, 2);

            UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost(), Session);

            player.TakeVitals(vitals, host.Status);
            Check.Bool("light as status: vitals without Roaming Sight leave the light at the status's",
                !light.RoamingSight && light.RuleLevel == 5, true);

            vitals.Spells.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, 3);
            Check.Str("light as status: Roaming Sight cast lights the view at level 6 at once",
                light.RoamingSight + " " + light.RuleLevel + " " + told, "True " + UWMiscSpellRules.RemoteViewLightLevel + " 3");

            vitals.Spells.EndAllSpells();
            Check.Str("light as status: its end takes it away", light.RoamingSight + " " + light.RuleLevel, "False 5");

            // New vitals that hold the spell already (the second game's load): the light takes it when they are handed.
            UWPlayerVitals loaded = new UWPlayerVitals(new FakeVitalsHost(), Session);

            loaded.Spells.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, 3);
            player.TakeVitals(loaded, host.Status);
            Check.Bool("light as status: vitals handed with Roaming Sight running light the view", light.RoamingSight, true);

            vitals.Spells.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, 3);
            vitals.Spells.EndAllSpells();
            Check.Bool("light as status: the vitals handed before are no longer heard", light.RoamingSight, true);

            player.Clear();
            host.Status.Brightness = 1;
            host.RefreshStatus();
            loaded.Spells.EndAllSpells();
            Check.Str("light as status: after the scene neither host nor vitals reach the light",
                light.MagicBrightness + " " + light.RoamingSight, "5 True");
        }

        /// <summary>
        /// ONE PLAYER HOST: UWPlayerHost.Attach hands the vitals and itself to the session with the
        /// game's wear, and wires the shared events - here the five-minute block, which the session trace's 90 seconds do
        /// not reach: once in 24 player ticks it asks the game's world (UWPlayerHostRules.FiveMinuteBlock), and the swim
        /// check runs on every tick with the game's row after it.
        /// </summary>
        private void CheckPlayerHostAttach(CheckContext context)
        {
            UWGameSession session = new UWGameSession(context.Data.GameData);
            Session = session;

            HostPolicyStub policy = new HostPolicyStub { Data = context.Data };
            UWPlayerHost host = new UWPlayerHost(Session, true, UWPlayerTick.PitTicks);

            host.Use(policy);

            UWPlayerVitals vitals = WoundedVitals(host);

            policy.Vitals = vitals;

            // The world's questions of the host's block counted between a listener before the host's and one after it
            // (an event calls its listeners in order); the vitals' own questions (the mana's level) fall outside.
            int mark = 0;
            int byBlock = 0;
            int blocks = 0;

            vitals.FiveMinuteBlockDue += () => mark = policy.WorldAsked;
            host.Attach(session.PlayerState, vitals);
            vitals.FiveMinuteBlockDue += () =>
            {
                blocks++;
                byBlock += policy.WorldAsked - mark;
            };

            session.PlayerState.Defender.WearOnCriticalHit(3);
            Check.Str("one player host: the vitals and the host to the session, the wear the game's",
                (session.PlayerState.Vitals == vitals) + " " + (session.PlayerState.Host == host) + " "
                + string.Join(",", policy.Calls), "True True wear 3");

            const int Ticks = 60;

            for (int tick = 0; tick < Ticks; tick++)
                vitals.RunGameTick(0);

            Check.Str("one player host: 60 player ticks - each five-minute block asks the game's world once, the swim check runs every tick",
                (blocks > 0) + " " + (byBlock == blocks) + " " + policy.SwimChecks, "True True " + Ticks);
        }

        /// <summary>
        /// The core's avatar, IUWPlayerAvatar from the session's player
        /// with no scene. Without a motion core there is no body and every answer is the empty one; with one the
        /// spots are the core's tile and cell at the floor's and the feet's height, the place and the heading the
        /// core's, and the vitals, the inventory and the immunities the session's player's.
        /// </summary>
        private void CheckSessionAvatar(CheckContext context)
        {
            DataImport data = context.Data;
            UWGameSession session = new UWGameSession(data.GameData);
            int left = 0;
            UWSessionAvatar avatar = new UWSessionAvatar(session, () => left++);

            Session = session;

            Check.Bool("core avatar: no body without a motion core", avatar.HasBody, false);
            Check.Bool("core avatar: ... its spots are nowhere", !avatar.FloorSpot.IsOnMap && !avatar.FeetSpot.IsOnMap, true);
            Check.Bool("core avatar: ... on the ground, not swimming, not on lava", avatar.IsOnGround && !avatar.IsSwimming && !avatar.IsOnLava, true);
            Check.Bool("core avatar: ... a jump does nothing", avatar.Jump(4, false, 0), false);

            avatar.BounceUp(3);
            avatar.FollowFloor(1, 2, true);
            Check.Bool("core avatar: ... no vitals, no inventory, no immunities",
                avatar.Vitals == null && avatar.Inventory == null && avatar.DamageTypeProof == 0, true);
            Check.Near("core avatar: ... heading 0", avatar.ViewYawDegrees, 0f, 0.0);

            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
            {
                Check.Bool("core avatar: a level to stand on", false, true);

                return;
            }

            // A flat open tile with a floor above 0, and a slope to the north.
            int flatX = -1;
            int flatY = -1;
            int slopeX = -1;
            int slopeY = -1;

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile at = level.GetTile(x, y);

                    if (at == null)
                        continue;

                    if (flatX < 0 && at.TileType == UWTile.TileTypeEnum.open && at.FloorHeight > 0)
                    {
                        flatX = x;
                        flatY = y;
                    }

                    if (slopeX < 0 && at.TileType == UWTile.TileTypeEnum.slope_n && at.Slope >= 2 * UWWorldScale.ZPosStep)
                    {
                        slopeX = x;
                        slopeY = y;
                    }
                }
            }

            Check.Bool("core avatar: the first level has a flat tile and a slope to stand on", flatX >= 0 && slopeX >= 0, true);

            if (flatX < 0 || slopeX < 0)
                return;

            session.World.CurrentLevel = level;

            UWTile flat = level.GetTile(flatX, flatY);
            int floor = UWMath.Clamp(UWUnits.WorldToZPos(flat.FloorHeight), 0, 127);
            UWPlayerMotion motion = new UWPlayerMotion(new FakeMotionWorld(_context), data.GameData.CommonObjectProperties);

            // In the second eighth towards the east and the last towards the north, feet two zpos above the floor.
            motion.PlaceAt((flatX << 8) + 0x25, (flatY << 8) + 0xE1, (floor + 2) << 3, 0x4000);
            session.PlayerState.TakeMotion(motion);

            UWSpot floorSpot = avatar.FloorSpot;
            UWSpot feetSpot = avatar.FeetSpot;

            Check.Bool("core avatar: a body with a motion core", avatar.HasBody, true);
            Check.Str("core avatar: the floor spot is the core's tile and cell at the floor's zpos",
                floorSpot.Tile.X + "/" + floorSpot.Tile.Y + " " + floorSpot.FineX + "/" + floorSpot.FineY + " at " + floorSpot.ZPos,
                flatX + "/" + flatY + " 1/7 at " + floor);
            Check.Str("core avatar: the feet spot is the same cell at the feet's zpos",
                feetSpot.Tile.X + "/" + feetSpot.Tile.Y + " " + feetSpot.FineX + "/" + feetSpot.FineY + " at " + feetSpot.ZPos,
                flatX + "/" + flatY + " 1/7 at " + (floor + 2));

            avatar.GetEyePosition(out float eyeX, out float z);
            Check.Near("core avatar: the place towards the east, in the world's units", eyeX,
                (((flatX << 8) + 0x25) * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize, 0.0);
            Check.Near("core avatar: ... and towards the north", z,
                (((flatY << 8) + 0xE1) * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize, 0.0);
            Check.Near("core avatar: the heading east is 90 degrees", avatar.ViewYawDegrees, 90f, 0.0);

            // A slope to the north: the floor under the low edge and under the high edge.
            UWTile slope = level.GetTile(slopeX, slopeY);
            int low = UWMath.Clamp(UWUnits.WorldToZPos(slope.FloorHeight), 0, 127);
            int high = UWMath.Clamp(UWUnits.WorldToZPos(slope.FloorHeight + (slope.Slope * (0xFF / 256f))), 0, 127);

            motion.PlaceAt((slopeX << 8) + 0x80, slopeY << 8, low << 3, 0);
            Check.Int("core avatar: on a slope the floor's zpos at the low edge", avatar.FloorSpot.ZPos, low);

            motion.PlaceAt((slopeX << 8) + 0x80, (slopeY << 8) + 0xFF, high << 3, 0);
            Check.Int("core avatar: ... and at the high edge", avatar.FloorSpot.ZPos, high);
            Check.Bool("core avatar: ... which is higher", high > low, true);

            // The session's player's numbers.
            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);
            UWArmourProtection.Status status = new UWArmourProtection.Status { DamageTypeProof = 5 };
            UWInventoryModel inventory = new UWInventoryModel(() => data, () => level, Session);

            session.PlayerState.TakeVitals(vitals, status);
            session.PlayerState.TakeInventory(inventory);

            Check.Bool("core avatar: the vitals and the inventory are the session's player's",
                ReferenceEquals(avatar.Vitals, vitals) && ReferenceEquals(avatar.Inventory, inventory), true);
            Check.Int("core avatar: the immunities are the worn status's", avatar.DamageTypeProof, 5);

            avatar.LeaveCombatMode();
            Check.Int("core avatar: leaving the combat mode is the game's around it", left, 1);

            Check.Bool("core avatar: on the ground is the core's not airborne, not hovering, not in water",
                avatar.IsOnGround == (!motion.IsAirborne && !motion.IsInWater
                    && motion.CurrentState != UWPlayerMotion.State.Levitating && motion.CurrentState != UWPlayerMotion.State.Flying), true);

            // THE PLAYER AS A BLOW'S DEFENDER (UWPlayerDefender): one for the session, over its player's vitals,
            // worn status and inventory.
            UWPlayerDefender defender = session.PlayerState.Defender;
            int worn = 0;

            vitals.Skills.SetSkillByNumber(UWPlayerSkills.DefenceSkillNumber, 9);
            vitals.Skills.SetSkillByNumber(UWPlayerSkills.FirstNamedSkillNumber + (int)UWSkill.Axe, 7);
            status.WeaponSkill = UWSkill.Axe;
            status.Armour[UWArmourProtection.PartBody] = 6;
            status.Protection[UWArmourProtection.PartLegs] = 3;
            defender.WearOnCriticalHit = part => worn += 10 + part;

            Check.Bool("defender: the session's player has one, the player's kind",
                ReferenceEquals(defender, session.PlayerState.Defender) && defender.DefenderKind == UWDefenderKind.Player, true);
            Check.Int("defender: the check value is Defence and half the skill of the weapon in hand", defender.Defence, 9 + (7 / 2));
            Check.Str("defender: the armour and the protection of a part are the worn status's",
                defender.ArmourAt(UWArmourProtection.PartBody) + " " + defender.ArmourAt(UWArmourProtection.PartLegs) + " "
                + defender.ProtectionAt(UWArmourProtection.PartLegs) + " " + defender.ProtectionAt(UWArmourProtection.PartBody), "6 0 3 0");
            Check.Str("defender: no part, no armour and no protection", defender.ArmourAt(-1) + " " + defender.ProtectionAt(99), "0 0");
            Check.Bool("defender: an empty slot is no metal", defender.IsArmourMetalAt(UWArmourProtection.PartBody), false);

            inventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Chest] = new UWObject(0x20);
            Check.Bool("defender: leather on the part is no metal", defender.IsArmourMetalAt(UWArmourProtection.PartBody), false);
            inventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Chest] = new UWObject(0x21);
            Check.Bool("defender: mail on the part is metal", defender.IsArmourMetalAt(UWArmourProtection.PartBody), true);
            Check.Bool("defender: ... and only on that part", defender.IsArmourMetalAt(UWArmourProtection.PartLegs), false);
            inventory.EquipSlots[(int)UWArmorItemMap.BodySlot.Chest] = null;

            defender.OnCriticalHit(2);
            Check.Int("defender: a critical hit wears the part's piece the game's way", worn, 12);

            session.PlayerState.Clear();
            defender.OnCriticalHit(2);
            Check.Str("defender: the scene gone - no wear, no defence, no armour",
                worn + " " + defender.Defence + " " + defender.ArmourAt(UWArmourProtection.PartBody), "12 0 0");
            session.PlayerState.TakeVitals(vitals, status);
            session.PlayerState.TakeInventory(inventory);

            CheckPlayerHostRules(data, level);

            // Another session's avatar knows nothing of this player.
            UWSessionAvatar other = new UWSessionAvatar(new UWGameSession(data.GameData), null);

            Check.Bool("core avatar: another session's has no body", other.HasBody, false);
            other.LeaveCombatMode();
        }

        /// <summary>
        /// THE PLAYER HOST'S RULES BOTH GAMES' HOSTS CALL (UWPlayerHostRules): the status
        /// made anew with its stealth onto the vitals, the worn curse's strike of the status pass, and the loop of the
        /// player ticks that came due with the carried lights burning on each. Runs inside a current session (the lights' last
        /// quality is the game's).
        /// </summary>
        private void CheckPlayerHostRules(DataImport data, UWLevel level)
        {
            UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());
            UWArmourProtection.Status status = new UWArmourProtection.Status();

            // THE STATUS: class 3 minor 2 is the first of the stealth spells, bit 2 of the bonus.
            vitals.Spells.TryAddActiveSpell(3, 2, 3);
            status.Armour[UWArmourProtection.PartBody] = 6;
            Session.PlayerHostRules.ComputeStatus(vitals, null, data, status);
            Check.Str("host rules: the status is made anew from what is cast, its stealth on the vitals at once",
                status.Armour[UWArmourProtection.PartBody] + " " + status.StealthBonus + " " + vitals.Noise.StealthBonus, "0 2 2");

            status.Armour[UWArmourProtection.PartBody] = 6;
            Session.PlayerHostRules.ComputeStatus(null, null, data, status);
            Check.Int("host rules: without vitals the status stays as it is", status.Armour[UWArmourProtection.PartBody], 6);

            // THE TICKS: each counts one and wears the spell by one.
            int cycle = vitals.TickInCycle;

            Session.PlayerHostRules.RunPlayerTicks(2, vitals, status, null);
            Check.Str("host rules: two ticks count two and wear the spell by two",
                (vitals.TickInCycle - cycle) + " " + vitals.Spells.ActiveSpells.Count + " " + vitals.Spells.ActiveSpells[0].Stability, "2 1 1");

            Session.PlayerHostRules.RunPlayerTicks(1, vitals, status, null);
            Check.Int("host rules: the third tick ends the spell", vitals.Spells.ActiveSpells.Count, 0);

            Session.PlayerHostRules.RunPlayerTicks(0, vitals, status, null);
            Session.PlayerHostRules.RunPlayerTicks(3, null, status, null);
            Session.PlayerHostRules.RunPlayerTicks(3, vitals, null, null);
            Check.Int("host rules: no ticks, no vitals or no status - nothing runs", vitals.TickInCycle - cycle, 3);

            // THE LIGHTS BURN ON EACH TICK AND ITS COUNTER: a lit light in a hand through the loop loses what the same
            // light loses on the same ticks one by one.
            int lit = -1;

            for (int id = UWObjectMechanics.FirstUnlitLightId + UWObjectMechanics.LitLightOffset;
                id <= UWObjectMechanics.LastUnlitLightId + UWObjectMechanics.LitLightOffset && lit < 0; id++)
            {
                if (data.GameData.ObjectProperties != null && data.GameData.ObjectProperties.GetLightDuration(id) > 0)
                    lit = id;
            }

            UWInventoryModel byLoop = new UWInventoryModel(() => data, () => level, Session);
            UWInventoryModel byHand = new UWInventoryModel(() => data, () => level, Session);
            UWPlayerVitals loopVitals = WoundedVitals(new FakeVitalsHost());
            UWPlayerVitals handVitals = WoundedVitals(new FakeVitalsHost());
            UWObject loopLight = new UWObject((ushort)Math.Max(0, lit)) { Quality = 60 };
            UWObject handLight = new UWObject((ushort)Math.Max(0, lit)) { Quality = 60 };

            byLoop.EquipSlots[(int)UWArmorItemMap.BodySlot.RightHandSlot] = loopLight;
            byHand.EquipSlots[(int)UWArmorItemMap.BodySlot.RightHandSlot] = handLight;

            Session.PlayerHostRules.RunPlayerTicks(24, loopVitals, status, byLoop);

            for (int tick = 0; tick < 24; tick++)
            {
                handVitals.RunGameTick(status.DamageTypeProof);
                byHand.BurnTick(1, handVitals.TickInCycle);
            }

            Check.Bool("host rules: a lit light in the hand burns over a cycle of ticks (quality " + loopLight.Quality + " of 60)",
                lit >= 0 && loopLight.Quality < 60, true);
            Check.Int("host rules: ... as on the same ticks one by one", loopLight.Quality, handLight.Quality);

            // THE WORN CURSE: no dice is no roll and no strike (the first game's host asked every pass, the second's only
            // with dice - the same), with dice the backfire's rule.
            RecordingRandom rolls = new RecordingRandom(1, 1);

            Session.Random.Use(rolls);

            try
            {
                int before = vitals.CurrentHP;

                status.CurseDice = 0;
                Session.PlayerHostRules.StrikeWornCurse(vitals, status);
                Check.Str("host rules: no worn curse - no dice rolled, nothing struck",
                    rolls.Ranges.Count + " " + (before - vitals.CurrentHP), "0 0");

                status.CurseDice = 2;
                Session.PlayerHostRules.StrikeWornCurse(vitals, status);
                Check.Bool("host rules: a worn curse of two dice rolls two and strikes (" + before + " to " + vitals.CurrentHP + ")",
                    rolls.Ranges.Count == 2 && vitals.CurrentHP < before && vitals.CurrentHP >= 3, true);

                Session.PlayerHostRules.StrikeWornCurse(null, status);
                Session.PlayerHostRules.StrikeWornCurse(vitals, null);
                Check.Int("host rules: no vitals or no status - no curse", rolls.Ranges.Count, 2);
            }
            finally
            {
                Session.Random.Use(null);
            }

            CheckPlayerHost(data);
            CheckPlayerStoreUw2();
        }

        /// <summary>
        /// THE SECOND GAME'S PLAYER STORE (UWPlayerStore): one announcement for another
        /// record, none for the same one; the drawn weapon is the record's; the record outlives the scene's end.
        /// </summary>
        private static void CheckPlayerStoreUw2()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw2);
            UWPlayerStore store = session.PlayerState.Record;
            UWPlayerRecordUw2 first = UWPlayerRecordUw2.NewWithoutSave();
            UWPlayerRecordUw2 second = UWPlayerRecordUw2.NewWithoutSave();
            int replaced = 0;

            store.Replaced += () => replaced++;

            store.Replace(first);
            store.Replace(first);

            Check.Str("store: one announcement for a new record, none for the same again", replaced + " " + (store.File == first), "1 True");

            store.Replace(second);
            Check.Str("store: another record - another announcement", replaced + " " + (store.File == second), "2 True");

            // THE DRAWN WEAPON IS THE RECORD'S BIT: bit 0 of the state word 0x60, the poison above it untouched.
            second.Record[UWPlayerRecordUw2.StateWordOffset] = (byte)(5 << 1);

            int stateBefore = second.Record[UWPlayerRecordUw2.StateWordOffset];

            session.PlayerState.DrawWeapon(true);

            bool drawn = session.PlayerState.IsWeaponDrawn && second.Record[UWPlayerRecordUw2.StateWordOffset] == (stateBefore | 1)
                && second.Poison == 5;

            session.PlayerState.DrawWeapon(false);
            Check.Str("store: the drawn weapon is bit 0 of the record's state word, the poison kept",
                drawn + " " + session.PlayerState.IsWeaponDrawn + " " + (second.Record[UWPlayerRecordUw2.StateWordOffset] == (stateBefore & ~1)),
                "True False True");

            // A load puts a drawn weapon away and remembers it for the music (punt_fightmode after a restore); not again.
            session.PlayerState.DrawWeapon(true);
            session.PlayerState.PutWeaponAwayOnLoad();

            string firstState = session.PlayerState.WeaponPutAwayOnLoad + " " + session.PlayerState.IsWeaponDrawn;

            session.PlayerState.PutWeaponAwayOnLoad();
            Check.Str("store: a load puts a drawn weapon away and says so, a sheathed one not",
                firstState + " " + session.PlayerState.WeaponPutAwayOnLoad, "True False False");

            session.PlayerState.Clear();
            Check.Bool("store: the scene's end leaves the record", store.File == second, true);

            store.Replace(null);
            Check.Str("store: no record - announced", replaced + " " + (store.File == null), "3 True");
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

            public void WearOnCriticalHit(int part) => Calls.Add("wear " + part);

            public void OnVitalsChanged()
            {
            }

            public void OnSwimCheckRun() => SwimChecks++;

            public void OnIdentificationReset()
            {
            }

            public void OnDamaged(UWDamageRequest request, UWDamageOutcome outcome)
            {
            }

            public void OnCombatShake(int level)
            {
            }

            public void OnUnsteadyShake(int duration)
            {
            }

            public void OnMessage(string message)
            {
            }

            public void OnKill(bool rewarded)
            {
            }

            public void OnActiveSpellsChanged(bool hastened, bool roamingSight, bool timeFrozen, bool telekinesis)
            {
            }

            public int FrameTicks;

            public readonly List<string> Calls = new List<string>();

            public int TakeFrameTicks(UWSessionClock clock)
            {
                Calls.Add("time");

                return FrameTicks;
            }

            public void OnFrameStart() => Calls.Add("start");

            public void OnClockAdvanced(int frameTicks) => Calls.Add("clock " + frameTicks + " at " + Vitals.ClockValue);

            public void OnTicksCounted(int ticks) => Calls.Add("counted " + ticks);

            public void OnTicksRun(int ticks) => Calls.Add("ran " + ticks + " spell " + Vitals.Spells.ActiveSpells.Count);
        }

        /// <summary>
        /// THE PLAYER'S HOST (UWPlayerHost): the status made anew and told, the stale
        /// mark and the status pass's due mark as both games' components keep them, the curse once per pass.
        /// </summary>
        private void CheckPlayerHost(DataImport data)
        {
            HostPolicyStub policy = new HostPolicyStub { Vitals = WoundedVitals(new FakeVitalsHost()), Data = data };
            UWPlayerHost first = new UWPlayerHost(Session, true, UWPlayerTick.PitTicks);
            UWPlayerHost second = new UWPlayerHost(Session, false, UWPlayerVariantUw2.TickPitTicks);
            int told = 0;
            bool listenerReady = false;

            first.Use(policy);
            first.StatusRefreshed += status =>
            {
                told++;

                // A listener that is not there yet keeps the status stale, as the first game's light and movement.
                if (!listenerReady)
                    first.MarkStatusStale();
            };

            Check.Str("host: the first game's starts stale, the second game's not, neither with a pass due",
                first.IsStatusStale + " " + second.IsStatusStale + " " + first.IsStatusPassDue, "True False False");

            policy.Vitals.Spells.TryAddActiveSpell(3, 2, 3);
            first.RefreshStatusIfStale();
            Check.Str("host: a stale status is made anew and told, its stealth on the vitals",
                told + " " + first.Status.StealthBonus + " " + policy.Vitals.Noise.StealthBonus, "1 2 2");
            Check.Bool("host: ... and stays stale while a listener could not take it", first.IsStatusStale, true);

            listenerReady = true;
            first.RefreshStatusIfStale();
            first.RefreshStatusIfStale();
            Check.Str("host: once every listener took it, it is no longer stale - no third refresh", told + " " + first.IsStatusStale, "2 False");

            first.MarkStatusStale();
            first.RefreshStatusIfStale();
            Check.Int("host: marked stale, the next look makes it anew", told, 3);

            RecordingRandom rolls = new RecordingRandom(1, 1, 1, 1);

            Session.Random.Use(rolls);

            try
            {
                first.RunStatusPass();
                Check.Str("host: no pass due - no refresh, no roll", told + " " + rolls.Ranges.Count, "3 0");

                first.Status.CurseDice = 9;
                first.RequestStatusPass();
                first.RequestStatusPass();
                first.RunStatusPass();
                Check.Str("host: a pass asked twice runs once - made anew (no curse worn), no dice", told + " " + rolls.Ranges.Count + " "
                    + first.IsStatusPassDue, "4 0 False");

                first.RunStatusPass();
                Check.Int("host: ... and not again", told, 4);
            }
            finally
            {
                Session.Random.Use(null);
            }

            second.RefreshStatus();
            Check.Str("host: without a game nothing is computed and the status stays empty",
                second.Status.StealthBonus + " " + second.IsStatusStale, "0 False");

            // THE FRAME'S ORDER (RunFrame): the game's start, the stale status, the time onto the vitals' clock, the game's
            // after the clock, the count, the game's after the count, the ticks (a spell of stability 1 ends on the first),
            // the status pass the ending asked for, the game's after the ticks.
            HostPolicyStub game = new HostPolicyStub { Vitals = WoundedVitals(new FakeVitalsHost()), Data = data };
            UWPlayerHost host = new UWPlayerHost(Session, true, UWPlayerTick.PitTicks);
            int refreshed = 0;

            host.Use(game);
            host.StatusRefreshed += status => game.Calls.Add("status");
            host.StatusRefreshed += status => refreshed++;
            game.Vitals.StatusPassDue += host.RequestStatusPass;
            game.Vitals.Spells.TryAddActiveSpell(3, 2, 1);
            game.Calls.Clear();

            int clock = game.Vitals.ClockValue;

            game.FrameTicks = UWPlayerTick.PitTicks - 1;
            host.RunFrame(null);
            Check.Str("host frame: a frame short of a tick - the stale status first, the pass the new spell asked for after the count",
                string.Join(", ", game.Calls), "start, status, time, clock " + (UWPlayerTick.PitTicks - 1) + " at " + (clock + UWPlayerTick.PitTicks - 1)
                + ", counted 0, status, ran 0 spell 1");

            game.Calls.Clear();
            game.FrameTicks = 1;
            host.RunFrame(null);
            Check.Str("host frame: the frame the tick comes due - the spell ends, the pass makes the status anew after the ticks",
                string.Join(", ", game.Calls), "start, time, clock 1 at " + (clock + UWPlayerTick.PitTicks) + ", counted 1, status, ran 1 spell 0");
            Check.Str("host frame: the count handed on, nothing stale left", host.TicksFed + " " + host.IsStatusStale + " " + host.IsStatusPassDue,
                UWPlayerTick.PitTicks + " False False");

            game.Calls.Clear();
            game.FrameTicks = 0;
            host.PreloadTicks(UWPlayerTick.PitTicks);
            host.RunFrame(null);
            game.FrameTicks = 1;
            host.RunFrame(null);
            Check.Str("host frame: a whole tick preloaded - a held frame counts nothing, the next frame's time brings the tick",
                string.Join(", ", game.Calls), "start, time, clock 0 at " + (clock + UWPlayerTick.PitTicks) + ", counted 0, ran 0 spell 0, start, time, clock 1 at "
                + (clock + UWPlayerTick.PitTicks + 1) + ", counted 1, ran 1 spell 0");

            UWPlayerHost idle = new UWPlayerHost(Session, true, UWPlayerTick.PitTicks);

            idle.RunFrame(null);
            Check.Str("host frame: without a game nothing runs", idle.TicksFed + " " + idle.IsStatusStale, "0 True");

            CheckPlayerHostNoise(data);
        }

        /// <summary>
        /// THE HOST'S NOISE (its own call at the terrain's stage, UWPlayerHost.TickNoise): the clock's
        /// running frames since the last call go to the vitals' noise rule - held frames bring none, a new clock (a new or loaded game) none either. A reference fed by hand
        /// with the same ticks shows the same noise.
        /// </summary>
        private void CheckPlayerHostNoise(DataImport data)
        {
            NoiseHost noise = new NoiseHost { IsMoving = true, MovementFraction = 1f };
            UWPlayerVitals vitals = new UWPlayerVitals(noise, Session);
            UWPlayerVitals reference = new UWPlayerVitals(noise, Session);
            UWPlayerHost host = new UWPlayerHost(Session, false, UWPlayerTick.PitTicks);
            UWSessionClock clock = new UWSessionClock();
            const int FrameTicks = 8;

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);
            reference.Initialise(null, UWPlayerVitals.StartValues.Default);
            host.Use(new HostPolicyStub { Vitals = vitals, Data = data });

            host.TickNoise(null);

            int withoutClock = vitals.Noise.Quietness;

            // A quarter second of walking, frame by frame.
            for (int frame = 0; frame < 4; frame++)
            {
                clock.BeginFrameTicks(FrameTicks, true);
                host.TickNoise(clock);
            }

            reference.Noise.TickQuietness(4 * FrameTicks);

            int walked = vitals.Noise.Quietness;

            // Standing: forty held frames, then forty running ones.
            noise.IsMoving = false;

            for (int frame = 0; frame < 40; frame++)
            {
                clock.BeginFrameTicks(FrameTicks, false);
                host.TickNoise(clock);
            }

            int held = vitals.Noise.Quietness;

            reference.Noise.TickQuietness(0);

            for (int frame = 0; frame < 40; frame++)
            {
                clock.BeginFrameTicks(FrameTicks, true);
                host.TickNoise(clock);
            }

            reference.Noise.TickQuietness(40 * FrameTicks);

            int stood = vitals.Noise.Quietness;

            // A new clock starts below the last count: no time has passed.
            UWSessionClock newClock = new UWSessionClock();

            newClock.BeginFrameTicks(FrameTicks * 40, true);
            host.TickNoise(newClock);

            Check.Str("host noise: no clock, walking, held, standing, a new clock",
                withoutClock + " " + (walked > 0) + " " + (held == walked) + " " + (stood < walked) + " " + (vitals.Noise.Quietness == stood),
                "0 True True True True");
            Check.Int("host noise: the same as the noise rule fed the clock's running ticks by hand", vitals.Noise.Quietness, reference.Noise.Quietness);

            // The player's frame leaves the noise alone: the attack's noise after the noise call is the frame's last.
            vitals.Noise.MakeNoise(UWPlayerNoise.ChargingNoise);
            newClock.BeginFrameTicks(FrameTicks * 40, true);
            host.RunFrame(newClock);
            Check.Int("host noise: the player's frame does not run the noise", vitals.Noise.Quietness, UWPlayerNoise.ChargingNoise);
        }

        private void CheckSessionStartResets(CheckContext context)
        {
            DataImport data = context.Data;

            Session = new UWGameSession(data.GameData);

            string empty = DescribeSession();

            // NEW GAME: everything of the previous game is gone, with a new character seeded.
            DirtySession(context);
            Session = new UWGameSession(data.GameData);
            Check.Str("session: New Game starts with every session value reset", DescribeSession(), empty);

            UWPlayerRecordUw1 newCharacter = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules));

            Session.PlayerState.Record.Replace(newCharacter);
            ExpectSeeded("session: New Game", newCharacter);

            // LOAD: the same, seeded from each save game.
            List<string> saves = new List<string>();

            if (!string.IsNullOrEmpty(context.SavesPath) && Directory.Exists(context.SavesPath))
                foreach (string save in Directory.GetDirectories(context.SavesPath).OrderBy(path => path, StringComparer.Ordinal))
                    if (File.Exists(Path.Combine(save, "PLAYER.DAT")))
                        saves.Add(save);

            foreach (string save in saves)
            {
                UWPlayerRecordUw1 player = UWPlayerRecordUw1.Load(save);
                string name = Path.GetFileName(save);

                DirtySession(context);
                Session = new UWGameSession(data.GameData);
                Check.Str("session: Load " + name + " starts with every session value reset", DescribeSession(), empty);

                Session.PlayerState.Record.Replace(UWPlayerRecordUw1.Load(save));
                ExpectSeeded("session: Load " + name, player);
            }

            if (saves.Count == 0)
                Check.Pass("session: Load", "no saves given (--saves <folder>)");

            // AND A NEW GAME AFTER THE LOAD: nothing of the loaded game survives.
            DirtySession(context);
            Session = new UWGameSession(data.GameData);
            Check.Str("session: New Game after Load starts with every session value reset", DescribeSession(), empty);
        }

        /// <summary>The stores over the record hold exactly what PLAYER.DAT holds; nothing else was set.</summary>
        private void ExpectSeeded(string name, UWPlayerRecordUw1 player)
        {
            bool quests = Session.Quests.All.Count == Enumerable.Range(0, UWPlayerRecordUw1.QuestCount).Count(at => player.GetQuest(at) != 0);
            bool variables = Session.Variables.All.Count == Enumerable.Range(0, UWPlayerRecordUw1.VariableCount).Count(at => player.GetVariable(at) != 0);

            for (int at = 0; at < UWPlayerRecordUw1.QuestCount; at++)
                quests &= Session.Quests.Get(at) == player.GetQuest(at);

            for (int at = 0; at < UWPlayerRecordUw1.VariableCount; at++)
                variables &= Session.Variables.Get(at) == player.GetVariable(at);

            Check.Bool(name + ": the quest flags are the save game's", quests, true);
            Check.Bool(name + ": the game variables are the save game's", variables, true);
            Check.Bool(name + ": the story flags are the save game's",
                Session.Story.TalismansDestroyable == player.GetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.TalismansDestroyableBit)
                && Session.Story.GaramonBuried == player.GetBit(UWPlayerRecordUw1.EndgameBitsOffset, UWPlayerRecordUw1.GaramonBuriedBit)
                && Session.Story.CupOfWonderFound == player.GetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.CupOfWonderBit)
                && Session.Story.KeyOfTruthGiven == player.GetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.KeyOfTruthBit)
                && Session.Story.OrbDestroyed == player.GetBit(UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.OrbDestroyedBit)
                && Session.Story.OrbManaBackup == player.Record[UWPlayerRecordUw1.OrbManaOffset]
                && Session.Story.SilverTreeLevel == player.SilverTreeLevel
                && Session.Story.MoonstoneLevel == player.MoonstoneLevel, true);
        }

        /// <summary>Gives every session-owned value something other than its start value, through
        /// the rules the game uses.</summary>
        private void DirtySession(CheckContext context)
        {
            DataImport data = context.Data;

            Session.Quests.Set(5, 3);
            Session.Variables.Set(31, 7);
            Session.Story.TalismansDestroyable = true;
            Session.Story.GaramonBuried = true;
            Session.Story.CupOfWonderFound = true;
            Session.Story.KeyOfTruthGiven = true;
            Session.Story.OrbDestroyed = true;
            Session.Story.OrbManaBackup = 42;
            Session.Story.SilverTreeLevel = 4;
            Session.Story.MoonstoneLevel = 2;
            Session.World.CurrentLevel = context.Level(0);
            Session.ArmourProtection.ResistBlowsAddsArmour = true;

            UWSessionQuirks quirks = Session.Quirks;

            for (int kind = 0; kind < quirks.LavaFlagKept.Length; kind++)
                quirks.LavaFlagKept[kind] = true;

            quirks.LastCastTicks = 3200;
            quirks.CastDelayTicks = 64;

            Session.ObjectLightColour.TryGet(UWObjectIds.FirstCreature - 1, out _, out _, out _);

            Session.TrapLog.Detail = "dirty";
            Session.TrapLog.Record(new UWObject(0x180), null, true);
            Session.LevelWriter.Warnings.Add("dirty");

            Session.CritterClock.Advance(64, false);
            Session.CritterAlarm.Kind = 3;
            Session.CritterAlarm.Index = 7;
        }

        /// <summary>Every session-owned value.</summary>
        private string DescribeSession()
        {
            UWGameSession session = Session;
            StringBuilder text = new StringBuilder();

            text.Append("quests ").Append(string.Join(",", Session.Quests.All.OrderBy(o => o.Key).Select(o => o.Key + "=" + o.Value)));
            text.Append("; variables ").Append(string.Join(",", Session.Variables.All.OrderBy(o => o.Key).Select(o => o.Key + "=" + o.Value)));
            text.Append("; story ").Append(Session.Story.TalismansDestroyable).Append(Session.Story.GaramonBuried)
                .Append(Session.Story.CupOfWonderFound).Append(Session.Story.KeyOfTruthGiven).Append(Session.Story.OrbDestroyed)
                .Append(' ').Append(Session.Story.OrbManaBackup).Append(' ').Append(Session.Story.SilverTreeLevel)
                .Append(' ').Append(Session.Story.MoonstoneLevel).Append(' ').Append(Session.Story.SilverTreeLevel);
            text.Append("; carried level ").Append(Session.World.CurrentLevel != null);
            text.Append("; resist blows ").Append(Session.ArmourProtection.ResistBlowsAddsArmour);
            text.Append("; lava ").Append(Session.Quirks.LavaFlagKept[(int)UWCreatureMotion.Kind.Land])
                .Append(Session.Quirks.LavaFlagKept[(int)UWCreatureMotion.Kind.Flier])
                .Append(Session.Quirks.LavaFlagKept[(int)UWCreatureMotion.Kind.Swimmer]);
            text.Append("; cast pause ").Append(session.Quirks.LastCastTicks).Append('+').Append(session.Quirks.CastDelayTicks);
            text.Append("; light colours ").Append(session.LightColours.Count);
            text.Append("; trap log ").Append(Session.TrapLog.Entries.Count).Append(' ').Append(Session.TrapLog.Detail ?? "-");
            text.Append("; writer warnings ").Append(Session.LevelWriter.Warnings.Count);
            text.Append("; critter clock ").Append(session.CritterClock.Clock).Append('/').Append(session.CritterClock.Phase);
            text.Append("; alarm ").Append(session.CritterAlarm.Kind).Append('/').Append(session.CritterAlarm.Index);

            return text.ToString();
        }

        /// <summary>
        /// The session's generator is the original's rand
        /// (UWOriginalRandom) with the original's way of taking a range (rand() % n), every call one
        /// roll; the same seed repeats the sequence, two sessions draw independently, a scripted
        /// source sits in front without moving the generator.
        /// </summary>
        private void CheckSessionRandom()
        {
            Check.Group("Session random (UWSessionRandom: the original's rand, one per session)");

            UWGameSession before = Session;

            try
            {
                UWSessionRandom random = new UWSessionRandom(1);

                Check.Seq("session rng: seed 1 rolls the original's 346, 130, 10982",
                    new[] { random.Next(UWOriginalRandom.Range), random.Next(UWOriginalRandom.Range), random.Next(UWOriginalRandom.Range) },
                    new[] { 346, 130, 10982 });

                // Every way of drawing is one roll of the original's generator, taken as it takes it.
                UWSessionRandom session = new UWSessionRandom(0x4D2);
                UWOriginalRandom original = new UWOriginalRandom(0x4D2);
                bool same = true;

                for (int at = 0; at < 200; at++)
                {
                    same &= session.Next(7) == original.Next() % 7;
                    same &= session.Next(8) == (original.Next() & 7);
                    same &= session.Next(-3, 4) == -3 + (original.Next() % 7);
                    same &= session.Next(1) == 0 && original.Next() >= 0;
                }

                Check.Bool("session rng: Next(n) is rand() % n, Next(a, b) a + rand() % (b - a), one roll each", same, true);

                int wide = new UWSessionRandom(5).Next(1 << 20);
                UWOriginalRandom originalRandom = new UWOriginalRandom(5);
                int expected = (int)((((long)originalRandom.Next() << 15) | (long)originalRandom.Next()) % (1 << 20));

                Check.Int("session rng: a range beyond 0x8000 takes two rolls", wide, expected);

                // The seed: the same seed repeats, the lower word counts (InitRNG), Reseed restarts.
                int[] first = Draw(new UWSessionRandom(77), 12);

                Check.Seq("session rng: the same seed draws the same sequence", Draw(new UWSessionRandom(77), 12), first);
                Check.Seq("session rng: only the seed's lower word counts, as InitRNG takes it", Draw(new UWSessionRandom(77 + 0x10000), 12), first);

                UWSessionRandom again = new UWSessionRandom(3);

                Draw(again, 5);
                again.Reseed(77);
                Check.Seq("session rng: Reseed starts the sequence again", Draw(again, 12), first);

                // A scripted source in front; taken away, the generator continues where it was.
                UWSessionRandom scripted = new UWSessionRandom(77);
                int[] head = Draw(scripted, 4);

                scripted.Use(new ConstantRandom(5));
                Check.Seq("session rng: a scripted source answers while it is in front", Draw(scripted, 3), new[] { 5, 5, 5 });

                scripted.Use(null);
                Check.Seq("session rng: without it the generator continues where it was",
                    head.Concat(Draw(scripted, 8)).ToArray(), first);

                // Two sessions: each its own generator.
                UWGameSession a = new UWGameSession(UWGameProfiles.Uw1, 77);
                UWGameSession b = new UWGameSession(UWGameProfiles.Uw1, 77);

                Session = a;
                int[] fromFirst = new int[6];

                for (int at = 0; at < fromFirst.Length; at++)
                    fromFirst[at] = Session.Random.Next(UWOriginalRandom.Range);

                Check.Seq("session rng: a session draws from its own generator", fromFirst, first.Take(6).ToArray());
                Check.Seq("session rng: the other session's generator did not move", Draw(b.Random, 12), first);
                Check.Bool("session rng: without a script the active source is the generator itself", ReferenceEquals(Session.Random.Active, a.Random), true);

                Session.Random.Reseed(77);
                Check.Seq("session rng: Reseed on the session starts its sequence again", Draw(a.Random, 12), first);

                // THE DRAWING'S OWN GENERATOR: pictures rolled between two
                // rule draws leave the rules' sequence as it was.
                UWGameSession c = new UWGameSession(UWGameProfiles.Uw1, 77);
                UWGameSession d = new UWGameSession(UWGameProfiles.Uw1, 77);
                int[] plain = Draw(c.Random, 6);
                int[] withPictures = new int[6];

                Session = d;

                for (int at = 0; at < withPictures.Length; at++)
                {
                    for (int picture = 0; picture < at + 3; picture++)
                        Session.PresentationRandom.Next(0, 8);

                    withPictures[at] = Session.Random.Next(UWOriginalRandom.Range);
                }

                Check.Seq("presentation rng: pictures drawn between the rules' rolls leave them as they were", withPictures, plain);
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>
        /// THE LIZARD WORDS' ANSWERS follow the menu (GitHub issue 20): the VM clears and
        /// refills one list for every menu, so the shown answers must not be cached by that list and its count - Sseetharee's
        /// second menu has four answers as the first, and 4 chosen there is not "Why not?". Her conversation is run with All
        /// through its first menus: the shown answers are always the pending ones with their meanings.
        /// </summary>
        private void CheckLizardChoices(CheckContext context)
        {
            Check.Group("Lizard words: the answers shown are the menu's (Sseetharee, slot 15)");

            UWLevel level = context.Level(0);
            IUWChoicesPort old = Session.Program.Choices;

            if (level == null)
            {
                Check.Fail("lizard answers", "no level");

                return;
            }

            Session.Program.Choices = new FakeChoicesPort { LizardWords = UWLizardWordsEnum.All };

            try
            {
                UWNpc npc = new UWNpc((ushort)UWObjectIds.FirstCreature) { WhoAmI = 15 };
                UWConversationSession conversation = TalkOn(level, context.Data, npc, 15);
                List<string> menus = new List<string>();
                int stale = 0;

                conversation.Advance();

                for (int menu = 0; menu < 3 && !conversation.IsFinished && conversation.Choices.Count > 0; menu++)
                {
                    // Asked twice, as the views ask every frame: the second answer comes from the cache.
                    IReadOnlyList<string> first = conversation.Choices;
                    string shown = string.Join(" | ", conversation.Choices);
                    string wanted = string.Join(" | ", conversation.RawChoices.Select(choice =>
                        UWLizardWords.Shown(Session.Program.LizardWords, choice, Session.Knowledge)));

                    if (shown != wanted)
                        stale++;

                    menus.Add(shown);
                    conversation.Choose(first.Count);
                }

                Check.Bool("lizard answers: at least two menus run (" + string.Join(" / ", menus) + ")", menus.Count >= 2, true);
                Check.Int("lizard answers: menus whose shown answers were not the pending ones", stale, 0);
            }
            finally
            {
                Session.Program.Choices = old;
            }
        }

        /// <summary>
        /// A CALL TO 65535 ENDS THE CONVERSATION: Sseetharee's answer
        /// "Why not?" calls the jump target the data never got; the original ends the conversation, so we end it too
        /// instead of stopping with "Instruction pointer 65535 lies outside the program". Every answer path of her
        /// conversation (to eight answers deep) is run: none may end in an error, and "Why not?" ends it.
        /// </summary>
        private void CheckConversationNoTarget(CheckContext context)
        {
            Check.Group("A conversation's CALL 65535 ends it (Sseetharee, slot 15)");

            UWLevel level = context.Level(0);

            if (level == null)
            {
                Check.Fail("call 65535", "no level");

                return;
            }

            Queue<List<int>> paths = new Queue<List<int>>();
            List<string> errors = new List<string>();
            int runs = 0;
            int endedOnWhyNot = 0;

            paths.Enqueue(new List<int>());

            while (paths.Count > 0 && runs < 3000)
            {
                List<int> path = paths.Dequeue();
                UWNpc npc = new UWNpc((ushort)UWObjectIds.FirstCreature) { WhoAmI = 15 };
                UWConversationSession conversation = TalkOn(level, context.Data, npc, 15);

                runs++;
                conversation.Advance();

                foreach (int pick in path)
                {
                    if (!conversation.IsFinished)
                        conversation.Choose(pick);
                }

                if (!string.IsNullOrEmpty(conversation.Error))
                {
                    errors.Add(string.Join(",", path) + ": " + conversation.Error);

                    continue;
                }

                if (conversation.IsFinished)
                {
                    if (conversation.Lines.Count > 0 && conversation.Lines[conversation.Lines.Count - 1].Text == "Why not?")
                        endedOnWhyNot++;

                    continue;
                }

                if (path.Count >= 8)
                    continue;

                for (int k = 1; k <= conversation.RawChoices.Count; k++)
                    paths.Enqueue(new List<int>(path) { k });
            }

            Check.Str("call 65535: no answer path ends in an error (" + runs + " runs)", string.Join(" / ", errors), string.Empty);
            Check.Bool("call 65535: \"Why not?\" ends the conversation (" + endedOnWhyNot + " paths)", endedOnWhyNot > 0, true);
        }

        /// <summary>
        /// MURGO'S LESSONS TEACH THE WORDS (GitHub issue 20): his mimes come by print, not
        /// say, and only say reports what was seen, so the lesson must be learned through print as well. His conversation is run until the
        /// lesson menu, "What does "sseth" mean?" is chosen, and then "Other..." with "Urgo" typed: both words
        /// must be known afterwards, in a knowledge of its own.
        /// </summary>
        private void CheckLizardLessons(CheckContext context)
        {
            Check.Group("Lizard words: Murgo's lessons teach them (slot 24)");

            UWLevel level = context.Level(0);
            UWKnowledge old = Session.Knowledge;

            if (level == null)
            {
                Check.Fail("lizard lessons", "no level");

                return;
            }

            try
            {
                Queue<List<int>> paths = new Queue<List<int>>();
                string found = null;
                int runs = 0;

                paths.Enqueue(new List<int>());

                while (paths.Count > 0 && runs < 5000 && found == null)
                {
                    List<int> path = paths.Dequeue();

                    Session.Knowledge = new UWKnowledge();

                    UWNpc npc = new UWNpc((ushort)UWObjectIds.FirstCreature) { WhoAmI = 24 };
                    UWConversationSession conversation = TalkOn(level, context.Data, npc, 24);

                    runs++;
                    conversation.Advance();

                    foreach (int pick in path)
                    {
                        if (!conversation.IsFinished && !conversation.IsAskingText)
                            conversation.Choose(pick);
                    }

                    if (conversation.IsFinished || conversation.IsAskingText)
                        continue;

                    int sseth = -1;
                    int other = -1;

                    for (int k = 0; k < conversation.RawChoices.Count; k++)
                    {
                        if (conversation.RawChoices[k].Contains("\"sseth\""))
                            sseth = k + 1;
                        else if (conversation.RawChoices[k].StartsWith("Other"))
                            other = k + 1;
                    }

                    if (sseth > 0 && other > 0)
                    {
                        conversation.Choose(sseth);

                        for (int k = 0; k < conversation.RawChoices.Count; k++)
                        {
                            if (conversation.RawChoices[k].StartsWith("Other"))
                                other = k + 1;
                        }

                        conversation.Choose(other);

                        if (conversation.IsAskingText)
                            conversation.SupplyText("Urgo");

                        found = "sseth " + Session.Knowledge.HasFlag(UWLizardWords.Find("sseth").Flag)
                            + ", urgo " + Session.Knowledge.HasFlag(UWLizardWords.Find("urgo").Flag)
                            + ", bica " + Session.Knowledge.HasFlag(UWLizardWords.Find("bica").Flag);
                        continue;
                    }

                    if (path.Count >= 9)
                        continue;

                    for (int k = 1; k <= conversation.RawChoices.Count; k++)
                        paths.Enqueue(new List<int>(path) { k });
                }

                Check.Str("lizard lessons: the menu reached (" + runs + " runs) and the words learned", found,
                    "sseth True, urgo True, bica False");

                // His name guessed right ("Murgo" typed at "Thy name is ...") teaches urgo as well.
                string name = null;
                string wrong = null;

                paths.Clear();
                paths.Enqueue(new List<int>());
                runs = 0;

                while (paths.Count > 0 && runs < 5000 && (name == null || wrong == null))
                {
                    List<int> path = paths.Dequeue();

                    runs++;

                    foreach (string typed in new[] { "Murgo", "Gurgo" })
                    {
                        Session.Knowledge = new UWKnowledge();

                        UWNpc npc = new UWNpc((ushort)UWObjectIds.FirstCreature) { WhoAmI = 24 };
                        UWConversationSession conversation = TalkOn(level, context.Data, npc, 24);

                        conversation.Advance();

                        foreach (int pick in path)
                        {
                            if (!conversation.IsFinished && !conversation.IsAskingText)
                                conversation.Choose(pick);
                        }

                        if (!conversation.IsAskingText || !conversation.Lines[conversation.Lines.Count - 1].Text.StartsWith("I have it."))
                        {
                            if (typed == "Murgo" && !conversation.IsFinished && !conversation.IsAskingText && path.Count < 6)
                            {
                                for (int k = 1; k <= conversation.RawChoices.Count; k++)
                                    paths.Enqueue(new List<int>(path) { k });
                            }

                            break;
                        }

                        conversation.SupplyText(typed);

                        string known = "urgo " + Session.Knowledge.HasFlag(UWLizardWords.FlagPrefix + UWLizardWords.NameWord);

                        if (typed == "Murgo")
                            name = known;
                        else
                            wrong = known;
                    }
                }

                Check.Str("lizard lessons: his name guessed right teaches urgo, a wrong guess not",
                    name + " / " + wrong, "urgo True / urgo False");
            }
            finally
            {
                Session.Knowledge = old;
            }
        }

        /// <summary>
        /// The barter's global draw: once the four slots are full,
        /// setup_to_barter (BARTER.C) passes over an item when the global rand masked to three bits
        /// is below five - five in eight, from the session's generator. A scripted source answers 4, 5 and 7 for the three items after
        /// the first four: the first is passed over, the other two take slots 0 and 1.
        /// </summary>
        private void CheckBarterOverflow(CheckContext context)
        {
            Check.Group("Barter overflow (setup_to_barter: five in eight from the session's generator)");

            DataImport data = context.Data;
            UWLevel level = context.Level(0);
            List<int> valuable = new List<int>();
            UWCommonObjectProperties.Entry entry;

            // Valuable things of a minor class other than 0 (the first of minor class 0 is kept back).
            for (int id = 0x80; id < 0x140 && valuable.Count < 7; id++)
                if (((id >> 4) & 3) != 0 && data.GameData.CommonObjectProperties.TryGet(id, out entry) && entry.Value > 0)
                    valuable.Add(id);

            if (level == null || valuable.Count < 7)
            {
                Check.Fail("barter overflow", "no level or fewer than seven valuable objects");

                return;
            }

            UWNpc npc = new UWNpc((ushort)UWObjectIds.FirstCreature) { LootSpawned = true };

            foreach (int id in valuable)
                npc.Contents.Add(new UWObject((ushort)id));

            // Any conversation will do: the function is called the way the machine calls it, by name.
            UWConversationSession conversation = TalkOn(level, data, npc, 1);
            UWConversationTrade trade = conversation.Trade;
            RecordingRandom script = new RecordingRandom(4, 5, 7);

            if (trade == null)
            {
                Check.Fail("barter overflow", "no trade: " + conversation.Error);

                return;
            }

            Session.Random.Use(script);

            try
            {
                conversation.CallUnknown("setup_to_barter", 0, Array.Empty<int>(), Array.Empty<int>(), null);
            }
            finally
            {
                Session.Random.Use(null);
            }

            Check.Str("barter overflow: three rolls, each one of eight", string.Join(" ", script.Ranges), "8 8 8");
            Check.Seq("barter overflow: the slots hold items 6, 7, 3 and 4 (item 5 rolled 4, passed over)",
                trade.NpcItems.Select(item => item == null ? -1 : valuable.IndexOf(item.ID) + 1).ToArray(),
                new[] { 6, 7, 3, 4 });
        }

        private static int[] Draw(UWSessionRandom random, int count)
        {
            int[] rolls = new int[count];

            for (int at = 0; at < count; at++)
                rolls[at] = random.Next(UWOriginalRandom.Range);

            return rolls;
        }

        /// <summary>Walks the public properties and fields of two sessions side by side and lists
        /// every reference both hold (the installation's data excepted - that one is shared on
        /// purpose). Holders of the engine-free layer are walked one level further.</summary>
        private static void CollectShared(object first, object second, string path, List<string> shared, int depth)
        {
            if (first == null || second == null || depth > 2)
                return;

            Type type = first.GetType();
            List<(string Name, object First, object Second)> members = new List<(string, object, object)>();

            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (property.GetIndexParameters().Length == 0)
                    members.Add((property.Name, property.GetValue(first), property.GetValue(second)));

            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                members.Add((field.Name, field.GetValue(first), field.GetValue(second)));

            foreach ((string name, object a, object b) in members)
            {
                // The installation's data and the game's profile are shared by design: read once,
                // never changed (the profile one instance per game); OBJECTS.DAT's table among them,
                // which the player's light reads; the installation's pictures too, which the weapon hand shows (its
                // frames and the power gem); the game's texts and its spell table (UWMagicFacts.Spells).
                if (a == null || b == null || a is string || a.GetType().IsValueType || a is UWGameData || a is UWGameTexts || a is IUWGameProfile
                    || a is UWObjectProperties || a is UWTexture || a is IReadOnlyList<UWRunicMagic.Spell>)
                    continue;

                if (ReferenceEquals(a, b))
                    shared.Add(path + "." + name);
                else if (a.GetType().Namespace == typeof(UWGameSession).Namespace)
                    CollectShared(a, b, path + "." + name, shared, depth + 1);
            }
        }

        /// <summary>UWOriginalRandom: RNG_seg005_DE7 is Borland's rand, InitRNG sets
        /// the seed. The Gray Goblin #234 of level 1 seeds its barter with its object number: its
        /// threshold nibble 9 gives 54, moved by -2 percent to 53.</summary>
        private static void CheckOriginalRandom()
        {
            Check.Group("Original random generator");

            UWOriginalRandom random = new UWOriginalRandom(1);

            ExpectInt("rng: seed 1, first roll", random.Next(), 346);
            ExpectInt("rng: seed 1, second roll", random.Next(), 130);
            ExpectInt("rng: seed 1, third roll", random.Next(), 10982);

            ExpectInt("rng: goblin #234 threshold 9 * 6 with noise -25 to 25",
                new UWOriginalRandom(234).Noise(54, -25, 25), 53);
        }
    }
}

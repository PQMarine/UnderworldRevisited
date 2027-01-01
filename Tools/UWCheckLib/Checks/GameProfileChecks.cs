using System.Collections.Generic;
using System.IO;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE GAME PROFILE: the first game's profile holds
    /// what the code holds as values of the game - the image folder, the program with its size and hash,
    /// the cache, save and game folders; the install code and the game folder
    /// read them from it; the game data and the session carry the profile, and a session without
    /// data is the first game's. With the image at hand: the profile's folder and program are in it.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckGameProfile(CheckContext context)
        {
            Check.Group("The game profile (UW2 plan, phase 0 step 1)");

            IUWGameProfile uw1 = UWGameProfiles.Uw1;

            Check.Str("profile: the first game's values", uw1.Game + "|" + uw1.ImageFolder + "|" + uw1.Executable + "|" + uw1.ExecutableSize + "|"
                + uw1.ExecutableSha1 + "|" + uw1.CacheFolder + "|" + uw1.SaveFolder + "|" + uw1.GameFolder,
                "Uw1|UW|UW.EXE|547248|226fed4dba9718a7c972de5451b520fcd16546c0|UW1|UNDEROM1|UW1");
            IUWGameProfile uw2 = UWGameProfiles.Uw2;

            Check.Str("profile: the second game's values (phase 0 step 4)", uw2.Game + "|" + uw2.ImageFolder + "|" + uw2.Executable + "|" + uw2.ExecutableSize + "|"
                + uw2.ExecutableSha1 + "|" + uw2.CacheFolder + "|" + uw2.SaveFolder + "|" + uw2.GameFolder,
                "Uw2|UW2|UW2.EXE|675184|41a23de0fa85c375920ae5d0dbd2ec5f4657c758|UW2|UNDEROM2|UW2");
            Check.Bool("profile: the second game's rule set exists (phase 2 step 4), and every variant, the trap tables last (G3 part H1)",
                uw2.CreateOriginalRules() != null && uw2.Motion != null
                && new UWGameSession(uw2).TrapKinds != null && new UWGameSession(uw2).DoActions != null && uw2.Traps != null, true);
            Check.Str("profile: a start that fails: the first game asks for the data, the second shows its menu screen (IsPlayable)", uw1.IsPlayable + " " + uw2.IsPlayable, "True False");
            // The install facts: the values the install, mod and language code read from the profile.
            foreach (IUWGameProfile game in UWGameProfiles.All)
                Check.Str("profile: the install facts of " + game.Game, game.GogProductId + "|" + game.EaKey + "|" + string.Join("+", game.GogFolderNames) + "|"
                    + game.SteamFolderName + "|" + game.DocumentNumber + "|" + game.ModId + "|" + game.ModPictureFolder + "|" + game.TextPackFolder + "|"
                    + game.AdoptsLegacyFiles + "|" + (UWGameProfiles.ByModId(game.ModId.ToUpperInvariant()) == game),
                    game == uw1 ? "1207662463|Ultima Underworld 1 (EA)|Ultima Underworld|Ultima Underworld I|1|uw1|UW1||True|True"
                    : "1207662473|Ultima Underworld 2 (EA)|Ultima Underworld 2+Ultima Underworld II|Ultima Underworld II|2|uw2|UW2|UW2|False|True");
            Check.Str("profile: an unknown mod id names no game", (UWGameProfiles.ByModId("uw3") == null) + " " + (UWGameProfiles.ByModId(null) == null), "True True");
            // The trap variant's entry points: the move triggers 0x1A0 to 0x1BF, the door's modes, the
            // resting thing's plates.
            foreach (IUWGameProfile game in UWGameProfiles.All)
            {
                System.Text.StringBuilder move = new System.Text.StringBuilder();

                for (int id = 0x1A0; id < 0x1C0; id++)
                    if (game.Traps.IsMoveTrigger(id))
                        move.Append(id.ToString("X")).Append(' ');

                Check.Str("profile: the trap entry points of " + game.Game, move + "| " + game.Traps.DoorTriggerMode(true) + " "
                    + game.Traps.DoorTriggerMode(false) + " " + game.Facts.Traps.RestingThingPlateMode, game == uw1 ? "1A0 | -1 -1 -1" : "1A0 1AD 1AE 1AF 1B0 1BD 1BE 1BF | 8 9 6");
            }

            // The text and sound variants: the numbers the shared classes take for the second game.
            foreach (IUWGameProfile game in UWGameProfiles.All)
            {
                IUWTextVariant texts = game.Texts;
                UWTextFacts textsFacts = game.Facts.Texts;

                Check.Str("profile: the sentence numbers of " + game.Game, texts.GeneralMessage(UWStringIds.CannotBarterContainerMessage) + " "
                    + texts.GeneralMessage(UWStringIds.RunesOnlyMessage) + " " + texts.GeneralMessage(UWStringIds.DoesNotFitMessage) + " "
                    + texts.GeneralMessage(UWStringIds.NoPlaceToPutMessage) + " " + texts.GeneralMessage(UWStringIds.NoEffectMessage) + " " + texts.GeneralMessage(UWStringIds.TooHeavyToTakeMessage) + " | "
                    + textsFacts.CannotRepairMessage + " " + textsFacts.RepairEstimatePrefix + " " + textsFacts.RepairEstimateInfix + " " + textsFacts.RepairEstimateSuffix + " "
                    + textsFacts.FirstRepairDifficultyWord + " " + textsFacts.TheftMessageBase + " " + textsFacts.LevelUpMessage + " " + textsFacts.FirstTasteMessage + " "
                    + textsFacts.ShrineAdvancedGreatlyMessage + " " + textsFacts.ShrineAdvancedMessage + " "
                    + textsFacts.FirstDirectionMessage + " " + textsFacts.CreatureDetectedMessage + " " + textsFacts.NoCreatureDetectedMessage + " "
                    + textsFacts.CreatureKindDetectedMessage + " | sound " + game.Sound.PlayedEffect(UWSoundsDat.AliasOfFirst) + " "
                    + game.Sound.PlayedEffect(UWSoundsDat.AliasOfSecond) + " " + game.Sound.PlayedEffect(7),
                    game == uw1 ? "187 248 249 259 133 253 | 143 217 218 219 220 226 148 173 29 30 37 60 63 -1 | sound 90 91 7"
                    : "202 263 264 275 -1 269 | 157 232 233 234 235 241 162 188 -1 -1 41 64 67 326 | sound 1 2 7");
            }

            // The second game's compression: three literals, then the ring's 4078 for three ("abcabc");
            // a reference into the spaces the ring starts with; a stream cut short stops where it ends.
            byte[] stream = { 0x07, (byte)'a', (byte)'b', (byte)'c', 0xEE, 0xF0, 0x00, 0x00 };

            Check.Str("lzss: literals and a reference back", System.Text.Encoding.ASCII.GetString(UWLzss.Decode(stream, 0, 6, 6)), "abcabc");
            Check.Str("lzss: a reference into the starting spaces, then a cut stream", "[" + System.Text.Encoding.ASCII.GetString(UWLzss.Decode(new byte[] { 0x00, 0x00, 0x01, 0x05 }, 0, 4, 4)) + "]",
                "[" + new string(' ', 4) + "]");
            Check.Str("profile: the game folder is the profile's", UWGameFolder.Under("root", uw1), Path.Combine("root", UWGameFolder.Uw1));
            Check.Bool("profile: one instance per game, both listed, the first first", UWGameProfiles.Of(UWGame.Uw1) == uw1 && UWGameProfiles.Of(UWGame.Uw2) == uw2
                && UWGameProfiles.All.Length == 2 && UWGameProfiles.All[0] == uw1 && UWGameProfiles.All[1] == uw2, true);
            Check.Str("profile: a session without data plays the game it names; null data or no game is refused",
                (new UWGameSession(uw1, 1).Game == uw1) + " " + (new UWGameSession(uw2, 1).Game == uw2) + " "
                + Refused(() => new UWGameSession((UWGameData)null, 1)) + " " + Refused(() => new UWGameSession((IUWGameProfile)null, 1)),
                "True True True True");

            if (context.HasData)
            {
                Check.Bool("profile: the game data carries the first game's profile", context.Data.GameData.Profile == uw1, true);
                Check.Bool("profile: ... and a session on it plays that game", new UWGameSession(context.Data.GameData, 1).Game == uw1, true);
            }

            if (!string.IsNullOrEmpty(context.ImagePath) && File.Exists(context.ImagePath))
            {
                Check.Bool("profile: the image has the profile's folder (a file of its DATA read through it)", UWGogInstall.ReadDataFile(context.ImagePath, uw1, "PALS.DAT") != null, true);
                CheckBothGamesInImage(context.ImagePath);
            }

            // Phase 0 step 2: the session's rule set is its game's; the rules ask the game's variants.
            Check.Bool("profile: a session's rule set is its game's original (a new one per session)",
                new UWGameSession(UWGameProfiles.Uw1, 1).Rules != new UWGameSession(UWGameProfiles.Uw1, 1).Rules, true);

            if (context.HasData)
                CheckMagicVariantAsked(context);
        }

        /// <summary>Whether making make throws ArgumentNullException (a refused null).</summary>
        private static bool Refused(System.Func<object> make)
        {
            try
            {
                make();
            }
            catch (System.ArgumentNullException)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Both games in the one game.gog (phase 0 step 4): the image holds each game's folder with
        /// its supported program and not a program of another build; the second game extracts into
        /// a cache folder of its own (the tools' cache, beside the first game's) with its DATA and
        /// UW2.EXE as the first game's has UW.EXE; each game's saves are looked for in its own
        /// folder beside the image.
        /// </summary>
        private void CheckBothGamesInImage(string image)
        {
            Check.Str("install: the image holds both games (first, second, another build of the second)",
                UWGogInstall.HasGame(image, UWGameProfiles.Uw1) + " " + UWGogInstall.HasGame(image, UWGameProfiles.Uw2) + " "
                + UWGogInstall.HasGame(image, new OtherBuildProfile()), "True True False");
            Check.Bool("install: the second game's DATA read straight from the image (LEV.ARK, T64.TR)",
                UWGogInstall.ReadDataFile(image, UWGameProfiles.Uw2, "LEV.ARK") != null && UWGogInstall.ReadDataFile(image, UWGameProfiles.Uw2, "T64.TR") != null
                && UWGogInstall.ReadDataFile(image, UWGameProfiles.Uw1, "T64.TR") == null, true);

            string cacheRoot = Path.Combine(Path.GetTempPath(), "UnderworldRevisited");
            string data = UWGogInstall.EnsureExtracted(image, cacheRoot, UWGameProfiles.Uw2, out string error);
            string gameFolder = data == null ? null : Path.GetDirectoryName(data);

            Check.Str("install: the second game extracts into its own cache folder", data == null ? "failed: " + error
                : Path.GetFileName(gameFolder) + "/" + Path.GetFileName(data), "UW2/DATA");

            if (data != null)
            {
                string exe = Path.Combine(gameFolder, UWGameProfiles.Uw2.Executable);

                Check.Bool("install: ... with LEV.ARK, CRIT, CUTS and SOUND, and UW2.EXE the supported build (not the first game's)",
                    File.Exists(Path.Combine(data, "LEV.ARK")) && Directory.Exists(Path.Combine(gameFolder, "CRIT"))
                    && Directory.Exists(Path.Combine(gameFolder, "CUTS")) && Directory.Exists(Path.Combine(gameFolder, "SOUND"))
                    && UWGogInstall.IsSupportedExe(exe, UWGameProfiles.Uw2) && !UWGogInstall.IsSupportedExe(exe, UWGameProfiles.Uw1), true);

                CheckSecondGameScreens(data);

                // A NEW EXTRACTION KEEPS A SAVE: the second game without an installation of its
                // own saves into this folder, and the next extraction must not delete the slot with the folder. A slot written in,
                // the marker changed as another image would, extracted again.
                string marker = Path.Combine(gameFolder, UWGogInstall.MarkerFileName);
                string markerText = File.ReadAllText(marker);

                WriteSlot(gameFolder, "SAVE3", new System.DateTime(2026, 12, 6));
                File.WriteAllText(marker, markerText + "|another image");

                // THE SHARE DONE (the busy line): reported from 0 of the whole to the whole, never backwards.
                long first = -1L, last = -1L, reportedTotal = -1L;
                int reports = 0;
                bool forward = true;

                string again = UWGogInstall.EnsureExtracted(image, cacheRoot, UWGameProfiles.Uw2, out error, (done, total) =>
                {
                    if (reports++ == 0)
                        first = done;

                    forward &= done >= last && (reportedTotal < 0L || total == reportedTotal);
                    last = done;
                    reportedTotal = total;
                });
                bool kept = File.Exists(Path.Combine(gameFolder, "SAVE3", UWGogInstall.SlotMarkerFile));

                Check.Str("install: a new extraction keeps a save left in the cache folder, and writes the marker again",
                    (again == null ? "failed: " + error : "extracted") + " " + (kept ? "kept" : "lost") + " "
                    + (File.ReadAllText(marker) == markerText ? "marker" : "other marker"), "extracted kept marker");
                Check.Str("install: ... its share reported from nothing to the whole, forward only, the whole above 1 MB",
                    first + " " + (last == reportedTotal) + " " + forward + " " + (reportedTotal > 1000000L) + " " + (reports > 10), "0 True True True True");

                // A cache in place reports nothing.
                int againReports = 0;

                UWGogInstall.EnsureExtracted(image, cacheRoot, UWGameProfiles.Uw2, out error, (done, total) => againReports++);
                Check.Int("install: ... and an extraction already in place reports no share", againReports, 0);

                if (Directory.Exists(Path.Combine(gameFolder, "SAVE3")))
                    Directory.Delete(Path.Combine(gameFolder, "SAVE3"), true);
            }

            // Where this machine's saves are found (machine-specific, so reported, not pinned).
            foreach (IUWGameProfile game in UWGameProfiles.All)
                Check.Pass("install: the " + game.Game + " saves for this image", UWGogInstall.GetSavegameFolder(image, game) ?? "none");

            CheckSaveFolderRule();
            CheckSavesOutOfCache();
            CheckSteamInstall();
            CheckGameDocuments();
            CheckValuableRoll();
            CheckPlayerUw2();
            CheckDeathUw2();
            CheckFoodUw2();
            CheckSleepUw2();
            CheckMagicPartAUw2();
            CheckStatusUw2();
            CheckCritterUw2();
            CheckCombatUw2();
        }

        /// <summary>The second game's combat steps (uw2 COMBAT.C, DAMAGE.C).</summary>
        private void CheckCombatUw2()
        {
            IUWCombatVariant combat = UWGameProfiles.Uw2.Combat;
            UWCombatFacts combatFacts = UWGameProfiles.Uw2.Facts.Combat;
            string got = string.Empty;

            foreach (int minor in new[] { 0, 3, 4, 7, 8 })
            {
                combat.WeaponEnchantment(0xC, minor, out int accuracy, out int damage);
                got += accuracy + "/" + damage + " ";
            }

            Check.Str("uw2 combat: a weapon's enchantment, attack score / damage, effect 0 3 4 7 8", got.Trim(), "0/1 0/7 1/0 7/0 0/0");
            Check.Str("uw2 combat: fire on cold resistance doubled, cold on fire, not on both, 200 goes to 255",
                combat.Unresisted(0x20, 10, 8) + " " + combat.Unresisted(8, 10, 0x20) + " " + combat.Unresisted(0x28, 10, 0x20) + " " + combat.Unresisted(0x20, 200, 8),
                "20 20 10 255");
            Check.Str("uw2 combat: doors take damage, the bit and the protected class spare the rest",
                combatFacts.DoorsTakeDamage + " " + combat.ShrugsOff(true, 0) + " " + combat.ShrugsOff(false, UWObjectDamageRules.ImmuneQualityClass) + " " + combat.ShrugsOff(false, 0),
                "True True True False");

            combat.WeaponEnchantment(0xC, 15, out int lastAccuracy, out int lastDamage);
            combat.WeaponEnchantment(0xC, 8, out int firstAccuracy, out int firstDamage);

            Check.Str("uw2 combat: special weapons add nothing but effect 15's damage", firstAccuracy + "/" + firstDamage + " " + lastAccuracy + "/" + lastDamage, "0/0 0/5");
            Check.Str("uw2 combat: the special power of effect 7 8 13 15, another class, the first game",
                combat.SpecialWeapon(0xC, 7) + " " + combat.SpecialWeapon(0xC, 8) + " " + combat.SpecialWeapon(0xC, 13) + " " + combat.SpecialWeapon(0xC, 15) + " "
                + combat.SpecialWeapon(0xB, 9) + " " + UWGameProfiles.Uw1.Combat.SpecialWeapon(0xC, 9), "0 1 6 8 0 0");
            Check.Str("the inventory look's Lore target, first and second game", UWGameProfiles.Uw1.Facts.Inventory.LoreLookTarget + " " + UWGameProfiles.Uw2.Facts.Inventory.LoreLookTarget, "10 8");
            Check.Str("uw2 combat: a power fires on a critical, power 6 on every hit, none without one",
                UWCombatVariantUw2.PowerFires(1, true) + " " + UWCombatVariantUw2.PowerFires(1, false) + " " + UWCombatVariantUw2.PowerFires(6, false) + " " + UWCombatVariantUw2.PowerFires(0, true),
                "True False True False");
            Check.Str("uw2 combat: the kind of a dagger, a cudgel, a jewelled dagger, a sword, the fist, a bow",
                combat.PlayerWeaponKind(3) + " " + combat.PlayerWeaponKind(7) + " " + combat.PlayerWeaponKind(0xA) + " " + combat.PlayerWeaponKind(0) + " "
                + combat.PlayerWeaponKind(UWCombat.FistObjectId) + " " + combat.PlayerWeaponKind(0x19), "2 1 2 2 0 0");
            Check.Str("uw2 combat: the hit's sound of fist, blunt, sharp", combat.MeleeHitSound(0) + " " + combat.MeleeHitSound(1) + " " + combat.MeleeHitSound(2), "4 4 27");
            Check.Str("uw2 combat: the wall's sound of fist, blunt, sharp", combat.WallSound(0) + " " + combat.WallSound(1) + " " + combat.WallSound(2), "8 7 7");
            Check.Str("uw2 combat: blocked on metal: fist, blunt, sharp; sharp on leather",
                combat.BlockedSound(0, true) + " " + combat.BlockedSound(1, true) + " " + combat.BlockedSound(2, true) + " " + combat.BlockedSound(2, false), "8 7 7 8");
            Check.Str("uw2 combat: debris of a chair by class, a dagger, fire on a dagger, a stone", combat.DebrisOf(Session, 0x150, 4, null) + " " + combat.DebrisOf(Session, 3, 4, null) + " "
                + combat.DebrisOf(Session, 3, 8, null) + " " + combat.DebrisOf(Session, 0xA0, 4, null), "220 199 214 214");
            IUWObjectVariant objects = UWGameProfiles.Uw2.Objects;
            UWObjectFacts objectsFacts = UWGameProfiles.Uw2.Facts.Objects;

            Check.Str("uw2 objects: a light is used up at 1, burns out at 1, and its two messages",
                objects.LightUsedUp(2) + " " + objects.LightUsedUp(1) + " " + objectsFacts.BurntOutQuality + " " + objectsFacts.LightUsedUpString + " " + objectsFacts.HandsFullString,
                "False True 1 139 262");
            Check.Str("objects: the storage crystal never stacks in the second game (AddTogether INVPANEL.C:705), the first game's 0xA1 (gold) does",
                objects.NeverStacks(0xA1) + " " + objects.NeverStacks(0xA0) + " " + UWGameProfiles.Uw1.Objects.NeverStacks(0xA1), "True False False");
            IUWMagicVariant magic = UWGameProfiles.Uw2.Magic;
            UWMagicFacts magicFacts = UWGameProfiles.Uw2.Facts.Magic;

            Check.Str("uw2 magic: the table, eight to a circle, In Lor as spell 5, the strings",
                magicFacts.Spells.Count + " " + magicFacts.SpellsPerCircle + " " + magicFacts.Spells[5].RuneSequence + "/" + magicFacts.Spells[5].MajorClass + "/" + magicFacts.Spells[5].MinorClass
                + " " + magicFacts.FailStringBase + " " + magicFacts.HealedString, "69 8 8568/0/131 226 293");
            Check.Str("uw2 magic: a missile and a target spell pay when released, others at once",
                magic.PaysOnRelease(magicFacts.Spells[33]) + " " + magic.PaysOnRelease(magicFacts.Spells[6]), "True False");
            Check.Str("uw2 objects: a burnt-out light has no condition, other things keep theirs",
                objects.LookQuality(0x91, 1) + " " + objects.LookQuality(0x95, 1) + " " + objects.LookQuality(0x91, 2) + " " + objects.LookQuality(0x10, 1),
                "0 0 2 1");
            Check.Str("uw2 objects: the look's strings: owners, nothing, spike, bones",
                objectsFacts.LastOwnerRace + " " + objectsFacts.NothingToSeeString + " " + objectsFacts.DoorSpikedString + " " + objectsFacts.BonesLeadString, "30 169 146 27");
            Check.Str("uw2 objects: a blackrock gem is cool, warm with an owner, others have no word",
                objects.NameWordString(new UWObject(0x118)) + " " + objects.NameWordString(new UWObject(0x11F) { Owner = 3 }) + " " + objects.NameWordString(new UWObject(0x91)),
                "357 358 -1");
            Check.Str("uw2 combat: the launch sounds of a throw, a bow, a sling and the jeweled bow",
                combatFacts.ThrowSound + " " + combat.ShotSound(0x19) + " " + combat.ShotSound(0x18) + " " + combat.ShotSound(0x1F), "28 10 10 28");
            Check.Str("uw2 combat: only a bow or crossbow that flew twangs",
                combat.Twangs(0x19, true) + " " + combat.Twangs(0x1A, true) + " " + combat.Twangs(0x18, true) + " " + combat.Twangs(0x19, false) + " " + combat.Twangs(0x1F, true),
                "True True False False False");
            Check.Str("uw2 combat: no room to fire, and no second sound on a missile's hit",
                combatFacts.NoRoomSound + " " + combatFacts.NoRoomToFireString + " " + combatFacts.MissileDamageSounds, "45 271 False");
            Check.Str("uw1/uw2 a spell missile's launch sound: magic arrow, acid (missile_fire's 0xA; spell_fire's 0x28 and 0xA)",
                UWGameProfiles.Uw1.Combat.SpellMissileLaunchSound(0x17) + " " + UWGameProfiles.Uw1.Combat.SpellMissileLaunchSound(0x16) + " "
                + combat.SpellMissileLaunchSound(0x17) + " " + combat.SpellMissileLaunchSound(0x16), "10 10 40 10");
            Check.Str("uw1/uw2 animations ending in one step (toast_animobj moves the last into the gap, the loop skips it)",
                EndInOneStep(1) + " " + EndInOneStep(2) + " " + EndInOneStep(3) + " " + EndInOneStep(4), "0| 0|1 01|2 01|32");
            Check.Str("uw1/uw2 a missile launch's added volume: uw1 none; uw2 arrow, magic arrow, acid, snowball, throw (MISSILE.C)",
                UWGameProfiles.Uw1.Combat.MissileLaunchVolume(UWSoundEffectId.Miss, 0x10) + " "
                + combat.MissileLaunchVolume(UWSoundEffectId.Miss, 0x10) + " " + combat.MissileLaunchVolume(0x28, 0x17) + " "
                + combat.MissileLaunchVolume(UWSoundEffectId.Miss, 0x16) + " " + combat.MissileLaunchVolume(UWSoundEffectId.Miss, 0x1C) + " "
                + combat.MissileLaunchVolume(0x1C, 0x20), "0 20 20 0 0 0");
            Check.Str("uw1/uw2 the sound of a blow on anything but the player: uw1 always 4; uw2 by the player's last swing - fist, blunt, edged, launcher, none (do_damage)",
                UWGameProfiles.Uw1.Combat.OtherHitSound(UWCombatVariantUw2.SharpWeapon) + " " + combat.OtherHitSound(UWCombatVariantUw2.FistWeapon) + " "
                + combat.OtherHitSound(UWCombatVariantUw2.BluntWeapon) + " " + combat.OtherHitSound(UWCombatVariantUw2.SharpWeapon) + " "
                + combat.OtherHitSound(UWCombatVariantUw2.LauncherWeapon) + " " + combat.OtherHitSound(UWCombatVariantUw2.LauncherWithoutAmmunition), "4 4 4 27 4 4");
            Check.Str("uw1/uw2 the own missile's impact sound (SpawnImpactAnimo's 7; mts_doanim none)",
                UWGameProfiles.Uw1.Facts.Combat.OwnMissileImpactSound + " " + combatFacts.OwnMissileImpactSound, "7 " + UWAttackResolution.NoSound);
            Check.Str("uw1/uw2 the view's flash on a creature's critical hit (0xB8; fill_FB(0x23))",
                UWGameProfiles.Uw1.Facts.Combat.CriticalFlashColour.ToString("X") + " " + combatFacts.CriticalFlashColour.ToString("X"), "B8 23");
        }

        /// <summary>The second game's record holds sequences: the brain's slots go in and come back.</summary>
        private static void CheckCritterUw2()
        {
            IUWCritterVariant critter = UWGameProfiles.Uw2.Critter;
            UWCritterFacts critterFacts = UWGameProfiles.Uw2.Facts.Critter;
            string got = string.Empty;

            // A cast carries its spell slot (OBJ_CAST), a shot none: sequence 6 comes back as either (AI.C:1136, test 19.9).
            foreach (int slot in new[] { UWCritterBrain.AnimStanding, UWCritterBrain.AnimWalking, UWCritterBrain.AnimCombatIdle, UWCritterBrain.AnimBash,
                UWCritterBrain.AnimSpell, UWCritterBrain.AnimMissile, UWCritterBrain.AnimDying })
                got += critter.RecordOfSlot(slot) + ":" + (critter.SlotOfRecord(critter.RecordOfSlot(slot), slot == UWCritterBrain.AnimSpell ? 1 : 0) == slot) + " ";

            Check.Str("uw2 critter: the brain's slots as the record's sequences, and back (spell with a slot, missile without)", got.Trim(),
                "0:True 1:True 2:True 3:True 6:True 6:True 7:True");

            // player_grabbed's rows (UWTheftRules): the clearing limit, the contents, the knights.
            IUWCritterVariant first = UWGameProfiles.Uw1.Critter;
            UWCritterFacts firstFacts = UWGameProfiles.Uw1.Facts.Critter;

            Check.Str("uw1/uw2 theft: clearing limit, contents cleared, knights forgive",
                firstFacts.TheftClearOwnerLimit.ToString("X") + " " + firstFacts.TheftClearsContents + " " + firstFacts.KnightsForgiveTheft + " | "
                + critterFacts.TheftClearOwnerLimit.ToString("X") + " " + critterFacts.TheftClearsContents + " " + critterFacts.KnightsForgiveTheft,
                "1B False True | 1D True False");

            // The trap effects' rows (UWTrapEffects): the arrow's sound, the crystal ball's blind Search, the
            // spell trap's classes on the player (0..14).
            IUWTrapVariant trapsFirst = UWGameProfiles.Uw1.Traps;
            UWTrapFacts trapsFirstFacts = UWGameProfiles.Uw1.Facts.Traps;
            IUWTrapVariant trapsSecond = UWGameProfiles.Uw2.Traps;
            UWTrapFacts trapsSecondFacts = UWGameProfiles.Uw2.Facts.Traps;
            System.Text.StringBuilder onPlayer = new System.Text.StringBuilder();

            for (int spellClass = 0; spellClass < 15; spellClass++)
                onPlayer.Append(trapsFirst.SpellTrapCastsOnPlayer(spellClass) ? '1' : '.').Append(trapsSecond.SpellTrapCastsOnPlayer(spellClass) ? '2' : '.');

            Check.Str("uw1/uw2 trap effects: arrow sound, crystal ball's blind Search, spell classes on the player",
                trapsFirstFacts.ArrowSound + " " + trapsFirstFacts.CrystalBallBlindSearch + " | " + trapsSecondFacts.ArrowSound + " "
                + trapsSecondFacts.CrystalBallBlindSearch + " | " + onPlayer, "-1 -1 | 10 45 | ........1.................12..");

            // The one entry's kinds: the second game's checkTrap modes, the door's modes back to kinds.
            System.Text.StringBuilder modes = new System.Text.StringBuilder();

            foreach (UWTriggerKind kind in System.Enum.GetValues(typeof(UWTriggerKind)))
                modes.Append(kind).Append(':').Append(UWTrapVariantUw2.ModeOf(kind)).Append(' ');

            Check.Str("uw2 trigger kinds: checkTrap's modes, the door's modes back", modes.ToString()
                + UWTrapVariantUw2.KindOfDoorMode(trapsSecond.DoorTriggerMode(true)) + " " + UWTrapVariantUw2.KindOfDoorMode(trapsSecond.DoorTriggerMode(false)),
                "Use:4 CarriedUse:4 Look:5 RevealLook:0 PickUp:2 Open:8 Close:9 Unlock:11 Move:0 Open Close");

            // print_path_to(ward, player, creature, 0): the direction only between different squares, the full stop always; mpos
            // counts a component as none when it is less than half the other, so one square east is north-east (abs(1)/2 = 0).
            System.Func<int, string> line = id => "#" + id + " ";

            Check.Str("trap effects: the ward's line on the same square, four east, four north, one east (mpos: north-east)",
                UWTrapEffects.WardLine(line, 246, new UWTilePos(10, 10), new UWTilePos(10, 10)) + "|"
                + UWTrapEffects.WardLine(line, 246, new UWTilePos(10, 10), new UWTilePos(14, 10)) + "|"
                + UWTrapEffects.WardLine(line, 246, new UWTilePos(10, 10), new UWTilePos(10, 14)) + "|"
                + UWTrapEffects.WardLine(line, 246, new UWTilePos(10, 10), new UWTilePos(11, 10)),
                "#246 .|#246 #39 .|#246 #37 .|#246 #38 .");
        }

        /// <summary>uw2 print_info and pass_time's step, their strings as our block counts them.</summary>
        private static void CheckStatusUw2()
        {
            Check.Str("uw2 status: hunger's words, starving and stuffed", UWStatusReportUw2.HungerWord(0) + " " + UWStatusReportUw2.HungerWord(255), "118 126");
            Check.Str("uw2 status: fatigue's words, wide awake and fatigued", UWStatusReportUw2.FatigueWord(0) + " " + UWStatusReportUw2.FatigueWord(255), "132 127");
            Check.Str("uw2 status: the new game's clock is in the third daypart", UWStatusReportUw2.DaypartWord(UWPlayerRecordUw2.NewGameClock).ToString(), "87");
            Check.Str("uw2 status: no world known, Britannia, an unknown world, a known one",
                UWStatusReportUw2.WorldWord(0, 1) + " " + UWStatusReportUw2.WorldWord(4, 1) + " " + UWStatusReportUw2.WorldWord(4, 9) + " " + UWStatusReportUw2.WorldWord(1, 9), "-1 76 75 77");
        }

        /// <summary>uw2 player_sleep: the lines of lying down (ours one above the game's), no dream of Garamon.</summary>
        private static void CheckSleepUw2()
        {
            IUWPlayerVariant first = UWGameProfiles.Uw1.Player;
            UWPlayerFacts firstFacts = UWGameProfiles.Uw1.Facts.Player;
            IUWPlayerVariant second = UWGameProfiles.Uw2.Player;
            UWPlayerFacts secondFacts = UWGameProfiles.Uw2.Facts.Player;

            Check.Str("sleep: uw1 lies down with one line", first.CampLine(0) + " " + first.CampLine(1) + " " + first.CampLine(2), "16 16 16");
            Check.Str("sleep: uw2 ground, bedroll, bed", second.CampLine(0) + " " + second.CampLine(1) + " " + second.CampLine(2), "16 23 24");
            Check.Str("sleep: Garamon dreams in uw1 only", firstFacts.HasGaramonDreams + " " + secondFacts.HasGaramonDreams, "True False");
            Check.Bool("sleep: uw2 may lie down on the Void's level", second.MaySleepAt(UWGameProfiles.Uw2.CreateOriginalRules(), 65), true);
        }

        /// <summary>UW2 phase 4 magic stage 2 part A: the Academy's mana, Map Area, Portal, the Void's tremor, what is built.</summary>
        private static void CheckMagicPartAUw2()
        {
            IUWPlayerVariant first = UWGameProfiles.Uw1.Player;
            UWPlayerFacts firstFacts = UWGameProfiles.Uw1.Facts.Player;
            IUWPlayerVariant second = UWGameProfiles.Uw2.Player;
            UWPlayerFacts secondFacts = UWGameProfiles.Uw2.Facts.Player;

            Check.Str("uw2 mana: level 40, the Academy's 1st, 2nd, 8th at x 24 and 25, level 49; uw1 on 42",
                second.MayRestoreMana(40, 0) + " " + second.MayRestoreMana(41, 0) + " " + second.MayRestoreMana(42, 30) + " " + second.MayRestoreMana(48, 24) + " "
                + second.MayRestoreMana(48, 25) + " " + second.MayRestoreMana(49, 0) + " " + first.MayRestoreMana(42, 0), "True True False False True True True");
            Check.Str("uw2 map area: the radius at Casting 0, 10, 15, 16, 30",
                UWSpecialSpellRulesUw2.MapAreaRadius(0) + " " + UWSpecialSpellRulesUw2.MapAreaRadius(10) + " " + UWSpecialSpellRulesUw2.MapAreaRadius(15) + " "
                + UWSpecialSpellRulesUw2.MapAreaRadius(16) + " " + UWSpecialSpellRulesUw2.MapAreaRadius(30), "2 4 5 5 11");
            Check.Str("uw2 portal: height 15 at fine z 0, 2 at 0, 15 at 13, 15 at 12",
                UWExtraSpellRulesUw2.PortalAllows(15, 0) + " " + UWExtraSpellRulesUw2.PortalAllows(2, 0) + " " + UWExtraSpellRulesUw2.PortalAllows(15, 13) + " " + UWExtraSpellRulesUw2.PortalAllows(15, 12), "False True True False");

            string voidThings = string.Empty;

            for (int slot = 0; slot < 6; slot++)
                voidThings += UWExtraSpellRulesUw2.VoidThing(new UWTile(0, 1u | ((uint)slot << 10), new ushort[64])) + " ";

            Check.Str("uw2 tremor: the Void's thing by floor slot 0 to 5", voidThings.Trim(), "194 185 182 297 160 -1");

            IUWMagicVariant magic = UWGameProfiles.Uw2.Magic;
            UWMagicFacts magicFacts = UWGameProfiles.Uw2.Facts.Magic;
            string built = string.Empty;

            foreach (int spellIndex in new[] { 7, 15, 46, 58, 61, 63, 67, 0, 24, 33, 4, 65, 2, 19, 10 })
                built += magic.IsBuilt(magicFacts.Spells[spellIndex]) ? "1" : "0";

            Check.Str("uw2 magic built: Locate, Dispel Hunger, Map Area, Freeze Time, Roaming Sight (part D3), Armageddon, Mana Boost; Create Food (part E1), Frost (part B), Fireball, Detect Trap (part D2), Acid; Magic Arrow, Lightning (part C1), Deadly Seeker (C2)",
                built, "111111111111111");

            Check.Str("uw2 missiles: the projectile of class 5's minors 1 to 6 (release_missile's items plus 0x10), 7 none",
                string.Join(" ", magic.GetProjectileId(1), magic.GetProjectileId(2), magic.GetProjectileId(3), magic.GetProjectileId(4),
                    magic.GetProjectileId(5), magic.GetProjectileId(6), magic.GetProjectileId(7)), "23 21 20 22 27 28 -1");
            Check.Str("uw1 missiles: the first game's four", string.Join(" ", UWGameProfiles.Uw1.Magic.GetProjectileId(1),
                UWGameProfiles.Uw1.Magic.GetProjectileId(4), UWGameProfiles.Uw1.Magic.GetProjectileId(5)), "23 22 -1");
            ExpectBool("uw2 missiles: the other fireball 0x1D explodes like the first (mts_doanim), 10d6 fire",
                UWObjectDamageRules.TryGetBlast(0x1D, out int fireDice, out int fireSides, out int _) && fireDice == 10 && fireSides == 6
                && UWRunicMagic.GetProjectileImpactId(0x1D) == UWRunicMagic.GetProjectileImpactId(0x14), true);

            // Stage 2 part B: area_spells[] (SPELLS.C:729) - count, how far ahead, radius - and every class 6 spell built.
            string areaTable = string.Empty;

            for (int minor = 1; minor <= 7; minor++)
            {
                UWAreaSpellRulesUw2.TryGetEntry(minor, out UWAreaSpellRulesUw2.Entry entry);
                areaTable += entry.Count + "/" + entry.Ahead + "/" + entry.Radius + " ";
            }

            Check.Str("uw2 area spells: count/ahead/radius of Reveal, Sheet Lightning, Confusion, Flame Wind, Repel Undead, Shockwave, Frost",
                areaTable.Trim(), "100/1/2 6/4/2 12/4/2 10/4/2 50/4/2 50/0/1 5/3/1");

            string area = string.Empty;

            foreach (UWRunicMagic.Spell spell in magicFacts.Spells)
            {
                if (spell.MajorClass == UWAreaSpellRulesUw2.MajorClass)
                    area += magic.IsBuilt(spell) ? "1" : "0";
            }

            Check.Str("uw2 area spells: every class 6 spell of the table built", area, new string('1', area.Length));

            UWTile[] tiles = new UWTile[0x1000];

            for (int at = 0; at < tiles.Length; at++)
                tiles[at] = new UWTile(at, 1u, new ushort[64]);

            UWLevel level = new UWLevel(9) { TileData = tiles };

            level.EnsureAutomap();
            UWSpecialSpellRulesUw2.MapCircle(level, null, 10, 10, 2);
            int middle = CountMapped(level);

            level = new UWLevel(9) { TileData = tiles };
            level.EnsureAutomap();
            UWSpecialSpellRulesUw2.MapCircle(level, null, 1, 1, 2);

            Check.Str("uw2 map area: radius 2 in the middle, and at the corner as automap_area clips it, the byte of an open tile",
                middle + " " + CountMapped(level) + " " + level.AutomapTiles[new UWTilePos(2, 2).Index] + " " + level.AutomapTiles[new UWTilePos(3, 2).Index], "13 6 1 0");
        }

        private static int CountMapped(UWLevel level)
        {
            int count = 0;

            foreach (byte at in level.AutomapTiles)
            {
                if (at != 0)
                    count++;
            }

            return count;
        }

        /// <summary>uw2 UseFood: what is eaten and what it leaves.</summary>
        private static void CheckFoodUw2()
        {
            Check.Str("uw2 food: eaten on use: meat, plant, dream plant, candle, sword",
                UWFoodUw2.IsEatenOnUse(0xB0) + " " + UWFoodUw2.IsEatenOnUse(0xCE) + " " + UWFoodUw2.IsEatenOnUse(0x114) + " " + UWFoodUw2.IsEatenOnUse(0x92) + " " + UWFoodUw2.IsEatenOnUse(4),
                "True True True False False");
            Check.Bool("uw2 food: the candle only from the head", UWFoodUw2.IsEatenFromHead(0x92), true);
            Check.Str("uw2 food: leftovers of a piece of meat, a stick's meat, a honeycomb, ale, an apple",
                UWFoodUw2.LeftoverOf(0xB0) + " " + UWFoodUw2.LeftoverOf(0xBE) + " " + UWFoodUw2.LeftoverOf(0xBA) + " " + UWFoodUw2.LeftoverOf(0xBB) + " " + UWFoodUw2.LeftoverOf(0xB2),
                "197 318 210 317 0");

            UWRules rules = UWGameProfiles.Uw2.CreateOriginalRules();

            Check.Str("uw2 rules: a meal's sixths, an interrupted night's fatigue",
                rules.Vitals.Meal.BlocksPerPoint + " " + rules.Sleep.Relief.InterruptedFatigue, "6 24");
        }

        /// <summary>uw2 player_is_dead: the ninth, Britannia against the worlds below, and do_gem's place.</summary>
        private static void CheckDeathUw2()
        {
            Check.Str("uw2 death: Britannia's last level, the next, a ninth of 1000",
                UWDeathRulesUw2.Decide(8) + " " + UWDeathRulesUw2.Decide(9) + " " + UWDeathRulesUw2.ExperienceLoss(1000), "Final Gem 111");

            UWTilePos gem = UWAreaSpellRules.MoveAlong(new UWTilePos(UWDeathRulesUw2.GemTileX, UWDeathRulesUw2.GemTileY), 0x40, UWDeathRulesUw2.GemDistance);

            Check.Str("uw2 death: move_along at heading 0x40, the cosine's whole way, a gain of one", gem.X + " " + gem.Y, "36 40");

            bool near = true;

            for (int heading = 0; heading < 256; heading++)
            {
                UWTilePos at = UWAreaSpellRules.MoveAlong(new UWTilePos(UWDeathRulesUw2.GemTileX, UWDeathRulesUw2.GemTileY), heading, UWDeathRulesUw2.GemDistance);

                near &= System.Math.Abs(at.X - UWDeathRulesUw2.GemTileX) <= 8 && System.Math.Abs(at.Y - UWDeathRulesUw2.GemTileY) <= 8;
            }

            Check.Bool("uw2 death: every heading stays within eight tiles", near, true);
        }

        /// <summary>The second game's player steps (uw2 SKILLCHK.C, PLAYTIME.C): the gate, the halving by world,
        /// the long cycle and the skill point.</summary>
        private void CheckPlayerUw2()
        {
            IUWPlayerVariant player = UWGameProfiles.Uw2.Player;
            UWPlayerFacts playerFacts = UWGameProfiles.Uw2.Facts.Player;
            UWRules rules = UWGameProfiles.Uw2.CreateOriginalRules();

            Check.Str("uw2 player: the level's line, no orb's lair", playerFacts.LevelUpString + " " + playerFacts.HasOrbLair, "162 False");
            Check.Str("uw2 player: a mapped tile counts by the world (first of the world, last, next)",
                player.ExplorationWeight(1) + " " + player.ExplorationWeight(7) + " " + player.ExplorationWeight(8), "1 1 2");
            Check.Str("uw2 player: the long cycle, the skill point, the gate below the cap, above it and past the ceiling",
                playerFacts.LongCycleTicks + " " + rules.Experience.PerSkillPoint + " " + player.ExperienceGate(rules.Experience, 1000, 10)
                + " " + player.ExperienceGate(rules.Experience, rules.Experience.AwardCap + 1, 10) + " " + player.ExperienceGate(rules.Experience, UWPlayerVariantUw2.ExperienceCeiling, 1),
                "30 1500 Count CountWithoutLevels Ignore");
            // The cap on the total after the gain (SKILLCHK.C:91): landing on 96000 counts levels, crossing it not.
            Check.Str("uw2 player: the gate landing on the cap and crossing it",
                player.ExperienceGate(rules.Experience, rules.Experience.AwardCap - 10, 10) + " "
                + player.ExperienceGate(rules.Experience, rules.Experience.AwardCap - 10, 11),
                "Count CountWithoutLevels");

            bool halved = true;
            bool twice = true;

            for (int roll = 0; roll < 200; roll++)
            {
                int gain = player.ExperienceGain(Session.Random, 11, 1, 1);
                int early = player.ExperienceGain(Session.Random, 10, 1, 5);

                halved &= gain == 5 || gain == 6;
                twice &= early == 3;
            }

            Check.Str("uw2 player: a gain halved at random, and again plus one in a world too early for the level",
                halved + " " + twice, "True True");
        }

        /// <summary>The second game's valuable (TREASURE.C:103-107): the same range in every world, the last
        /// six types at most, never type 1, and the first world mostly the coin.</summary>
        private void CheckValuableRoll()
        {
            IUWObjectVariant objects = UWGameProfiles.Uw2.Objects;
            UWObjectFacts objectsFacts = UWGameProfiles.Uw2.Facts.Objects;
            bool inRange = true;

            foreach (int level in new[] { 1, 8, 9, 57, 65, 80 })
            {
                for (int roll = 0; roll < 2000; roll++)
                {
                    int type = objects.RollValuableType(Session, level);

                    inRange &= type >= 0 && type <= 6 && type != 1;
                }
            }

            Check.Bool("loot: the second game's valuable stays 0 or 2 to 6 on every level", inRange, true);
        }

        /// <summary>
        /// THE STEAM RELEASE on a made-up library: the image as game.bin, found from the folder and its
        /// UNDEROM1; each game in its own folder ("Ultima Underworld I", "II") with its own UNDEROMn and no
        /// cloud_saves; the first game's saves found from the second's image beside it; libraryfolders.vdf read,
        /// the old numbered form as well, an app's size not taken for a path.
        /// </summary>
        private static void CheckSteamInstall()
        {
            string root = Path.Combine(Path.GetTempPath(), "UWCheckSteam_" + System.Guid.NewGuid().ToString("N"));
            string first = UWGogInstall.SteamGameFolder(root, UWGameProfiles.Uw1);
            string second = UWGogInstall.SteamGameFolder(root, UWGameProfiles.Uw2);
            IUWGameProfile uw1 = UWGameProfiles.Uw1;
            IUWGameProfile uw2 = UWGameProfiles.Uw2;

            try
            {
                Directory.CreateDirectory(Path.Combine(first, uw1.SaveFolder, "SAVE1"));
                Directory.CreateDirectory(Path.Combine(second, uw2.SaveFolder));
                File.WriteAllBytes(Path.Combine(first, UWGogInstall.SteamImageFileName), new byte[0]);
                File.WriteAllBytes(Path.Combine(second, UWGogInstall.SteamImageFileName), new byte[0]);
                File.WriteAllLines(Path.Combine(first, "dosboxULTIMA1_single.conf"), new[] { "[autoexec]", "mount C \"..\"", "#mount C \"..\\cloud_saves\" -t overlay" });

                string image = UWGogInstall.FindImage(first);
                string secondImage = UWGogInstall.FindImage(Path.Combine(second, uw2.SaveFolder));

                Check.Str("steam: game.bin found from the folder and from its UNDEROM2; the dialog takes it",
                    Relative(root, image) + " " + Relative(root, secondImage) + " " + UWGameFolderBrowser.HasImage(first),
                    "steamapps/common/Ultima Underworld I/game.bin steamapps/common/Ultima Underworld II/game.bin True");
                Check.Str("steam: each game's saves in its own UNDEROMn, without cloud_saves; the first's from the second's image",
                    Relative(root, UWGogInstall.GetSavegameFolder(image, uw1)) + " " + Relative(root, UWGogInstall.GetSavegameFolder(secondImage, uw2)) + " "
                    + Relative(root, UWGogInstall.GetSavegameFolder(secondImage, uw1)),
                    "steamapps/common/Ultima Underworld I/UNDEROM1 steamapps/common/Ultima Underworld II/UNDEROM2 steamapps/common/Ultima Underworld I/UNDEROM1");

                string vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t\t\"apps\"\n\t\t{\n\t\t\t\"228980\"\t\t\"1234\"\n\t\t}\n\t}\n"
                    + "\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\SteamLibrary\"\n\t}\n}\n";
                string old = "\"LibraryFolders\"\n{\n\t\"TimeNextStatsReport\"\t\t\"1\"\n\t\"1\"\t\t\"E:\\\\Games\\\\Steam\"\n}\n";

                Check.Str("steam: libraryfolders.vdf's paths, escapes made single; the old numbered form",
                    string.Join("|", UWGogInstall.ParseLibraryFolders(vdf)) + " " + string.Join("|", UWGogInstall.ParseLibraryFolders(old)),
                    @"C:\Program Files (x86)\Steam|D:\SteamLibrary E:\Games\Steam");

                string[] candidates = UWGogInstall.GetCandidateFolders(false);
                int gogFirst = System.Array.IndexOf(candidates, @"D:\Ultima Underworld");
                int gogSecond = System.Array.IndexOf(candidates, @"D:\Ultima Underworld 2");
                int steamFirst = System.Array.FindIndex(candidates, at => at.EndsWith(@"steamapps\common\Ultima Underworld I"));
                int steamSecond = System.Array.FindIndex(candidates, at => at.EndsWith(@"steamapps\common\Ultima Underworld II"));

                Check.Bool("steam: the libraries' folders searched, GOG's first game, Steam's, GOG's second, Steam's",
                    gogFirst >= 0 && steamFirst > gogFirst && gogSecond > steamFirst && steamSecond > gogSecond, true);

                // ONE GAME'S FOLDERS (GitHub issue 49): the Game window's search and the save folder's
                // last resort look in the running game's folders only, in the full list's order.
                string[] firstOnly = UWGogInstall.GetCandidateFolders(false, uw1);
                string[] secondOnly = UWGogInstall.GetCandidateFolders(false, uw2);

                Check.Str("install: each game's own folders only, the other's names left out",
                    Named(firstOnly, @"D:\Ultima Underworld") + " " + Named(firstOnly, @"D:\Ultima Underworld 2") + " "
                    + Named(firstOnly, @"D:\Ultima Underworld II") + " " + Ending(firstOnly, @"common\Ultima Underworld I") + " "
                    + Ending(firstOnly, @"common\Ultima Underworld II") + " | "
                    + Named(secondOnly, @"D:\Ultima Underworld") + " " + Named(secondOnly, @"D:\Ultima Underworld 2") + " "
                    + Named(secondOnly, @"D:\Ultima Underworld II") + " " + Ending(secondOnly, @"common\Ultima Underworld I") + " "
                    + Ending(secondOnly, @"common\Ultima Underworld II"),
                    "True False False True False | False True True False True");
                Check.Bool("install: one game's list is the full list without the other's, in its order; every folder in one of them",
                    IsInOrder(candidates, firstOnly) && IsInOrder(candidates, secondOnly)
                    && System.Array.TrueForAll(candidates, at => Named(firstOnly, at) || Named(secondOnly, at)), true);
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (System.Exception)
                {
                }
            }
        }

        /// <summary>The help's documents: kind and game by the file name, GOG's manual beside game.gog and
        /// Steam's extras, one of each kind per game, in the help's order.</summary>
        private static void CheckGameDocuments()
        {
            string got = string.Empty;

            foreach (string name in new[] { "Ultima_Underworld-Manual.pdf", "Ultima_Underworld_II-Manual.pdf", "Ultima_Underworld_I_Map.pdf",
                "Ultima_Underworld_II_A_Safe_Passage_Through_Britannia.pdf", "Ultima_Underworld_I_Memoirs_of_Cabirus.pdf", "Ultima_Underworld_II_Reference_Card.pdf",
                "ultima underworld 2 cluebook.PDF", "Ultima_Underworld_I_Manual.txt", "Notes.pdf" })
            {
                got += UWGameDocuments.Classify(name, out UWGameDocuments.KindEnum kind, out int game) ? kind + "/" + game + " " : "- ";
            }

            Check.Str("documents: kind and game by name; a text file and a stranger's PDF are none", got.Trim(),
                "Manual/1 Manual/2 Map/1 SafePassage/2 Memoirs/1 ReferenceCard/2 Cluebook/2 - -");

            string root = Path.Combine(Path.GetTempPath(), "UWCheckDocs_" + System.Guid.NewGuid().ToString("N"));

            try
            {
                string gog = Path.Combine(root, "Ultima Underworld");
                string steam = Path.Combine(root, "Ultima Underworld I");

                Directory.CreateDirectory(gog);
                Directory.CreateDirectory(Path.Combine(steam, UWGameDocuments.ExtrasFolder));

                foreach (string name in new[] { "Ultima_Underworld-Manual.pdf", "Ultima_Underworld_II-Manual.pdf" })
                    File.WriteAllBytes(Path.Combine(gog, name), new byte[0]);

                foreach (string name in new[] { "Ultima_Underworld_I_Cluebook.pdf", "Ultima_Underworld_I_Manual.pdf", "Ultima_Underworld_I_Map.pdf",
                    "Ultima_Underworld_I_Memoirs_of_Cabirus.pdf", "Ultima_Underworld_I_Reference_Card.pdf" })
                    File.WriteAllBytes(Path.Combine(steam, UWGameDocuments.ExtrasFolder, name), new byte[0]);

                string ListDocuments(List<UWGameDocuments.Document> documents)
                {
                    string list = string.Empty;

                    foreach (UWGameDocuments.Document document in documents)
                        list += document.Kind + "=" + Relative(root, document.Path) + (document.IsSpoiler ? "!" : string.Empty) + " ";

                    return list.Trim();
                }

                Check.Str("documents: the first game's from GOG and Steam, one of each, GOG's manual first",
                    ListDocuments(UWGameDocuments.Find(new[] { gog, steam }, UWGameProfiles.Uw1)),
                    "Manual=Ultima Underworld/Ultima_Underworld-Manual.pdf ReferenceCard=Ultima Underworld I/Extras/Ultima_Underworld_I_Reference_Card.pdf "
                    + "Map=Ultima Underworld I/Extras/Ultima_Underworld_I_Map.pdf Memoirs=Ultima Underworld I/Extras/Ultima_Underworld_I_Memoirs_of_Cabirus.pdf "
                    + "Cluebook=Ultima Underworld I/Extras/Ultima_Underworld_I_Cluebook.pdf!");
                string goodies = Path.Combine(root, "Gog", "Ultima_Underworld_1_2_cluebook");

                Directory.CreateDirectory(goodies);
                File.WriteAllBytes(Path.Combine(goodies, "Ultima Underworld - Cluebook .pdf"), new byte[0]);
                File.WriteAllBytes(Path.Combine(goodies, "Ultima Underworld II - Cluebook .pdf"), new byte[0]);
                File.WriteAllBytes(Path.Combine(root, "Gog", "Ultima Underworld 2 - Quick Reference Card.pdf"), new byte[0]);
                File.WriteAllBytes(Path.Combine(root, "Gog", "Ultima Underworld - Map .pdf"), new byte[0]);

                Check.Str("documents: GOG's goodies as unpacked, the PDFs beside the image or in their ZIP's folder",
                    ListDocuments(UWGameDocuments.Find(new[] { Path.Combine(root, "Gog") }, UWGameProfiles.Uw1)) + " | " + ListDocuments(UWGameDocuments.Find(new[] { Path.Combine(root, "Gog") }, UWGameProfiles.Uw2)),
                    "Map=Gog/Ultima Underworld - Map .pdf Cluebook=Gog/Ultima_Underworld_1_2_cluebook/Ultima Underworld - Cluebook .pdf! | "
                    + "ReferenceCard=Gog/Ultima Underworld 2 - Quick Reference Card.pdf Cluebook=Gog/Ultima_Underworld_1_2_cluebook/Ultima Underworld II - Cluebook .pdf!");
                Check.Str("documents: the second game's, and Steam's alone",
                    ListDocuments(UWGameDocuments.Find(new[] { gog, steam }, UWGameProfiles.Uw2)) + " | " + ListDocuments(UWGameDocuments.Find(new[] { steam }, UWGameProfiles.Uw1).GetRange(0, 1)),
                    "Manual=Ultima Underworld/Ultima_Underworld_II-Manual.pdf | Manual=Ultima Underworld I/Extras/Ultima_Underworld_I_Manual.pdf");
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (System.Exception)
                {
                }
            }
        }

        /// <summary>A made-up slot: LEV.ARK and PLAYER.DAT of one byte, PLAYER.DAT dated when.</summary>
        private static void WriteSlot(string saveFolder, string slot, System.DateTime when)
        {
            string slotFolder = Path.Combine(saveFolder, slot);

            Directory.CreateDirectory(slotFolder);
            File.WriteAllBytes(Path.Combine(slotFolder, UWGogInstall.SlotMarkerFile), new byte[1]);
            File.WriteAllBytes(Path.Combine(slotFolder, "PLAYER.DAT"), new byte[1]);
            File.SetLastWriteTimeUtc(Path.Combine(slotFolder, "PLAYER.DAT"), when);
        }

        /// <summary>
        /// THE SAVES OUT OF THE CACHE: UWSavegameStore.MoveSaveFolders moves only save folders and overwrites
        /// nothing - a slot already in the target keeps its place, the moved one goes beside it.
        /// </summary>
        private static void CheckSavesOutOfCache()
        {
            string root = Path.Combine(Path.GetTempPath(), "UWCheckCacheSaves_" + System.Guid.NewGuid().ToString("N"));
            string cache = Path.Combine(root, "GameData", "UW2");
            string own = Path.Combine(root, "UNDEROM2");

            try
            {
                Directory.CreateDirectory(Path.Combine(cache, "DATA"));
                WriteSlot(cache, "SAVE1", new System.DateTime(2026, 12, 1));
                WriteSlot(cache, "SAVE2", new System.DateTime(2026, 12, 2));
                WriteSlot(own, "SAVE2", new System.DateTime(2026, 12, 3));
                WriteSlot(own, "SAVE2-moved", new System.DateTime(2026, 12, 4));

                List<string> moved = UWSavegameStore.MoveSaveFolders(cache, own);

                moved.Sort(System.StringComparer.Ordinal);
                Check.Str("saves out of the cache: SAVE1 moved, SAVE2 beside the one there, DATA stays; names",
                    string.Join(", ", moved) + " | " + Directory.Exists(Path.Combine(cache, "DATA")) + " "
                    + Directory.GetDirectories(cache).Length + " | "
                    + File.GetLastWriteTimeUtc(Path.Combine(own, "SAVE2", "PLAYER.DAT")).Day + " "
                    + File.GetLastWriteTimeUtc(Path.Combine(own, "SAVE2-moved2", "PLAYER.DAT")).Day + " | "
                    + UWSavegameStore.IsSaveFolderName("save4") + " " + UWSavegameStore.IsSaveFolderName("SOUND"),
                    "SAVE1, SAVE2 -> SAVE2-moved2 | True 1 | 3 2 | True False");

                Check.Str("saves out of the cache: nothing to move from a folder without saves or none at all",
                    UWSavegameStore.MoveSaveFolders(cache, own).Count + " " + UWSavegameStore.MoveSaveFolders(Path.Combine(root, "none"), own).Count,
                    "0 0");
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (System.Exception)
                {
                }
            }
        }

        /// <summary>
        /// The save folder rule on made-up installations: an older one keeps its saves in
        /// UNDEROMn; GOG's current installers in cloud_saves/UNDEROMn, which DOSBox lays over drive C:
        /// (it need not exist yet); an installation serves only the game whose UNDEROMn it has; the second
        /// game's saves are also found in its own product's installation beside the first's.
        /// </summary>
        private static void CheckSaveFolderRule()
        {
            string root = Path.Combine(Path.GetTempPath(), "UWCheckSaves_" + System.Guid.NewGuid().ToString("N"));
            string first = Path.Combine(root, "Ultima Underworld");
            string second = Path.Combine(root, "Ultima Underworld 2");
            string image = Path.Combine(first, UWGogInstall.ImageFileName);
            string secondImage = Path.Combine(second, UWGogInstall.ImageFileName);
            IUWGameProfile uw1 = UWGameProfiles.Uw1;
            IUWGameProfile uw2 = UWGameProfiles.Uw2;

            try
            {
                Directory.CreateDirectory(Path.Combine(first, uw1.SaveFolder));
                File.WriteAllBytes(image, new byte[0]);

                Check.Str("saves: an older installation keeps them in UNDEROM1; the second game has none there",
                    Relative(root, UWGogInstall.GetSavegameFolder(image, uw1)) + " " + Relative(root, UWGogInstall.GetSavegameFolder(image, uw2)),
                    "Ultima Underworld/UNDEROM1 none");

                Directory.CreateDirectory(Path.Combine(first, UWGogInstall.CloudSavesFolderName));

                // GOG's configuration with the overlay commented out (a DOSBox setup of one's own),
                // then mounting it.
                string conf = Path.Combine(first, "dosboxULTIMA1_single.conf");

                File.WriteAllLines(conf, new[] { "[autoexec]", "mount C \"..\"", "#mount C \"..\\cloud_saves\" -t overlay" });

                Check.Str("saves: automatic without a save and with the overlay commented out stays in UNDEROM1",
                    Relative(root, UWGogInstall.GetSavegameFolder(image, uw1)), "Ultima Underworld/UNDEROM1");

                File.WriteAllLines(conf, new[] { "[autoexec]", "mount C \"..\"", "mount c \"..\\cloud_saves\" -t overlay" });

                Check.Str("saves: a current installer's go to cloud_saves/UNDEROM1 (DOSBox's overlay; it need not exist yet)",
                    Relative(root, UWGogInstall.GetSavegameFolder(image, uw1)), "Ultima Underworld/cloud_saves/UNDEROM1");

                // THE OVERLAY (GOG Galaxy): an older local SAVE2 (LEV.ARK and PLAYER.DAT) newer than cloud_saves'
                // SAVE1 does not pull automatic away from the overlay, and both slots are read through it.
                string local = Path.Combine(first, uw1.SaveFolder);
                string cloud = Path.Combine(first, UWGogInstall.CloudSavesFolderName, uw1.SaveFolder);

                WriteSlot(local, "SAVE2", new System.DateTime(2026, 2, 1));
                WriteSlot(local, "SAVE1", new System.DateTime(2026, 2, 1));
                WriteSlot(cloud, "SAVE1", new System.DateTime(2026, 1, 1));

                Check.Str("saves: automatic stays on the overlay without SAVE0, the switches cloud_saves and the installation; the modes by name",
                    Relative(root, UWGogInstall.GetSavegameFolder(image, uw1)) + " "
                    + Relative(root, UWGogInstall.GetSavegameFolder(image, uw1, UWGogInstall.SaveFolderModeEnum.CloudSaves)) + " "
                    + Relative(root, UWGogInstall.GetSavegameFolder(image, uw1, UWGogInstall.SaveFolderModeEnum.Installation)) + " "
                    + UWGogInstall.ParseSaveFolderMode(string.Empty) + " " + UWGogInstall.ParseSaveFolderMode("installation"),
                    "Ultima Underworld/cloud_saves/UNDEROM1 Ultima Underworld/cloud_saves/UNDEROM1 Ultima Underworld/UNDEROM1 Automatic Installation");

                Check.Str("saves: through the overlay slot 1 from cloud_saves, 2 from UNDEROM1 beneath, 3 (empty) cloud_saves'; the installation's own",
                    Relative(root, UWGogInstall.SlotFolderToRead(cloud, 1)) + " " + Relative(root, UWGogInstall.SlotFolderToRead(cloud, 2)) + " "
                    + Relative(root, UWGogInstall.SlotFolderToRead(cloud, 3)) + " " + Relative(root, UWGogInstall.SlotFolderToRead(local, 1)) + " "
                    + Relative(root, UWGogInstall.OverlayBaseOf(cloud)) + " " + Relative(root, UWGogInstall.OverlayBaseOf(local)),
                    "Ultima Underworld/cloud_saves/UNDEROM1/SAVE1 Ultima Underworld/UNDEROM1/SAVE2 Ultima Underworld/cloud_saves/UNDEROM1/SAVE3 "
                    + "Ultima Underworld/UNDEROM1/SAVE1 Ultima Underworld/UNDEROM1 none");

                // A DOSBox of one's own without the overlay (the user's UW2 test install): its SAVE0 in UNDEROM1 is newer
                // than cloud_saves' - the installation's folder; the other way round cloud_saves.
                WriteSlot(local, "SAVE0", new System.DateTime(2026, 3, 1));
                WriteSlot(cloud, "SAVE0", new System.DateTime(2026, 1, 15));
                string ownDosbox = Relative(root, UWGogInstall.GetSavegameFolder(image, uw1));

                File.SetLastWriteTimeUtc(Path.Combine(cloud, "SAVE0", "PLAYER.DAT"), new System.DateTime(2026, 4, 1));
                Check.Str("saves: automatic follows the newer SAVE0, the original's working copy",
                    ownDosbox + " " + Relative(root, UWGogInstall.GetSavegameFolder(image, uw1)),
                    "Ultima Underworld/UNDEROM1 Ultima Underworld/cloud_saves/UNDEROM1");

                Directory.Delete(cloud, true);
                Directory.Delete(Path.Combine(local, "SAVE0"), true);
                Directory.Delete(Path.Combine(local, "SAVE1"), true);
                Directory.Delete(Path.Combine(local, "SAVE2"), true);
                Check.Str("saves: ... and the first game's installation holds no saves of the second (it has no UNDEROM2)",
                    Relative(root, UWGogInstall.GetSavegameFolder(image, uw2)), "none");

                Directory.CreateDirectory(Path.Combine(second, uw2.SaveFolder));
                Directory.CreateDirectory(Path.Combine(second, UWGogInstall.CloudSavesFolderName));
                File.WriteAllBytes(secondImage, new byte[0]);
                File.WriteAllLines(Path.Combine(second, "dosboxULTIMA2_single.conf"), new[] { "[autoexec]", "mount C \"..\\cloud_saves\" -t overlay" });

                Check.Str("saves: the second game's are found in its own product beside the first's, from either image",
                    Relative(root, UWGogInstall.GetSavegameFolder(image, uw2)) + " " + Relative(root, UWGogInstall.GetSavegameFolder(secondImage, uw2)),
                    "Ultima Underworld 2/cloud_saves/UNDEROM2 Ultima Underworld 2/cloud_saves/UNDEROM2");

                Directory.CreateDirectory(Path.Combine(root, "Elsewhere", uw2.SaveFolder));
                File.WriteAllBytes(Path.Combine(root, "Elsewhere", UWGogInstall.ImageFileName), new byte[0]);

                Check.Str("saves: the folder chosen for the second game comes first, then the image's, then the others given",
                    Relative(root, UWGogInstall.GetSavegameFolder(image, uw2, UWGogInstall.SaveFolderModeEnum.Automatic, Path.Combine(root, "Elsewhere"), null)) + " "
                    + Relative(root, UWGogInstall.GetSavegameFolder(secondImage, uw1, UWGogInstall.SaveFolderModeEnum.Automatic, string.Empty, null)),
                    "Elsewhere/UNDEROM2 Ultima Underworld/cloud_saves/UNDEROM1");

                Directory.Delete(second, true);
                Check.Str("saves: ... the others given are asked last",
                    Relative(root, UWGogInstall.GetSavegameFolder(image, uw2, UWGogInstall.SaveFolderModeEnum.Automatic, string.Empty, new[] { Path.Combine(root, "Nowhere"), Path.Combine(root, "Elsewhere") })),
                    "Elsewhere/UNDEROM2");

                string[] candidates = UWGogInstall.GetCandidateFolders(false);

                Check.Bool("install: the second game's own folders are searched, after the first's",
                    System.Array.IndexOf(candidates, @"D:\Ultima Underworld 2") > System.Array.IndexOf(candidates, @"D:\Ultima Underworld")
                    && System.Array.IndexOf(candidates, @"D:\Ultima Underworld") >= 0, true);
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (IOException)
                {
                }
            }
        }

        private static bool Named(string[] list, string folder) => System.Array.IndexOf(list, folder) >= 0;

        private static bool Ending(string[] list, string end) => System.Array.FindIndex(list, at => at.EndsWith(end)) >= 0;

        /// <summary>part's folders all in whole, in its order.</summary>
        private static bool IsInOrder(string[] whole, string[] part)
        {
            int at = 0;

            foreach (string folder in part)
            {
                while (at < whole.Length && whole[at] != folder)
                    at++;

                if (at >= whole.Length)
                    return false;

                at++;
            }

            return true;
        }

        /// <summary>A path below root with forward slashes, "none" for null.</summary>
        private static string Relative(string root, string path)
        {
            return path == null ? "none" : Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
        }

        /// <summary>
        /// The second game's main menu screen: BYT.ARK's 11 blocks with 3 and 10
        /// empty, block 5 a compressed full screen whose bytes are the ones an independent decoder (a
        /// scratch Python script after UE's FORMATS.md; the picture checked by eye: the
        /// title over grey stone) gave; the screen in palette 2, every pixel opaque.
        /// </summary>
        private static void CheckSecondGameScreens(string data)
        {
            UWArk ark = UWArk.Read(Path.Combine(data, UWScreensUw2.ArchiveName), UWArk.LayoutEnum.Uw2);
            byte[] menu = ark.ReadBlock(UWScreensUw2.MainMenuBlock);

            Check.Str("screens: BYT.ARK's blocks (count, 3 and 10 empty, the menu compressed, its length)",
                ark.BlockCount + " " + ark.ReadBlock(3).Length + " " + ark.ReadBlock(10).Length + " "
                + ark.IsCompressed(UWScreensUw2.MainMenuBlock) + " " + menu.Length, "11 0 0 True 64000");
            Check.Str("screens: the main menu screen decodes to the independent decoder's bytes", Sha1(menu),
                "d856857852124670470baa53f977dd2e6d96ab2a");

            UWPicture screen = UWScreensUw2.MainMenu(data);

            Check.Bool("screens: the main menu screen is 320 x 200, opaque", screen != null && screen.Width == 320 && screen.Height == 200
                && System.Array.TrueForAll(screen.Pixels, pixel => pixel.A == 255), true);
        }

        private static string Sha1(byte[] bytes)
        {
            using (System.Security.Cryptography.SHA1 sha = System.Security.Cryptography.SHA1.Create())
                return System.BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
        }

        /// <summary>The second game with a program of another build: the image must not count as holding it.</summary>
        private sealed class OtherBuildProfile : IUWGameProfile
        {
            private readonly IUWGameProfile _uw2 = UWGameProfiles.Uw2;

            public UWGame Game => _uw2.Game;

            public string Title => _uw2.Title;

            public string ImageFolder => _uw2.ImageFolder;

            public string Executable => _uw2.Executable;

            public long ExecutableSize => _uw2.ExecutableSize;

            public string ExecutableSha1 => "0000000000000000000000000000000000000000";

            public string CacheFolder => _uw2.CacheFolder;

            public string SaveFolder => _uw2.SaveFolder;

            public string GameFolder => _uw2.GameFolder;

            public System.Collections.Generic.IReadOnlyList<string> GogFolderNames => _uw2.GogFolderNames;

            public string GogProductId => _uw2.GogProductId;

            public string EaKey => _uw2.EaKey;

            public string SteamFolderName => _uw2.SteamFolderName;

            public string ModId => _uw2.ModId;

            public string ModPictureFolder => _uw2.ModPictureFolder;

            public string TextPackFolder => _uw2.TextPackFolder;

            public int DocumentNumber => _uw2.DocumentNumber;

            public bool AdoptsLegacyFiles => _uw2.AdoptsLegacyFiles;
            public bool IsPlayable => _uw2.IsPlayable;

            public UWArk.LayoutEnum ArchiveLayout => _uw2.ArchiveLayout;

            public UWLevArkFile LevArk => _uw2.LevArk;

            public UW3DModelLayout Models => _uw2.Models;

            public UWRules CreateOriginalRules() => _uw2.CreateOriginalRules();

            public IUWMagicVariant Magic => _uw2.Magic;

            public IUWCombatVariant Combat => _uw2.Combat;

            public IUWPlayerVariant Player => _uw2.Player;

            public IUWCritterVariant Critter => _uw2.Critter;

            public IUWObjectVariant Objects => _uw2.Objects;

            public IUWTrapVariant Traps => _uw2.Traps;

            public IUWTravelVariant Travel => _uw2.Travel;

            public IUWTerrainVariant Terrain => _uw2.Terrain;

            public IUWDeathVariant Death => _uw2.Death;

            public UWEndRows End => _uw2.End;

            public UWCommandKeys CommandKeys => _uw2.CommandKeys;

            public UWQuestTable QuestTable => _uw2.QuestTable;

            public IUWMotionVariant Motion => _uw2.Motion;

            public IUWInventoryVariant Inventory => _uw2.Inventory;

            public IUWConversationVariant Conversation => _uw2.Conversation;

            public IUWTextVariant Texts => _uw2.Texts;

            public IUWSoundVariant Sound => _uw2.Sound;

            public IUWHandVariant Hand => _uw2.Hand;

            public IUWUseVariant Use => _uw2.Use;

            public UWGameFacts Facts => _uw2.Facts;

            public IUWSaveVariant Save => _uw2.Save;

            public UWPlayerPolicy CreatePlayerPolicy(UWSessionPlayer player, UWPlayerHost host, UWDataImport.DataImport data) =>
                _uw2.CreatePlayerPolicy(player, host, data);

            public IUWMusicDirector CreateMusicDirector(IUWMusicOutputPort output, IUWMusicFramePort host) => _uw2.CreateMusicDirector(output, host);

            public UWTrapTable CreateTrapKinds(UWGameSession session) => _uw2.CreateTrapKinds(session);

            public UWDoActionTable CreateDoActions(UWGameSession session) => _uw2.CreateDoActions(session);

            public UWConversationFunctionTable ConversationFunctions => _uw2.ConversationFunctions;
        }

        /// <summary>The rune cast asks the game's magic variant (phase 0 step 2): a game whose variant
        /// refuses the place blocks the cast; one whose variant allows it casts, and the variant was
        /// asked; the first game's variant pays on release for projectiles only.</summary>
        private void CheckMagicVariantAsked(CheckContext context)
        {
            UWGameSession before = Session;
            TestProfile profile = new TestProfile();

            try
            {
                UWGameData data = new UWGameData(context.Data.GameData.DataPath, null, profile);

                foreach (bool allow in new[] { false, true })
                {
                    Session = new UWGameSession(data, 1);
                    profile.Spy.Allow = allow;
                    profile.Spy.Asked = 0;

                    FakeSpellHost host = new FakeSpellHost(new FakeWorld(_context), UWCastContext.ThePlayer) { PlayerLevel = 1, GameTicks = 256000L };

                    Check.Str("profile: In Lor where the game's magic " + (allow ? "allows" : "refuses") + " the place",
                        Session.SpellCasting.CastRunes(8, 11, UWRunicMagic.EmptyRune, host) + ", asked " + (profile.Spy.Asked > 0),
                        (allow ? "Cast" : "Blocked") + ", asked True");
                }

                // Combat: each step answers what the test game's variant says.
                UWAttackerStats poisoner = new UWAttackerStats(5, 40, 7, 128, 0, 0, false, 0x14);
                UWAttackOutcome hit = new UWAttackOutcome(UWSkillCheck.ResultEnum.Success, UWDefenderKind.Player, 0, 3, 3,
                    UWAttackResolution.NoSound, 5, false, UWDamageTypes.Physical, Session.DamagePipeline.CreatureBlow(3, 0, false));

                // The player: the experience asks the game's gate and gain.
                UWExperience.State state = new UWExperience.State { Level = 1 };
                int levels = Session.Experience.Change(ref state, 100, 5);

                Check.Str("profile: the experience asks the game (gate without levels, gain times ten)", state.Experience + " " + levels, "1000 0");
                Check.Str("profile: the trap targets are the game's", Session.Game.Player.TrapDetectTarget(Session.PlayerState) + " " + Session.Game.Player.TrapDisarmTarget(Session.PlayerState), "99 98");

                // Objects: a pick of skill 1 against height 2 opens because the test game says so.
                UWLockRules.PickResult pick = Session.LockRules.PickLock(MakeDoorLock(5, 2, true, true, out UWObject _), null, null, 1);

                Check.Str("profile: the pick asks the game's roll", pick.Unlocked + ", asked " + (((SpyObjects)profile.Objects).Asked > 0), "True, asked True");

                // Conversations: a hostile creature attacking the player answers when the game says so.
                Check.Bool("profile: who answers asks the game (a hostile attacker)", UWClickRules.CreatureAnswers(5, 5, 1, UWNpc.AttitudeHostile, false, Session.Game.Conversation), true);

                // Motion: a sure lava roll burns through the boots when the game says so.
                Check.Int("profile: the lava asks the game (boots on, a sure roll)", new UWPlayerTerrainRules(Session).TickLava(0, true, true, 8, 1.0), 1);

                Check.Str("profile: the combat steps ask the game (unresisted, shrugs off, debris, poison)",
                    Session.DamageTypes.Scale(0, 10, UWDamageTypes.Physical) + " " + Session.ObjectDamageRules.ShrugsOff(false, 0) + " "
                    + Session.ObjectDamageRules.RollDebrisObjectId() + " " + Session.AttackResolution.PoisonNibble(poisoner, hit, 0, 0),
                    "77 True 511 -1");

                // Phase 0 step 3: a fired trap runs the kind from its game's table (the test game's text
                // trap is a spy), a conversation function comes from its game's table.
                List<UWObject> master = context.Data.Session.World.Levels[0].Masterlist;
                UWObject trigger = new UWObject((ushort)UWObjectMechanics.MoveTriggerId) { Quantity = (ushort)master.Count, Flags = 6 };

                master.Add(new UWObject((ushort)UWObjectMechanics.TextStringTrapId));

                try
                {
                    Session.TrapRules.FireTraps(trigger, null, new FakeTrapHost(_context, context.Data, 0));
                }
                finally
                {
                    master.RemoveAt(master.Count - 1);
                }

                Check.Int("profile: a fired trap runs its game's table (the text trap a spy)", profile.TrapKindsRun, 1);

                UWConversationSession talk = new UWConversationSession(context.Data, null, 1, Session);

                Check.Str("profile: a conversation function comes from its game's table (a spy, and setup_to_barter missing there)",
                    talk.CallUnknown(SpyFunction, 0, new int[0], new int[0], null) + " " + talk.MissingFunctions.Contains(SpyFunction) + " "
                    + talk.CallUnknown("setup_to_barter", 0, new int[0], new int[0], null) + " " + talk.MissingFunctions.Contains("setup_to_barter"),
                    "42 False 0 True");
            }
            finally
            {
                Session = before;
            }

            IUWMagicVariant uw1 = UWGameProfiles.Uw1.Magic;
            int projectiles = 0;
            int others = 0;

            foreach (UWRunicMagic.Spell spell in Session.RunicMagic.AllSpells)
            {
                if (uw1.PaysOnRelease(spell) != (spell.MajorClass == UWSpellCasting.ProjectileMajorClass))
                    others++;
                else if (spell.MajorClass == UWSpellCasting.ProjectileMajorClass)
                    projectiles++;
            }

            Check.Bool("profile: the first game pays on release for its projectiles only (" + projectiles + " of them)", others == 0 && projectiles > 0, true);

            // The first game's weapon enchantment: class 0xC, (minor & 7) + 1 by bit 3; another class nothing.
            IUWCombatVariant combat = UWGameProfiles.Uw1.Combat;
            UWCombatFacts combatFacts = UWGameProfiles.Uw1.Facts.Combat;
            string enchant = string.Empty;

            foreach (int[] classMinor in new[] { new[] { 0xC, 3 }, new[] { 0xC, 0xB }, new[] { 5, 3 } })
            {
                combat.WeaponEnchantment(classMinor[0], classMinor[1], out int accuracy, out int damage);
                enchant += (enchant.Length > 0 ? " " : string.Empty) + accuracy + "/" + damage;
            }

            Check.Str("profile: the first game's weapon enchantments (0xC/3, 0xC/0xB, 5/3)", enchant, "4/0 0/4 0/0");

            // The first game's player steps.
            IUWPlayerVariant player = UWGameProfiles.Uw1.Player;
            UWPlayerFacts playerFacts = UWGameProfiles.Uw1.Facts.Player;
            UWRules rules = UWRules.CreateOriginal();

            Check.Str("profile: the first game's experience gate below, at and above the cap",
                player.ExperienceGate(rules.Experience, rules.Experience.AwardCap, 10) + " " + player.ExperienceGate(rules.Experience, rules.Experience.AwardCap + 1, 10),
                "Count Ignore");
            Check.Str("profile: the first game's gain on level 2 for a level 6 and a level 7 character", player.ExperienceGain(Session.Random, 100, 2, 6) + " " + player.ExperienceGain(Session.Random, 100, 2, 7), "100 51");
            Check.Str("profile: the first game's sleep on level 8 and in the Void, its trap targets",
                player.MaySleepAt(rules, 8) + " " + player.MaySleepAt(rules, 9) + " " + player.TrapDetectTarget(Session.PlayerState) + " " + player.TrapDisarmTarget(Session.PlayerState), "True False 8 8");

            // The creatures: the dying brain cries what its game says; the first game's steps.
            FakeCritterHost critterHost = new FakeCritterHost { Game = new TestProfile() };
            UWCritterBrain brain = MakeBrain(MakeRecord(5, 5, 0, 2, -1, -1, 3), MakeRow(), 5, critterHost);

            brain.OnDamaged(critterHost, 1, 5);
            Check.Bool("profile: a dying creature cries its game's death cry", critterHost.HasEvent("sound 77"), true);

            IUWCritterVariant critter = UWGameProfiles.Uw1.Critter;
            UWCritterFacts critterFacts = UWGameProfiles.Uw1.Facts.Critter;
            UWObjectClassProperties.Critter crier = MakeRow();

            crier.Row[8] = 0x09;

            Check.Str("profile: the first game's door (hostile, friendly) and death cry (byte 8 & 7 of 1, of 0)",
                critter.TriesDoor(UWNpc.AttitudeHostile) + " " + critter.TriesDoor(2) + " " + critter.DeathCry(crier) + " " + critter.DeathCry(MakeRow()),
                "True False " + UWCritterRules.DeathSound + " -1");

            // The first game's item and trap steps; its valuable roll and bite on a fixed seed.
            IUWObjectVariant objects = UWGameProfiles.Uw1.Objects;
            UWObjectFacts objectsFacts = UWGameProfiles.Uw1.Facts.Objects;
            IUWTrapVariant traps = UWGameProfiles.Uw1.Traps;

            Check.Str("profile: the first game's lights (quality 0, 1) and door trap lock (owner 0, 5)",
                objects.LightUsedUp(0) + " " + objects.LightUsedUp(1) + " " + traps.SwapsLock(0) + " " + traps.SwapsLock(5), "True False True True");

            string rolls = string.Empty;

            Session.Random.Use(new UWSessionRandom(7));

            try
            {
                for (int level = 1; level <= 9; level++)
                    rolls += objects.RollValuableType(Session, level) + " ";
            }
            finally
            {
                Session.Random.Use(null);
            }

            Check.Bool("profile: the first game's valuables lie within 0 to 6 on every level (" + rolls.Trim() + ")",
                System.Array.TrueForAll(rolls.Trim().Split(' '), roll => int.Parse(roll) >= 0 && int.Parse(roll) <= 6), true);

            // The first game's motion steps: tenths (forward 100 swimming, on lava), the boots, the impact.
            IUWMotionVariant firstMotion = UWGameProfiles.Uw1.Motion;
            UWMotionFacts firstMotionFacts = UWGameProfiles.Uw1.Facts.Motion;
            UWRulesMotion.SpeedRules speed = rules.Motion.Speed;

            Check.Str("profile: the first game's speed shares (100 swimming, on lava), the boots (on, off), impact 0x100, 0x101, 0x3FF",
                firstMotion.ScaleSpeed(speed, 100, 1, 30) + " " + firstMotion.ScaleSpeed(speed, 100, 2, 30) + " " + firstMotion.LavaSpares(true) + " " + firstMotion.LavaSpares(false) + " "
                + firstMotion.ImpactDamage(0x100, false, 10) + " " + firstMotion.ImpactDamage(0x101, true, 10) + " " + firstMotion.ImpactDamage(0x3FF, false, 10),
                "30 50 True False 0 1 3");
            Check.Str("profile: the first game's turn in every state (swimming, lava), the view's follow 0x400, falls hurt on level 9",
                firstMotion.ScaleTurn(0x120, 1) + " " + firstMotion.ScaleTurn(0x120, 2) + " " + firstMotionFacts.FacingFollow.ToString("X") + " " + firstMotion.FallHurts(9),
                "288 288 400 True");

            // The second game's motion (UW2 plan phase 2 step 4; Underworld Exhumed uw2 motion/PHYSICS.C
            // newFPS, :591, :604; OBJPHYS.C:299): twentieths, swimming by the skill, the turn's share below
            // levitation, 0x600, no fall damage on 65-72, lava for all, the impact above 0x180.
            IUWMotionVariant motion2 = UWGameProfiles.Uw2.Motion;
            UWMotionFacts motion2Facts = UWGameProfiles.Uw2.Facts.Motion;

            Check.Str("profile: the second game's speeds of 100 (foot, swimming at skill 0 and 30, lava, levitating, flying, slow fall)",
                motion2.ScaleSpeed(speed, 100, 0, 0) + " " + motion2.ScaleSpeed(speed, 100, 1, 0) + " " + motion2.ScaleSpeed(speed, 100, 1, 30) + " "
                + motion2.ScaleSpeed(speed, 100, 2, 0) + " " + motion2.ScaleSpeed(speed, 100, 4, 0) + " " + motion2.ScaleSpeed(speed, 100, 5, 0) + " "
                + motion2.ScaleSpeed(speed, 100, 6, 0), "100 20 95 70 5 70 20");
            Check.Str("profile: the second game's turn of 100 (foot, swimming, lava, ice, levitating - PlayerTurn always, pTurn is never read), the follow, falls on 64, 65, 72, 73",
                motion2.ScaleTurn(100, 0) + " " + motion2.ScaleTurn(100, 1) + " " + motion2.ScaleTurn(100, 2) + " " + motion2.ScaleTurn(100, 3) + " "
                + motion2.ScaleTurn(100, 4) + " " + motion2Facts.FacingFollow.ToString("X") + " " + motion2.FallHurts(64) + " " + motion2.FallHurts(65) + " "
                + motion2.FallHurts(72) + " " + motion2.FallHurts(73), "100 100 100 100 100 600 True False False True");
            // munge_vectors: no strength keeps the first; full ice strength takes the second (100
            // east as 15/16 of it, the table's 0x7FFF / 0x800 = 15: 93); a current of 0x8D east added to 100
            // north (vector 2115, 1500, a sixteenth 132, 93: speed 161, heading NE).
            UWMotionVariantUw2.MungeVectors(UWMotionVariantUw2.MungeIce, 0x1234, 50, 0x4000, 100, 0, out int h0, out int s0);
            UWMotionVariantUw2.MungeVectors(UWMotionVariantUw2.MungeIce, 0, 100, 0x4000, 100, 0x40, out int h1, out int s1);
            UWMotionVariantUw2.MungeVectors(UWMotionVariantUw2.MungeAdd, 0, 100, 0x4000, 0x8D, 0x20, out int h2, out int s2);

            Check.Str("profile: munge_vectors - none, full ice to east, a current east on a run north (heading speed)",
                h0.ToString("X4") + " " + s0 + " " + h1.ToString("X4") + " " + s1 + " " + s2 + " " + (h2 > 0x2400 && h2 < 0x2A00),
                "1234 50 4000 93 161 True");

            Check.Str("profile: the second game's lava (boots on), impact 0x180, 0x200 object, creature, fragile object",
                motion2.LavaSpares(true) + " " + motion2.ImpactDamage(0x180, false, 40) + " " + motion2.ImpactDamage(0x200, false, 40) + " "
                + motion2.ImpactDamage(0x400, true, 40) + " " + motion2.ImpactDamage(0x200, false, 0x1F), "False 0 2 1 8");

            // The impact's wear: undone in the first game (OBJPHYS.C:316-319), kept in the second
            // (OBJPHYS.C:295-312); the debris's quality, the worn 0 in the first, 0x28 in the second (DAMAGE.C:178-180).
            Check.Str("profile: the impact's wear undone (first game, second game), the debris's quality",
                UWGameProfiles.Uw1.Facts.Motion.ImpactWearUndone + " " + motion2Facts.ImpactWearUndone + " "
                + UWGameProfiles.Uw1.Facts.Combat.DebrisQuality + " " + UWGameProfiles.Uw2.Facts.Combat.DebrisQuality, "True False 0 40");

            // do_zbounce's stop in water (bouncing on snow): the first game by bit 0, the second
            // by the low two bits exactly 1 - its ice (3) and lava (2) bounce. Terrain bits 0, 1, 2, 3, 5 in each game.
            Check.Str("profile: a fall stops as in water on terrain bits 0, 1, 2, 3, 5 (first game, second game)",
                firstMotion.LandsInWater(0) + " " + firstMotion.LandsInWater(1) + " " + firstMotion.LandsInWater(2) + " " + firstMotion.LandsInWater(3) + " "
                + firstMotion.LandsInWater(5) + " / " + motion2.LandsInWater(0) + " " + motion2.LandsInWater(1) + " " + motion2.LandsInWater(2) + " "
                + motion2.LandsInWater(3) + " " + motion2.LandsInWater(5),
                "False True False True True / False True False False True");

            Check.Str("profile: an object put down in water splashes (first game, second game; obj_deal)",
                firstMotionFacts.PutDownSplashes + " " + motion2Facts.PutDownSplashes, "False True");

            System.Func<IUWMotionVariant, int, string> splash = (motion, mass) =>
            {
                int sound = motion.WaterLandingSound(mass, out int volume);

                return sound.ToString("X") + "@" + volume;
            };

            Check.Str("profile: the sound of a fall into water at mass 3, 50, 800 (first game, second game; do_zbounce)",
                splash(firstMotion, 3) + " " + splash(firstMotion, 50) + " " + splash(firstMotion, 800) + " / "
                + splash(motion2, 3) + " " + splash(motion2, 50) + " " + splash(motion2, 800),
                "5@-11 5@-11 5@4 / 18@0 19@0 5@0");

            // The first game's conversation steps.
            IUWConversationVariant conversation = UWGameProfiles.Uw1.Conversation;

            Check.Str("profile: the first game's talkers (0x16, 0x8E, 0xE7, 0x8C), demands (3 vs 2, 2 vs 2, 2 vs 2 ally), attitude (0, 1)",
                conversation.AlwaysAnswers(0x16) + " " + conversation.AlwaysAnswers(0x8E) + " " + conversation.AlwaysAnswers(0xE7) + " " + conversation.AlwaysAnswers(0x8C) + " "
                + conversation.DemandGivesIn(3, 2, false) + " " + conversation.DemandGivesIn(2, 2, false) + " " + conversation.DemandGivesIn(2, 2, true) + " "
                + conversation.GivingInLowersAttitude(0) + " " + conversation.GivingInLowersAttitude(1),
                "True True True False True False True False True");
            Check.Str("uw1/uw2 do_inv_create joins a like pile of the partner (npc_inv_create): first game, second game",
                UWGameProfiles.Uw1.Facts.Conversation.InvCreateJoinsStack + " " + UWGameProfiles.Uw2.Facts.Conversation.InvCreateJoinsStack, "True False");
            Check.Str("uw1/uw2 x_obj_stuff writes the link with bit 0x200 (LINK_SPECIAL): first game, second game",
                UWGameProfiles.Uw1.Facts.Conversation.XObjStuffLinkSpecial + " " + UWGameProfiles.Uw2.Facts.Conversation.XObjStuffLinkSpecial, "True False");

            // The prison tower's goblin guard compares the voucher scroll's link with 512 + 33.
            Check.Str("uw1/uw2 x_obj_stuff reads the link 0x221 (text 33): first game without bit 0x200, second game raw",
                UWConversationObjectFunctions.XObjStuffLinkRead(UWGameProfiles.Uw1.Facts.Conversation.XObjStuffLinkSpecial, 0x221) + " "
                + UWConversationObjectFunctions.XObjStuffLinkRead(UWGameProfiles.Uw2.Facts.Conversation.XObjStuffLinkSpecial, 0x221), "33 545");
            Check.Str("uw1/uw2 x_obj_stuff writes the link 8: first game, second game",
                UWConversationObjectFunctions.XObjStuffLinkWritten(UWGameProfiles.Uw1.Facts.Conversation.XObjStuffLinkSpecial, 8) + " "
                + UWConversationObjectFunctions.XObjStuffLinkWritten(UWGameProfiles.Uw2.Facts.Conversation.XObjStuffLinkSpecial, 8), "520 8");
            Check.Bool("profile: ... and a hostile attacker does not answer in the first game", UWClickRules.CreatureAnswers(5, 5, 1, UWNpc.AttitudeHostile, false, Session.Game.Conversation), false);

            // The first game's tables: the trap tables built once per session, the conversation functions once for the
            // profile, sealed, and the spy is not in them.
            IUWGameProfile first = UWGameProfiles.Uw1;
            UWGameSession one = new UWGameSession(first);
            UWGameSession other = new UWGameSession(first);

            Check.Bool("profile: the first game's tables are built once (the same instance on every read)",
                one.TrapKinds == one.TrapKinds && one.DoActions == one.DoActions && first.ConversationFunctions == first.ConversationFunctions, true);
            Check.Bool("profile: another session has trap tables of its own, for they run on their session's rules",
                one.TrapKinds != other.TrapKinds && one.DoActions != other.DoActions, true);
            Check.Str("profile: the first game's text trap, a_do 2 (the camera) and setup_to_barter are handled, the spy function is not",
                one.TrapKinds.IsHandled(UWObjectMechanics.TextStringTrapId) + " " + one.DoActions.IsHandled(UWObjectMechanics.DoTrapCameraAction) + " "
                + first.ConversationFunctions.Contains("setup_to_barter") + " " + first.ConversationFunctions.Contains(SpyFunction),
                "True True True False");
        }

        /// <summary>The test game's one conversation function.</summary>
        private const string SpyFunction = "spy_function";

        /// <summary>A game like the first whose magic is a spy that may refuse the place.</summary>
        private sealed class TestProfile : IUWGameProfile
        {
            public readonly SpyMagic Spy = new SpyMagic();

            /// <summary>How often the test game's own trap table ran a kind.</summary>
            public int TrapKindsRun;

            private readonly UWGame _game;

            /// <summary>A test game like the first; as game (the second) it says so and has a game
            /// folder of its own.</summary>
            public TestProfile(UWGame game = UWGame.Uw1)
            {
                _game = game;

                _trapKinds = new UWTrapTable().Register(UWObjectMechanics.TextStringTrapId, "spy", (trap, trigger, switchObject, host) =>
                {
                    TrapKindsRun++;

                    return true;
                });
                _trapKinds.Seal();

                ConversationFunctions = new UWConversationFunctionTable()
                    .Register(SpyFunction, UWConversationFunctionTable.Provider.Session, (session, call) => 42);
                ConversationFunctions.Seal();
            }

            private readonly IUWGameProfile _uw1 = UWGameProfiles.Uw1;

            public UWGame Game => _game;

            public string Title => "test";

            public string ImageFolder => _uw1.ImageFolder;

            public string Executable => _uw1.Executable;

            public long ExecutableSize => _uw1.ExecutableSize;

            public string ExecutableSha1 => _uw1.ExecutableSha1;

            public string CacheFolder => _uw1.CacheFolder;

            public string SaveFolder => _uw1.SaveFolder;

            public string GameFolder => _game == UWGame.Uw1 ? _uw1.GameFolder : "UW2";

            // The install facts of the game it plays.
            public System.Collections.Generic.IReadOnlyList<string> GogFolderNames => UWGameProfiles.Of(_game).GogFolderNames;

            public string GogProductId => UWGameProfiles.Of(_game).GogProductId;

            public string EaKey => UWGameProfiles.Of(_game).EaKey;

            public string SteamFolderName => UWGameProfiles.Of(_game).SteamFolderName;

            public string ModId => UWGameProfiles.Of(_game).ModId;

            public string ModPictureFolder => UWGameProfiles.Of(_game).ModPictureFolder;

            public string TextPackFolder => UWGameProfiles.Of(_game).TextPackFolder;

            public int DocumentNumber => UWGameProfiles.Of(_game).DocumentNumber;

            public bool AdoptsLegacyFiles => UWGameProfiles.Of(_game).AdoptsLegacyFiles;
            public bool IsPlayable => true;

            public UWArk.LayoutEnum ArchiveLayout => _game == UWGame.Uw1 ? UWArk.LayoutEnum.Uw1 : UWArk.LayoutEnum.Uw2;

            public UWLevArkFile LevArk => _game == UWGame.Uw1 ? UWLevArkFile.Uw1 : UWLevArkFile.Uw2;

            public UW3DModelLayout Models => _game == UWGame.Uw1 ? UW3DModelLayout.Uw1 : UW3DModelLayout.Uw2;

            public UWRules CreateOriginalRules() => _uw1.CreateOriginalRules();

            public IUWMagicVariant Magic => Spy;

            public IUWCombatVariant Combat { get; } = new SpyCombat();

            public IUWPlayerVariant Player { get; } = new SpyPlayer();

            public IUWCritterVariant Critter { get; } = new SpyCritter();

            public IUWObjectVariant Objects { get; } = new SpyObjects();

            public IUWTrapVariant Traps { get; } = new SpyTraps();

            public IUWTravelVariant Travel { get; } = new UWTravelVariantUw1();

            public IUWTerrainVariant Terrain { get; } = new UWTerrainVariantUw1();

            public IUWDeathVariant Death { get; } = new UWDeathVariantUw1();

            public UWEndRows End => UWEndRows.Uw1;

            public UWCommandKeys CommandKeys => UWCommandKeys.Uw1;

            public UWQuestTable QuestTable { get; } = new UWQuestTableUw1();

            public IUWMotionVariant Motion { get; } = new SpyMotion();

            public IUWInventoryVariant Inventory { get; } = new UWInventoryVariantUw1();

            public IUWConversationVariant Conversation { get; } = new SpyConversation();

            public IUWTextVariant Texts => UWGameProfiles.Of(_game).Texts;

            public IUWSoundVariant Sound => UWGameProfiles.Of(_game).Sound;

            public IUWHandVariant Hand => UWGameProfiles.Of(_game).Hand;

            public IUWUseVariant Use => UWGameProfiles.Of(_game).Use;

            public UWGameFacts Facts => UWGameProfiles.Of(_game).Facts;

            public IUWSaveVariant Save => UWGameProfiles.Of(_game).Save;

            public UWPlayerPolicy CreatePlayerPolicy(UWSessionPlayer player, UWPlayerHost host, UWDataImport.DataImport data) =>
                UWGameProfiles.Of(_game).CreatePlayerPolicy(player, host, data);

            public IUWMusicDirector CreateMusicDirector(IUWMusicOutputPort output, IUWMusicFramePort host)
                => UWGameProfiles.Of(_game).CreateMusicDirector(output, host);

            private readonly UWTrapTable _trapKinds;

            public UWTrapTable CreateTrapKinds(UWGameSession session) => _trapKinds;

            public UWDoActionTable CreateDoActions(UWGameSession session) => _uw1.CreateDoActions(session);

            public UWConversationFunctionTable ConversationFunctions { get; }
        }

        /// <summary>A conversation variant whose steps give themselves away: everyone answers.</summary>
        private sealed class SpyConversation : IUWConversationVariant
        {
            public int BarterSlots => UWGameProfiles.Uw1.Facts.Conversation.BarterSlots;

            public bool DemandsNothingRefused => UWGameProfiles.Uw1.Facts.Conversation.DemandsNothingRefused;

            public bool FirstOfferAnswered => UWGameProfiles.Uw1.Facts.Conversation.FirstOfferAnswered;

            public bool DemandHardOn(int levelNumber) => UWGameProfiles.Uw1.Conversation.DemandHardOn(levelNumber);

            public int PiledCoinId => UWGameProfiles.Uw1.Facts.Conversation.PiledCoinId;

            public bool ValuesInThirtyTwoBits => UWGameProfiles.Uw1.Facts.Conversation.ValuesInThirtyTwoBits;

            public UWObject TalkBefore(UWGameSession session, UWObject obj, out bool done)
                => UWGameProfiles.Uw1.Conversation.TalkBefore(session, obj, out done);

            public bool IsTalkedTo(UWObject obj) => UWGameProfiles.Uw1.Conversation.IsTalkedTo(obj);

            public bool AnswersTalk(UWGameSession session, UWObject obj) => UWGameProfiles.Uw1.Conversation.AnswersTalk(session, obj);

            public bool StillnessSilences => UWGameProfiles.Uw1.Facts.Conversation.StillnessSilences;

            public int NothingToTalkString => UWGameProfiles.Uw1.Facts.Conversation.NothingToTalkString;

            public int XSkills(UWConversationPlayer player, int skill, int value) => UWGameProfiles.Uw1.Conversation.XSkills(player, skill, value);

            public int XTraps(UWGameSession game, int variable, int value) => UWGameProfiles.Uw1.Conversation.XTraps(game, variable, value);

            public bool AlwaysAnswers(int whoami) => true;

            public bool DemandGivesIn(int playerScore, int npcScore, bool ally) => false;

            public bool GivingInLowersAttitude(int attitude) => false;

            public bool InvCreateJoinsStack => true;

            public bool XObjStuffLinkSpecial => true;
        }

        /// <summary>A motion variant whose steps give themselves away: the lava spares nobody.</summary>
        private sealed class SpyMotion : IUWMotionVariant
        {
            public bool BlinkHoldsMovement => false;

            public int ScaleSpeed(UWRulesMotion.SpeedRules rules, int baseSpeed, int state, int swimmingSkill) => baseSpeed;

            public int ScaleTurn(int turnStep, int state) => turnStep;

            public int FacingFollow => 0x400;

            public bool FallHurts(int level) => true;

            public bool IceAndCurrents => false;

            public bool LavaSpares(bool dragonSkinBoots) => false;

            public int ImpactDamage(int impact, bool creature, int hitPoints) => 0;

            public bool ImpactWearUndone => true;

            public bool LandsInWater(int flags) => (flags & 1) != 0;

            public bool PutDownSplashes => false;

            public bool IceHoldsPlacedObjects => false;

            public bool NothingRestsInVoid => true;

            public bool StrikesMobilesAgain(int itemId) => false;

            public int WaterLandingSound(int mass, out int volume) { volume = 0; return 5; }
        }

        /// <summary>An item variant whose steps give themselves away: every light is used up, the
        /// valuable is always the third, every pick succeeds.</summary>
        private sealed class SpyObjects : IUWObjectVariant
        {
            public bool HidesInvisibleThings => false;

            public bool LocksFreedOnSpill => false;

            public bool SaysEmptied => false;

            public bool MarkedChestOnlyBreaks => false;

            public bool GathersGlowingRocks => true;

            public UWLockRules.Outcome? PickLock(UWGameSession session, int skill, int difficulty) => null;

            public int Asked;

            public bool LightUsedUp(int quality) => true;

            public int LookQuality(int itemId, int quality) => quality;

            public int LastOwnerRace => 0;

            public int NameWordString(UWObject item) => -1;

            public int NothingToSeeString => 0;

            public int NamelessCreatureKindString(UWNpc npc) => -1;

            public bool HasTalismans => true;

            public int DoorSpikedString => 0;

            public int BonesLeadString => 0;

            public int BurntOutQuality => 0;

            public bool NeverStacks(int itemId) => false;

            public int LightUsedUpString => 0;

            public int HandsFullString => 0;

            public int TooFarToTakeString => 0;

            public int CannotReachToTakeString => 0;

            public int TooHeavyToPickUpString => 0;

            public int RollValuableType(UWGameSession session, int dungeonLevel)
            {
                Asked++;

                return 2;
            }

            public UWSkillCheck.ResultEnum PickRoll(UWGameSession session, int picklock, int lockHeight)
            {
                Asked++;

                return UWSkillCheck.ResultEnum.Success;
            }
        }

        /// <summary>A trap variant whose steps give themselves away.</summary>
        private sealed class SpyTraps : IUWTrapVariant
        {
            public bool OpenTriggerOnDoorOpen => false;

            public bool NightDoorsQuiet => false;

            public bool RunesOnContact => false;

            public bool FireMoveTrigger(UWGameSession session, UWObject trigger, IUWTrapHost host) => false;

            public bool DetectsTrap(UWGameSession session, UWObject obj, int searchSkill) => false;

            public string TrapFoundQuestion(UWGameTexts texts) => string.Empty;

            public void StepPlatesAndTimers(UWMobileWorld mobile, IUWWorld world, UWLevel level, IUWLateTriggerHost triggers,
                long now, bool timeFrozen, ref UWLateTriggerReport report)
            {
            }

            public bool Bites(UWGameSession session, int trackSkill) => trackSkill > 10;

            public bool SwapsLock(int trapOwner) => false;

            public bool IsMoveTrigger(int objectId) => false;

            public bool MaySetOff(UWObject trigger, UWTrapRules.Setter setter) => false;

            public int DoorTriggerMode(bool opening) => -1;

            public int RestingThingPlateMode => -1;

            public void FireTriggersOfDestroyed(UWGameSession session, UWObject obj, int tileX, int tileY, IUWTrapHosts hosts)
            {
            }

            public void DisarmTrap(UWGameSession session, UWObject obj, int skill)
            {
            }

            public bool FireTrapInTile(UWGameSession session, UWObject trap, int tileX, int tileY, IUWTrapHost host) => false;

            public int ChainTriggerIdMask => 0x1F0;

            public bool IsTimerTrigger(int objectId) => false;

            public int ArrowSound => -1;

            public int CrystalBallBlindSearch => -1;

            public bool SpellTrapCastsOnPlayer(int majorClass) => false;

            public bool SetOff(UWGameSession session, UWTriggerKind kind, UWObject obj, int tileX, int tileY, UWTrapRules.Setter setter,
                int searchSkill, IUWTrapHosts hosts) => false;
        }

        /// <summary>A creature variant whose death cry gives itself away.</summary>
        private sealed class SpyCritter : IUWCritterVariant
        {
            public bool ResistancesFromCommonTable => false;

            public bool TimePassKeepsTalkerFacing => false;

            public int TheftClearOwnerLimit => 0x1B;

            public bool TheftClearsContents => false;

            public bool KnightsForgiveTheft => true;

            public bool TriesDoor(int attitude) => true;

            public bool MayOpenDoorsOn(int dungeonLevel) => true;

            public int DeathCry(UWObjectClassProperties.Critter row) => 77;

            public int FootstepSound(int category, int frame) => -1;

            public int CombatTheme => 6;

            public int FoeHurtTheme => 5;

            public bool KeepsPlayingTheme(int requested, int playing, bool swing) => false;

            public bool HasSpecialDeath(int whoami) => false;

            public bool ApplySpecialDeath(UWGameSession session, UWCreatureRef creature, UWSpecialDeaths.Stage stage, IUWWorld world, out System.Action afterTalk)
            {
                afterTalk = null;

                return true;
            }

            public int BloodObject(int bloodIndex) => -1;

            public bool CorpseAlways(int dungeonLevel) => false;

            public int SlotOfRecord(int raw, int castSlot) => raw;

            public int RecordOfSlot(int slot) => slot;

            public bool CountsDownHeldGoal => false;
        }

        /// <summary>A player variant whose steps give themselves away.</summary>
        private sealed class SpyPlayer : IUWPlayerVariant
        {
            public bool SwimLowersReach => false;

            public bool RefusesFight(UWSessionPlayer player) => false;

            public bool HasVoidDrain => UWGameProfiles.Uw1.Facts.Player.HasVoidDrain;

            public bool IsParalysed(UWPlayerStore record) => UWGameProfiles.Uw1.Player.IsParalysed(record);

            public UWPlayerFile NewCharacter(UWNewCharacter character) => UWGameProfiles.Uw1.Player.NewCharacter(character);

            public UWPlayerFile BlankRecord() => UWGameProfiles.Uw1.Player.BlankRecord();

            public void PassMinutes(UWGameSession session, int minutes) => UWGameProfiles.Uw1.Player.PassMinutes(session, minutes);

            public int LevelUpString => 148;

            public int TickSeconds => 21;

            public int ExplorationWeight(int dungeonLevel) => dungeonLevel;

            public bool HasOrbLair => true;

            public UWExperienceGateEnum ExperienceGate(UWRulesExperience rules, int experience, int gain) => UWExperienceGateEnum.CountWithoutLevels;

            public int ExperienceGain(IUWRandom random, int gain, int dungeonLevel, int characterLevel) => gain * 10;

            public bool MaySleepAt(UWRules rules, int dungeonLevel) => false;

            public bool IsHeldAwake(UWSessionPlayer player) => false;

            public int CampLine(int how) => 0;

            public bool PassingOutKills(UWSessionPlayer player) => false;

            public bool HasGaramonDreams => true;

            public bool SleepWakesFromVoid(UWPlayerRecordUw2 file, int dungeonLevel) => false;

            public bool KeepCrashesInSleep(UWPlayerRecordUw2 file) => false;

            public bool DreamIsVoid(UWPlayerRecordUw2 file) => false;

            public bool WakingWalkingThemes => false;

            public bool NightSetsDayClock => false;

            public float PassOutBlackSeconds => 0f;

            public int PickDream(UWPlayerRecordUw2 file, int comfort, System.Func<int, int> roll) => -1;

            public int DreamCutscene(int dream) => -1;

            public void DreamShown(UWPlayerRecordUw2 file, int dream)
            {
            }

            public int LongCycleTicks => 24;

            public int TrapDetectTarget(UWSessionPlayer player) => 99;

            public int TrapDisarmTarget(UWSessionPlayer player) => 98;

            public bool MayRestoreMana(int dungeonLevel, int tileX) => true;
        }

        /// <summary>A combat variant whose every step gives itself away.</summary>
        private static string EndInOneStep(int count)
        {
            List<int> now = new List<int>();
            List<int> left = new List<int>();

            UWAnimListRules.EndInOneStep(count, now, left);

            return string.Concat(now) + "|" + string.Concat(left);
        }

        private sealed class SpyCombat : IUWCombatVariant
        {
            public int AltarasDaggerId => -1;

            public bool HasSatellites => false;

            public int OtherHitSound(int playersLastWeaponKind) => 0;

            public int SpecialWeapon(int major, int minor) => 0;

            public void WeaponEnchantment(int major, int minor, out int accuracy, out int damage)
            {
                accuracy = 99;
                damage = 99;
            }

            public bool PoisonGetsThrough(UWGameSession session, in UWAttackerStats attacker, in UWAttackOutcome outcome) => false;

            public int Unresisted(int resistances, int damage, int damageType) => 77;

            public bool ShrugsOff(bool isProtected, int qualityClass) => true;

            public bool DoorsTakeDamage => false;

            public int RollDebris(UWGameSession session) => 0x1FF;

            public int DebrisOf(UWGameSession session, int item, int damageType, UWDataImport.DataImport data) => 0x1FF;

            public int DebrisQuality => 0;

            public int PlayerWeaponKind(int weaponId) => -1;

            public int MeleeHitSound(int weaponKind) => 0;

            public int WallSound(int weaponKind) => 0;

            public bool MissSoundsAtWall => true;

            public bool PuntForgetsTheSwing => true;

            public int BlockedSound(int weaponKind, bool armourMetal) => 0;

            public int ThrowSound => 0;

            public int ShotSound(int launcherId) => 0;

            public bool Twangs(int launcherId, bool fired) => false;

            public int NoRoomSound => 0;

            public int NoRoomToFireString => 0;

            public bool MissileDamageSounds => false;

            public int OwnMissileImpactSound => UWAttackResolution.NoSound;

            public int SpellMissileLaunchSound(int projectileId) => UWSoundEffectId.Miss;

            public int MissileLaunchVolume(int launchSound, int projectileId) => 0;

            public int CriticalFlashColour => 0;
        }

        private sealed class SpyMagic : IUWMagicVariant
        {
            public bool CastSpellsLearned => false;

            public bool Allow;

            public int Asked;

            private readonly IUWMagicVariant _uw1 = new UWMagicVariantUw1();

            public bool TryUnpackSpell(int packedSpell, out UWRunicMagic.Spell spell) => _uw1.TryUnpackSpell(packedSpell, out spell);

            public bool IsBuilt(UWRunicMagic.Spell spell) => _uw1.IsBuilt(spell);

            public void PlayCastSound(IUWSpellHost host, UWRunicMagic.Spell spell) => _uw1.PlayCastSound(host, spell);

            public bool MayCast(IUWSpellHost host) => _uw1.MayCast(host);

            public bool MayCastHere(IUWSpellHost host, int circle)
            {
                Asked++;

                return Allow;
            }

            public bool PaysOnRelease(UWRunicMagic.Spell spell) => _uw1.PaysOnRelease(spell);

            public int GetProjectileId(int effectMinor) => _uw1.GetProjectileId(effectMinor);

            public int SpellPicture(int majorClass, int effectMinor) => _uw1.SpellPicture(majorClass, effectMinor);

            public bool TargetsByClick => false;

            public void CastOnTarget(UWGameSession session, int minor, int major, int heldMana, IUWSpellHost host, UWObject target, bool carried) =>
                _uw1.CastOnTarget(session, minor, major, heldMana, host, target, carried);

            public void TooSoon(IUWSpellHost host) => _uw1.TooSoon(host);

            public bool TryApplyOwn(UWRunicMagic.Spell spell, int minor, IUWSpellHost host, out bool took) => _uw1.TryApplyOwn(spell, minor, host, out took);

            public int TremorThing(IUWSpellHost host, UWLevel level, UWTile tile) => _uw1.TremorThing(host, level, tile);

            public int GateTravelLevel(IUWSpellHost host) => _uw1.GateTravelLevel(host);

            public void GateTravelTo(IUWSpellHost host, int level, UWObject stone) => _uw1.GateTravelTo(host, level, stone);

            public bool BeforeArmageddon(IUWSpellHost host) => _uw1.BeforeArmageddon(host);

            public void AfterArmageddon(IUWSpellHost host) => _uw1.AfterArmageddon(host);
        }
    }
}

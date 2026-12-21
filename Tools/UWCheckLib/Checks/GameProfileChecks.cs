using System.Collections.Generic;
using System.IO;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE GAME PROFILE (Docs/UW2-PLAN.md phase 0 step 1, 2026-10-28): the first game's profile holds
    /// what the code held as literals before - the image folder, the program with its size and hash,
    /// the cache, save and game folders - with the same values; the install code and the game folder
    /// read them from it; the game data and the session carry the profile, and a session without
    /// data is the first game's. With the image at hand: the profile's folder and program are in it.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckGameProfile(CheckContext pOContext)
        {
            Check.Group("The game profile (UW2 plan, phase 0 step 1)");

            IUWGameProfile lOUw1 = UWGameProfiles.Uw1;

            Check.Str("profile: the first game's values", lOUw1.Game + "|" + lOUw1.ImageFolder + "|" + lOUw1.Executable + "|" + lOUw1.ExecutableSize + "|"
                + lOUw1.ExecutableSha1 + "|" + lOUw1.CacheFolder + "|" + lOUw1.SaveFolder + "|" + lOUw1.GameFolder,
                "Uw1|UW|UW.EXE|547248|226fed4dba9718a7c972de5451b520fcd16546c0|UW1|UNDEROM1|UW1");
            IUWGameProfile lOUw2 = UWGameProfiles.Uw2;

            Check.Str("profile: the second game's values (phase 0 step 4)", lOUw2.Game + "|" + lOUw2.ImageFolder + "|" + lOUw2.Executable + "|" + lOUw2.ExecutableSize + "|"
                + lOUw2.ExecutableSha1 + "|" + lOUw2.CacheFolder + "|" + lOUw2.SaveFolder + "|" + lOUw2.GameFolder,
                "Uw2|UW2|UW2.EXE|675184|41a23de0fa85c375920ae5d0dbd2ec5f4657c758|UW2|UNDEROM2|UW2");
            Check.Bool("profile: the second game's rule set exists (phase 2 step 4), and every variant, the trap tables last (G3 part H1)",
                lOUw2.CreateOriginalRules() != null && lOUw2.Motion != null
                && lOUw2.TrapKinds != null && lOUw2.DoActions != null && lOUw2.Traps != null, true);
            Check.Str("profile: the first game is playable, the second not yet (phase 0 step 5)", lOUw1.IsPlayable + " " + lOUw2.IsPlayable, "True False");
            // The install facts (cleanup plan 2 phase B step 4, 2026-11-28): the values the install, mod and language code held.
            foreach (IUWGameProfile lOGame in UWGameProfiles.All)
                Check.Str("profile: the install facts of " + lOGame.Game, lOGame.GogProductId + "|" + lOGame.EaKey + "|" + string.Join("+", lOGame.GogFolderNames) + "|"
                    + lOGame.SteamFolderName + "|" + lOGame.DocumentNumber + "|" + lOGame.ModId + "|" + lOGame.ModPictureFolder + "|" + lOGame.TextPackFolder + "|"
                    + lOGame.AdoptsLegacyFiles + "|" + (UWGameProfiles.ByModId(lOGame.ModId.ToUpperInvariant()) == lOGame),
                    lOGame == lOUw1 ? "1207662463|Ultima Underworld 1 (EA)|Ultima Underworld|Ultima Underworld I|1|uw1|UW1||True|True"
                    : "1207662473|Ultima Underworld 2 (EA)|Ultima Underworld 2+Ultima Underworld II|Ultima Underworld II|2|uw2|UW2|UW2|False|True");
            Check.Str("profile: an unknown mod id names no game", (UWGameProfiles.ByModId("uw3") == null) + " " + (UWGameProfiles.ByModId(null) == null), "True True");
            // The trap variant's entry points (phase B step 7, 2026-11-28): the move triggers 0x1A0 to 0x1BF, the door's modes, the
            // resting thing's plates.
            foreach (IUWGameProfile lOGame in UWGameProfiles.All)
            {
                System.Text.StringBuilder lOMove = new System.Text.StringBuilder();

                for (int liId = 0x1A0; liId < 0x1C0; liId++)
                    if (lOGame.Traps.IsMoveTrigger(liId))
                        lOMove.Append(liId.ToString("X")).Append(' ');

                Check.Str("profile: the trap entry points of " + lOGame.Game, lOMove + "| " + lOGame.Traps.DoorTriggerMode(true) + " "
                    + lOGame.Traps.DoorTriggerMode(false) + " " + lOGame.Traps.RestingThingPlateMode, lOGame == lOUw1 ? "1A0 | -1 -1 -1" : "1A0 1AD 1AE 1AF 1B0 1BD 1BE 1BF | 8 9 6");
            }

            // The text and sound variants (phase B step 5, 2026-11-28): the numbers the shared classes held for the second game.
            foreach (IUWGameProfile lOGame in UWGameProfiles.All)
            {
                IUWTextVariant lITexts = lOGame.Texts;

                Check.Str("profile: the sentence numbers of " + lOGame.Game, lITexts.GeneralMessage(UWStringIds.CannotBarterContainerMessage) + " "
                    + lITexts.GeneralMessage(UWStringIds.RunesOnlyMessage) + " " + lITexts.GeneralMessage(UWStringIds.DoesNotFitMessage) + " "
                    + lITexts.GeneralMessage(UWStringIds.NoPlaceToPutMessage) + " " + lITexts.GeneralMessage(UWStringIds.NoEffectMessage) + " | "
                    + lITexts.CannotRepairMessage + " " + lITexts.RepairEstimatePrefix + " " + lITexts.RepairEstimateInfix + " " + lITexts.RepairEstimateSuffix + " "
                    + lITexts.FirstRepairDifficultyWord + " " + lITexts.TheftMessageBase + " " + lITexts.LevelUpMessage + " " + lITexts.FirstTasteMessage + " "
                    + lITexts.ShrineAdvancedGreatlyMessage + " " + lITexts.ShrineAdvancedMessage + " | sound " + lOGame.Sound.PlayedEffect(UWSoundsDat.AliasOfFirst) + " "
                    + lOGame.Sound.PlayedEffect(UWSoundsDat.AliasOfSecond) + " " + lOGame.Sound.PlayedEffect(7),
                    lOGame == lOUw1 ? "187 248 249 259 133 | 143 217 218 219 220 226 148 173 29 30 | sound 90 91 7"
                    : "202 263 264 275 -1 | 157 232 233 234 235 241 162 188 -1 -1 | sound 1 2 7");
            }

            // The second game's compression: three literals, then the ring's 4078 for three ("abcabc");
            // a reference into the spaces the ring starts with; a stream cut short stops where it ends.
            byte[] lyStream = { 0x07, (byte)'a', (byte)'b', (byte)'c', 0xEE, 0xF0, 0x00, 0x00 };

            Check.Str("lzss: literals and a reference back", System.Text.Encoding.ASCII.GetString(UWLzss.Decode(lyStream, 0, 6, 6)), "abcabc");
            Check.Str("lzss: a reference into the starting spaces, then a cut stream", "[" + System.Text.Encoding.ASCII.GetString(UWLzss.Decode(new byte[] { 0x00, 0x00, 0x01, 0x05 }, 0, 4, 4)) + "]",
                "[" + new string(' ', 4) + "]");
            Check.Str("profile: the game folder is the profile's", UWGameFolder.Under("root", lOUw1), Path.Combine("root", UWGameFolder.Uw1));
            Check.Bool("profile: one instance per game, both listed, the first first", UWGameProfiles.Of(UWGame.Uw1) == lOUw1 && UWGameProfiles.Of(UWGame.Uw2) == lOUw2
                && UWGameProfiles.All.Length == 2 && UWGameProfiles.All[0] == lOUw1 && UWGameProfiles.All[1] == lOUw2, true);
            Check.Str("profile: a session without data plays the game it names; null data or no game is refused",
                (new UWGameSession(lOUw1, 1).Game == lOUw1) + " " + (new UWGameSession(lOUw2, 1).Game == lOUw2) + " "
                + fRefused(() => new UWGameSession((UWGameData)null, 1)) + " " + fRefused(() => new UWGameSession((IUWGameProfile)null, 1)),
                "True True True True");

            if (pOContext.HasData)
            {
                Check.Bool("profile: the game data carries the first game's profile", pOContext.Data.GameData.Profile == lOUw1, true);
                Check.Bool("profile: ... and a session on it plays that game", new UWGameSession(pOContext.Data.GameData, 1).Game == lOUw1, true);
            }

            if (!string.IsNullOrEmpty(pOContext.ImagePath) && File.Exists(pOContext.ImagePath))
            {
                Check.Bool("profile: the image has the profile's folder (a file of its DATA read through it)", UWGogInstall.ReadDataFile(pOContext.ImagePath, lOUw1, "PALS.DAT") != null, true);
                fCheckBothGamesInImage(pOContext.ImagePath);
            }

            // Phase 0 step 2: the session's rule set is its game's; the rules ask the game's variants.
            Check.Bool("profile: a session's rule set is its game's original (a new one per session)",
                new UWGameSession(UWGameProfiles.Uw1, 1).Rules != new UWGameSession(UWGameProfiles.Uw1, 1).Rules, true);

            if (pOContext.HasData)
                fCheckMagicVariantAsked(pOContext);
        }

        /// <summary>Whether making pFMake throws ArgumentNullException (a refused null).</summary>
        private static bool fRefused(System.Func<object> pFMake)
        {
            try
            {
                pFMake();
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
        private static void fCheckBothGamesInImage(string psImage)
        {
            Check.Str("install: the image holds both games (first, second, another build of the second)",
                UWGogInstall.HasGame(psImage, UWGameProfiles.Uw1) + " " + UWGogInstall.HasGame(psImage, UWGameProfiles.Uw2) + " "
                + UWGogInstall.HasGame(psImage, new OtherBuildProfile()), "True True False");
            Check.Bool("install: the second game's DATA read straight from the image (LEV.ARK, T64.TR)",
                UWGogInstall.ReadDataFile(psImage, UWGameProfiles.Uw2, "LEV.ARK") != null && UWGogInstall.ReadDataFile(psImage, UWGameProfiles.Uw2, "T64.TR") != null
                && UWGogInstall.ReadDataFile(psImage, UWGameProfiles.Uw1, "T64.TR") == null, true);

            string lsCacheRoot = Path.Combine(Path.GetTempPath(), "UnderworldRevisited");
            string lsData = UWGogInstall.EnsureExtracted(psImage, lsCacheRoot, UWGameProfiles.Uw2, out string lsError);
            string lsGameFolder = lsData == null ? null : Path.GetDirectoryName(lsData);

            Check.Str("install: the second game extracts into its own cache folder", lsData == null ? "failed: " + lsError
                : Path.GetFileName(lsGameFolder) + "/" + Path.GetFileName(lsData), "UW2/DATA");

            if (lsData != null)
            {
                string lsExe = Path.Combine(lsGameFolder, UWGameProfiles.Uw2.Executable);

                Check.Bool("install: ... with LEV.ARK, CRIT, CUTS and SOUND, and UW2.EXE the supported build (not the first game's)",
                    File.Exists(Path.Combine(lsData, "LEV.ARK")) && Directory.Exists(Path.Combine(lsGameFolder, "CRIT"))
                    && Directory.Exists(Path.Combine(lsGameFolder, "CUTS")) && Directory.Exists(Path.Combine(lsGameFolder, "SOUND"))
                    && UWGogInstall.IsSupportedExe(lsExe, UWGameProfiles.Uw2) && !UWGogInstall.IsSupportedExe(lsExe, UWGameProfiles.Uw1), true);

                fCheckSecondGameScreens(lsData);

                // A NEW EXTRACTION KEEPS A SAVE (2026-12-06): up to 0.31.1 the second game without an installation of its
                // own saved into this folder, and the next extraction deleted it with the folder. A slot written in,
                // the marker changed as another image would, extracted again.
                string lsMarker = Path.Combine(lsGameFolder, UWGogInstall.MarkerFileName);
                string lsMarkerText = File.ReadAllText(lsMarker);

                fWriteSlot(lsGameFolder, "SAVE3", new System.DateTime(2026, 12, 6));
                File.WriteAllText(lsMarker, lsMarkerText + "|another image");

                // THE SHARE DONE (2026-12-06, the busy line): reported from 0 of the whole to the whole, never backwards.
                long llFirst = -1L, llLast = -1L, llTotal = -1L;
                int liReports = 0;
                bool lbForward = true;

                string lsAgain = UWGogInstall.EnsureExtracted(psImage, lsCacheRoot, UWGameProfiles.Uw2, out lsError, (plDone, plTotal) =>
                {
                    if (liReports++ == 0)
                        llFirst = plDone;

                    lbForward &= plDone >= llLast && (llTotal < 0L || plTotal == llTotal);
                    llLast = plDone;
                    llTotal = plTotal;
                });
                bool lbKept = File.Exists(Path.Combine(lsGameFolder, "SAVE3", UWGogInstall.SlotMarkerFile));

                Check.Str("install: a new extraction keeps a save left in the cache folder, and writes the marker again",
                    (lsAgain == null ? "failed: " + lsError : "extracted") + " " + (lbKept ? "kept" : "lost") + " "
                    + (File.ReadAllText(lsMarker) == lsMarkerText ? "marker" : "other marker"), "extracted kept marker");
                Check.Str("install: ... its share reported from nothing to the whole, forward only, the whole above 1 MB",
                    llFirst + " " + (llLast == llTotal) + " " + lbForward + " " + (llTotal > 1000000L) + " " + (liReports > 10), "0 True True True True");

                // A cache in place reports nothing.
                int liAgain = 0;

                UWGogInstall.EnsureExtracted(psImage, lsCacheRoot, UWGameProfiles.Uw2, out lsError, (plDone, plTotal) => liAgain++);
                Check.Int("install: ... and an extraction already in place reports no share", liAgain, 0);

                if (Directory.Exists(Path.Combine(lsGameFolder, "SAVE3")))
                    Directory.Delete(Path.Combine(lsGameFolder, "SAVE3"), true);
            }

            // Where this machine's saves are found (machine-specific, so reported, not pinned).
            foreach (IUWGameProfile lOGame in UWGameProfiles.All)
                Check.Pass("install: the " + lOGame.Game + " saves for this image", UWGogInstall.GetSavegameFolder(psImage, lOGame) ?? "none");

            fCheckSaveFolderRule();
            fCheckSavesOutOfCache();
            fCheckSteamInstall();
            fCheckGameDocuments();
            fCheckValuableRoll();
            fCheckPlayerUw2();
            fCheckDeathUw2();
            fCheckFoodUw2();
            fCheckSleepUw2();
            fCheckMagicPartAUw2();
            fCheckStatusUw2();
            fCheckCritterUw2();
            fCheckCombatUw2();
        }

        /// <summary>The second game's combat steps (uw2 COMBAT.C, DAMAGE.C).</summary>
        private static void fCheckCombatUw2()
        {
            IUWCombatVariant lICombat = UWGameProfiles.Uw2.Combat;
            string lsGot = string.Empty;

            foreach (int liMinor in new[] { 0, 3, 4, 7, 8 })
            {
                lICombat.WeaponEnchantment(0xC, liMinor, out int liAccuracy, out int liDamage);
                lsGot += liAccuracy + "/" + liDamage + " ";
            }

            Check.Str("uw2 combat: a weapon's enchantment, attack score / damage, effect 0 3 4 7 8", lsGot.Trim(), "0/1 0/7 1/0 7/0 0/0");
            Check.Str("uw2 combat: fire on cold resistance doubled, cold on fire, not on both, 200 goes to 255",
                lICombat.Unresisted(0x20, 10, 8) + " " + lICombat.Unresisted(8, 10, 0x20) + " " + lICombat.Unresisted(0x28, 10, 0x20) + " " + lICombat.Unresisted(0x20, 200, 8),
                "20 20 10 255");
            Check.Str("uw2 combat: doors take damage, the bit and the protected class spare the rest",
                lICombat.DoorsTakeDamage + " " + lICombat.ShrugsOff(true, 0) + " " + lICombat.ShrugsOff(false, UWObjectDamageRules.ImmuneQualityClass) + " " + lICombat.ShrugsOff(false, 0),
                "True True True False");

            lICombat.WeaponEnchantment(0xC, 15, out int liLastAccuracy, out int liLastDamage);
            lICombat.WeaponEnchantment(0xC, 8, out int liFirstAccuracy, out int liFirstDamage);

            Check.Str("uw2 combat: special weapons add nothing but effect 15's damage", liFirstAccuracy + "/" + liFirstDamage + " " + liLastAccuracy + "/" + liLastDamage, "0/0 0/5");
            Check.Str("uw2 combat: the special power of effect 7 8 13 15, another class, the first game",
                lICombat.SpecialWeapon(0xC, 7) + " " + lICombat.SpecialWeapon(0xC, 8) + " " + lICombat.SpecialWeapon(0xC, 13) + " " + lICombat.SpecialWeapon(0xC, 15) + " "
                + lICombat.SpecialWeapon(0xB, 9) + " " + UWGameProfiles.Uw1.Combat.SpecialWeapon(0xC, 9), "0 1 6 8 0 0");
            Check.Str("the inventory look's Lore target, first and second game", UWGameProfiles.Uw1.Inventory.LoreLookTarget + " " + UWGameProfiles.Uw2.Inventory.LoreLookTarget, "10 8");
            Check.Str("uw2 combat: a power fires on a critical, power 6 on every hit, none without one",
                UWCombatVariantUw2.PowerFires(1, true) + " " + UWCombatVariantUw2.PowerFires(1, false) + " " + UWCombatVariantUw2.PowerFires(6, false) + " " + UWCombatVariantUw2.PowerFires(0, true),
                "True False True False");
            Check.Str("uw2 combat: the kind of a dagger, a cudgel, a jewelled dagger, a sword, the fist, a bow",
                lICombat.PlayerWeaponKind(3) + " " + lICombat.PlayerWeaponKind(7) + " " + lICombat.PlayerWeaponKind(0xA) + " " + lICombat.PlayerWeaponKind(0) + " "
                + lICombat.PlayerWeaponKind(UWCombat.FistObjectId) + " " + lICombat.PlayerWeaponKind(0x19), "2 1 2 2 0 0");
            Check.Str("uw2 combat: the hit's sound of fist, blunt, sharp", lICombat.MeleeHitSound(0) + " " + lICombat.MeleeHitSound(1) + " " + lICombat.MeleeHitSound(2), "4 4 27");
            Check.Str("uw2 combat: the wall's sound of fist, blunt, sharp", lICombat.WallSound(0) + " " + lICombat.WallSound(1) + " " + lICombat.WallSound(2), "8 7 7");
            Check.Str("uw2 combat: blocked on metal: fist, blunt, sharp; sharp on leather",
                lICombat.BlockedSound(0, true) + " " + lICombat.BlockedSound(1, true) + " " + lICombat.BlockedSound(2, true) + " " + lICombat.BlockedSound(2, false), "8 7 7 8");
            Check.Str("uw2 combat: debris of a chair by class, a dagger, fire on a dagger, a stone", lICombat.DebrisOf(0x150, 4, null) + " " + lICombat.DebrisOf(3, 4, null) + " "
                + lICombat.DebrisOf(3, 8, null) + " " + lICombat.DebrisOf(0xA0, 4, null), "220 199 214 214");
            IUWObjectVariant lIObjects = UWGameProfiles.Uw2.Objects;

            Check.Str("uw2 objects: a light is used up at 1, burns out at 1, and its two messages",
                lIObjects.LightUsedUp(2) + " " + lIObjects.LightUsedUp(1) + " " + lIObjects.BurntOutQuality + " " + lIObjects.LightUsedUpString + " " + lIObjects.HandsFullString,
                "False True 1 139 262");
            Check.Str("objects: the storage crystal never stacks in the second game (AddTogether INVPANEL.C:705), the first game's 0xA1 (gold) does",
                lIObjects.NeverStacks(0xA1) + " " + lIObjects.NeverStacks(0xA0) + " " + UWGameProfiles.Uw1.Objects.NeverStacks(0xA1), "True False False");
            IUWMagicVariant lIMagic = UWGameProfiles.Uw2.Magic;

            Check.Str("uw2 magic: the table, eight to a circle, In Lor as spell 5, the strings",
                lIMagic.Spells.Count + " " + lIMagic.SpellsPerCircle + " " + lIMagic.Spells[5].RuneSequence + "/" + lIMagic.Spells[5].MajorClass + "/" + lIMagic.Spells[5].MinorClass
                + " " + lIMagic.FailStringBase + " " + lIMagic.HealedString, "69 8 8568/0/131 226 293");
            Check.Str("uw2 magic: a missile and a target spell pay when released, others at once",
                lIMagic.PaysOnRelease(lIMagic.Spells[33]) + " " + lIMagic.PaysOnRelease(lIMagic.Spells[6]), "True False");
            Check.Str("uw2 objects: a burnt-out light has no condition, other things keep theirs",
                lIObjects.LookQuality(0x91, 1) + " " + lIObjects.LookQuality(0x95, 1) + " " + lIObjects.LookQuality(0x91, 2) + " " + lIObjects.LookQuality(0x10, 1),
                "0 0 2 1");
            Check.Str("uw2 objects: the look's strings: owners, nothing, spike, bones",
                lIObjects.LastOwnerRace + " " + lIObjects.NothingToSeeString + " " + lIObjects.DoorSpikedString + " " + lIObjects.BonesLeadString, "30 169 146 27");
            Check.Str("uw2 objects: a blackrock gem is cool, warm with an owner, others have no word",
                lIObjects.NameWordString(new UWObject(0x118)) + " " + lIObjects.NameWordString(new UWObject(0x11F) { Owner = 3 }) + " " + lIObjects.NameWordString(new UWObject(0x91)),
                "357 358 -1");
            Check.Str("uw2 combat: the launch sounds of a throw, a bow, a sling and the jeweled bow",
                lICombat.ThrowSound + " " + lICombat.ShotSound(0x19) + " " + lICombat.ShotSound(0x18) + " " + lICombat.ShotSound(0x1F), "28 10 10 28");
            Check.Str("uw2 combat: only a bow or crossbow that flew twangs",
                lICombat.Twangs(0x19, true) + " " + lICombat.Twangs(0x1A, true) + " " + lICombat.Twangs(0x18, true) + " " + lICombat.Twangs(0x19, false) + " " + lICombat.Twangs(0x1F, true),
                "True True False False False");
            Check.Str("uw2 combat: no room to fire, and no second sound on a missile's hit",
                lICombat.NoRoomSound + " " + lICombat.NoRoomToFireString + " " + lICombat.MissileDamageSounds, "45 271 False");
            Check.Str("uw1/uw2 a spell missile's launch sound: magic arrow, acid (missile_fire's 0xA; spell_fire's 0x28 and 0xA)",
                UWGameProfiles.Uw1.Combat.SpellMissileLaunchSound(0x17) + " " + UWGameProfiles.Uw1.Combat.SpellMissileLaunchSound(0x16) + " "
                + lICombat.SpellMissileLaunchSound(0x17) + " " + lICombat.SpellMissileLaunchSound(0x16), "10 10 40 10");
            Check.Str("uw1/uw2 animations ending in one step (toast_animobj moves the last into the gap, the loop skips it)",
                fEndInOneStep(1) + " " + fEndInOneStep(2) + " " + fEndInOneStep(3) + " " + fEndInOneStep(4), "0| 0|1 01|2 01|32");
            Check.Str("uw1/uw2 a missile launch's added volume: uw1 none; uw2 arrow, magic arrow, acid, snowball, throw (MISSILE.C)",
                UWGameProfiles.Uw1.Combat.MissileLaunchVolume(UWSoundEffectId.Miss, 0x10) + " "
                + lICombat.MissileLaunchVolume(UWSoundEffectId.Miss, 0x10) + " " + lICombat.MissileLaunchVolume(0x28, 0x17) + " "
                + lICombat.MissileLaunchVolume(UWSoundEffectId.Miss, 0x16) + " " + lICombat.MissileLaunchVolume(UWSoundEffectId.Miss, 0x1C) + " "
                + lICombat.MissileLaunchVolume(0x1C, 0x20), "0 20 20 0 0 0");
            Check.Str("uw1/uw2 the sound of a blow on anything but the player: uw1 always 4; uw2 by the player's last swing - fist, blunt, edged, launcher, none (do_damage)",
                UWGameProfiles.Uw1.Combat.OtherHitSound(UWCombatVariantUw2.SharpWeapon) + " " + lICombat.OtherHitSound(UWCombatVariantUw2.FistWeapon) + " "
                + lICombat.OtherHitSound(UWCombatVariantUw2.BluntWeapon) + " " + lICombat.OtherHitSound(UWCombatVariantUw2.SharpWeapon) + " "
                + lICombat.OtherHitSound(UWCombatVariantUw2.LauncherWeapon) + " " + lICombat.OtherHitSound(UWCombatVariantUw2.LauncherWithoutAmmunition), "4 4 4 27 4 4");
            Check.Str("uw1/uw2 the own missile's impact sound (SpawnImpactAnimo's 7; mts_doanim none)",
                UWGameProfiles.Uw1.Combat.OwnMissileImpactSound + " " + lICombat.OwnMissileImpactSound, "7 " + UWAttackResolution.NoSound);
            Check.Str("uw1/uw2 the view's flash on a creature's critical hit (0xB8; fill_FB(0x23))",
                UWGameProfiles.Uw1.Combat.CriticalFlashColour.ToString("X") + " " + lICombat.CriticalFlashColour.ToString("X"), "B8 23");
        }

        /// <summary>The second game's record holds sequences: the brain's slots go in and come back.</summary>
        private static void fCheckCritterUw2()
        {
            IUWCritterVariant lICritter = UWGameProfiles.Uw2.Critter;
            string lsGot = string.Empty;

            // A cast carries its spell slot (OBJ_CAST), a shot none: sequence 6 comes back as either (AI.C:1136, test 19.9).
            foreach (int liSlot in new[] { UWCritterBrain.AnimStanding, UWCritterBrain.AnimWalking, UWCritterBrain.AnimCombatIdle, UWCritterBrain.AnimBash,
                UWCritterBrain.AnimSpell, UWCritterBrain.AnimMissile, UWCritterBrain.AnimDying })
                lsGot += lICritter.RecordOfSlot(liSlot) + ":" + (lICritter.SlotOfRecord(lICritter.RecordOfSlot(liSlot), liSlot == UWCritterBrain.AnimSpell ? 1 : 0) == liSlot) + " ";

            Check.Str("uw2 critter: the brain's slots as the record's sequences, and back (spell with a slot, missile without)", lsGot.Trim(),
                "0:True 1:True 2:True 3:True 6:True 6:True 7:True");

            // player_grabbed's rows (UWTheftRules, phase E2 step E9a): the clearing limit, the contents, the knights.
            IUWCritterVariant lIFirst = UWGameProfiles.Uw1.Critter;

            Check.Str("uw1/uw2 theft: clearing limit, contents cleared, knights forgive",
                lIFirst.TheftClearOwnerLimit.ToString("X") + " " + lIFirst.TheftClearsContents + " " + lIFirst.KnightsForgiveTheft + " | "
                + lICritter.TheftClearOwnerLimit.ToString("X") + " " + lICritter.TheftClearsContents + " " + lICritter.KnightsForgiveTheft,
                "1B False True | 1D True False");

            // The trap effects' rows (UWTrapEffects, phase E2 step E9b): the arrow's sound, the crystal ball's blind Search, the
            // spell trap's classes on the player (0..14).
            IUWTrapVariant lITrapsFirst = UWGameProfiles.Uw1.Traps;
            IUWTrapVariant lITrapsSecond = UWGameProfiles.Uw2.Traps;
            System.Text.StringBuilder lOOnPlayer = new System.Text.StringBuilder();

            for (int liClass = 0; liClass < 15; liClass++)
                lOOnPlayer.Append(lITrapsFirst.SpellTrapCastsOnPlayer(liClass) ? '1' : '.').Append(lITrapsSecond.SpellTrapCastsOnPlayer(liClass) ? '2' : '.');

            Check.Str("uw1/uw2 trap effects: arrow sound, crystal ball's blind Search, spell classes on the player",
                lITrapsFirst.ArrowSound + " " + lITrapsFirst.CrystalBallBlindSearch + " | " + lITrapsSecond.ArrowSound + " "
                + lITrapsSecond.CrystalBallBlindSearch + " | " + lOOnPlayer, "-1 -1 | 10 45 | ........1.................12..");

            // The one entry's kinds (D50): the second game's checkTrap modes, the door's modes back to kinds.
            System.Text.StringBuilder lOModes = new System.Text.StringBuilder();

            foreach (UWTriggerKind leKind in System.Enum.GetValues(typeof(UWTriggerKind)))
                lOModes.Append(leKind).Append(':').Append(UWTrapVariantUw2.ModeOf(leKind)).Append(' ');

            Check.Str("uw2 trigger kinds: checkTrap's modes, the door's modes back", lOModes.ToString()
                + UWTrapVariantUw2.KindOfDoorMode(lITrapsSecond.DoorTriggerMode(true)) + " " + UWTrapVariantUw2.KindOfDoorMode(lITrapsSecond.DoorTriggerMode(false)),
                "Use:4 CarriedUse:4 Look:5 RevealLook:0 PickUp:2 Open:8 Close:9 Unlock:11 Move:0 Open Close");

            // print_path_to(ward, player, creature, 0): the direction only between different squares, the full stop always; mpos
            // counts a component as none when it is less than half the other, so one square east is north-east (abs(1)/2 = 0).
            System.Func<int, string> lfLine = piId => "#" + piId + " ";

            Check.Str("trap effects: the ward's line on the same square, four east, four north, one east (mpos: north-east)",
                UWTrapEffects.WardLine(lfLine, 246, new UWTilePos(10, 10), new UWTilePos(10, 10)) + "|"
                + UWTrapEffects.WardLine(lfLine, 246, new UWTilePos(10, 10), new UWTilePos(14, 10)) + "|"
                + UWTrapEffects.WardLine(lfLine, 246, new UWTilePos(10, 10), new UWTilePos(10, 14)) + "|"
                + UWTrapEffects.WardLine(lfLine, 246, new UWTilePos(10, 10), new UWTilePos(11, 10)),
                "#246 .|#246 #39 .|#246 #37 .|#246 #38 .");
        }

        /// <summary>uw2 print_info and pass_time's step, their strings as our block counts them.</summary>
        private static void fCheckStatusUw2()
        {
            Check.Str("uw2 status: hunger's words, starving and stuffed", UWStatusReportUw2.HungerWord(0) + " " + UWStatusReportUw2.HungerWord(255), "118 126");
            Check.Str("uw2 status: fatigue's words, wide awake and fatigued", UWStatusReportUw2.FatigueWord(0) + " " + UWStatusReportUw2.FatigueWord(255), "132 127");
            Check.Str("uw2 status: the new game's clock is in the third daypart", UWStatusReportUw2.DaypartWord(UWPlayerRecordUw2.NewGameClock).ToString(), "87");
            Check.Str("uw2 status: no world known, Britannia, an unknown world, a known one",
                UWStatusReportUw2.WorldWord(0, 1) + " " + UWStatusReportUw2.WorldWord(4, 1) + " " + UWStatusReportUw2.WorldWord(4, 9) + " " + UWStatusReportUw2.WorldWord(1, 9), "-1 76 75 77");
        }

        /// <summary>uw2 player_sleep: the lines of lying down (ours one above the game's), no dream of Garamon.</summary>
        private static void fCheckSleepUw2()
        {
            IUWPlayerVariant lIFirst = UWGameProfiles.Uw1.Player;
            IUWPlayerVariant lISecond = UWGameProfiles.Uw2.Player;

            Check.Str("sleep: uw1 lies down with one line", lIFirst.CampLine(0) + " " + lIFirst.CampLine(1) + " " + lIFirst.CampLine(2), "16 16 16");
            Check.Str("sleep: uw2 ground, bedroll, bed", lISecond.CampLine(0) + " " + lISecond.CampLine(1) + " " + lISecond.CampLine(2), "16 23 24");
            Check.Str("sleep: Garamon dreams in uw1 only", lIFirst.HasGaramonDreams + " " + lISecond.HasGaramonDreams, "True False");
            Check.Bool("sleep: uw2 may lie down on the Void's level", lISecond.MaySleepAt(UWGameProfiles.Uw2.CreateOriginalRules(), 65), true);
        }

        /// <summary>UW2 phase 4 magic stage 2 part A: the Academy's mana, Map Area, Portal, the Void's tremor, what is built.</summary>
        private static void fCheckMagicPartAUw2()
        {
            IUWPlayerVariant lIFirst = UWGameProfiles.Uw1.Player;
            IUWPlayerVariant lISecond = UWGameProfiles.Uw2.Player;

            Check.Str("uw2 mana: level 40, the Academy's 1st, 2nd, 8th at x 24 and 25, level 49; uw1 on 42",
                lISecond.MayRestoreMana(40, 0) + " " + lISecond.MayRestoreMana(41, 0) + " " + lISecond.MayRestoreMana(42, 30) + " " + lISecond.MayRestoreMana(48, 24) + " "
                + lISecond.MayRestoreMana(48, 25) + " " + lISecond.MayRestoreMana(49, 0) + " " + lIFirst.MayRestoreMana(42, 0), "True True False False True True True");
            Check.Str("uw2 map area: the radius at Casting 0, 10, 15, 16, 30",
                UWSpecialSpellRulesUw2.MapAreaRadius(0) + " " + UWSpecialSpellRulesUw2.MapAreaRadius(10) + " " + UWSpecialSpellRulesUw2.MapAreaRadius(15) + " "
                + UWSpecialSpellRulesUw2.MapAreaRadius(16) + " " + UWSpecialSpellRulesUw2.MapAreaRadius(30), "2 4 5 5 11");
            Check.Str("uw2 portal: height 15 at fine z 0, 2 at 0, 15 at 13, 15 at 12",
                UWExtraSpellRulesUw2.PortalAllows(15, 0) + " " + UWExtraSpellRulesUw2.PortalAllows(2, 0) + " " + UWExtraSpellRulesUw2.PortalAllows(15, 13) + " " + UWExtraSpellRulesUw2.PortalAllows(15, 12), "False True True False");

            string lsVoid = string.Empty;

            for (int liSlot = 0; liSlot < 6; liSlot++)
                lsVoid += UWExtraSpellRulesUw2.VoidThing(new UWTile(0, 1u | ((uint)liSlot << 10), new ushort[64])) + " ";

            Check.Str("uw2 tremor: the Void's thing by floor slot 0 to 5", lsVoid.Trim(), "194 185 182 297 160 -1");

            IUWMagicVariant lIMagic = UWGameProfiles.Uw2.Magic;
            string lsBuilt = string.Empty;

            foreach (int liSpell in new[] { 7, 15, 46, 58, 61, 63, 67, 0, 24, 33, 4, 65, 2, 19, 10 })
                lsBuilt += lIMagic.IsBuilt(lIMagic.Spells[liSpell]) ? "1" : "0";

            Check.Str("uw2 magic built: Locate, Dispel Hunger, Map Area, Freeze Time, Roaming Sight (part D3), Armageddon, Mana Boost; Create Food (part E1), Frost (part B), Fireball, Detect Trap (part D2), Acid; Magic Arrow, Lightning (part C1), Deadly Seeker (C2)",
                lsBuilt, "111111111111111");

            Check.Str("uw2 missiles: the projectile of class 5's minors 1 to 6 (release_missile's items plus 0x10), 7 none",
                string.Join(" ", lIMagic.GetProjectileId(1), lIMagic.GetProjectileId(2), lIMagic.GetProjectileId(3), lIMagic.GetProjectileId(4),
                    lIMagic.GetProjectileId(5), lIMagic.GetProjectileId(6), lIMagic.GetProjectileId(7)), "23 21 20 22 27 28 -1");
            Check.Str("uw1 missiles: the first game's four", string.Join(" ", UWGameProfiles.Uw1.Magic.GetProjectileId(1),
                UWGameProfiles.Uw1.Magic.GetProjectileId(4), UWGameProfiles.Uw1.Magic.GetProjectileId(5)), "23 22 -1");
            fExpectBool("uw2 missiles: the other fireball 0x1D explodes like the first (mts_doanim), 10d6 fire",
                UWObjectDamageRules.TryGetBlast(0x1D, out int liFireDice, out int liFireSides, out int _) && liFireDice == 10 && liFireSides == 6
                && UWRunicMagic.GetProjectileImpactId(0x1D) == UWRunicMagic.GetProjectileImpactId(0x14), true);

            // Stage 2 part B: area_spells[] (SPELLS.C:729) - count, how far ahead, radius - and every class 6 spell built.
            string lsAreaTable = string.Empty;

            for (int liMinor = 1; liMinor <= 7; liMinor++)
            {
                UWAreaSpellRulesUw2.TryGetEntry(liMinor, out UWAreaSpellRulesUw2.Entry lOEntry);
                lsAreaTable += lOEntry.Count + "/" + lOEntry.Ahead + "/" + lOEntry.Radius + " ";
            }

            Check.Str("uw2 area spells: count/ahead/radius of Reveal, Sheet Lightning, Confusion, Flame Wind, Repel Undead, Shockwave, Frost",
                lsAreaTable.Trim(), "100/1/2 6/4/2 12/4/2 10/4/2 50/4/2 50/0/1 5/3/1");

            string lsArea = string.Empty;

            foreach (UWRunicMagic.Spell lOSpell in lIMagic.Spells)
            {
                if (lOSpell.MajorClass == UWAreaSpellRulesUw2.MajorClass)
                    lsArea += lIMagic.IsBuilt(lOSpell) ? "1" : "0";
            }

            Check.Str("uw2 area spells: every class 6 spell of the table built", lsArea, new string('1', lsArea.Length));

            UWTile[] lOTiles = new UWTile[0x1000];

            for (int liAt = 0; liAt < lOTiles.Length; liAt++)
                lOTiles[liAt] = new UWTile(liAt, 1u, new ushort[64]);

            UWLevel lOLevel = new UWLevel(9) { TileData = lOTiles };

            lOLevel.EnsureAutomap();
            UWSpecialSpellRulesUw2.MapCircle(lOLevel, null, 10, 10, 2);
            int liMiddle = fCountMapped(lOLevel);

            lOLevel = new UWLevel(9) { TileData = lOTiles };
            lOLevel.EnsureAutomap();
            UWSpecialSpellRulesUw2.MapCircle(lOLevel, null, 1, 1, 2);

            Check.Str("uw2 map area: radius 2 in the middle, and at the corner as automap_area clips it, the byte of an open tile",
                liMiddle + " " + fCountMapped(lOLevel) + " " + lOLevel.AutomapTiles[new UWTilePos(2, 2).Index] + " " + lOLevel.AutomapTiles[new UWTilePos(3, 2).Index], "13 6 1 0");
        }

        private static int fCountMapped(UWLevel pOLevel)
        {
            int liCount = 0;

            foreach (byte lyAt in pOLevel.AutomapTiles)
            {
                if (lyAt != 0)
                    liCount++;
            }

            return liCount;
        }

        /// <summary>uw2 UseFood: what is eaten and what it leaves.</summary>
        private static void fCheckFoodUw2()
        {
            Check.Str("uw2 food: eaten on use: meat, plant, dream plant, candle, sword",
                UWFoodUw2.IsEatenOnUse(0xB0) + " " + UWFoodUw2.IsEatenOnUse(0xCE) + " " + UWFoodUw2.IsEatenOnUse(0x114) + " " + UWFoodUw2.IsEatenOnUse(0x92) + " " + UWFoodUw2.IsEatenOnUse(4),
                "True True True False False");
            Check.Bool("uw2 food: the candle only from the head", UWFoodUw2.IsEatenFromHead(0x92), true);
            Check.Str("uw2 food: leftovers of a piece of meat, a stick's meat, a honeycomb, ale, an apple",
                UWFoodUw2.LeftoverOf(0xB0) + " " + UWFoodUw2.LeftoverOf(0xBE) + " " + UWFoodUw2.LeftoverOf(0xBA) + " " + UWFoodUw2.LeftoverOf(0xBB) + " " + UWFoodUw2.LeftoverOf(0xB2),
                "197 318 210 317 0");

            UWRules lORules = UWGameProfiles.Uw2.CreateOriginalRules();

            Check.Str("uw2 rules: a meal's sixths, an interrupted night's fatigue",
                lORules.Vitals.Meal.BlocksPerPoint + " " + lORules.Sleep.Relief.InterruptedFatigue, "6 24");
        }

        /// <summary>uw2 player_is_dead: the ninth, Britannia against the worlds below, and do_gem's place.</summary>
        private static void fCheckDeathUw2()
        {
            Check.Str("uw2 death: Britannia's last level, the next, a ninth of 1000",
                UWDeathRulesUw2.Decide(8) + " " + UWDeathRulesUw2.Decide(9) + " " + UWDeathRulesUw2.ExperienceLoss(1000), "Final Gem 111");

            UWTilePos lOGem = UWAreaSpellRules.MoveAlong(new UWTilePos(UWDeathRulesUw2.GemTileX, UWDeathRulesUw2.GemTileY), 0x40, UWDeathRulesUw2.GemDistance);

            Check.Str("uw2 death: move_along at heading 0x40, the cosine's whole way, a gain of one", lOGem.X + " " + lOGem.Y, "36 40");

            bool lbNear = true;

            for (int liHeading = 0; liHeading < 256; liHeading++)
            {
                UWTilePos lOAt = UWAreaSpellRules.MoveAlong(new UWTilePos(UWDeathRulesUw2.GemTileX, UWDeathRulesUw2.GemTileY), liHeading, UWDeathRulesUw2.GemDistance);

                lbNear &= System.Math.Abs(lOAt.X - UWDeathRulesUw2.GemTileX) <= 8 && System.Math.Abs(lOAt.Y - UWDeathRulesUw2.GemTileY) <= 8;
            }

            Check.Bool("uw2 death: every heading stays within eight tiles", lbNear, true);
        }

        /// <summary>The second game's player steps (uw2 SKILLCHK.C, PLAYTIME.C): the gate, the halving by world,
        /// the long cycle and the skill point.</summary>
        private static void fCheckPlayerUw2()
        {
            IUWPlayerVariant lIPlayer = UWGameProfiles.Uw2.Player;
            UWRules lORules = UWGameProfiles.Uw2.CreateOriginalRules();

            Check.Str("uw2 player: the level's line, no orb's lair", lIPlayer.LevelUpString + " " + lIPlayer.HasOrbLair, "162 False");
            Check.Str("uw2 player: a mapped tile counts by the world (first of the world, last, next)",
                lIPlayer.ExplorationWeight(1) + " " + lIPlayer.ExplorationWeight(7) + " " + lIPlayer.ExplorationWeight(8), "1 1 2");
            Check.Str("uw2 player: the long cycle, the skill point, the gate below the cap, above it and past the ceiling",
                lIPlayer.LongCycleTicks + " " + lORules.Experience.PerSkillPoint + " " + lIPlayer.ExperienceGate(lORules.Experience, 1000, 10)
                + " " + lIPlayer.ExperienceGate(lORules.Experience, lORules.Experience.AwardCap + 1, 10) + " " + lIPlayer.ExperienceGate(lORules.Experience, UWPlayerVariantUw2.ExperienceCeiling, 1),
                "30 1500 Count CountWithoutLevels Ignore");
            // The cap on the total after the gain (SKILLCHK.C:91): landing on 96000 counts levels, crossing it not.
            Check.Str("uw2 player: the gate landing on the cap and crossing it",
                lIPlayer.ExperienceGate(lORules.Experience, lORules.Experience.AwardCap - 10, 10) + " "
                + lIPlayer.ExperienceGate(lORules.Experience, lORules.Experience.AwardCap - 10, 11),
                "Count CountWithoutLevels");

            bool lbHalved = true;
            bool lbTwice = true;

            for (int liRoll = 0; liRoll < 200; liRoll++)
            {
                int liGain = lIPlayer.ExperienceGain(11, 1, 1);
                int liEarly = lIPlayer.ExperienceGain(10, 1, 5);

                lbHalved &= liGain == 5 || liGain == 6;
                lbTwice &= liEarly == 3;
            }

            Check.Str("uw2 player: a gain halved at random, and again plus one in a world too early for the level",
                lbHalved + " " + lbTwice, "True True");
        }

        /// <summary>The second game's valuable (TREASURE.C:103-107): the same range in every world, the last
        /// six types at most, never type 1, and the first world mostly the coin.</summary>
        private static void fCheckValuableRoll()
        {
            IUWObjectVariant lIObjects = UWGameProfiles.Uw2.Objects;
            bool lbInRange = true;

            foreach (int liLevel in new[] { 1, 8, 9, 57, 65, 80 })
            {
                for (int liRoll = 0; liRoll < 2000; liRoll++)
                {
                    int liType = lIObjects.RollValuableType(liLevel);

                    lbInRange &= liType >= 0 && liType <= 6 && liType != 1;
                }
            }

            Check.Bool("loot: the second game's valuable stays 0 or 2 to 6 on every level", lbInRange, true);
        }

        /// <summary>
        /// The save folder rule on made-up installations (2026-10-29): an older one keeps its saves in
        /// UNDEROMn; GOG's current installers in cloud_saves/UNDEROMn, which DOSBox lays over drive C:
        /// (it need not exist yet); an installation serves only the game whose UNDEROMn it has; the second
        /// game's saves are also found in its own product's installation beside the first's.
        /// </summary>
        /// <summary>
        /// THE STEAM RELEASE (2026-11-05) on a made-up library: the image as game.bin, found from the folder and its
        /// UNDEROM1; each game in its own folder ("Ultima Underworld I", "II") with its own UNDEROMn and no
        /// cloud_saves; the first game's saves found from the second's image beside it; libraryfolders.vdf read,
        /// the old numbered form as well, an app's size not taken for a path.
        /// </summary>
        private static void fCheckSteamInstall()
        {
            string lsRoot = Path.Combine(Path.GetTempPath(), "UWCheckSteam_" + System.Guid.NewGuid().ToString("N"));
            string lsFirst = UWGogInstall.SteamGameFolder(lsRoot, UWGameProfiles.Uw1);
            string lsSecond = UWGogInstall.SteamGameFolder(lsRoot, UWGameProfiles.Uw2);
            IUWGameProfile lOUw1 = UWGameProfiles.Uw1;
            IUWGameProfile lOUw2 = UWGameProfiles.Uw2;

            try
            {
                Directory.CreateDirectory(Path.Combine(lsFirst, lOUw1.SaveFolder, "SAVE1"));
                Directory.CreateDirectory(Path.Combine(lsSecond, lOUw2.SaveFolder));
                File.WriteAllBytes(Path.Combine(lsFirst, UWGogInstall.SteamImageFileName), new byte[0]);
                File.WriteAllBytes(Path.Combine(lsSecond, UWGogInstall.SteamImageFileName), new byte[0]);
                File.WriteAllLines(Path.Combine(lsFirst, "dosboxULTIMA1_single.conf"), new[] { "[autoexec]", "mount C \"..\"", "#mount C \"..\\cloud_saves\" -t overlay" });

                string lsImage = UWGogInstall.FindImage(lsFirst);
                string lsSecondImage = UWGogInstall.FindImage(Path.Combine(lsSecond, lOUw2.SaveFolder));

                Check.Str("steam: game.bin found from the folder and from its UNDEROM2; the dialog takes it",
                    fRelative(lsRoot, lsImage) + " " + fRelative(lsRoot, lsSecondImage) + " " + UWGameFolderBrowser.HasImage(lsFirst),
                    "steamapps/common/Ultima Underworld I/game.bin steamapps/common/Ultima Underworld II/game.bin True");
                Check.Str("steam: each game's saves in its own UNDEROMn, without cloud_saves; the first's from the second's image",
                    fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw1)) + " " + fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsSecondImage, lOUw2)) + " "
                    + fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsSecondImage, lOUw1)),
                    "steamapps/common/Ultima Underworld I/UNDEROM1 steamapps/common/Ultima Underworld II/UNDEROM2 steamapps/common/Ultima Underworld I/UNDEROM1");

                string lsVdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t\t\"apps\"\n\t\t{\n\t\t\t\"228980\"\t\t\"1234\"\n\t\t}\n\t}\n"
                    + "\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\SteamLibrary\"\n\t}\n}\n";
                string lsOld = "\"LibraryFolders\"\n{\n\t\"TimeNextStatsReport\"\t\t\"1\"\n\t\"1\"\t\t\"E:\\\\Games\\\\Steam\"\n}\n";

                Check.Str("steam: libraryfolders.vdf's paths, escapes made single; the old numbered form",
                    string.Join("|", UWGogInstall.ParseLibraryFolders(lsVdf)) + " " + string.Join("|", UWGogInstall.ParseLibraryFolders(lsOld)),
                    @"C:\Program Files (x86)\Steam|D:\SteamLibrary E:\Games\Steam");

                string[] lsCandidates = UWGogInstall.GetCandidateFolders(false);
                int liGogFirst = System.Array.IndexOf(lsCandidates, @"D:\Ultima Underworld");
                int liGogSecond = System.Array.IndexOf(lsCandidates, @"D:\Ultima Underworld 2");
                int liSteamFirst = System.Array.FindIndex(lsCandidates, lsAt => lsAt.EndsWith(@"steamapps\common\Ultima Underworld I"));
                int liSteamSecond = System.Array.FindIndex(lsCandidates, lsAt => lsAt.EndsWith(@"steamapps\common\Ultima Underworld II"));

                Check.Bool("steam: the libraries' folders searched, GOG's first game, Steam's, GOG's second, Steam's",
                    liGogFirst >= 0 && liSteamFirst > liGogFirst && liGogSecond > liSteamFirst && liSteamSecond > liGogSecond, true);

                // ONE GAME'S FOLDERS (issue 49, second follow-up, 2026-12-05): the Game window's search and the save folder's
                // last resort look in the running game's folders only, in the full list's order.
                string[] lsFirstOnly = UWGogInstall.GetCandidateFolders(false, lOUw1);
                string[] lsSecondOnly = UWGogInstall.GetCandidateFolders(false, lOUw2);

                Check.Str("install: each game's own folders only, the other's names left out",
                    fNamed(lsFirstOnly, @"D:\Ultima Underworld") + " " + fNamed(lsFirstOnly, @"D:\Ultima Underworld 2") + " "
                    + fNamed(lsFirstOnly, @"D:\Ultima Underworld II") + " " + fEnding(lsFirstOnly, @"common\Ultima Underworld I") + " "
                    + fEnding(lsFirstOnly, @"common\Ultima Underworld II") + " | "
                    + fNamed(lsSecondOnly, @"D:\Ultima Underworld") + " " + fNamed(lsSecondOnly, @"D:\Ultima Underworld 2") + " "
                    + fNamed(lsSecondOnly, @"D:\Ultima Underworld II") + " " + fEnding(lsSecondOnly, @"common\Ultima Underworld I") + " "
                    + fEnding(lsSecondOnly, @"common\Ultima Underworld II"),
                    "True False False True False | False True True False True");
                Check.Bool("install: one game's list is the full list without the other's, in its order; every folder in one of them",
                    fIsInOrder(lsCandidates, lsFirstOnly) && fIsInOrder(lsCandidates, lsSecondOnly)
                    && System.Array.TrueForAll(lsCandidates, lsAt => fNamed(lsFirstOnly, lsAt) || fNamed(lsSecondOnly, lsAt)), true);
            }
            finally
            {
                try
                {
                    Directory.Delete(lsRoot, true);
                }
                catch (System.Exception)
                {
                }
            }
        }

        /// <summary>The help's documents (2026-11-05): kind and game by the file name, GOG's manual beside game.gog and
        /// Steam's extras, one of each kind per game, in the help's order.</summary>
        private static void fCheckGameDocuments()
        {
            string lsGot = string.Empty;

            foreach (string lsName in new[] { "Ultima_Underworld-Manual.pdf", "Ultima_Underworld_II-Manual.pdf", "Ultima_Underworld_I_Map.pdf",
                "Ultima_Underworld_II_A_Safe_Passage_Through_Britannia.pdf", "Ultima_Underworld_I_Memoirs_of_Cabirus.pdf", "Ultima_Underworld_II_Reference_Card.pdf",
                "ultima underworld 2 cluebook.PDF", "Ultima_Underworld_I_Manual.txt", "Notes.pdf" })
            {
                lsGot += UWGameDocuments.Classify(lsName, out UWGameDocuments.KindEnum leKind, out int liGame) ? leKind + "/" + liGame + " " : "- ";
            }

            Check.Str("documents: kind and game by name; a text file and a stranger's PDF are none", lsGot.Trim(),
                "Manual/1 Manual/2 Map/1 SafePassage/2 Memoirs/1 ReferenceCard/2 Cluebook/2 - -");

            string lsRoot = Path.Combine(Path.GetTempPath(), "UWCheckDocs_" + System.Guid.NewGuid().ToString("N"));

            try
            {
                string lsGog = Path.Combine(lsRoot, "Ultima Underworld");
                string lsSteam = Path.Combine(lsRoot, "Ultima Underworld I");

                Directory.CreateDirectory(lsGog);
                Directory.CreateDirectory(Path.Combine(lsSteam, UWGameDocuments.ExtrasFolder));

                foreach (string lsName in new[] { "Ultima_Underworld-Manual.pdf", "Ultima_Underworld_II-Manual.pdf" })
                    File.WriteAllBytes(Path.Combine(lsGog, lsName), new byte[0]);

                foreach (string lsName in new[] { "Ultima_Underworld_I_Cluebook.pdf", "Ultima_Underworld_I_Manual.pdf", "Ultima_Underworld_I_Map.pdf",
                    "Ultima_Underworld_I_Memoirs_of_Cabirus.pdf", "Ultima_Underworld_I_Reference_Card.pdf" })
                    File.WriteAllBytes(Path.Combine(lsSteam, UWGameDocuments.ExtrasFolder, lsName), new byte[0]);

                string fList(List<UWGameDocuments.Document> pODocuments)
                {
                    string lsList = string.Empty;

                    foreach (UWGameDocuments.Document lODocument in pODocuments)
                        lsList += lODocument.Kind + "=" + fRelative(lsRoot, lODocument.Path) + (lODocument.IsSpoiler ? "!" : string.Empty) + " ";

                    return lsList.Trim();
                }

                Check.Str("documents: the first game's from GOG and Steam, one of each, GOG's manual first",
                    fList(UWGameDocuments.Find(new[] { lsGog, lsSteam }, UWGameProfiles.Uw1)),
                    "Manual=Ultima Underworld/Ultima_Underworld-Manual.pdf ReferenceCard=Ultima Underworld I/Extras/Ultima_Underworld_I_Reference_Card.pdf "
                    + "Map=Ultima Underworld I/Extras/Ultima_Underworld_I_Map.pdf Memoirs=Ultima Underworld I/Extras/Ultima_Underworld_I_Memoirs_of_Cabirus.pdf "
                    + "Cluebook=Ultima Underworld I/Extras/Ultima_Underworld_I_Cluebook.pdf!");
                string lsGoodies = Path.Combine(lsRoot, "Gog", "Ultima_Underworld_1_2_cluebook");

                Directory.CreateDirectory(lsGoodies);
                File.WriteAllBytes(Path.Combine(lsGoodies, "Ultima Underworld - Cluebook .pdf"), new byte[0]);
                File.WriteAllBytes(Path.Combine(lsGoodies, "Ultima Underworld II - Cluebook .pdf"), new byte[0]);
                File.WriteAllBytes(Path.Combine(lsRoot, "Gog", "Ultima Underworld 2 - Quick Reference Card.pdf"), new byte[0]);
                File.WriteAllBytes(Path.Combine(lsRoot, "Gog", "Ultima Underworld - Map .pdf"), new byte[0]);

                Check.Str("documents: GOG's goodies as unpacked, the PDFs beside the image or in their ZIP's folder",
                    fList(UWGameDocuments.Find(new[] { Path.Combine(lsRoot, "Gog") }, UWGameProfiles.Uw1)) + " | " + fList(UWGameDocuments.Find(new[] { Path.Combine(lsRoot, "Gog") }, UWGameProfiles.Uw2)),
                    "Map=Gog/Ultima Underworld - Map .pdf Cluebook=Gog/Ultima_Underworld_1_2_cluebook/Ultima Underworld - Cluebook .pdf! | "
                    + "ReferenceCard=Gog/Ultima Underworld 2 - Quick Reference Card.pdf Cluebook=Gog/Ultima_Underworld_1_2_cluebook/Ultima Underworld II - Cluebook .pdf!");
                Check.Str("documents: the second game's, and Steam's alone",
                    fList(UWGameDocuments.Find(new[] { lsGog, lsSteam }, UWGameProfiles.Uw2)) + " | " + fList(UWGameDocuments.Find(new[] { lsSteam }, UWGameProfiles.Uw1).GetRange(0, 1)),
                    "Manual=Ultima Underworld/Ultima_Underworld_II-Manual.pdf | Manual=Ultima Underworld I/Extras/Ultima_Underworld_I_Manual.pdf");
            }
            finally
            {
                try
                {
                    Directory.Delete(lsRoot, true);
                }
                catch (System.Exception)
                {
                }
            }
        }

        /// <summary>A made-up slot: LEV.ARK and PLAYER.DAT of one byte, PLAYER.DAT dated pdWhen.</summary>
        private static void fWriteSlot(string psSaveFolder, string psSlot, System.DateTime pdWhen)
        {
            string lsSlot = Path.Combine(psSaveFolder, psSlot);

            Directory.CreateDirectory(lsSlot);
            File.WriteAllBytes(Path.Combine(lsSlot, UWGogInstall.SlotMarkerFile), new byte[1]);
            File.WriteAllBytes(Path.Combine(lsSlot, "PLAYER.DAT"), new byte[1]);
            File.SetLastWriteTimeUtc(Path.Combine(lsSlot, "PLAYER.DAT"), pdWhen);
        }

        /// <summary>
        /// THE SAVES OUT OF THE CACHE (2026-12-06): UWSavegameStore.MoveSaveFolders moves only save folders and overwrites
        /// nothing - a slot already in the target keeps its place, the moved one goes beside it.
        /// </summary>
        private static void fCheckSavesOutOfCache()
        {
            string lsRoot = Path.Combine(Path.GetTempPath(), "UWCheckCacheSaves_" + System.Guid.NewGuid().ToString("N"));
            string lsCache = Path.Combine(lsRoot, "GameData", "UW2");
            string lsOwn = Path.Combine(lsRoot, "UNDEROM2");

            try
            {
                Directory.CreateDirectory(Path.Combine(lsCache, "DATA"));
                fWriteSlot(lsCache, "SAVE1", new System.DateTime(2026, 12, 1));
                fWriteSlot(lsCache, "SAVE2", new System.DateTime(2026, 12, 2));
                fWriteSlot(lsOwn, "SAVE2", new System.DateTime(2026, 12, 3));
                fWriteSlot(lsOwn, "SAVE2-moved", new System.DateTime(2026, 12, 4));

                List<string> lOMoved = UWSavegameStore.MoveSaveFolders(lsCache, lsOwn);

                lOMoved.Sort(System.StringComparer.Ordinal);
                Check.Str("saves out of the cache: SAVE1 moved, SAVE2 beside the one there, DATA stays; names",
                    string.Join(", ", lOMoved) + " | " + Directory.Exists(Path.Combine(lsCache, "DATA")) + " "
                    + Directory.GetDirectories(lsCache).Length + " | "
                    + File.GetLastWriteTimeUtc(Path.Combine(lsOwn, "SAVE2", "PLAYER.DAT")).Day + " "
                    + File.GetLastWriteTimeUtc(Path.Combine(lsOwn, "SAVE2-moved2", "PLAYER.DAT")).Day + " | "
                    + UWSavegameStore.IsSaveFolderName("save4") + " " + UWSavegameStore.IsSaveFolderName("SOUND"),
                    "SAVE1, SAVE2 -> SAVE2-moved2 | True 1 | 3 2 | True False");

                Check.Str("saves out of the cache: nothing to move from a folder without saves or none at all",
                    UWSavegameStore.MoveSaveFolders(lsCache, lsOwn).Count + " " + UWSavegameStore.MoveSaveFolders(Path.Combine(lsRoot, "none"), lsOwn).Count,
                    "0 0");
            }
            finally
            {
                try
                {
                    Directory.Delete(lsRoot, true);
                }
                catch (System.Exception)
                {
                }
            }
        }

        private static void fCheckSaveFolderRule()
        {
            string lsRoot = Path.Combine(Path.GetTempPath(), "UWCheckSaves_" + System.Guid.NewGuid().ToString("N"));
            string lsFirst = Path.Combine(lsRoot, "Ultima Underworld");
            string lsSecond = Path.Combine(lsRoot, "Ultima Underworld 2");
            string lsImage = Path.Combine(lsFirst, UWGogInstall.ImageFileName);
            string lsSecondImage = Path.Combine(lsSecond, UWGogInstall.ImageFileName);
            IUWGameProfile lOUw1 = UWGameProfiles.Uw1;
            IUWGameProfile lOUw2 = UWGameProfiles.Uw2;

            try
            {
                Directory.CreateDirectory(Path.Combine(lsFirst, lOUw1.SaveFolder));
                File.WriteAllBytes(lsImage, new byte[0]);

                Check.Str("saves: an older installation keeps them in UNDEROM1; the second game has none there",
                    fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw1)) + " " + fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw2)),
                    "Ultima Underworld/UNDEROM1 none");

                Directory.CreateDirectory(Path.Combine(lsFirst, UWGogInstall.CloudSavesFolderName));

                // GOG's configuration with the overlay commented out (a DOSBox setup of the user's own,
                // 2026-10-29), then mounting it.
                string lsConf = Path.Combine(lsFirst, "dosboxULTIMA1_single.conf");

                File.WriteAllLines(lsConf, new[] { "[autoexec]", "mount C \"..\"", "#mount C \"..\\cloud_saves\" -t overlay" });

                Check.Str("saves: automatic without a save and with the overlay commented out stays in UNDEROM1",
                    fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw1)), "Ultima Underworld/UNDEROM1");

                File.WriteAllLines(lsConf, new[] { "[autoexec]", "mount C \"..\"", "mount c \"..\\cloud_saves\" -t overlay" });

                Check.Str("saves: a current installer's go to cloud_saves/UNDEROM1 (DOSBox's overlay; it need not exist yet)",
                    fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw1)), "Ultima Underworld/cloud_saves/UNDEROM1");

                // THE OVERLAY (2026-11-12, GOG Galaxy): an older local SAVE2 (LEV.ARK and PLAYER.DAT) newer than cloud_saves'
                // SAVE1 no longer pulls automatic away from the overlay, and both slots are read through it.
                string lsLocal = Path.Combine(lsFirst, lOUw1.SaveFolder);
                string lsCloud = Path.Combine(lsFirst, UWGogInstall.CloudSavesFolderName, lOUw1.SaveFolder);

                fWriteSlot(lsLocal, "SAVE2", new System.DateTime(2026, 2, 1));
                fWriteSlot(lsLocal, "SAVE1", new System.DateTime(2026, 2, 1));
                fWriteSlot(lsCloud, "SAVE1", new System.DateTime(2026, 1, 1));

                Check.Str("saves: automatic stays on the overlay without SAVE0, the switches cloud_saves and the installation; the modes by name",
                    fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw1)) + " "
                    + fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw1, UWGogInstall.SaveFolderModeEnum.CloudSaves)) + " "
                    + fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw1, UWGogInstall.SaveFolderModeEnum.Installation)) + " "
                    + UWGogInstall.ParseSaveFolderMode(string.Empty) + " " + UWGogInstall.ParseSaveFolderMode("installation"),
                    "Ultima Underworld/cloud_saves/UNDEROM1 Ultima Underworld/cloud_saves/UNDEROM1 Ultima Underworld/UNDEROM1 Automatic Installation");

                Check.Str("saves: through the overlay slot 1 from cloud_saves, 2 from UNDEROM1 beneath, 3 (empty) cloud_saves'; the installation's own",
                    fRelative(lsRoot, UWGogInstall.SlotFolderToRead(lsCloud, 1)) + " " + fRelative(lsRoot, UWGogInstall.SlotFolderToRead(lsCloud, 2)) + " "
                    + fRelative(lsRoot, UWGogInstall.SlotFolderToRead(lsCloud, 3)) + " " + fRelative(lsRoot, UWGogInstall.SlotFolderToRead(lsLocal, 1)) + " "
                    + fRelative(lsRoot, UWGogInstall.OverlayBaseOf(lsCloud)) + " " + fRelative(lsRoot, UWGogInstall.OverlayBaseOf(lsLocal)),
                    "Ultima Underworld/cloud_saves/UNDEROM1/SAVE1 Ultima Underworld/UNDEROM1/SAVE2 Ultima Underworld/cloud_saves/UNDEROM1/SAVE3 "
                    + "Ultima Underworld/UNDEROM1/SAVE1 Ultima Underworld/UNDEROM1 none");

                // A DOSBox of one's own without the overlay (the user's UW2 test install): its SAVE0 in UNDEROM1 is newer
                // than cloud_saves' - the installation's folder; the other way round cloud_saves.
                fWriteSlot(lsLocal, "SAVE0", new System.DateTime(2026, 3, 1));
                fWriteSlot(lsCloud, "SAVE0", new System.DateTime(2026, 1, 15));
                string lsOwnDosbox = fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw1));

                File.SetLastWriteTimeUtc(Path.Combine(lsCloud, "SAVE0", "PLAYER.DAT"), new System.DateTime(2026, 4, 1));
                Check.Str("saves: automatic follows the newer SAVE0, the original's working copy",
                    lsOwnDosbox + " " + fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw1)),
                    "Ultima Underworld/UNDEROM1 Ultima Underworld/cloud_saves/UNDEROM1");

                Directory.Delete(lsCloud, true);
                Directory.Delete(Path.Combine(lsLocal, "SAVE0"), true);
                Directory.Delete(Path.Combine(lsLocal, "SAVE1"), true);
                Directory.Delete(Path.Combine(lsLocal, "SAVE2"), true);
                Check.Str("saves: ... and the first game's installation holds no saves of the second (it has no UNDEROM2)",
                    fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw2)), "none");

                Directory.CreateDirectory(Path.Combine(lsSecond, lOUw2.SaveFolder));
                Directory.CreateDirectory(Path.Combine(lsSecond, UWGogInstall.CloudSavesFolderName));
                File.WriteAllBytes(lsSecondImage, new byte[0]);
                File.WriteAllLines(Path.Combine(lsSecond, "dosboxULTIMA2_single.conf"), new[] { "[autoexec]", "mount C \"..\\cloud_saves\" -t overlay" });

                Check.Str("saves: the second game's are found in its own product beside the first's, from either image",
                    fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw2)) + " " + fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsSecondImage, lOUw2)),
                    "Ultima Underworld 2/cloud_saves/UNDEROM2 Ultima Underworld 2/cloud_saves/UNDEROM2");

                Directory.CreateDirectory(Path.Combine(lsRoot, "Elsewhere", lOUw2.SaveFolder));
                File.WriteAllBytes(Path.Combine(lsRoot, "Elsewhere", UWGogInstall.ImageFileName), new byte[0]);

                Check.Str("saves: the folder chosen for the second game comes first, then the image's, then the others given",
                    fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw2, UWGogInstall.SaveFolderModeEnum.Automatic, Path.Combine(lsRoot, "Elsewhere"), null)) + " "
                    + fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsSecondImage, lOUw1, UWGogInstall.SaveFolderModeEnum.Automatic, string.Empty, null)),
                    "Elsewhere/UNDEROM2 Ultima Underworld/cloud_saves/UNDEROM1");

                Directory.Delete(lsSecond, true);
                Check.Str("saves: ... the others given are asked last",
                    fRelative(lsRoot, UWGogInstall.GetSavegameFolder(lsImage, lOUw2, UWGogInstall.SaveFolderModeEnum.Automatic, string.Empty, new[] { Path.Combine(lsRoot, "Nowhere"), Path.Combine(lsRoot, "Elsewhere") })),
                    "Elsewhere/UNDEROM2");

                string[] lsCandidates = UWGogInstall.GetCandidateFolders(false);

                Check.Bool("install: the second game's own folders are searched, after the first's",
                    System.Array.IndexOf(lsCandidates, @"D:\Ultima Underworld 2") > System.Array.IndexOf(lsCandidates, @"D:\Ultima Underworld")
                    && System.Array.IndexOf(lsCandidates, @"D:\Ultima Underworld") >= 0, true);
            }
            finally
            {
                try
                {
                    Directory.Delete(lsRoot, true);
                }
                catch (IOException)
                {
                }
            }
        }

        private static bool fNamed(string[] psList, string psFolder) => System.Array.IndexOf(psList, psFolder) >= 0;

        private static bool fEnding(string[] psList, string psEnd) => System.Array.FindIndex(psList, lsAt => lsAt.EndsWith(psEnd)) >= 0;

        /// <summary>psPart's folders all in psWhole, in its order.</summary>
        private static bool fIsInOrder(string[] psWhole, string[] psPart)
        {
            int liAt = 0;

            foreach (string lsFolder in psPart)
            {
                while (liAt < psWhole.Length && psWhole[liAt] != lsFolder)
                    liAt++;

                if (liAt >= psWhole.Length)
                    return false;

                liAt++;
            }

            return true;
        }

        /// <summary>A path below psRoot with forward slashes, "none" for null.</summary>
        private static string fRelative(string psRoot, string psPath)
        {
            return psPath == null ? "none" : Path.GetRelativePath(psRoot, psPath).Replace(Path.DirectorySeparatorChar, '/');
        }

        /// <summary>
        /// The second game's main menu screen (phase 0 step 5): BYT.ARK's 11 blocks with 3 and 10
        /// empty, block 5 a compressed full screen whose bytes are the ones an independent decoder (a
        /// scratch Python script after UE's FORMATS.md, 2026-10-28; the picture checked by eye: the
        /// title over grey stone) gave; the screen in palette 2, every pixel opaque.
        /// </summary>
        private static void fCheckSecondGameScreens(string psData)
        {
            UWArk lOArk = UWArk.Read(Path.Combine(psData, UWScreensUw2.ArchiveName), UWArk.LayoutEnum.Uw2);
            byte[] lyMenu = lOArk.ReadBlock(UWScreensUw2.MainMenuBlock);

            Check.Str("screens: BYT.ARK's blocks (count, 3 and 10 empty, the menu compressed, its length)",
                lOArk.BlockCount + " " + lOArk.ReadBlock(3).Length + " " + lOArk.ReadBlock(10).Length + " "
                + lOArk.IsCompressed(UWScreensUw2.MainMenuBlock) + " " + lyMenu.Length, "11 0 0 True 64000");
            Check.Str("screens: the main menu screen decodes to the independent decoder's bytes", fSha1(lyMenu),
                "d856857852124670470baa53f977dd2e6d96ab2a");

            UWPicture lOScreen = UWScreensUw2.MainMenu(psData);

            Check.Bool("screens: the main menu screen is 320 x 200, opaque", lOScreen != null && lOScreen.Width == 320 && lOScreen.Height == 200
                && System.Array.TrueForAll(lOScreen.Pixels, lOPixel => lOPixel.A == 255), true);
        }

        private static string fSha1(byte[] pyBytes)
        {
            using (System.Security.Cryptography.SHA1 lOSha = System.Security.Cryptography.SHA1.Create())
                return System.BitConverter.ToString(lOSha.ComputeHash(pyBytes)).Replace("-", string.Empty).ToLowerInvariant();
        }

        /// <summary>The second game with a program of another build: the image must not count as holding it.</summary>
        private sealed class OtherBuildProfile : IUWGameProfile
        {
            private readonly IUWGameProfile mOUw2 = UWGameProfiles.Uw2;

            public UWGame Game => mOUw2.Game;

            public string Title => mOUw2.Title;

            public string ImageFolder => mOUw2.ImageFolder;

            public string Executable => mOUw2.Executable;

            public long ExecutableSize => mOUw2.ExecutableSize;

            public string ExecutableSha1 => "0000000000000000000000000000000000000000";

            public string CacheFolder => mOUw2.CacheFolder;

            public string SaveFolder => mOUw2.SaveFolder;

            public string GameFolder => mOUw2.GameFolder;

            public System.Collections.Generic.IReadOnlyList<string> GogFolderNames => mOUw2.GogFolderNames;

            public string GogProductId => mOUw2.GogProductId;

            public string EaKey => mOUw2.EaKey;

            public string SteamFolderName => mOUw2.SteamFolderName;

            public string ModId => mOUw2.ModId;

            public string ModPictureFolder => mOUw2.ModPictureFolder;

            public string TextPackFolder => mOUw2.TextPackFolder;

            public int DocumentNumber => mOUw2.DocumentNumber;

            public bool AdoptsLegacyFiles => mOUw2.AdoptsLegacyFiles;
            public bool IsPlayable => mOUw2.IsPlayable;

            public UWArk.LayoutEnum ArchiveLayout => mOUw2.ArchiveLayout;

            public UWLevArkFile LevArk => mOUw2.LevArk;

            public UW3DModelLayout Models => mOUw2.Models;

            public UWRules CreateOriginalRules() => mOUw2.CreateOriginalRules();

            public IUWMagicVariant Magic => mOUw2.Magic;

            public IUWCombatVariant Combat => mOUw2.Combat;

            public IUWPlayerVariant Player => mOUw2.Player;

            public IUWCritterVariant Critter => mOUw2.Critter;

            public IUWObjectVariant Objects => mOUw2.Objects;

            public IUWTrapVariant Traps => mOUw2.Traps;

            public IUWTravelVariant Travel => mOUw2.Travel;

            public IUWTerrainVariant Terrain => mOUw2.Terrain;

            public IUWDeathVariant Death => mOUw2.Death;

            public UWEndRows End => mOUw2.End;

            public IUWMotionVariant Motion => mOUw2.Motion;

            public IUWInventoryVariant Inventory => mOUw2.Inventory;

            public IUWConversationVariant Conversation => mOUw2.Conversation;

            public IUWTextVariant Texts => mOUw2.Texts;

            public IUWSoundVariant Sound => mOUw2.Sound;

            public IUWHandVariant Hand => mOUw2.Hand;

            public IUWUseVariant Use => mOUw2.Use;

            public IUWMusicDirector CreateMusicDirector(IUWMusicOutput pIOutput, IUWMusicHost pIHost) => mOUw2.CreateMusicDirector(pIOutput, pIHost);

            public UWTrapTable TrapKinds => mOUw2.TrapKinds;

            public UWDoActionTable DoActions => mOUw2.DoActions;

            public UWConversationFunctionTable ConversationFunctions => mOUw2.ConversationFunctions;
        }

        /// <summary>The rune cast asks the game's magic variant (phase 0 step 2): a game whose variant
        /// refuses the place blocks the cast; one whose variant allows it casts, and the variant was
        /// asked; the first game's variant pays on release for projectiles only.</summary>
        private static void fCheckMagicVariantAsked(CheckContext pOContext)
        {
            UWGameSession lOBefore = UWGameSession.Current;
            TestProfile lOProfile = new TestProfile();

            try
            {
                UWGameData lOData = new UWGameData(pOContext.Data.GameData.DataPath, null, lOProfile);

                foreach (bool lbAllow in new[] { false, true })
                {
                    UWGameSession.MakeCurrent(new UWGameSession(lOData, 1));
                    lOProfile.Spy.Allow = lbAllow;
                    lOProfile.Spy.Asked = 0;

                    FakeSpellHost lOHost = new FakeSpellHost(new FakeWorld(), UWCastContext.ThePlayer) { PlayerLevel = 1, GameTicks = 256000L };

                    Check.Str("profile: In Lor where the game's magic " + (lbAllow ? "allows" : "refuses") + " the place",
                        UWSpellCasting.CastRunes(8, 11, UWRunicMagic.EmptyRune, lOHost) + ", asked " + (lOProfile.Spy.Asked > 0),
                        (lbAllow ? "Cast" : "Blocked") + ", asked True");
                }

                // Combat: each step answers what the test game's variant says.
                UWAttackerStats lOPoisoner = new UWAttackerStats(5, 40, 7, 128, 0, 0, false, 0x14);
                UWAttackOutcome lOHit = new UWAttackOutcome(UWSkillCheck.ResultEnum.Success, UWDefenderKind.Player, 0, 3, 3,
                    UWAttackResolution.NoSound, 5, false, UWDamageTypes.Physical, UWDamageRequest.CreatureBlow(3, 0, false));

                // The player: the experience asks the game's gate and gain.
                UWExperience.State lOState = new UWExperience.State { Level = 1 };
                int liLevels = UWExperience.Change(ref lOState, 100, 5);

                Check.Str("profile: the experience asks the game (gate without levels, gain times ten)", lOState.Experience + " " + liLevels, "1000 0");
                Check.Str("profile: the trap targets are the game's", UWGameSession.Current.Game.Player.TrapDetectTarget() + " " + UWGameSession.Current.Game.Player.TrapDisarmTarget(), "99 98");

                // Objects: a pick of skill 1 against height 2 opens because the test game says so.
                UWLockRules.PickResult lOPick = UWLockRules.PickLock(fMakeDoorLock(5, 2, true, true, out UWObject _), null, null, 1);

                Check.Str("profile: the pick asks the game's roll", lOPick.Unlocked + ", asked " + (((SpyObjects)lOProfile.Objects).Asked > 0), "True, asked True");

                // Conversations: a hostile creature attacking the player answers when the game says so.
                Check.Bool("profile: who answers asks the game (a hostile attacker)", UWClickRules.CreatureAnswers(5, 5, 1, UWNpc.AttitudeHostile, false), true);

                // Motion: a sure lava roll burns through the boots when the game says so.
                Check.Int("profile: the lava asks the game (boots on, a sure roll)", new UWPlayerTerrainRules().TickLava(0, true, true, 8, 1.0), 1);

                Check.Str("profile: the combat steps ask the game (unresisted, shrugs off, debris, poison)",
                    UWDamageTypes.Scale(0, 10, UWDamageTypes.Physical) + " " + UWObjectDamageRules.ShrugsOff(false, 0) + " "
                    + UWObjectDamageRules.RollDebrisObjectId() + " " + UWAttackResolution.PoisonNibble(lOPoisoner, lOHit, 0, 0),
                    "77 True 511 -1");

                // Phase 0 step 3: a fired trap runs the kind from its game's table (the test game's text
                // trap is a spy), a conversation function comes from its game's table.
                List<UWObject> lOMaster = pOContext.Data.Levels[0].Masterlist;
                UWObject lOTrigger = new UWObject((ushort)UWObjectMechanics.MoveTriggerId) { Quantity = (ushort)lOMaster.Count, Flags = 6 };

                lOMaster.Add(new UWObject((ushort)UWObjectMechanics.TextStringTrapId));

                try
                {
                    UWTrapRules.FireTraps(lOTrigger, null, new FakeTrapHost(pOContext.Data, 0));
                }
                finally
                {
                    lOMaster.RemoveAt(lOMaster.Count - 1);
                }

                Check.Int("profile: a fired trap runs its game's table (the text trap a spy)", lOProfile.TrapKindsRun, 1);

                UWConversationSession lOTalk = new UWConversationSession(pOContext.Data, null, 1, null, UWGameSession.Current);

                Check.Str("profile: a conversation function comes from its game's table (a spy, and setup_to_barter missing there)",
                    lOTalk.CallUnknown(SpyFunction, 0, new int[0], new int[0], null) + " " + lOTalk.MissingFunctions.Contains(SpyFunction) + " "
                    + lOTalk.CallUnknown("setup_to_barter", 0, new int[0], new int[0], null) + " " + lOTalk.MissingFunctions.Contains("setup_to_barter"),
                    "42 False 0 True");
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }

            IUWMagicVariant lIUw1 = UWGameProfiles.Uw1.Magic;
            int liProjectiles = 0;
            int liOthers = 0;

            foreach (UWRunicMagic.Spell lOSpell in UWRunicMagic.AllSpells)
            {
                if (lIUw1.PaysOnRelease(lOSpell) != (lOSpell.MajorClass == UWSpellCasting.ProjectileMajorClass))
                    liOthers++;
                else if (lOSpell.MajorClass == UWSpellCasting.ProjectileMajorClass)
                    liProjectiles++;
            }

            Check.Bool("profile: the first game pays on release for its projectiles only (" + liProjectiles + " of them)", liOthers == 0 && liProjectiles > 0, true);

            // The first game's weapon enchantment: class 0xC, (minor & 7) + 1 by bit 3; another class nothing.
            IUWCombatVariant lICombat = UWGameProfiles.Uw1.Combat;
            string lsEnchant = string.Empty;

            foreach (int[] liClass in new[] { new[] { 0xC, 3 }, new[] { 0xC, 0xB }, new[] { 5, 3 } })
            {
                lICombat.WeaponEnchantment(liClass[0], liClass[1], out int liAccuracy, out int liDamage);
                lsEnchant += (lsEnchant.Length > 0 ? " " : string.Empty) + liAccuracy + "/" + liDamage;
            }

            Check.Str("profile: the first game's weapon enchantments (0xC/3, 0xC/0xB, 5/3)", lsEnchant, "4/0 0/4 0/0");

            // The first game's player steps.
            IUWPlayerVariant lIPlayer = UWGameProfiles.Uw1.Player;
            UWRules lORules = UWRules.CreateOriginal();

            Check.Str("profile: the first game's experience gate below, at and above the cap",
                lIPlayer.ExperienceGate(lORules.Experience, lORules.Experience.AwardCap, 10) + " " + lIPlayer.ExperienceGate(lORules.Experience, lORules.Experience.AwardCap + 1, 10),
                "Count Ignore");
            Check.Str("profile: the first game's gain on level 2 for a level 6 and a level 7 character", lIPlayer.ExperienceGain(100, 2, 6) + " " + lIPlayer.ExperienceGain(100, 2, 7), "100 51");
            Check.Str("profile: the first game's sleep on level 8 and in the Void, its trap targets",
                lIPlayer.MaySleepAt(lORules, 8) + " " + lIPlayer.MaySleepAt(lORules, 9) + " " + lIPlayer.TrapDetectTarget() + " " + lIPlayer.TrapDisarmTarget(), "True False 8 8");

            // The creatures: the dying brain cries what its game says; the first game's steps.
            FakeCritterHost lOCritterHost = new FakeCritterHost { Game = new TestProfile() };
            UWCritterBrain lOBrain = fMakeBrain(fMakeRecord(5, 5, 0, 2, -1, -1, 3), fMakeRow(), 5, lOCritterHost);

            lOBrain.OnDamaged(lOCritterHost, 1, 5);
            Check.Bool("profile: a dying creature cries its game's death cry", lOCritterHost.HasEvent("sound 77"), true);

            IUWCritterVariant lICritter = UWGameProfiles.Uw1.Critter;
            UWObjectClassProperties.Critter lOCrier = fMakeRow();

            lOCrier.Row[8] = 0x09;

            Check.Str("profile: the first game's door (hostile, friendly) and death cry (byte 8 & 7 of 1, of 0)",
                lICritter.TriesDoor(UWNpc.AttitudeHostile) + " " + lICritter.TriesDoor(2) + " " + lICritter.DeathCry(lOCrier) + " " + lICritter.DeathCry(fMakeRow()),
                "True False " + UWCritterRules.DeathSound + " -1");

            // The first game's item and trap steps; its valuable roll and bite on a fixed seed.
            IUWObjectVariant lIObjects = UWGameProfiles.Uw1.Objects;
            IUWTrapVariant lITraps = UWGameProfiles.Uw1.Traps;

            Check.Str("profile: the first game's lights (quality 0, 1) and door trap lock (owner 0, 5)",
                lIObjects.LightUsedUp(0) + " " + lIObjects.LightUsedUp(1) + " " + lITraps.SwapsLock(0) + " " + lITraps.SwapsLock(5), "True False True True");

            string lsRolls = string.Empty;

            UWRandom.Use(new UWSessionRandom(7));

            try
            {
                for (int liLevel = 1; liLevel <= 9; liLevel++)
                    lsRolls += lIObjects.RollValuableType(liLevel) + " ";
            }
            finally
            {
                UWRandom.Use(null);
            }

            Check.Bool("profile: the first game's valuables lie within 0 to 6 on every level (" + lsRolls.Trim() + ")",
                System.Array.TrueForAll(lsRolls.Trim().Split(' '), lsRoll => int.Parse(lsRoll) >= 0 && int.Parse(lsRoll) <= 6), true);

            // The first game's motion steps: tenths (forward 100 swimming, on lava), the boots, the impact.
            IUWMotionVariant lIMotion = UWGameProfiles.Uw1.Motion;
            UWRulesMotion.SpeedRules lOSpeed = lORules.Motion.Speed;

            Check.Str("profile: the first game's speed shares (100 swimming, on lava), the boots (on, off), impact 0x100, 0x101, 0x3FF",
                lIMotion.ScaleSpeed(lOSpeed, 100, 1, 30) + " " + lIMotion.ScaleSpeed(lOSpeed, 100, 2, 30) + " " + lIMotion.LavaSpares(true) + " " + lIMotion.LavaSpares(false) + " "
                + lIMotion.ImpactDamage(0x100, false, 10) + " " + lIMotion.ImpactDamage(0x101, true, 10) + " " + lIMotion.ImpactDamage(0x3FF, false, 10),
                "30 50 True False 0 1 3");
            Check.Str("profile: the first game's turn in every state (swimming, lava), the view's follow 0x400, falls hurt on level 9",
                lIMotion.ScaleTurn(0x120, 1) + " " + lIMotion.ScaleTurn(0x120, 2) + " " + lIMotion.FacingFollow.ToString("X") + " " + lIMotion.FallHurts(9),
                "288 288 400 True");

            // The second game's motion (UW2 plan phase 2 step 4; Underworld Exhumed uw2 motion/PHYSICS.C
            // newFPS, :591, :604; OBJPHYS.C:299): twentieths, swimming by the skill, the turn's share below
            // levitation, 0x600, no fall damage on 65-72, lava for all, the impact above 0x180.
            IUWMotionVariant lIMotion2 = UWGameProfiles.Uw2.Motion;

            Check.Str("profile: the second game's speeds of 100 (foot, swimming at skill 0 and 30, lava, levitating, flying, slow fall)",
                lIMotion2.ScaleSpeed(lOSpeed, 100, 0, 0) + " " + lIMotion2.ScaleSpeed(lOSpeed, 100, 1, 0) + " " + lIMotion2.ScaleSpeed(lOSpeed, 100, 1, 30) + " "
                + lIMotion2.ScaleSpeed(lOSpeed, 100, 2, 0) + " " + lIMotion2.ScaleSpeed(lOSpeed, 100, 4, 0) + " " + lIMotion2.ScaleSpeed(lOSpeed, 100, 5, 0) + " "
                + lIMotion2.ScaleSpeed(lOSpeed, 100, 6, 0), "100 20 95 70 5 70 20");
            Check.Str("profile: the second game's turn of 100 (foot, swimming, lava, ice, levitating - PlayerTurn always, pTurn is never read), the follow, falls on 64, 65, 72, 73",
                lIMotion2.ScaleTurn(100, 0) + " " + lIMotion2.ScaleTurn(100, 1) + " " + lIMotion2.ScaleTurn(100, 2) + " " + lIMotion2.ScaleTurn(100, 3) + " "
                + lIMotion2.ScaleTurn(100, 4) + " " + lIMotion2.FacingFollow.ToString("X") + " " + lIMotion2.FallHurts(64) + " " + lIMotion2.FallHurts(65) + " "
                + lIMotion2.FallHurts(72) + " " + lIMotion2.FallHurts(73), "100 100 100 100 100 600 True False False True");
            // munge_vectors (part C): no strength keeps the first; full ice strength takes the second (100
            // east as 15/16 of it, the table's 0x7FFF / 0x800 = 15: 93); a current of 0x8D east added to 100
            // north (vector 2115, 1500, a sixteenth 132, 93: speed 161, heading NE).
            UWMotionVariantUw2.MungeVectors(UWMotionVariantUw2.MungeIce, 0x1234, 50, 0x4000, 100, 0, out int liH0, out int liS0);
            UWMotionVariantUw2.MungeVectors(UWMotionVariantUw2.MungeIce, 0, 100, 0x4000, 100, 0x40, out int liH1, out int liS1);
            UWMotionVariantUw2.MungeVectors(UWMotionVariantUw2.MungeAdd, 0, 100, 0x4000, 0x8D, 0x20, out int liH2, out int liS2);

            Check.Str("profile: munge_vectors - none, full ice to east, a current east on a run north (heading speed)",
                liH0.ToString("X4") + " " + liS0 + " " + liH1.ToString("X4") + " " + liS1 + " " + liS2 + " " + (liH2 > 0x2400 && liH2 < 0x2A00),
                "1234 50 4000 93 161 True");

            Check.Str("profile: the second game's lava (boots on), impact 0x180, 0x200 object, creature, fragile object",
                lIMotion2.LavaSpares(true) + " " + lIMotion2.ImpactDamage(0x180, false, 40) + " " + lIMotion2.ImpactDamage(0x200, false, 40) + " "
                + lIMotion2.ImpactDamage(0x400, true, 40) + " " + lIMotion2.ImpactDamage(0x200, false, 0x1F), "False 0 2 1 8");

            // The impact's wear (2026-11-07): undone in the first game (OBJPHYS.C:316-319), kept in the second
            // (OBJPHYS.C:295-312); the debris's quality, the worn 0 in the first, 0x28 in the second (DAMAGE.C:178-180).
            Check.Str("profile: the impact's wear undone (first game, second game), the debris's quality",
                UWGameProfiles.Uw1.Motion.ImpactWearUndone + " " + lIMotion2.ImpactWearUndone + " "
                + UWGameProfiles.Uw1.Combat.DebrisQuality + " " + UWGameProfiles.Uw2.Combat.DebrisQuality, "True False 0 40");

            // do_zbounce's stop in water (per user 2026-11-06, Bouncing on snow): the first game by bit 0, the second
            // by the low two bits exactly 1 - its ice (3) and lava (2) bounce. Terrain bits 0, 1, 2, 3, 5 in each game.
            Check.Str("profile: a fall stops as in water on terrain bits 0, 1, 2, 3, 5 (first game, second game)",
                lIMotion.LandsInWater(0) + " " + lIMotion.LandsInWater(1) + " " + lIMotion.LandsInWater(2) + " " + lIMotion.LandsInWater(3) + " "
                + lIMotion.LandsInWater(5) + " / " + lIMotion2.LandsInWater(0) + " " + lIMotion2.LandsInWater(1) + " " + lIMotion2.LandsInWater(2) + " "
                + lIMotion2.LandsInWater(3) + " " + lIMotion2.LandsInWater(5),
                "False True False True True / False True False False True");

            Check.Str("profile: an object put down in water splashes (first game, second game; obj_deal)",
                lIMotion.PutDownSplashes + " " + lIMotion2.PutDownSplashes, "False True");

            System.Func<IUWMotionVariant, int, string> lFSplash = (pIMotion, piMass) =>
            {
                int liSound = pIMotion.WaterLandingSound(piMass, out int liVolume);

                return liSound.ToString("X") + "@" + liVolume;
            };

            Check.Str("profile: the sound of a fall into water at mass 3, 50, 800 (first game, second game; do_zbounce)",
                lFSplash(lIMotion, 3) + " " + lFSplash(lIMotion, 50) + " " + lFSplash(lIMotion, 800) + " / "
                + lFSplash(lIMotion2, 3) + " " + lFSplash(lIMotion2, 50) + " " + lFSplash(lIMotion2, 800),
                "5@-11 5@-11 5@4 / 18@0 19@0 5@0");

            // The first game's conversation steps.
            IUWConversationVariant lIConversation = UWGameProfiles.Uw1.Conversation;

            Check.Str("profile: the first game's talkers (0x16, 0x8E, 0xE7, 0x8C), demands (3 vs 2, 2 vs 2, 2 vs 2 ally), attitude (0, 1)",
                lIConversation.AlwaysAnswers(0x16) + " " + lIConversation.AlwaysAnswers(0x8E) + " " + lIConversation.AlwaysAnswers(0xE7) + " " + lIConversation.AlwaysAnswers(0x8C) + " "
                + lIConversation.DemandGivesIn(3, 2, false) + " " + lIConversation.DemandGivesIn(2, 2, false) + " " + lIConversation.DemandGivesIn(2, 2, true) + " "
                + lIConversation.GivingInLowersAttitude(0) + " " + lIConversation.GivingInLowersAttitude(1),
                "True True True False True False True False True");
            Check.Str("uw1/uw2 do_inv_create joins a like pile of the partner (npc_inv_create): first game, second game",
                UWGameProfiles.Uw1.Conversation.InvCreateJoinsStack + " " + UWGameProfiles.Uw2.Conversation.InvCreateJoinsStack, "True False");
            Check.Str("uw1/uw2 x_obj_stuff writes the link with bit 0x200 (LINK_SPECIAL): first game, second game",
                UWGameProfiles.Uw1.Conversation.XObjStuffLinkSpecial + " " + UWGameProfiles.Uw2.Conversation.XObjStuffLinkSpecial, "True False");

            // Per user 2026-11-19: the prison tower's goblin guard compares the voucher scroll's link with 512 + 33.
            Check.Str("uw1/uw2 x_obj_stuff reads the link 0x221 (text 33): first game without bit 0x200, second game raw",
                UWConversationTrade.XObjStuffLinkRead(UWGameProfiles.Uw1.Conversation.XObjStuffLinkSpecial, 0x221) + " "
                + UWConversationTrade.XObjStuffLinkRead(UWGameProfiles.Uw2.Conversation.XObjStuffLinkSpecial, 0x221), "33 545");
            Check.Str("uw1/uw2 x_obj_stuff writes the link 8: first game, second game",
                UWConversationTrade.XObjStuffLinkWritten(UWGameProfiles.Uw1.Conversation.XObjStuffLinkSpecial, 8) + " "
                + UWConversationTrade.XObjStuffLinkWritten(UWGameProfiles.Uw2.Conversation.XObjStuffLinkSpecial, 8), "520 8");
            Check.Bool("profile: ... and a hostile attacker does not answer in the first game", UWClickRules.CreatureAnswers(5, 5, 1, UWNpc.AttitudeHostile, false), false);

            // The first game's tables: built once for its profile, sealed, and the spy is not in them.
            IUWGameProfile lOFirst = UWGameProfiles.Uw1;

            Check.Bool("profile: the first game's tables are built once (the same instance on every read)",
                lOFirst.TrapKinds == lOFirst.TrapKinds && lOFirst.DoActions == lOFirst.DoActions && lOFirst.ConversationFunctions == lOFirst.ConversationFunctions, true);
            Check.Str("profile: the first game's text trap, a_do 2 (the camera) and setup_to_barter are handled, the spy function is not",
                lOFirst.TrapKinds.IsHandled(UWObjectMechanics.TextStringTrapId) + " " + lOFirst.DoActions.IsHandled(UWObjectMechanics.DoTrapCameraAction) + " "
                + lOFirst.ConversationFunctions.Contains("setup_to_barter") + " " + lOFirst.ConversationFunctions.Contains(SpyFunction),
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

            private readonly UWGame meGame;

            /// <summary>A test game like the first; as peGame (the second) it says so and has a game
            /// folder of its own.</summary>
            public TestProfile(UWGame peGame = UWGame.Uw1)
            {
                meGame = peGame;

                TrapKinds = new UWTrapTable().Register(UWObjectMechanics.TextStringTrapId, "spy", (pOTrap, pOTrigger, pOSwitch, pIHost) =>
                {
                    TrapKindsRun++;

                    return true;
                });
                TrapKinds.Seal();

                ConversationFunctions = new UWConversationFunctionTable()
                    .Register(SpyFunction, UWConversationFunctionTable.Provider.Session, (pOSession, pOCall) => 42);
                ConversationFunctions.Seal();
            }

            private readonly IUWGameProfile mOUw1 = UWGameProfiles.Uw1;

            public UWGame Game => meGame;

            public string Title => "test";

            public string ImageFolder => mOUw1.ImageFolder;

            public string Executable => mOUw1.Executable;

            public long ExecutableSize => mOUw1.ExecutableSize;

            public string ExecutableSha1 => mOUw1.ExecutableSha1;

            public string CacheFolder => mOUw1.CacheFolder;

            public string SaveFolder => mOUw1.SaveFolder;

            public string GameFolder => meGame == UWGame.Uw1 ? mOUw1.GameFolder : "UW2";

            // The install facts of the game it plays.
            public System.Collections.Generic.IReadOnlyList<string> GogFolderNames => UWGameProfiles.Of(meGame).GogFolderNames;

            public string GogProductId => UWGameProfiles.Of(meGame).GogProductId;

            public string EaKey => UWGameProfiles.Of(meGame).EaKey;

            public string SteamFolderName => UWGameProfiles.Of(meGame).SteamFolderName;

            public string ModId => UWGameProfiles.Of(meGame).ModId;

            public string ModPictureFolder => UWGameProfiles.Of(meGame).ModPictureFolder;

            public string TextPackFolder => UWGameProfiles.Of(meGame).TextPackFolder;

            public int DocumentNumber => UWGameProfiles.Of(meGame).DocumentNumber;

            public bool AdoptsLegacyFiles => UWGameProfiles.Of(meGame).AdoptsLegacyFiles;
            public bool IsPlayable => true;

            public UWArk.LayoutEnum ArchiveLayout => meGame == UWGame.Uw1 ? UWArk.LayoutEnum.Uw1 : UWArk.LayoutEnum.Uw2;

            public UWLevArkFile LevArk => meGame == UWGame.Uw1 ? UWLevArkFile.Uw1 : UWLevArkFile.Uw2;

            public UW3DModelLayout Models => meGame == UWGame.Uw1 ? UW3DModelLayout.Uw1 : UW3DModelLayout.Uw2;

            public UWRules CreateOriginalRules() => mOUw1.CreateOriginalRules();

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

            public IUWMotionVariant Motion { get; } = new SpyMotion();

            public IUWInventoryVariant Inventory { get; } = new UWInventoryVariantUw1();

            public IUWConversationVariant Conversation { get; } = new SpyConversation();

            public IUWTextVariant Texts => UWGameProfiles.Of(meGame).Texts;

            public IUWSoundVariant Sound => UWGameProfiles.Of(meGame).Sound;

            public IUWHandVariant Hand => UWGameProfiles.Of(meGame).Hand;

            public IUWUseVariant Use => UWGameProfiles.Of(meGame).Use;

            public IUWMusicDirector CreateMusicDirector(IUWMusicOutput pIOutput, IUWMusicHost pIHost)
                => UWGameProfiles.Of(meGame).CreateMusicDirector(pIOutput, pIHost);

            public UWTrapTable TrapKinds { get; }

            public UWDoActionTable DoActions => mOUw1.DoActions;

            public UWConversationFunctionTable ConversationFunctions { get; }
        }

        /// <summary>A conversation variant whose steps give themselves away: everyone answers.</summary>
        private sealed class SpyConversation : IUWConversationVariant
        {
            public int BarterSlots => UWGameProfiles.Uw1.Conversation.BarterSlots;

            public bool DemandsNothingRefused => UWGameProfiles.Uw1.Conversation.DemandsNothingRefused;

            public bool FirstOfferAnswered => UWGameProfiles.Uw1.Conversation.FirstOfferAnswered;

            public bool DemandHardOn(int piLevelNumber) => UWGameProfiles.Uw1.Conversation.DemandHardOn(piLevelNumber);

            public int PiledCoinId => UWGameProfiles.Uw1.Conversation.PiledCoinId;

            public bool ValuesInThirtyTwoBits => UWGameProfiles.Uw1.Conversation.ValuesInThirtyTwoBits;

            public UWObject TalkBefore(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, out bool pbDone)
                => UWGameProfiles.Uw1.Conversation.TalkBefore(pOSession, pIScene, pOThing, out pbDone);

            public bool StillnessSilences => UWGameProfiles.Uw1.Conversation.StillnessSilences;

            public int NothingToTalkString => UWGameProfiles.Uw1.Conversation.NothingToTalkString;

            public int XSkills(IUWConversationHost pIHost, int piSkill, int piValue) => UWGameProfiles.Uw1.Conversation.XSkills(pIHost, piSkill, piValue);

            public int XTraps(UWGameSession pOGame, int piVariable, int piValue) => UWGameProfiles.Uw1.Conversation.XTraps(pOGame, piVariable, piValue);

            public bool AlwaysAnswers(int piWhoami) => true;

            public bool DemandGivesIn(int piPlayerScore, int piNpcScore, bool pbAlly) => false;

            public bool GivingInLowersAttitude(int piAttitude) => false;

            public bool InvCreateJoinsStack => true;

            public bool XObjStuffLinkSpecial => true;
        }

        /// <summary>A motion variant whose steps give themselves away: the lava spares nobody.</summary>
        private sealed class SpyMotion : IUWMotionVariant
        {
            public bool BlinkHoldsMovement => false;

            public int ScaleSpeed(UWRulesMotion.SpeedRules pORules, int piBase, int piState, int piSwimmingSkill) => piBase;

            public int ScaleTurn(int piTurnStep, int piState) => piTurnStep;

            public int FacingFollow => 0x400;

            public bool FallHurts(int piLevel) => true;

            public bool IceAndCurrents => false;

            public bool LavaSpares(bool pbDragonSkinBoots) => false;

            public int ImpactDamage(int piImpact, bool pbCreature, int piHitPoints) => 0;

            public bool ImpactWearUndone => true;

            public bool LandsInWater(int piFlags) => (piFlags & 1) != 0;

            public bool PutDownSplashes => false;

            public bool IceHoldsPlacedObjects => false;

            public bool NothingRestsInVoid => true;

            public bool StrikesMobilesAgain(int piItemId) => false;

            public int WaterLandingSound(int piMass, out int piVolume) { piVolume = 0; return 5; }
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

            public UWLockRules.Outcome? PickLock(int piSkill, int piDifficulty) => null;

            public int Asked;

            public bool LightUsedUp(int piQuality) => true;

            public int LookQuality(int piItemId, int piQuality) => piQuality;

            public int LastOwnerRace => 0;

            public int NameWordString(UWObject pOItem) => -1;

            public int NothingToSeeString => 0;

            public int NamelessCreatureKindString(UWNpc pONpc) => -1;

            public bool HasTalismans => true;

            public int DoorSpikedString => 0;

            public int BonesLeadString => 0;

            public int BurntOutQuality => 0;

            public bool NeverStacks(int piItemId) => false;

            public int LightUsedUpString => 0;

            public int HandsFullString => 0;

            public int TooFarToTakeString => 0;

            public int CannotReachToTakeString => 0;

            public int TooHeavyToPickUpString => 0;

            public int RollValuableType(int piDungeonLevel)
            {
                Asked++;

                return 2;
            }

            public UWSkillCheck.ResultEnum PickRoll(int piPicklock, int piLockHeight)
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

            public bool FireMoveTrigger(UWObject pOTrigger, IUWTrapHost pIHost) => false;

            public bool DetectsTrap(UWGameSession pOSession, UWObject pOThing, int piSearchSkill) => false;

            public string TrapFoundQuestion(UWDataImport.DataImport pOData) => string.Empty;

            public void StepPlatesAndTimers(UWMobileWorld pOMobile, IUWWorld pIWorld, UWLevel pOLevel, IUWLateTriggerHost pITriggers,
                long plNow, bool pbTimeFrozen, ref UWLateTriggerReport pOReport)
            {
            }

            public bool Bites(int piTrackSkill) => piTrackSkill > 10;

            public bool SwapsLock(int piTrapOwner) => false;

            public bool IsMoveTrigger(int piObjectId) => false;

            public bool MaySetOff(UWObject pOTrigger, UWTrapRules.Setter peSetter) => false;

            public int DoorTriggerMode(bool pbOpening) => -1;

            public int RestingThingPlateMode => -1;

            public bool FireTriggersOfDestroyed(UWObject pOSwitch, UWObject pOTrigger, IUWTrapHosts pIHosts) => false;

            public bool FireTrapInTile(UWObject pOTrap, int piTileX, int piTileY, IUWTrapHost pIHost) => false;

            public int ChainTriggerIdMask => 0x1F0;

            public bool IsTimerTrigger(int piObjectId) => false;

            public int ArrowSound => -1;

            public int CrystalBallBlindSearch => -1;

            public bool SpellTrapCastsOnPlayer(int piMajorClass) => false;

            public bool SetOff(UWTriggerKind peKind, UWObject pOThing, int piTileX, int piTileY, UWTrapRules.Setter peSetter,
                int piSearchSkill, IUWTrapHosts pIHosts) => false;
        }

        /// <summary>A creature variant whose death cry gives itself away.</summary>
        private sealed class SpyCritter : IUWCritterVariant
        {
            public bool ResistancesFromCommonTable => false;

            public bool TimePassKeepsTalkerFacing => false;

            public int TheftClearOwnerLimit => 0x1B;

            public bool TheftClearsContents => false;

            public bool KnightsForgiveTheft => true;

            public bool TriesDoor(int piAttitude) => true;

            public bool MayOpenDoorsOn(int piDungeonLevel) => true;

            public int DeathCry(UWObjectClassProperties.Critter pORow) => 77;

            public int FootstepSound(int piCategory, int piFrame) => -1;

            public int CombatTheme => 6;

            public int FoeHurtTheme => 5;

            public bool KeepsPlayingTheme(int piRequested, int piPlaying, bool pbSwing) => false;

            public bool HasSpecialDeath(int piWhoami) => false;

            public bool ApplySpecialDeath(UWCreatureRef pOCreature, UWSpecialDeaths.Stage peStage, IUWWorld pOWorld, out System.Action pfAfterTalk)
            {
                pfAfterTalk = null;

                return true;
            }

            public int BloodObject(int piBloodIndex) => -1;

            public bool CorpseAlways(int piDungeonLevel) => false;

            public int SlotOfRecord(int piRaw, int piCastSlot) => piRaw;

            public int RecordOfSlot(int piSlot) => piSlot;

            public bool CountsDownHeldGoal => false;
        }

        /// <summary>A player variant whose steps give themselves away.</summary>
        private sealed class SpyPlayer : IUWPlayerVariant
        {
            public bool SwimLowersReach => false;

            public bool RefusesFight(UWSessionPlayer pOPlayer) => false;

            public bool HasVoidDrain => UWGameProfiles.Uw1.Player.HasVoidDrain;

            public bool IsParalysed(UWPlayerStore pORecord) => UWGameProfiles.Uw1.Player.IsParalysed(pORecord);

            public bool MotionSkills(UWPlayerStore pORecord, out int piSwimming, out int piAcrobat)
                => UWGameProfiles.Uw1.Player.MotionSkills(pORecord, out piSwimming, out piAcrobat);

            public int MotionMaxWeight(UWPlayerStore pORecord) => UWGameProfiles.Uw1.Player.MotionMaxWeight(pORecord);

            public void EasyStepTaken(UWPlayerStore pORecord, UWPlayerVitals pOVitals) => UWGameProfiles.Uw1.Player.EasyStepTaken(pORecord, pOVitals);

            public int LevelUpString => 148;

            public int TickSeconds => 21;

            public int ExplorationWeight(int piDungeonLevel) => piDungeonLevel;

            public bool HasOrbLair => true;

            public UWExperienceGateEnum ExperienceGate(UWRulesExperience pORules, int piExperience, int piGain) => UWExperienceGateEnum.CountWithoutLevels;

            public int ExperienceGain(int piGain, int piDungeonLevel, int piCharacterLevel) => piGain * 10;

            public bool MaySleepAt(UWRules pORules, int piDungeonLevel) => false;

            public bool IsHeldAwake => false;

            public int CampLine(int piHow) => 0;

            public bool PassingOutKills => false;

            public bool HasGaramonDreams => true;

            public bool SleepWakesFromVoid(UWPlayerFile pOFile, int piDungeonLevel) => false;

            public bool KeepCrashesInSleep(UWPlayerFile pOFile) => false;

            public bool DreamIsVoid(UWPlayerFile pOFile) => false;

            public bool WakingWalkingThemes => false;

            public bool NightSetsDayClock => false;

            public float PassOutBlackSeconds => 0f;

            public int PickDream(UWPlayerFile pOFile, int piComfort, System.Func<int, int> pFRoll) => -1;

            public int DreamCutscene(int piDream) => -1;

            public void DreamShown(UWPlayerFile pOFile, int piDream)
            {
            }

            public int LongCycleTicks => 24;

            public int TrapDetectTarget() => 99;

            public int TrapDisarmTarget() => 98;

            public bool MayRestoreMana(int piDungeonLevel, int piTileX) => true;
        }

        /// <summary>A combat variant whose every step gives itself away.</summary>
        private static string fEndInOneStep(int piCount)
        {
            List<int> lONow = new List<int>();
            List<int> lOLeft = new List<int>();

            UWAnimListRules.EndInOneStep(piCount, lONow, lOLeft);

            return string.Concat(lONow) + "|" + string.Concat(lOLeft);
        }

        private sealed class SpyCombat : IUWCombatVariant
        {
            public int AltarasDaggerId => -1;

            public bool HasSatellites => false;

            public int OtherHitSound(int piPlayersLastWeaponKind) => 0;

            public int SpecialWeapon(int piMajor, int piMinor) => 0;

            public void WeaponEnchantment(int piMajor, int piMinor, out int piAccuracy, out int piDamage)
            {
                piAccuracy = 99;
                piDamage = 99;
            }

            public bool PoisonGetsThrough(in UWAttackerStats pOAttacker, in UWAttackOutcome pOOutcome) => false;

            public int Unresisted(int piResistances, int piDamage, int piDamageType) => 77;

            public bool ShrugsOff(bool pbProtected, int piQualityClass) => true;

            public bool DoorsTakeDamage => false;

            public int RollDebris() => 0x1FF;

            public int DebrisOf(int piItem, int piDamageType, UWDataImport.DataImport pOData) => 0x1FF;

            public int DebrisQuality => 0;

            public int PlayerWeaponKind(int piWeaponId) => -1;

            public int MeleeHitSound(int piWeaponKind) => 0;

            public int WallSound(int piWeaponKind) => 0;

            public bool MissSoundsAtWall => true;

            public bool PuntForgetsTheSwing => true;

            public int BlockedSound(int piWeaponKind, bool pbArmourMetal) => 0;

            public int ThrowSound => 0;

            public int ShotSound(int piLauncherId) => 0;

            public bool Twangs(int piLauncherId, bool pbFired) => false;

            public int NoRoomSound => 0;

            public int NoRoomToFireString => 0;

            public bool MissileDamageSounds => false;

            public int OwnMissileImpactSound => UWAttackResolution.NoSound;

            public int SpellMissileLaunchSound(int piProjectileId) => UWSoundEffectId.Miss;

            public int MissileLaunchVolume(int piLaunchSound, int piProjectileId) => 0;

            public int CriticalFlashColour => 0;
        }

        private sealed class SpyMagic : IUWMagicVariant
        {
            public bool CastSpellsLearned => false;

            public bool Allow;

            public int Asked;

            private readonly IUWMagicVariant mIUw1 = new UWMagicVariantUw1();

            public System.Collections.Generic.IReadOnlyList<UWRunicMagic.Spell> Spells => mIUw1.Spells;

            public bool TryUnpackSpell(int piSpell, out UWRunicMagic.Spell pOSpell) => mIUw1.TryUnpackSpell(piSpell, out pOSpell);

            public int SpellsPerCircle => mIUw1.SpellsPerCircle;

            public int FailStringBase => mIUw1.FailStringBase;

            public int HealedString => mIUw1.HealedString;

            public bool IsBuilt(UWRunicMagic.Spell pOSpell) => mIUw1.IsBuilt(pOSpell);

            public void PlayCastSound(IUWSpellHost pIHost, UWRunicMagic.Spell pOSpell) => mIUw1.PlayCastSound(pIHost, pOSpell);

            public bool MayCast(IUWSpellHost pIHost) => mIUw1.MayCast(pIHost);

            public bool MayCastHere(IUWSpellHost pIHost, int piCircle)
            {
                Asked++;

                return Allow;
            }

            public bool PaysOnRelease(UWRunicMagic.Spell pOSpell) => mIUw1.PaysOnRelease(pOSpell);

            public int GetProjectileId(int piEffectMinor) => mIUw1.GetProjectileId(piEffectMinor);

            public bool TargetsByClick => false;

            public void TooSoon(IUWSpellHost pIHost) => mIUw1.TooSoon(pIHost);

            public bool TryApplyOwn(UWRunicMagic.Spell pOSpell, int piMinor, IUWSpellHost pIHost, out bool pbTook) => mIUw1.TryApplyOwn(pOSpell, piMinor, pIHost, out pbTook);

            public int TremorThing(UWLevel pOLevel, UWTile pOTile) => mIUw1.TremorThing(pOLevel, pOTile);

            public int GateTravelLevel(IUWSpellHost pIHost) => mIUw1.GateTravelLevel(pIHost);

            public int NoMoonstoneString => mIUw1.NoMoonstoneString;

            public void GateTravelTo(IUWSpellHost pIHost, int piLevel, UWObject pOStone) => mIUw1.GateTravelTo(pIHost, piLevel, pOStone);

            public bool BeforeArmageddon(IUWSpellHost pIHost) => mIUw1.BeforeArmageddon(pIHost);

            public void AfterArmageddon(IUWSpellHost pIHost) => mIUw1.AfterArmageddon(pIHost);
        }
    }
}

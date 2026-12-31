using System.Collections.Generic;
using System.IO;
using System.Linq;
using UWDataImport.Audio;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S DATA LOADS: UWGameData built for the second profile from its DATA folder, each part that differs
    /// per game held to the files - the 256 T64.TR textures for walls and floors, the .GR files by type with UW2's three
    /// own names, PANELS.GR's 79 x 112 panels, the BYT.ARK screens under the first game's screen types in their palettes,
    /// POWER.GR's two pulse pictures, WEAP.DAT's eight records with WEAP.GR's pictures, TERRAIN.DAT's water and lava
    /// classes, CNV.ARK's 102 conversations, SOUNDS.DAT's 49 effects with a VOC for each digital one, the 17 themes in
    /// both music versions, and the creature art: every type's critter map, every sequence's frames found in the page the
    /// renderer would take and decoded to their size. The counts were measured on the shipped files.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckUw2GameData(CheckContext context)
        {
            Check.Group("The second game's data loads (UW2 plan, phase 2 step 1)");

            string dataPath = context.Uw2DataPath;

            if (dataPath == null)
            {
                Check.Pass("uw2 game data", "no second game here: skipped");

                return;
            }

            UWGameData data = new UWGameData(dataPath, null, UWGameProfiles.Uw2);

            // The textures: one T64.TR serves walls and floors.
            List<UWTexture> walls = data.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL);
            List<UWTexture> floors = data.Textures.GetTexturesByType(UWTexture.TextureTypes.FLOOR);

            Check.Str("textures: T64.TR's textures (of 264 entries, the 8 at the file's end absent), walls and floors the same list, each 64 x 64",
                walls.Count + " " + ReferenceEquals(walls, floors) + " " + walls.Count(t => t.Width == 64 && t.Height == 64 && t.PaletteIndices.Length == 4096)
                + " " + walls[255].Index, "256 True 256 255");

            // The .GR files by type.
            string counts = string.Join(" ", data.Textures.ImageFiles.OrderBy(p => p.Key.ToString()).Select(p => p.Key + ":" + p.Value.Count));

            Check.Str("images: every .GR file by type and its picture count (WEAP.GR as WEAPONS, GEMPT and GHED the second game's own)", counts,
                "ANIMO:64 ARMOR_F:66 ARMOR_M:66 BODIES:10 BUTTONS:108 CHAINS:4 CHARHEAD:168 CHRBTNS:27 COMPASS:20 CONVERSE:6 CURSORS:19 DOORS:13 "
                + "DRAGONS:36 EYES:10 FLASKS:77 GEMPT:17 GENHEAD:64 GHED:64 HEADS:10 INV:7 LFTI:12 OBJECTS:464 OPBTN:8 OPTB:4 OPTBTNS:16 "
                + "PANELS:4 POWER:11 QUESTION:1 SCRLEDGE:22 SPELLS:30 THRREDWIN:2 TMFLAT:16 TMOBJ:54 VIEWS:1 WEAPONS:248");

            List<UWTexture> panels = data.Textures.GetTexturesByType(UWTexture.TextureTypes.PANELS);

            Check.Str("panels: PANELS.GR's three panels and the narrow side (79 x 112, 3 x 112)",
                string.Join(" ", panels.Select(t => t.Width + "x" + t.Height)), "79x112 79x112 79x112 3x112");

            // The screens from BYT.ARK.
            List<string> screens = new List<string>();

            foreach (KeyValuePair<UWScreensUw2.ScreenEnum, UWTexture.TextureTypes> pair in UWTextures.Uw2ScreenTypes)
            {
                UWTexture screen = data.Textures.BitmapFiles.TryGetValue(pair.Value, out UWTexture found) ? found : null;

                if (screen == null || screen.PaletteIndices.Length != UWScreensUw2.ScreenWidth * UWScreensUw2.ScreenHeight
                    || screen.MainPaletteIndex != UWScreensUw2.PaletteOf(pair.Key))
                    screens.Add(pair.Value.ToString());
            }

            Check.Str("screens: BYT.ARK's nine screens under the first game's screen types, 320 x 200, each in its palette",
                data.Textures.BitmapFiles.Count + " " + string.Join(" ", screens), "9 ");

            Check.Str("power gem: unpowered, seven charging pictures, the pulse (POWER.GR 11: two)",
                data.PowerGem.Powering.Count + " " + data.PowerGem.FullyPowered.Count, "7 2");

            // The weapon pictures.
            UWWeaponAnimations weapons = data.WeaponAnimations;
            List<string> records = new List<string>();

            foreach (UWWeaponAnimations.Uw2Record record in weapons.Uw2Records)
            {
                records.Add(record.PictureCount + "/" + record.Pictures.Count + ":" + string.Join(",", record.FrameTotals));
            }

            Check.Str("weapons: WEAP.DAT's eight records (pictures stored / taken from WEAP.GR : the three swings' frame totals)",
                string.Join(" ", records), "31/31:9,9,7 31/31:9,9,7 31/31:9,9,7 31/31:7,7,7 31/31:9,9,7 31/31:9,9,7 31/31:9,9,7 31/31:7,7,7");
            Check.Str("weapons: record 0's first steps and places (0x20 0x21 0x22 0x43; 41,102), the left hand's pictures from WEAP.GR 124 on, no first-game swing",
                weapons.Uw2Records[0].Steps[0].ToString("X2") + " " + weapons.Uw2Records[0].Steps[1].ToString("X2") + " "
                + weapons.Uw2Records[0].Steps[2].ToString("X2") + " " + weapons.Uw2Records[0].Steps[3].ToString("X2") + "; "
                + weapons.Uw2Records[0].X[0] + "," + weapons.Uw2Records[0].Y[0] + " " + weapons.Uw2Records[4].Pictures[0].Index + " "
                + (weapons.GetWeaponAnimation(WeaponTypes.RightHandSword) == null), "20 21 22 43; 41,102 124 True");
            Check.Bool("weapons: WEAP.CM's two colour sets", data.MiscDataFiles.WeaponAttackPalettes.IsLoaded, true);

            // The terrain.
            int water = 0;
            int lava = 0;
            int agree = 0;

            for (int texture = 0; texture < UWTerrainUw2.TextureCount; texture++)
            {
                int terrainClass = data.Terrain.Uw2.Class(texture);

                water += data.Terrain.IsWaterFloor(texture) ? 1 : 0;
                lava += data.Terrain.IsLavaFloor(texture) ? 1 : 0;
                agree += (data.Terrain.IsWaterFloor(texture) == (terrainClass == UWTerrainUw2.ClassWater))
                    && (data.Terrain.IsLavaFloor(texture) == (terrainClass == UWTerrainUw2.ClassLava)) ? 1 : 0;
            }

            Check.Str("terrain: TERRAIN.DAT's water (13) and lava (3) textures served as Water and Lava, each texture agreeing with its class",
                water + " " + lava + " " + agree, "13 3 256");

            // The conversations.
            int conversations = 0;
            List<string> bad = new List<string>();

            for (int slot = 0; slot < data.Conversations.SlotCount; slot++)
            {
                if (!data.Conversations.HasConversation(slot))
                    continue;

                conversations++;

                UWConversations.Conversation conversation = data.Conversations.GetConversation(slot);

                if (conversation == null || !data.Strings.Blocks.ContainsKey(conversation.StringBlock) || conversation.Code.Length == 0)
                    bad.Add(slot.ToString());
            }

            Check.Str("conversations: CNV.ARK's conversations through UWArk, each with code and its string block",
                conversations + " " + string.Join(" ", bad), "102 ");

            // The sound.
            UWSound sound = UWSoundFolders.Of(data);
            List<string> noVoc = new List<string>();
            int digital = 0;

            for (int effect = 0; effect < sound.SoundsDat.Effects.Count; effect++)
            {
                if (sound.SoundsDat.Effects[effect].Digital == 0)
                    continue;

                digital++;

                UWVoc voc = sound.GetEffectVoc(effect);

                if (voc == null || !voc.IsLoaded)
                    noVoc.Add(effect.ToString());
            }

            Check.Str("sound: SOUNDS.DAT's effects (eight-byte entries), the digital ones, each one's VOC loads",
                sound.Effects.Count + " " + digital + " " + string.Join(" ", noVoc), "49 29 ");

            int themes = 0;

            for (int theme = 0; theme < 64; theme++)
            {
                UWXmi roland = sound.GetMusicTheme(theme, true);
                UWXmi other = sound.GetMusicTheme(theme, false);

                themes += roland != null && roland.IsLoaded && other != null && other.IsLoaded ? 1 : 0;
            }

            Check.Int("sound: the themes that load in both versions (UWRnn and UWAnn)", themes, 17);
            CheckGeneralMidiCoverage("the second game", sound, "UWR13 0:69 86, UWR13 0:69 87, UWR31 0:49 99, UWR31 128:0 90");

            // The creature art.
            CheckUw2CritterArt(data.CritterArtUw2);

            CheckUw2GameScreen(data.Textures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0));
            CheckUw2Furniture(data.Textures);
            CheckUw2Creation(data);
            CheckUw2ContainerMasks(data.ObjectClassProperties);

            Check.Bool("critters: the first game's ASSOC.ANM reader finds nothing in the second game's CRIT", data.CritterAnimations.IsLoaded, false);

            // The sprite records' scales: UW2.EXE's object records 0x20/0x28 and the critter record 0x18/0x18 at file 0x5EF2C on;
            // UW.EXE's four records 4/5 at 0x554E8 on (the words at +0x0A and +0x0C of each 0x0E-byte record).
            string uw2Exe = Path.Combine(Path.GetDirectoryName(dataPath), UWGameProfiles.Uw2.Executable);

            if (File.Exists(uw2Exe))
            {
                byte[] exe = File.ReadAllBytes(uw2Exe);
                string scales = string.Empty;

                for (int recordIndex = 0; recordIndex < 4; recordIndex++)
                {
                    int at = 0x5EF2A + (recordIndex * 0x0E);

                    scales += UWBinary.ReadU16(exe, at + 0x0A).ToString("X2") + "/" + UWBinary.ReadU16(exe, at + 0x0C).ToString("X2") + " ";
                }

                Check.Str("critters: UW2.EXE's sprite records' scales (objects, critters, objects, objects) and the creature pixel (0x18 / 0x20)",
                    scales + UWCritterArtUw2.CreaturePixelScale.ToString(System.Globalization.CultureInfo.InvariantCulture), "20/28 18/18 20/28 20/28 0.75");
            }
        }

        /// <summary>
        /// THE GAME SCREEN'S WINDOW: BYT.ARK block 4 paints the 3D view's place in index 0, edged by index 1 (the palette's
        /// (0, 0, 4), which the first game's art uses as its transparency marker - here an opaque colour, UWGameScreenUw2). The
        /// view of place_3d_view (16/16 as drawn, 208 x 128; see UWClassicLayoutUw2.Frame.ViewWindowTop) covers the rest of the
        /// window and 22 pixels of the frame - the gargoyle's teeth in its first two rows (x 110 to 129, rows 16 and 17), which
        /// 3DWIN.GR 0 draws over the view in the original too - and leaves eight of the window's black beside and under it (x
        /// 224, rows 141-143, and row 144).
        /// </summary>
        private static void CheckUw2GameScreen(UWTexture screen)
        {
            if (screen == null || !screen.HasPixels)
            {
                Check.Fail("screen: BYT.ARK's game screen (block 4) as MAIN", "absent");

                return;
            }

            byte[] pixels = screen.PaletteIndices;
            int width = screen.Width;
            int left = UWClassicLayoutUw2.Frame.ViewWindowLeft;
            int top = UWClassicLayoutUw2.Frame.ViewWindowTop;
            int right = left + UWClassicLayoutUw2.Frame.ViewWindowWidth - 1;
            int bottom = top + UWClassicLayoutUw2.Frame.ViewWindowHeight - 1;
            int insideCount = 0;
            int blackOutside = 0;

            for (int row = top - 1; row <= bottom + 1; row++)
            {
                for (int column = left - 1; column <= right + 1; column++)
                {
                    byte pixel = pixels[(row * width) + column];
                    bool inside = row >= top && row <= bottom && column >= left && column <= right;

                    if (inside && pixel > 1)
                        insideCount++;
                    else if (!inside && pixel == 0 && row != top - 1)
                        blackOutside++;
                }
            }

            Check.Str("screen: the game screen's pixels in the view other than its black and edge, its black beside or under the view",
                insideCount + " " + blackOutside, "22 8");
        }

        /// <summary>
        /// THE SCREEN'S FURNITURE (phase 3 step 1 part B): the pictures UWGameScreenUw2 places, at the
        /// sizes UE's calls give them, and the screen's places for the scroll and the command bar left
        /// in index 1 for the game to fill (the paper, the bar's picture).
        /// </summary>
        private static void CheckUw2Furniture(UWTextures textures)
        {
            string sizes = string.Empty;

            foreach (KeyValuePair<UWTexture.TextureTypes, int> picture in new[]
            {
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.COMPASS, 0),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.COMPASS, UWClassicLayoutUw2.Compass.FirstNeedle),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.POWER, 0),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.EYES, 0),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.SCRLEDGE, UWClassicLayoutUw2.MessageLog.EdgeLeftFirst),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.SCRLEDGE, UWClassicLayoutUw2.MessageLog.EdgeRightFirst),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.OPTB, 0),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.OPTB, 1),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.FLASKS, UWClassicLayoutUw2.Flasks.Empty),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.FLASKS, UWClassicLayoutUw2.Flasks.HealthFirst),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.PANELS, 0),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.BODIES, 0),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.ARMOR_M, 0),
                new KeyValuePair<UWTexture.TextureTypes, int>(UWTexture.TextureTypes.OBJECTS, 0x8C)
            })
            {
                UWTexture texture = textures.GetTextureByType(picture.Key, picture.Value);

                sizes += (texture != null ? texture.Width + "x" + texture.Height : "none") + " ";
            }

            // OPTB.GR's bar (0x4D x 0x1D in setup_icon_buttons' call), the compass face (change_sprite
            // 0x34 x 0x10), the scroll's edges 4 wide, drawn 0x1C of their rows.
            // Step 2: the empty flask (set_flask's 0x2057) and a slice, the panel's page (show's 0x4F x
            // 0x70), the body (InvDisplay[0]'s 0x24 x 0x45), an armour piece (InvDisplay[3]'s 0x21 x 0x2C),
            // an object (the key ring).
            Check.Str("screen: the furniture's pictures (compass face, first needle, gem, eyes, scroll edges, command bar plain and lit, "
                + "empty flask, flask slice, panel page, body, armour, object)",
                sizes.Trim(), "52x16 10x4 14x5 20x3 4x29 4x29 77x29 77x29 24x33 24x4 79x112 36x69 33x44 16x16");

            UWTexture screen = textures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0);

            if (screen == null || !screen.HasPixels)
                return;

            // The inventory page as init_scrgr shows it over the screen: the screen holds it already.
            UWTexture page = textures.GetTextureByType(UWTexture.TextureTypes.PANELS, 0);
            int differing = 0;

            for (int row = 0; page != null && row < page.Height; row++)
            {
                for (int column = 0; column < page.Width; column++)
                {
                    if (page.PaletteIndices[(row * page.Width) + column]
                        != screen.PaletteIndices[((UWClassicLayoutUw2.Panel.Top + row) * screen.Width) + UWClassicLayoutUw2.Panel.Left + column])
                        differing++;
                }
            }

            Check.Int("screen: the inventory page (PANELS.GR 0) against the screen's panel at 235/7 (differing pixels)", differing, 0);

            // Step 2 part B: the statistics page and the chain's four pictures of the slide; the last
            // stays drawn after it, against the chain the screen shows at rest.
            UWTexture stats = textures.GetTextureByType(UWTexture.TextureTypes.PANELS, 2);
            string chains = string.Empty;

            for (int chainIndex = 0; chainIndex < 4; chainIndex++)
            {
                UWTexture chain = textures.GetTextureByType(UWTexture.TextureTypes.CHAINS, chainIndex);

                chains += (chain != null ? chain.Width + "x" + chain.Height : "none") + " ";
            }

            UWTexture last = textures.GetTextureByType(UWTexture.TextureTypes.CHAINS, 3);
            int chainDiffering = 0;

            for (int row = 0; last != null && row < last.Height; row++)
            {
                for (int column = 0; column < last.Width; column++)
                {
                    byte pixel = last.PaletteIndices[(row * last.Width) + column];

                    if (pixel != 0 && pixel != screen.PaletteIndices[((UWClassicLayoutUw2.PanelSlide.ChainTop + row) * screen.Width)
                        + UWClassicLayoutUw2.PanelSlide.ChainLeft + column])
                        chainDiffering++;
                }
            }

            // Step 2 part C: 3DWIN.GR 0's two rows are the screen's view rows 16 and 17 from x 110 (its
            // index 0 left out), and a weapon picture holds WEAP.CM's sixteen indices (the ready sword,
            // right hand).
            UWTexture teeth = textures.GetTextureByType(UWTexture.TextureTypes.THRREDWIN, 0);
            int teethDiffering = 0;
            int teethLeft = UWClassicLayoutUw2.Frame.ViewWindowLeft + UWClassicLayoutUw2.ViewOverlay.TeethX;
            int teethTop = UWClassicLayoutUw2.Frame.ViewWindowTop + UWClassicLayoutUw2.ViewOverlay.TopY - UWClassicLayoutUw2.ViewOverlay.TeethY;

            for (int row = 0; teeth != null && row < teeth.Height; row++)
            {
                for (int column = 0; column < teeth.Width; column++)
                {
                    byte pixel = teeth.PaletteIndices[(row * teeth.Width) + column];

                    if (pixel != 0 && pixel != screen.PaletteIndices[((teethTop + row) * screen.Width) + teethLeft + column])
                        teethDiffering++;
                }
            }

            UWTexture sword = textures.GetTextureByType(UWTexture.TextureTypes.WEAPONS, UWClassicLayoutUw2.Weapon.PicturesPerHand + 27);
            int highest = 0;

            for (int at = 0; sword != null && at < sword.Width * sword.Height; at++)
                highest = System.Math.Max(highest, sword.PaletteIndices[at]);

            Check.Str("screen: the teeth (3DWIN.GR 0) against the view's first two rows (differing), the ready sword's size and highest index",
                (teeth != null ? teeth.Width + "x" + teeth.Height : "none") + " " + teethDiffering + " "
                + (sword != null ? sword.Width + "x" + sword.Height : "none") + " " + highest, "20x2 0 10x31 15");

            Check.Str("screen: the statistics page's picture, the chain's four pictures, the last chain against the screen (differing pixels)",
                (stats != null ? stats.Width + "x" + stats.Height : "none") + " " + chains + chainDiffering, "79x112 15x32 15x32 15x32 15x32 0");

            // The scroll's last row (198) is painted in the paper already, but for its two ends (x 16 and
            // 223, a darker brown: the paper's corners); the rest is left in index 1.
            Check.Str("screen: the scroll's place in the screen other than index 1 or the paper, the command bar's other than index 1 (pixels)",
                NotIndex(screen, UWClassicLayoutUw2.MessageLog.Left, UWClassicLayoutUw2.MessageLog.Top,
                    UWClassicLayoutUw2.MessageLog.Width, UWClassicLayoutUw2.MessageLog.Height, 1, (byte)UWClassicLayoutUw2.MessageLog.PaperColour) + " "
                + NotIndex(screen, UWClassicLayoutUw2.Commands.Left, UWClassicLayoutUw2.Commands.Top, 77, 29, 1, 1),
                "2 0");

            // The options panel (phase 3 step 4): the open bar, a group's unlit and lit pictures, the
            // message pictures, as UWClassicLayoutUw2.Options cuts them.
            string options = string.Empty;

            foreach (int pictureIndex in new[] { UWClassicLayoutUw2.Options.OpenBarPicture, UWClassicLayoutUw2.Options.FirstUnlitPicture,
                UWClassicLayoutUw2.Options.FirstLitPicture + 4, 13, UWClassicLayoutUw2.Options.SoundTitlePicture, 15 })
            {
                UWTexture picture = textures.GetTextureByType(UWTexture.TextureTypes.OPTBTNS, pictureIndex);

                options += (picture != null ? picture.Width + "x" + picture.Height : "none") + " ";
            }

            Check.Str("screen: the options' open bar, a group's unlit and lit pictures, the three message pictures (OPTBTNS.GR 2, 3, 12, 13, 14, 15)",
                options.Trim(), "77x29 80x116 80x116 80x65 80x65 80x65");
        }

        /// <summary>
        /// THE SECOND GAME'S CREATION (phase 3 step 5): its button pictures (the lit ones beside them), the
        /// first game's model on the second game's CHRGEN.DAT and SKILLS.DAT - the questions' answers and a
        /// fighter's base attributes and first skill choice.
        /// </summary>
        private void CheckUw2Creation(UWGameData data)
        {
            string sizes = string.Empty;

            foreach (int pictureIndex in new[] { 0, 1, 2, 3, 4, 6, 7, 0x11, 0x16 })
            {
                UWTexture picture = data.Textures.GetTextureByType(UWTexture.TextureTypes.CHRBTNS, pictureIndex);

                sizes += (picture != null ? picture.Width + "x" + picture.Height : "none") + " ";
            }

            Check.Str("creation: CHRBTNS.GR 0, 1, 2, 3, 4, 6, 7, 0x11, 0x16", sizes.Trim(),
                "67x16 67x16 67x16 35x35 35x35 145x16 35x35 31x68 27x67");

            UWCharacterGeneration generation = new UWCharacterGeneration(data.Texts, data.MiscDataFiles, Session);
            string trace = generation.IsLoaded + " |";

            generation.Begin();
            trace += generation.QuestionText + " " + string.Join("/", generation.Choices) + " |";
            generation.Choose(0);
            trace += string.Join("/", generation.Choices) + " |";
            generation.Choose(0);
            trace += generation.Choices.Count + " " + generation.Choices[0] + " |";

            data.MiscDataFiles.SkillChoices.TryGetBaseAttributes(0, out int strength, out int dexterity, out int intelligence, out int bonus);
            trace += strength + " " + dexterity + " " + intelligence + " " + bonus;

            Check.Str("creation: loaded | sex | hands | classes | the fighter's base and bonus", trace,
                "True |Choose character sex: Male/Female |Right/Left |8 Fighter |20 16 12 12");

            // Part B: a new character's PLAYER.DAT from fixed choices.
            int[] skills = new int[UWPlayerFile.SkillCount];

            skills[1] = 8;
            UWPlayerRecordUw2 newCharacter = UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Tester", CharacterClass = 5, Body = 3, IsFemale = true, IsLeftHanded = true, Difficulty = 1,
                Strength = 25, Dexterity = 15, Intelligence = 14, Attack = 9, Defense = 7, Skills = skills, MaxVitality = 35, MaxMana = 3
            });
            UWPlayerRecordUw2 back = UWPlayerRecordUw2.Read(newCharacter.ToBytes());

            Check.Str("creation: the player object's bytes | the new file read back: name, class, body, female, lefty, attributes, "
                + "vitality (workspace), maximum, mana, level, weight limit, skills 0-3, clock, easy, links",
                System.BitConverter.ToString(back.Workspace, 0, UWPlayerRecordUw2.PlayerObjectSize) + " | " + back.Name + " "
                + back.CharacterClass + " " + back.Body + " " + back.IsFemale + " "
                + back.LeftyBit + " " + back.Strength + "/" + back.Dexterity + "/"
                + back.Intelligence + " " + back.Vitality + " " + back.MaxVitality + " "
                + back.Mana + " " + back.CharacterLevel + " " + back.MaxWeight + " "
                + back.Skill(0) + "," + back.Skill(1) + "," + back.Skill(2) + ","
                + back.Skill(3) + " " + UWBinary.Read32(back.Record, UWPlayerRecordUw2.GameClockOffset).ToString("X") + " "
                + back.Record[UWPlayerRecordUw2.EasyOffset] + " " + (UWBinary.ReadU16(back.Workspace, UWInventoryWorkspace.PlayerLinkOffset) >> 6)
                // The workspace: the header and the empty record 0, as the count word 1 says (91). A workspace of the header alone
                // fails the first save with something carried.
                + " " + back.CountWord + " " + back.Workspace.Length,
                "7F-20-00-6C-00-00-00-00-23-00-00-00-00-00-00-00-00-00-00-00-00-01-00-4F-00-00-FD | Tester 5 3 True True 25/15/14 35 35 3 1 625 9,7,0,8 465000 1 0 1 99");

            // Part C: a save's place goes into the player object too, as a DOS save has it (record 30/42 fine 35/241, z 646, facing
            // 32497 -> object word 2 zpos 80 heading 3 fine 1/7, tile 30/42 at 0x16).
            newCharacter.WritePosition((30 << 8) | 35, (42 << 8) | 241, 646, 32497, 1);
            int pos = UWBinary.ReadU16(newCharacter.Workspace, UWPlayerRecordUw2.PlayerPosOffset);
            int home = UWBinary.ReadU16(newCharacter.Workspace, UWPlayerRecordUw2.PlayerHomeOffset);

            Check.Str("a save's place in the player object: zpos heading finex finey | tile x/y | low bits kept",
                (pos & 0x7F) + " " + ((pos >> 7) & 7) + " " + ((pos >> 13) & 7) + " " + ((pos >> 10) & 7) + " | "
                + ((home >> 10) & 0x3F) + "/" + ((home >> 4) & 0x3F) + " | " + (home & 0xF), "80 3 1 7 | 30/42 | 0");
        }

        /// <summary>
        /// THE CREATION'S ARRANGEMENT (UWChargenLayoutUw2, drawopt and mousopt): columns, rows, spacing,
        /// the question's and the first row's tops for the sex, the classes, the portraits and the name,
        /// the places of two answers and the answers under a few points.
        /// </summary>
        private static void CheckUw2ChargenLayout()
        {
            string Arranged(UWChargenLayoutUw2.Arrangement arrangement)
            {
                return arrangement.Columns + "x" + arrangement.Rows + " " + arrangement.Spacing + " " + arrangement.QuestionY + " " + arrangement.FirstRowY;
            }

            UWChargenLayoutUw2.Arrangement sex = UWChargenLayoutUw2.Arrange(2, 67, 16, true);
            UWChargenLayoutUw2.Arrangement classes = UWChargenLayoutUw2.Arrange(8, 67, 16, true);
            UWChargenLayoutUw2.Arrangement portraits = UWChargenLayoutUw2.Arrange(5, 35, 35, false);
            UWChargenLayoutUw2.Arrangement name = UWChargenLayoutUw2.Arrange(0, 1, 16, true);

            Check.Str("creation: sex, classes, portraits, name (columns x rows, spacing, question top, first row top)",
                Arranged(sex) + " | " + Arranged(classes) + " | " + Arranged(portraits) + " | " + Arranged(name),
                "1x2 46 127 107 | 1x8 46 187 167 | 1x5 62 195 195 | 1x0 79 107 87");

            UWChargenLayoutUw2.Place(classes, 7, out int x, out int y);
            UWChargenLayoutUw2.Place(portraits, 4, out int portraitX, out int portraitY);

            Check.Str("creation: the last class's and the last portrait's place",
                x + "," + y + " " + portraitX + "," + portraitY, "206,27 222,39");

            Check.Str("creation: the sex answer under (206,107) (272,92) (273,107) (206,91) (206,87) (205,107) (206,108)",
                UWChargenLayoutUw2.AnswerAt(sex, 206, 107) + " " + UWChargenLayoutUw2.AnswerAt(sex, 272, 92) + " "
                + UWChargenLayoutUw2.AnswerAt(sex, 273, 107) + " " + UWChargenLayoutUw2.AnswerAt(sex, 206, 91) + " "
                + UWChargenLayoutUw2.AnswerAt(sex, 206, 87) + " " + UWChargenLayoutUw2.AnswerAt(sex, 205, 107) + " "
                + UWChargenLayoutUw2.AnswerAt(sex, 206, 108), "0 0 -1 -1 1 -1 -1");
        }

        /// <summary>
        /// THE OPTIONS PANEL'S MODEL (UWOptionsPanelUw2, phase 3 step 4) through a walk of its groups: the
        /// group, the lit button and the message row after each step, and what a press asks the game to do.
        /// </summary>
        private static void CheckUw2OptionsPanel()
        {
            UWOptionsPanelUw2 panel = new UWOptionsPanelUw2 { DetailLevel = 2, MusicOn = true, SoundOn = true };
            System.Text.StringBuilder trace = new System.Text.StringBuilder();

            void LfStep(string what)
            {
                trace.Append(what).Append(':').Append(panel.Group).Append(',').Append(panel.Highlight).Append(',').Append(panel.MessageRow).Append(' ');
            }

            void LfPress(int button)
            {
                UWOptionsPanelUw2.Outcome outcome = panel.Press(button);

                trace.Append(outcome.Action).Append(outcome.Value).Append(' ');
                LfStep("p" + button);
            }

            panel.Open(UWOptionsPanelUw2.GroupEnum.Game);
            LfStep("open");
            LfPress(4);
            LfPress(5);
            LfPress(6);
            panel.Move(-1);
            LfStep("up");
            LfPress(5);
            panel.Move(1);
            LfStep("down");
            LfPress(3);

            Check.Str("options: game, detail (High), Very High, back, up, quit, down, no",
                trace.ToString().Trim(),
                "open:Game,0,-1 None0 p4:Detail,4,2 SetDetail3 p5:Detail,5,3 None0 p6:Game,0,-1 up:Game,6,-1 None0 p5:Quit,3,-1 down:Quit,2,-1 Close0 p3:Quit,3,-1");

            trace.Clear();
            panel.Open(UWOptionsPanelUw2.GroupEnum.Game);
            LfPress(1);
            panel.Move(-1);
            LfStep("up");
            LfPress(3);
            panel.OpenMusicSound(true);
            LfStep("sound");
            LfPress(3);
            LfPress(4);
            LfPress(0);
            LfPress(2);

            Check.Str("options: restore, up, slot 3, the sound page, off, done, save, slot 2",
                trace.ToString().Trim(),
                "ListSaves0 p1:File,1,1 up:File,5,1 Restore3 p3:File,3,1 sound:MusicSound,2,3 SetSound0 p3:MusicSound,3,2 None0 p4:Game,0,-1 ListSaves0 p0:File,3,-1 Save2 p2:File,2,-1");

            Check.Str("options: the button under (0, 0), (0, 111), (0, 112), (81, 0), (-1, 0) from the click area's corner",
                UWOptionsPanelUw2.ButtonAt(0, 0) + " " + UWOptionsPanelUw2.ButtonAt(0, 111) + " " + UWOptionsPanelUw2.ButtonAt(0, 112) + " "
                + UWOptionsPanelUw2.ButtonAt(81, 0) + " " + UWOptionsPanelUw2.ButtonAt(-1, 0), "6 0 -1 -1 -1");
        }

        private static int NotIndex(UWTexture screen, int left, int top, int width, int height, byte index, byte also)
        {
            int other = 0;

            for (int row = top; row < top + height && row < screen.Height; row++)
            {
                for (int column = left; column < left + width && column < screen.Width; column++)
                {
                    byte pixel = screen.PaletteIndices[(row * screen.Width) + column];

                    if (pixel != index && pixel != also)
                        other++;
                }
            }

            return other;
        }

        /// <summary>
        /// THE CONTAINERS' MASKS (phase 3 step 3 part C) through the second game's variant over its own
        /// OBJECTS.DAT: the key ring (0x8C) takes a key and the key ring, not a scroll; the quiver takes an
        /// arrow and a wand, not the plain stone; the rune bag a runestone; the food mask an apple, not a
        /// bottle of ale. Each container's mask is printed as the data has it.
        /// </summary>
        private static void CheckUw2ContainerMasks(UWObjectClassProperties classes)
        {
            IUWInventoryVariant variant = UWGameProfiles.Uw2.Inventory;
            List<string> masks = new List<string>();
            int keyRing = -1, quiver = -1, runes = -1, food = -1;

            for (int id = 0x80; id <= 0x8F; id++)
            {
                if (!classes.TryGetContainer(id, out UWObjectClassProperties.Container entry))
                    continue;

                masks.Add(id.ToString("X") + ":" + entry.ObjectMask.ToString("X"));

                if (entry.ObjectMask == UWInventoryVariantUw2.KeysMask && keyRing < 0)
                    keyRing = entry.ObjectMask;
                if (entry.ObjectMask == UWInventoryVariantUw2.MissilesMask)
                    quiver = entry.ObjectMask;
                if (entry.ObjectMask == UWInventoryVariantUw2.RunesMask)
                    runes = entry.ObjectMask;
                if (entry.ObjectMask == UWInventoryVariantUw2.FoodMask)
                    food = entry.ObjectMask;
            }

            System.Func<int, int, string> takes = (mask, id) =>
                variant.MatchesContainerMask(mask, new UWObject((ushort)id), classes) ? "1" : "0";

            Check.Str("containers: the masks by id, then key ring (key, key ring, scroll), quiver (arrow, wand, stone), rune bag (rune), food (apple, ale)",
                string.Join(" ", masks) + " | " + takes(keyRing, 0x101) + takes(keyRing, 0x8C) + takes(keyRing, 0x13A) + " "
                + takes(quiver, 0x12) + takes(quiver, 0x98) + takes(quiver, 0x13) + " " + takes(runes, 0xE8) + " "
                + takes(food, 0xB0) + takes(food, 0xBB),
                "80:FFFF 81:FFFF 82:FFFF 83:FFFF 84:FFFF 85:FFFF 86:FFFF 87:FFFF 88:202 89:202 8A:FFFF 8B:FFFF 8C:204 8D:201 8E:203 8F:200 | 110 110 1 10");
        }

        private static void CheckUw2CritterArt(UWCritterArtUw2 art)
        {
            Check.Bool("critters: AS.AN, CR.AN and PG.MP read whole", art != null && art.IsLoaded, true);

            if (art == null || !art.IsLoaded)
                return;

            SortedSet<int> maps = new SortedSet<int>();
            int types = 0;

            for (int type = 0; type < UWCritterArtUw2.TypeCount; type++)
            {
                int map = art.MapOf(type);

                if (map == UWCritterArtUw2.NoMap)
                    continue;

                types++;
                maps.Add(map);
            }

            Check.Str("critters: the creature types with a critter map (all but one), the maps they use (all 32)",
                types + " " + maps.Count, "63 32");

            int frames = 0;
            int sequences = 0;
            int lengthsAgree = 0;
            SortedSet<int> formats = new SortedSet<int>();
            List<string> missing = new List<string>();

            foreach (int map in maps)
            {
                for (int sequence = 0; sequence < UWCritterArtUw2.SequenceCount; sequence++)
                {
                    int length = art.SequenceLength(map, sequence);

                    if (length == 0)
                        continue;

                    sequences++;

                    bool same = true;

                    for (int angle = 0; angle < UWCritterArtUw2.AngleCount; angle++)
                    {
                        byte[] steps = art.SequenceBytes(map, sequence, angle);

                        same &= steps[UWCritterArtUw2.SequenceLengthByte] == length;

                        for (int step = 0; step < length && step < UWCritterArtUw2.SequenceLengthByte; step++)
                        {
                            UWCritterArtUw2.Frame frame = art.GetFrame(map, steps[step]);

                            if (frame == null || frame.Pixels == null || frame.Pixels.Length != frame.Width * frame.Height)
                            {
                                if (missing.Count < 8)
                                    missing.Add(map + "/" + sequence + "/" + angle + "/" + steps[step]);

                                continue;
                            }

                            frames++;
                            formats.Add(frame.Format);
                        }
                    }

                    lengthsAgree += same ? 1 : 0;
                }
            }

            Check.Str("critters: every used map's sequences, each step's frame in the page PG.MP names, decoded to its size (missing: map/sequence/angle/frame)",
                string.Join(" ", missing), string.Empty);
            Check.Str("critters: the sequences with frames (256), those whose eight angles all carry the count in byte 7 (248), the steps drawn, the formats (6 and 8)",
                sequences + " " + lengthsAgree + " " + frames + " " + string.Join(",", formats),
                "256 248 10544 6,8");
            Check.Str("critters: the page names (map 0o21 page 3, map 0 page 0)",
                UWCritterArtUw2.PageFileName(0x11, 3) + " " + UWCritterArtUw2.PageFileName(0, 0), "CR21.03 CR00.00");
        }
    }
}

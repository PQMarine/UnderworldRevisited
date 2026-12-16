using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited
{
    /// <summary>
    /// Project-wide settings. Among other things, replaces the hard-wired path
    /// "C:\UW\DATA" that used to sit directly in the loading code.
    /// </summary>
    public sealed class UWSettings : ScriptableObject
    {
        /// <summary>Name in the Resources folder, so the runtime can reach it without a scene reference.</summary>
        public const string ResourceName = "UWSettings";

        /// <summary>File by which a valid data directory is recognised.</summary>
        public const string MarkerFile = "LEV.ARK";

        /// <summary>
        /// THE GAME THE PLAYER RUNS (UW2 plan phase 0 step 3, 2026-10-28): the profile the paths below
        /// are resolved for, each game's kept apart, and the one the level loader builds its data
        /// for. The first game's until the switch (step 5) sets it from the menus.
        ///
        /// The value before UWLevelLoader.Start sets it (UWGameSwitch.Chosen, at every scene start before any data is read)
        /// is named here as the first game's, on purpose (phase B step 2, 2026-11-28): the choice is read in one place, at
        /// the start, where a game the installation lacks is logged and replaced.
        /// </summary>
        public static IUWGameProfile Game { get; set; } = UWGameProfiles.Uw1;

        /// <summary>Whether the running game is the first: the developer's overrides below (DataPath,
        /// SavegameFolder) name the first game's folders, as they did before there was a second.</summary>
        private static bool fIsFirstGame()
        {
            return Game.Game == UWGame.Uw1;
        }

        /// <summary>The DEVELOPER'S override of the game folder (cleanup step 8.8, 2026-10-24: one of
        /// the values the asset and settings.json both hold). The player's choice from the setup
        /// screen is UWUserSettings.GogInstallPath; this one wins when set (fResolveGogDataPath),
        /// so it stays empty in the shipped asset.</summary>
        [Tooltip("The GOG installation of Ultima Underworld (the folder with game.gog) or game.gog itself. The game data is extracted from the image once into a local cache. Used when DataPath is empty or invalid. Empty: common GOG installation folders are searched.")]
        public string GogInstallPath = string.Empty;

        [Tooltip("Optional: a directory with the first game's already extracted files (LEV.ARK, STRINGS.PAK, ...), with CRIT, CUTS, SOUND and UW.EXE next to it. Takes precedence over GogInstallPath when valid.")]
        [SerializeField]
        [UnityEngine.Serialization.FormerlySerializedAs("DataPath")]
        private string mDataPath = string.Empty;

        /// <summary>
        /// The DATA folder the game loads from: DataPath from the settings if it is valid,
        /// otherwise the DATA folder extracted from the GOG image (see UWDataImport.Install.UWGogInstall),
        /// or the DATA folder the environment variable UW_DATA names when nothing is configured.
        /// </summary>
        public string DataPath
        {
            get
            {
                if (fIsFirstGame() && IsValidDataPath(mDataPath))
                    return mDataPath;

                string lsExtracted = fResolveGogDataPath();

                return lsExtracted ?? (fIsFirstGame() ? mDataPath : null);
            }
            set
            {
                mDataPath = value;
            }
        }

        [Tooltip("The first game's folder that holds the save game folders SAVE1 to SAVE4, e.g. the UNDEROM1 folder of the GOG installation. Empty: that UNDEROM1 folder when the data comes from game.gog, otherwise the folder above the data folder, as in the original installation. The game no longer loads a save game at launch - loading happens from the main menu only.")]
        public string SavegameFolder = string.Empty;

        // DiagnosticSavegamePath went with the editor's automap dump (cleanup 9.2, 2026-10-25):
        // `uwdump automap --save <folder>` reads any save game's map.
        [Header("Diagnostics only")]
        [Tooltip("Pretends no game was found, so the first-run setup screen appears even though the GOG installation would be detected. Only until a folder is chosen there; delete settings.json in the persistent data folder to see it again.")]
        public bool ForceFirstRunSetup;

        // Music and sound - on or off and the two volumes - were held here too until cleanup step
        // 8.8 (2026-10-24): a live copy that UWSoundOptions filled from settings.json and that
        // UWAudioMixer read. The mixer asks UWSoundOptions now; settings.json (UWUserSettings) is
        // the one home of the four values, and the asset no longer carries them.

        [Tooltip("Point keeps the hard pixel edges of the original.")]
        public FilterMode TextureFilterMode = FilterMode.Point;

        /// <summary>
        /// Which path determines the colour of a pixel.
        ///
        /// MEANT TO BE SWITCHABLE, so it can become an option later. Both paths use the
        /// same meshes, the same UVs and the same slice layout - geometry and object
        /// placement notice nothing of the switch. Only the textures and the materials
        /// have to be swapped.
        ///
        /// WHAT HAS TO BE SWITCHED TOGETHER:
        ///
        ///   1. Texture array UWTextureArrayBuilder.Build versus BuildIndexed.
        ///   2. Materials     UW/Dungeon versus UW/DungeonPalette, likewise Billboard and
        ///                    Decal, once palette versions of them exist.
        ///   3. Light         the palette path has no point lights. The player light
        ///                    must be off, ambient floor and near-range capping are dropped.
        ///   4. Animation     UWAnimatedTextures copies water and lava frames into the
        ///                    slices and must not run in the palette path - there the
        ///                    rotation table turns through a single shader value.
        ///   5. Per frame     UWShadePalette.ApplyGlobals with light level and rotation step.
        ///
        /// Holding both texture sets at once costs memory. Whoever wants to switch while
        /// the game is running is best off building the second one at the first switch.
        /// </summary>
        public enum RenderModeEnum
        {
            /// <summary>Palette indices in the textures, lighting through SHADES.DAT and
            /// LIGHT.DAT as in the original. See UWShadePalette.</summary>
            Palette = 1,

            /// <summary>Lit by URP, with relief, specular highlights, glow and the rest -
            /// every one of them adjustable on its own below, so turning them all off gives
            /// the plain URP look. See UWRemasterRenderPath and
            /// UWTextureArrayBuilder.BuildNormals.</summary>
            Remastered = 2
        }

        /// <summary>Which curve brings the brightness values to the screen (Remastered
        /// mode only).</summary>
        public enum RemasterTonemappingEnum
        {
            Off,

            Neutral,

            Aces
        }

        [Tooltip("Palette computes like the original via palette indices, light level and distance. Remastered lights with URP; every one of its effects can be turned off on its own below.")]
        public RenderModeEnum RenderMode = RenderModeEnum.Palette;

        // Which path draws right now is not this setting but UWRenderPathHost.Mode (cleanup step
        // 6.5, 2026-10-24; IsRemasteredActive here until then): the detail level switches the path
        // at once, and the host follows this value - otherwise ground shadows, lights, relief and
        // torch shadows would stay on (per user, 2026-09-13).

        /// <summary>
        /// Counts the changes of these values (cleanup step 6.5, 2026-10-24): what is pushed into a
        /// material from them (UWRemasterRenderPath) is pushed again only when it moved, not every
        /// frame. The detail level writes the values in one place (UWGraphicsDetail.EffectValues
        /// .WriteTo, which marks it), an Inspector edit in the editor marks it through OnValidate;
        /// nothing else writes them.
        /// </summary>
        public int Revision { get; private set; }

        /// <summary>Marks the values as changed (see Revision).</summary>
        public void MarkChanged()
        {
            Revision++;
        }

        private void OnValidate()
        {
            Revision++;
        }

        [Tooltip("Ambient floor, so that unlit corners are not completely black.")]
        [Range(0f, 1f)]
        public float AmbientFloor = 0.08f;

        [Tooltip("Caps the contribution of individual point lights (torches) at close range, so walls right next to a light source do not burn out.")]
        [Range(0.3f, 5f)]
        public float PointLightCap = 1f;

        [Header("Remastered")]

        [Tooltip("How steep the relief from the height map (UWHeightMapBuilder) turns out. Since the height spans 0 to 1 instead of only varying by a third, 4 is too much: the joint edges tilted almost horizontal and went black. 2 is clearer than 1.2 (per user: less pronounced than hoped). Takes effect when BUILDING the normal array; a change while the game runs rebuilds it (takes a moment).")]
        [Range(0.5f, 12f)]
        public float RemasterHeightStrength = 2f;

        [Tooltip("How strongly the relief acts in the shader. 0 is flat, i.e. the plain URP look without relief.")]
        [Range(0f, 4f)]
        public float RemasterNormalStrength = 1f;

        [Tooltip("Strength of the specular highlight on walls and floor. Only this makes the relief visibly move along with the torch.")]
        [Range(0f, 2f)]
        public float RemasterSpecularStrength = 1.2f;

        [Tooltip("Sharpness of the specular highlight. High values give a small, hard reflection, low values a broad sheen.")]
        [Range(1f, 128f)]
        public float RemasterSpecularPower = 24f;

        [Tooltip("Strength of the glow around bright spots (torches, lava). 0 switches it off.")]
        [Range(0f, 3f)]
        public float RemasterBloomIntensity = 0.35f;

        [Tooltip("Brightness above which something glows. Lower means moderately bright surfaces glimmer too.")]
        [Range(0f, 3f)]
        public float RemasterBloomThreshold = 1.1f;

        [Tooltip("How far the glow bleeds out.")]
        [Range(0f, 1f)]
        public float RemasterBloomScatter = 0.7f;

        [Tooltip("Ambient occlusion: dark corners and joints. Strength and radius are in the renderer file UWUniversalRenderer at the ScreenSpaceAmbientOcclusion feature - URP keeps them internal.")]
        public bool RemasterAmbientOcclusion = true;

        [Tooltip("How much a surface reflects HEAD-ON. 0.04 is the physical value for stone - with it the highlight from a torch at the eye is almost invisible. Higher makes it visible; from about 0.2 everything looks polished or wet.")]
        [Range(0.01f, 0.4f)]
        public float RemasterSpecularBase = 0.06f;

        [Tooltip("How far the light wraps around the edges of the relief. 0 is hard Lambert - flanks facing away from the light go pitch black. Higher fills them in, as if there were scattered light.")]
        [Range(0f, 1f)]
        public float RemasterWrapLighting = 0.35f;

        [Tooltip("How rough the surfaces are. Roughness is stored per pixel in the texture (derived from its grain); this slider multiplies it. Lower means smoother and thus glossier - above 1 everything turns matte.")]
        [Range(0f, 2f)]
        public float RemasterRoughness = 1f;

        [Tooltip("How deep the walls appear (parallax, in fractions of a texture tile). 0 switches it off. It costs computation per pixel.")]
        [Range(0f, 0.2f)]
        public float RemasterParallaxDepth = 0.03f;

        [Tooltip("How many height levels the relief is rounded to. Few levels suit the hard pixels and look calmer in motion than a stepless relief.")]
        [Range(1f, 16f)]
        public float RemasterParallaxLevels = 4f;

        [Tooltip("Maximum number of steps the view ray takes. More means cleaner edges and more computation.")]
        [Range(4f, 48f)]
        public float RemasterParallaxSteps = 16f;

        [Tooltip("Reverses the direction of the parallax - for comparison only. Correct is OFF, since the handedness of the tangent frame is right (2026-09-13).")]
        public bool RemasterParallaxInvert = false;

        [Tooltip("How dark the relief's self-shadow gets: stones cast shadows into the joints, and the shadow moves with the light. 0 switches it off. Costs eight texture reads per pixel and light.")]
        [Range(0f, 1f)]
        public float RemasterSelfShadow = 0.8f;

        [Tooltip("How tall the relief counts for the self-shadow, in fractions of a texture tile (64 texels). Higher means longer shadows.")]
        [Range(0.001f, 0.1f)]
        public float RemasterSelfShadowDepth = 0.1f;

        [Tooltip("Maximum distance the shadow ray travels, in fractions of a texture tile. 0.15 is just under ten texels.")]
        [Range(0.01f, 0.3f)]
        public float RemasterSelfShadowReach = 0.15f;

        [Tooltip("How quickly the shadow becomes fully dark. Higher means hard edges, lower a soft falloff.")]
        [Range(0.5f, 16f)]
        public float RemasterSelfShadowSoftness = 10f;

        [Tooltip("How strongly recessed spots (joint rims, set-back stones) are permanently darkened, regardless of light direction. Also works with the light in hand, where the self-shadow disappears behind the stones.")]
        [Range(0f, 1f)]
        public float RemasterCavity = 0.8f;

        [Tooltip("How strongly lava glows by itself. It is recognised by palette range 16 to 23 - the same colours the original rotates.")]
        [Range(0f, 4f)]
        public float RemasterEmissiveStrength = 1f;

        [Tooltip("Torches, candles, lanterns, campfires, fire elementals, light stones, mushrooms and orbs become real light sources. In the original only the player's torch gives light - this is an intended deviation, in this mode only.")]
        public bool RemasterTorchLights = true;

        [Tooltip("Point lights cast shadows: the player light, the larger fires (torch, lantern, campfire) and the orbs. Costs computation.")]
        public bool RemasterTorchShadows = true;

        [Tooltip("How bright the player light's shadows are: 0 black, 1 no shadow. The light's shadow strength is one less this.")]
        [Range(0f, 1f)]
        public float RemasterShadowBrightness = 0.1f;

        [Tooltip("This many torches and fires in the world cast shadows at the same time - the ones nearest the player. Each shadowed point light needs six shadow maps; previously all of them cast shadows, and URP had to squeeze up to 18 maps into the atlas (stutter). The player light does not count.")]
        [Range(0, 8)]
        public int RemasterMaxShadowLights = 2;

        [Tooltip("Lava lights its surroundings - one light per three tiles, at most 48 per level.")]
        public bool RemasterLavaLights = true;

        [Tooltip("Factor on the player's CARRIED light. It was built for the mode in which it is the only light source, and otherwise outshines the placed lights.")]
        [Range(0f, 2f)]
        public float RemasterCarriedLightFactor = 0.6f;

        [Tooltip("Where a torch or candle shines, relative to the player centre (y up, z forward; the eye sits at y 20, the body has radius 12). x is the distance to the side: it shines on the side of the hand place it burns in (right hand or right shoulder right, left ones left), on the pointer from the main hand. To the side rather than at the eye, so the light casts shadows you can see. Keep horizontal values below 12, otherwise at a wall the light pokes into the wall.")]
        public Vector3 RemasterHandLightOffset = new Vector3(9f, 8f, 7f);

        [Tooltip("Where a lantern shines: at the belt, in front of the belly. x is the distance to the side: the side of the hand place it burns in, on the pointer the main hand's.")]
        public Vector3 RemasterBeltLightOffset = new Vector3(3f, -4f, 9f);

        [Tooltip("Where a light spell shines (In Lor and similar, when it is brighter than a carried light): in the hand that is not the weapon hand, the left one for a right-handed character. x is the distance to the side.")]
        public Vector3 RemasterMagicLightOffset = new Vector3(-8f, 10f, 6f);

        [Tooltip("How strongly the bright spots of glowing sprites glow themselves (flames, light stones, mushrooms, orbs). 0 switches it off.")]
        [Range(0f, 3f)]
        public float RemasterSpriteGlow = 1f;

        [Tooltip("How strongly the LIGHT of open fire flickers - placed torches, candles, campfires, fire elementals and the torch or candle in hand. The lantern burns behind glass and hardly flickers.")]
        [Range(0f, 0.8f)]
        public float RemasterFireFlicker = 0.35f;

        [Tooltip("By how many units the light of open fire jitters. This makes the shadows dance; a tile is 64 units wide.")]
        [Range(0f, 6f)]
        public float RemasterFireJitter = 1.5f;

        [Tooltip("How strongly the GLOW OF THE SPRITE of a fire flickers along. Only very slightly - a pulsing flame image looks odd, whereas the light may flicker strongly (per user, 2026-09-12).")]
        [Range(0f, 0.3f)]
        public float RemasterSpriteFlicker = 0.06f;

        [Tooltip("How many sparks rise from open fire (torch, candle, campfire, fire elemental). 0 switches them off.")]
        [Range(0f, 3f)]
        public float RemasterFireSparks = 1f;

        [Tooltip("How dense the smoke above open fire is. 0 switches it off.")]
        [Range(0f, 1f)]
        public float RemasterFireSmoke = 0.6f;

        [Tooltip("How much dust floats in the air in front of the player. It is only visible where light falls. 0 switches it off.")]
        [Range(0f, 3f)]
        public float RemasterDust = 1f;

        [Tooltip("How dark the soft spot under creatures and items is. The AO already darkens a bit around the feet, hence restrained. 0 switches it off.")]
        [Range(0f, 1f)]
        public float RemasterGroundShadow = 0.65f;

        [Tooltip("Size of the ground shadow relative to the width of the object (for creatures, their footprint).")]
        [Range(0.3f, 3f)]
        public float RemasterGroundShadowSize = 1.2f;

        [Tooltip("Factor on the brightness of all additional lights.")]
        [Range(0f, 3f)]
        public float RemasterLightBrightness = 1f;

        [Tooltip("How bright and dark values reach the screen. Neutral keeps the colours, ACES gives a filmic contrast.")]
        public RemasterTonemappingEnum RemasterTonemapping = RemasterTonemappingEnum.Neutral;

        [Tooltip("Demastering: the Remastered lighting decides only how bright a pixel is, its colour comes from the original's light table for its palette index (UWHallucination.hlsl). Bloom and tonemapping stay out of it.")]
        public bool RemasterDemaster;

        [Tooltip("Which sub-tile number the tile centre means. 3.5 is the centre of the eight sub-tiles and measured against the original: the secret door on 35/58 with sub-tile 0 stands exactly four wall texture pixels from the tile edge, and (0 - 3.5) times eight gives exactly minus 28, i.e. four units in front of the edge at 32.")]
        [Range(3f, 4f)]
        public float DoorSubTileReference = DefaultDoorSubTileReference;

        /// <summary>The measured reference point, also used where no settings asset exists
        /// (editor tools, see UWObjectSpawner.fGetDoorTranslation).</summary>
        public const float DefaultDoorSubTileReference = 3.5f;

        [Tooltip("Places doors at their sub-tile position instead of always in the tile centre. Applies equally to door leaf, frame, portcullis and secret doors.")]
        public bool UseDoorSubTilePosition = true;

        [Tooltip("On every swing, logs what the ray hit and how far away it was. Debugging only.")]
        public bool LogAttacks;

        [Tooltip("Position of the eyes at the top edge, measured from the centre of the top screen edge in original pixels. Y is negative downwards.")]
        public Vector2 EyesPosition = new Vector2(0f, -8f);

        [Tooltip("How long the eyes show the state of the enemy that was hit (seconds). A new hit resets the time.")]
        public float EyesSeconds = 4f;

        [Tooltip("Duration of the eyes fading in and out (seconds).")]
        public float EyesFadeSeconds = 0.3f;

        [Tooltip("Frames per second when the eyes play their frame sequence on a colour change.")]
        public float EyesFramesPerSecond = 8f;

        [Tooltip("Fine offset of the hit effect relative to the enemy's body centre (world units, negative downwards). The centre is the starting point, the variation comes on top.")]
        public float HitEffectHeightOffset;


        [Tooltip("Random height variation of the hit effect in world units. The value is afterwards clamped back into the enemy's extent, so the effect stays visible.")]
        public float HitEffectHeightVariation = 8f;

        [Tooltip("Delay between the blow and the visible hit effect (seconds) - in the original it appears when the weapon animation reaches the middle of the screen.")]
        public float HitEffectDelaySeconds;

        [Tooltip("How long a blood splatter is visible on a hit (seconds).")]
        public float HitEffectSeconds = 0.6f;

        [Tooltip("How far the impact flash on an OBJECT (barrel, chest, door) is pulled towards the player, in world units (a tile is 64). Without it the flash sits in the middle of the barrel and the model hides it. Creatures are not affected - their effect stays on the figure.")]
        public float HitEffectTowardsPlayer = 12f;

        [Header("Water and lava")]
        [Tooltip("View height while swimming above the tile's floor height. The user's first estimate was 16 to 32; readjusted to 20 in comparison with the original. 17 since 2026-09-17 from UW.EXE: the camera sits 0xA4 above the body (seg034_2F89_BCD, 41 units), swimming subtracts the swim counter, which starts at 0x60 (24 units, per UnderworldGodot); failed swimming checks raise it further and the view sinks towards about 11.")]
        public float SwimViewHeight = 17f;

        [Tooltip("How strongly the view sways while swimming without skill (units up and down). Halved on 2026-09-16: at 8 the view went so deep at the bottom of the sway that a lurker in front of it looked as if it were floating above the water.")]
        public float SwimSwayUnskilled = 4f;

        [Tooltip("How strongly the view still sways at full swimming skill.")]
        public float SwimSwaySkilled = 1f;

        [Tooltip("Sways per second.")]
        public float SwimSwayFrequency = 0.5f;

        [Tooltip("How far the image tilts sideways while swimming without skill, in degrees. Small in the original, but faster than the up and down (per user, 2026-09-01).")]
        public float SwimRollUnskilled = 1.5f;

        [Tooltip("How far the image still tilts at full swimming skill.")]
        public float SwimRollSkilled = 0.3f;

        [Tooltip("Tilts per second. Considerably faster than the up and down.")]
        public float SwimRollFrequency = 2.5f;

        [Tooltip("Classic scheme: keys 1 (down) and 3 (up) tilt the view by this many degrees per step, 2 levels it again. The original's 0x400 of 0x10000, 5.625 degrees (Underworld Exhumed uw1 game/PLAYER.C chg_plys, mvcheck's step; per user 2026-10-29, after 15 since 2026-09-13).")]
        [Range(1f, 30f)]
        public float ClassicLookStepDegrees = 5.625f;

        [Tooltip("Classic scheme: this many steps per direction. The original's four, up to its bound 0x1000, 22.5 degrees (chg_plyp; per user 2026-10-29, after three since 2026-09-13).")]
        [Range(1, 6)]
        public int ClassicLookSteps = 4;


        [Tooltip("How fast the view follows the target height, in units per second. Mainly affects the transition when entering and leaving.")]
        public float SwimViewFollowSpeed = 60f;

        [Tooltip("Swimming skill value at which speed and view steadiness are fully maxed out.")]
        public float SwimSkillForFullEffect = 15f;

        // The lava's interval, chance and damage (LavaDamageInterval, LavaDamageChance, LavaDamage),
        // the Void's VoidEffectTicksPerSecond, the swing's AttackChargeStepSeconds and the
        // ResistBlowsAddsArmour switch were rules, not rendering: since cleanup phase 10 (2026-10-26)
        // they are the rule set's vitals.lava.*, vitals.void.ticksPerSecond,
        // combat.player.chargeStepMilliseconds (chargeStepTicks since 2026-12-09) and combat.resistBlowsAddsArmour, set by a rules.json
        // beside settings.json (UWRules). An old asset that still holds the fields loads as before;
        // Unity skips the unknown values.

        [Header("Creatures")]
        [Tooltip("Writes every experience gain to the console. Levelling up is otherwise hard to observe, because it happens rarely.")]
        public bool LogExperience = true;

        // The cadence, speed scale, attack range and the wander and withdraw timers that used
        // to live here are gone since 2026-09-20: the creature brain
        // (UWCritterBrain) takes all of them from the original - the 16-slot clock, the
        // speed bytes of the creature table, the melee distances of NPC_Goal5_Attack. What
        // stays is the physics substitute: the clearances below.

        [Tooltip("Additional distance a creature keeps from diagonal walls. Diagonals need more than straight walls, because the creature's image follows the camera and overlaps a 45-degree wall differently at every rotation. 22 since 2026-09-28 (was 24): the original tests the corners of a box of the COMOBJ radius (2 eighths, 16 units), which against a 45-degree wall is 16 * 1.41 = 22.6 - and a diagonal corridor of two slant tiles is 45.25 wide, so 24 on each side shut every one of them (per user: Biden stuck at level 4, 15/33).")]
        public float CritterDiagonalClearance = 22f;

        [Tooltip("World units per radius point from COMOBJ.DAT. Every creature has radius 2 there. Larger values make creatures wider - then you can no longer get past a figure in a one-tile passage. 4 since 2026-09-17 (was 6, as wide as the player): in a SAVE4 of the original the player stood 20.25 units in front of Drog (player fine 64/160 on 13/35, Drog at eighths 2/2 plus 0xF), and our box of half width 12 plus the player radius 12 pushed the loaded player 4 units back, which made Drog look a quarter too small (per user with screenshots and the F1 position 816 / 2252 instead of 2248). With 4 the two may come within 20 units. Both have radius 2 in COMOBJ.DAT (goblin 71, adventurer 127), so the original evidently does not treat the radii as solid circles.")]
        public float CritterRadiusScale = 4f;

        [Tooltip("Distance a creature keeps from solid tiles (world units, 64 = one tile). Its image turns to face the camera and would otherwise partly stick into the wall. 0 switches the distance off.")]
        public float CritterWallClearance = 16f;

        [Tooltip("Health and mana flask fill animation after the resurrection: seconds per flask level (12 levels). 0.25 s as observed in the original (per user, 2026-09-14).")]
        [Range(0f, 0.5f)]
        public float FlaskFillStepSeconds = 0.25f;

        [Tooltip("Pull into the moongate at the end: seconds per step (64 steps). UW.EXE draws one frame per step without a wait; the original's frame rate is taken as 15 frames per second (per user, 2026-09-14: 0.1 too slow, one step per frame at 60 fps far too fast). 0 = one step per frame.")]
        [Range(0f, 0.2f)]
        public float MoongateStepSeconds = 1f / 15f;

        [Tooltip("Void creatures (level 9, goal 0xB): drift speed in world units per second. The reference sets speed 4 - not verified in world units, eyeballed.")]
        [Range(0f, 64f)]
        public float VoidCreatureDriftSpeed = 8f;

        [Tooltip("Void creatures: at most this far (in tiles) from the starting point. The reference does not limit this explicitly.")]
        [Range(0f, 3f)]
        public float VoidCreatureDriftRadius = 0.5f;

        [Tooltip("Void creatures: a new random direction this often (seconds) - in the reference once per AI pass.")]
        [Range(0.05f, 5f)]
        public float VoidCreatureTurnSeconds = 0.5f;

        [Tooltip("Distance a creature keeps from drops (world units): spots where the floor lies lower than it can climb. In the original creatures avoid the edge (per user, 2026-09-12: in our version a goblin on a ramp slid along the edge). Larger than the wall clearance, because a fall is worse than a wall.")]
        public float CritterDropClearance = 24f;

        [Tooltip("Distance a WATER creature (the lurker) keeps from the shore, in world units. Stepping onto land is refused anyway; this keeps it from pressing against the bank, where half its picture would lie on dry ground (per user on the original, 2026-09-13). 0 switches it off.")]
        public float CritterShoreClearance = 16f;

        [Tooltip("Smallest collider height of a creature, in world units (one unit per picture pixel). The player climbs anything up to 16 units, so a flesh slug (15 pixels) or a rotworm (17) would be a step to walk onto instead of a body to bump into.")]
        public float CritterMinimumColliderHeight = 24f;

        [Tooltip("How far a water creature is lifted above the tile floor, in world units. The painted ripple in its image lies three to four rows below the ground point, so at 0 the creature sits too deep. 10 was measured in the game: on level 1 the water tile floor is 16 and the lurker fits at y 26 (per user in the scene view, 2026-09-16). Negative sinks it. 0 since 2026-09-17: in the original a lurker lies exactly on the water floor (SAVE4, z 8 on floor 1), and its image is no longer cut off because the water floor no longer covers it (see UWOwnTile.hlsl). The lift of 10 made it look as if floating in front of walls.")]
        public float SwimmerHeightOffset = 0f;

        [Tooltip("Distance a WATER creature keeps from a HIGH edge - a solid tile or a floor more than one height level above the water - in world units. Larger than the shore distance, because against a wall rising out of the water the creature looked as if it were floating (per user, 2026-09-16). 24 since 2026-09-17: in a SAVE4 of the original a lurker pressed against a wall lay at ypos 5, 17 to 24 units from it; the floating came from the height, not from the distance. Like the shore distance it is a direction rule: it may not get closer than it already is.")]
        public float SwimmerHighEdgeClearance = 24f;

        [Tooltip("The same for a WATER creature, and it has to be considerably larger. You fight a lurker from the SHORE, which lies one floor level (16 units) above the water. Standing there the player climbs another 16, so anything whose top is at or below the water floor plus 32 can be walked onto. A whole tile of 64 leaves a clear margin - in the original you cannot stand on a lurker from the shore either (per user, 2026-09-16).")]
        public float SwimmerMinimumColliderHeight = 64f;

        [Tooltip("Vertical scale of creature images around their ground point; the width stays one unit per pixel. 1.3 since 2026-09-17: Drog on level 1 (SAVE4) stood at the same spot as in the original but looked squashed (per user with screenshots: he has to get bigger in any case). Measured about 1.35 from the screenshots, which was too much by eye; 1.25 still a little, 1.2 per user - all judged with square pixels. With DisplayAs4By3 on both screenshots side by side (Drog seen from behind in a corridor, same frame) he was as wide as in the original but about 8 percent shorter and looked bulkier (per user), so 1.3. Since 2026-10-29 the original's 1.25, its 4:5 (UWSpriteScale, in_scalebm; per user: keep to the original). Takes effect for frames built after the change, so reload the level.")]
        public float CritterSpriteHeightScale = UWDataImport.UWData.UWSpriteScale.PixelHeight;

        [Tooltip("Horizontal shift of the wall texture on door frames and lintels, in tiles. 0.5 since 2026-09-17: the lintel above the portcullis behind Drog on level 1 needed its texture shifted (per user against the original, first estimate a quarter tile, confirmed at 0.5). Half a tile is exactly the difference between our frame UVs (-0.5 to 0.5 around the door centre) and the wall mesh (0 to 1 per tile), so the texture now lines up with the walls. Applied to every door frame since 2026-09-17 (per user); the setting was called PortcullisFrameTextureShift before. Takes effect on reload.")]
        [UnityEngine.Serialization.FormerlySerializedAs("PortcullisFrameTextureShift")]
        public float DoorFrameTextureShift = 0.5f;

        [Tooltip("Diagnosis of the creature AI: the Shift+F1 overlay then shows ONLY the looked-at creature, with the last eight decisions - goal changes, the flee roll with its numbers, refused steps. Debugging only, off for playing. Used for the lurker session of 2026-09-16/17 and switched off again afterwards; the tool stays for the next creature.")]
        public bool CritterTrace;

        [Tooltip("Logs why a pursuing creature could not take a step: tile, tile floor, what the ground ray found and how high the creature itself stands. At most one line per second and creature. Debugging only.")]
        public bool CritterLogBlockedSteps;

        [Tooltip("Largest height difference a creature overcomes in one step (world units).")]
        public float CritterMaxStepHeight = 16f;

        [Tooltip("Rotation steps per second for lava and water on walls and floors. The original moves the palette for this (uw-formats.txt 3.1.4); how fast is not stored anywhere in the data. Same value as AnimatedObjectFramesPerSecond: the fountain has four frames, the water four rotation steps, and in the original both run at the same rate (user, 2026-08-30). Also applies to creatures: the flames of the fire elemental sit on the same palette slots and, in the original as in ours, run at the same rate as lava and water (user, 2026-09-08).")]
        [Range(1f, 30f)]
        public float PaletteRotationStepsPerSecond = 4f;

        [Tooltip("Frames per second for the animated objects (fountain water, silver tree, smoke). Not stored anywhere in the original data - none of the tables for these objects contains a time value.")]
        [Range(1f, 15f)]
        public float AnimatedObjectFramesPerSecond = 4f;

        [Tooltip("Height offset of the animated objects in world units (one pixel = one unit). In the data the fountain water sits one height step (= 2 units) above its basin; in the original that is a hint at the draw order, not at the height, and in our version the order is handled by the depth offset in the shader. The fitting value by eye is -4 (user, 2026-08-30), i.e. two height steps - why it is exactly double is not resolved.")]
        [Range(-8f, 8f)]
        public float AnimatedObjectHeightOffset = -4f;

        [Tooltip("Like PointLightCap, but for objects (billboards, doors, 3D models). A separate value, because their flat solid colours look brighter at the same light intensity than a muted stone texture.")]
        [Range(0.3f, 5f)]
        public float ObjectPointLightCap = 0.6f;

        private static UWSettings mOInstance;

        public static UWSettings Instance
        {
            get
            {
                // By reference (2026-12-06): the background start asks it too (UWBusy), and the asset loaded from Resources is
                // never destroyed, so Unity's own comparison has nothing to add.
                if ((object)mOInstance == null)
                    mOInstance = Resources.Load<UWSettings>(ResourceName);

                return mOInstance;
            }
        }

        public bool IsDataPathValid
        {
            get { return IsValidDataPath(DataPath); }
        }

        /// <summary>
        /// The original uw.exe contains a few real 3D models (shrine/ankh, door frame,
        /// bridge, ...) that exist nowhere else in the game - see UW3DModelImport.
        /// Optional: without the .exe the affected objects fall back to their 2D sprite.
        ///
        /// Looked up in the data folder first and then in the folder above it - in a normal
        /// installation (e.g. GOG: UNDEROM1\UW.EXE next to UNDEROM1\DATA) it lies above. If
        /// neither exists, the path in the data folder is returned (IsExePathValid is false).
        /// </summary>
        public string ExePath
        {
            get
            {
                if (string.IsNullOrEmpty(DataPath))
                    return null;

                string lsInData = Path.Combine(DataPath, Game.Executable);

                if (File.Exists(lsInData))
                    return lsInData;

                try
                {
                    DirectoryInfo lOParent = Directory.GetParent(DataPath.TrimEnd('\\', '/'));
                    string lsAbove = lOParent == null ? null : Path.Combine(lOParent.FullName, Game.Executable);

                    if (lsAbove != null && File.Exists(lsAbove))
                        return lsAbove;
                }
                catch
                {
                }

                return lsInData;
            }
        }

        /// <summary>The program as extracted, before any editor's package changed it (UWMods.BuildGameFiles) - for
        /// the 3D models, which read it at the offsets of the GOG build; ExePath where no package applied.</summary>
        public string OriginalExePath
        {
            get
            {
                string lsOriginal = fResolved().OriginalDataPath;

                if (string.IsNullOrEmpty(lsOriginal) || DataPath == null)
                    return ExePath;

                try
                {
                    DirectoryInfo lOParent = Directory.GetParent(lsOriginal.TrimEnd('\\', '/'));
                    string lsExe = lOParent == null ? null : Path.Combine(lOParent.FullName, Game.Executable);

                    return lsExe != null && File.Exists(lsExe) ? lsExe : ExePath;
                }
                catch (IOException)
                {
                    return ExePath;
                }
            }
        }

        public bool IsExePathValid
        {
            get { return !string.IsNullOrEmpty(ExePath) && File.Exists(ExePath); }
        }

        /// <summary>
        /// The folder that holds the four save game folders SAVE1 to SAVE4 - for loading
        /// from within the game (see UWSavegameSlots).
        ///
        /// In the original they sit NEXT TO the data folder: under UNDEROM1 are DATA, SAVE1
        /// to SAVE4 and a few more. If SavegameFolder is set, it is used as is; otherwise
        /// the folder above the data folder.
        ///
        /// WHY BOTH WAYS: the data folder may live somewhere other than the save games (for
        /// example extracted data in one place, the save games in the installation). If
        /// SavegameFolder is set in the settings, it reliably points to the right place.
        /// </summary>
        public string SavegameRoot
        {
            get
            {
                // The smoke run's scratch root for one step (cleanup plan 2, phase F step F-0: the second game's classic save
                // written through the screen's own path, never into the player's slots). Set by nothing else.
                if (ScriptedSavegameRoot != null)
                    return ScriptedSavegameRoot;

                SavegameRootAsks++;

                // An explicit folder wins; the data folder and the save games may live in
                // different places (e.g. extracted data elsewhere, saves in the GOG installation).
                if (fIsFirstGame() && !string.IsNullOrEmpty(SavegameFolder))
                    return SavegameFolder.TrimEnd('\\', '/');

                // Data from the GOG image: the save games are where the original (DOSBox) writes them -
                // the installation's UNDEROM1 folder, or cloud_saves/UNDEROM1 in GOG's current
                // installers (UWGogInstall.GetSavegameFolder).
                // Worked out at every ask (per user, 2026-10-29): the Game window's save folder switch, and
                // in automatic the folder of the newest save, which a save of either side can change.
                if (!(fIsFirstGame() && IsValidDataPath(mDataPath)) && fResolveGogDataPath() != null && fResolved().ImagePath != null)
                {
                    // The other installations only when the image's own and the game's folder have no save folder
                    // (issue 49: the list was made at every ask, Steam's libraries on every drive with it), and the walk
                    // over them once per run (fOtherSaveInstallation).
                    string lsFolder = UWDataImport.Install.UWGogInstall.GetSavegameFolder(fResolved().ImagePath, Game,
                        UWDataImport.Install.UWGogInstall.ParseSaveFolderMode(UWUserSettings.SaveFolder), fOwnFolder(Game), fOtherSaveInstallation());

                    if (lsFolder != null)
                        return lsFolder;

                    // NO INSTALLATION OF THE GAME'S OWN ANYWHERE (2026-12-06, per user: "Spielstände dann in den UserData
                    // Ordner neben settings.json"): the user folder's UNDEROM1 or UNDEROM2, beside settings.json. Until then
                    // the folder above the data, which here is the extraction cache that a new extraction deletes.
                    return OwnSaveFolder(Game);
                }

                string lsFrom = DataPath;

                if (string.IsNullOrEmpty(lsFrom))
                    return null;

                try
                {
                    DirectoryInfo lOParent = Directory.GetParent(lsFrom.TrimEnd('\\', '/'));

                    return lOParent == null ? null : lOParent.FullName;
                }
                catch
                {
                    return null;
                }
            }
        }

        public static bool IsValidDataPath(string psPath)
        {
            return !string.IsNullOrEmpty(psPath) && File.Exists(Path.Combine(psPath, MarkerFile));
        }

        /// <summary>
        /// Where the game is looked for when GogInstallPath is empty: the optional UW_DATA
        /// environment variable, then the common GOG installation folders (the folder holding
        /// game.gog), the Linux homes of a GOG game on Linux. One list for the game and the
        /// command line tools since cleanup 9.2 (2026-10-25), see UWGogInstall.GetCandidateFolders.
        /// </summary>
        public static string[] GetCandidateGogPaths()
        {
            return UWDataImport.Install.UWGogInstall.GetCandidateFolders(fIsLinux());
        }

        /// <summary>The common folders of one game only (UWGogInstall.GetCandidateFolders with the game): the Game window's
        /// search for the running game's installations.</summary>
        public static string[] GetCandidateGogPaths(IUWGameProfile pOGame)
        {
            return UWDataImport.Install.UWGogInstall.GetCandidateFolders(fIsLinux(), pOGame);
        }

        private static bool? mbLinux;

        /// <summary>The platform, asked once on the main thread: Application.platform is the main thread's, and the start's
        /// search runs in the background (UWBusy, WarmUpForBackground).</summary>
        private static bool fIsLinux()
        {
            if (mbLinux == null)
                mbLinux = Application.platform == RuntimePlatform.LinuxPlayer || Application.platform == RuntimePlatform.LinuxEditor;

            return mbLinux.Value;
        }

        // ------------------------------------------------- The start's slow part in the background (UWBusy)

        /// <summary>
        /// Held while the game is looked for, extracted, given its mods and its saves looked for (fFindImageInCandidates,
        /// fResolveGogDataPath, fFindOtherSaveInstallation, UWGameSwitch.Offered): the start does it on a worker thread
        /// (2026-12-06, UWBusy), and the main thread asking for the same meanwhile waits for that answer.
        /// </summary>
        internal static readonly object PrepareLock = new object();

        /// <summary>What the worker reads that only the main thread may ask Unity for: this asset, the user folder and
        /// the program's, the platform, settings.json.</summary>
        public static void WarmUpForBackground()
        {
            UWSettings lOSettings = Instance;
            string lsUser = UWUserFolder.Path;
            string lsProgram = UWUserFolder.ProgramFolder;
            UWDataImport.UWData.UWUserData lOData = UWUserSettings.Data;

            fIsLinux();
        }

        /// <summary>The start's slow part, for the worker: the game's data folder (the search, the extraction, the mods)
        /// and its save folder (the search for another installation's saves). Both are kept, so the start asks again in
        /// no time.</summary>
        public void PrepareForStart()
        {
            if (DataPath != null)
            {
                string lsSaves = SavegameRoot;
            }
        }

        /// <summary>The installation folder the worker's search found, written to settings.json on the main thread.</summary>
        private static string msFoundInstallPathPending;

        /// <summary>After the worker, on the main thread: what it could not do there (UWBusy.End).</summary>
        public static void ApplyFromBackground()
        {
            string lsFound;

            lock (PrepareLock)
            {
                lsFound = msFoundInstallPathPending;
                msFoundInstallPathPending = null;
            }

            if (lsFound != null && UWUserSettings.FoundInstallPath != lsFound)
                UWUserSettings.FoundInstallPath = lsFound;
        }

        /// <summary>
        /// SavegameRoot's last resort: the installation among the common folders that holds the running game's save folder,
        /// LOOKED FOR ONCE PER RUN, game and folders chosen (issue 49, second follow-up, 2026-12-05: the second game started
        /// from the first game's installation has no UNDEROM2 there, and every ask of the save folder - the Game window's
        /// once a second, the save and load pages' - walked every common folder again, on every drive). The find, or that
        /// there is none, is kept; the save folder inside it is still worked out at every ask (the mode, the newest save).
        /// Made only when the first of it is asked for, as before.
        /// </summary>
        private static IEnumerable<string> fOtherSaveInstallation()
        {
            string lsFound = fFindOtherSaveInstallation();

            if (lsFound != null)
                yield return lsFound;
        }

        private static string fFindOtherSaveInstallation()
        {
            lock (PrepareLock)
            {
                string lsKey = Game.Game + "|" + UWUserSettings.GogInstallPath + "|" + UWUserSettings.GogInstallPathUw2;
                string lsFound;

                if (!msOtherSaveInstallations.TryGetValue(lsKey, out lsFound))
                {
                    lsFound = null;
                    OtherSaveSearches++;
                    UWBusy.SetPhase(UWBusy.PhaseEnum.SearchingSaves);

                    foreach (string lsFolder in GetCandidateGogPaths(Game))
                    {
                        if (UWDataImport.Install.UWGogInstall.HoldsSaveFolder(lsFolder, Game))
                        {
                            lsFound = lsFolder;
                            break;
                        }
                    }

                    msOtherSaveInstallations[lsKey] = lsFound;
                    UWBusy.SetPhase(UWBusy.PhaseEnum.Loading);
                    Debug.Log("[Settings] Searched the common folders for the saves of " + Game.Game + ": " + (lsFound ?? "none"));
                }

                return lsFound;
            }
        }

        private static readonly Dictionary<string, string> msOtherSaveInstallations = new Dictionary<string, string>();

        /// <summary>The save folder of a game that has no installation of its own: UNDEROM1 or UNDEROM2 in the user
        /// folder, beside settings.json (UWUserFolder; UserData when portable). Made by the first save.</summary>
        public static string OwnSaveFolder(IUWGameProfile pOGame)
        {
            return UWUserFolder.Combine(pOGame.SaveFolder);
        }

        /// <summary>
        /// THE SAVES LEFT IN THE EXTRACTION CACHE (2026-12-06): up to 0.31.1 a game without an installation of its
        /// own saved into GameData/UW2 (GameData/UW2-mods with packages), which the next extraction deletes. Moved
        /// into OwnSaveFolder before the cache is looked at, once per game and run (UWSavegameStore.MoveSaveFolders:
        /// nothing overwritten, a slot already there gets the moved one beside it as SAVEn-moved).
        /// </summary>
        private static void fMoveSavesOutOfCache(string psCache, IUWGameProfile pOGame)
        {
            if (!msSavesMoved.Add(pOGame.Game))
                return;

            foreach (string lsFolder in new[] { pOGame.CacheFolder, pOGame.CacheFolder + "-mods" })
            {
                string lsFrom = Path.Combine(psCache, lsFolder);

                try
                {
                    List<string> lOMoved = UWSavegameStore.MoveSaveFolders(lsFrom, OwnSaveFolder(pOGame));

                    if (lOMoved.Count > 0)
                        Debug.Log("[Settings] Saves moved out of the data cache " + lsFrom + " into " + OwnSaveFolder(pOGame) + ": "
                            + string.Join(", ", lOMoved));
                }
                catch (System.Exception lOError) when (lOError is IOException || lOError is System.UnauthorizedAccessException)
                {
                    Debug.LogWarning("[Settings] Moving the saves out of " + lsFrom + " failed (" + lOError.Message + ")");
                }
            }
        }

        private static readonly HashSet<UWGame> msSavesMoved = new HashSet<UWGame>();

        /// <summary>How often the common folders were walked for a save folder in this run (once per game and folders
        /// chosen at most) - the smoke run checks the Game window does not walk them again (issue 49).</summary>
        public static int OtherSaveSearches { get; private set; }

        /// <summary>The smoke run's scratch root while one of its steps saves through a slot (SavegameRoot); null otherwise.</summary>
        internal static string ScriptedSavegameRoot;

        /// <summary>How often SavegameRoot was worked out in this run - the smoke run counts it on the save page (issue 49).</summary>
        public static int SavegameRootAsks { get; private set; }

        /// <summary>The data folder the game would use (see DataPath), or null if there is
        /// none - kept for the callers that search when the configured path is invalid.</summary>
        public static string AutoDetectDataPath()
        {
            UWSettings lOSettings = Instance;
            string lsPath = lOSettings != null ? lOSettings.DataPath : null;

            return IsValidDataPath(lsPath) ? lsPath : null;
        }

        /// <summary>
        /// WHAT WAS RESOLVED FOR ONE GAME, once per session and installation folder: the extracted DATA
        /// folder, the installation's save folder, why the image could not be used. One record per
        /// game since UW2 plan phase 0 step 3 (2026-10-28; one set of statics until then), so one
        /// game's paths never serve the other.
        /// </summary>
        private sealed class Resolved
        {
            /// <summary>The installation folder (and the setup flag) these were resolved for.</summary>
            public string For;

            public string DataPath;

            /// <summary>The extraction's DATA folder where DataPath is the copy with the editor's packages applied
            /// (UWMods.BuildGameFiles), else null.</summary>
            public string OriginalDataPath;

            /// <summary>The GOG image the data came from; the save folder is worked out from it at every ask.</summary>
            public string ImagePath;

            public string Error;
        }

        private static readonly Dictionary<UWGame, Resolved> msResolved = new Dictionary<UWGame, Resolved>();

        /// <summary>The running game's record.</summary>
        private static Resolved fResolved()
        {
            if (!msResolved.TryGetValue(Game.Game, out Resolved lOResolved))
            {
                lOResolved = new Resolved();
                msResolved[Game.Game] = lOResolved;
            }

            return lOResolved;
        }

        /// <summary>The game.gog the data was extracted from this session, or null - the manual
        /// lies next to it (UWManual). The installation's, one image for both games.</summary>
        public static string GogImagePath { get; private set; }

        /// <summary>
        /// The game.gog the installation folder leads to - the asset's, the player's choice from the
        /// setup screen, else the common folders - without extracting anything; null when there is
        /// none (UW2 plan phase 0 step 5: which games it holds is UWGameSwitch's question before the
        /// running game is known).
        /// </summary>
        public string FindGogImage()
        {
            string lsInstall = !string.IsNullOrEmpty(GogInstallPath) ? GogInstallPath : UWUserSettings.GogInstallPath;

            if (ForceFirstRunSetup && string.IsNullOrEmpty(UWUserSettings.GogInstallPath))
                return null;

            string lsImage = UWDataImport.Install.UWGogInstall.FindImage(lsInstall);

            return lsImage != null || !string.IsNullOrEmpty(lsInstall) ? lsImage : fFindImageInCandidates();
        }

        /// <summary>What FindGogImage and FindGogImage(game) are worked out from, as text: the asset's and the player's
        /// installation folder, the second game's own folder and the first-run setup. The common folders' find is once per
        /// run (fFindImageInCandidates), so it needs no part here. UWGameSwitch.Offered keys on it.</summary>
        public string GogImageChoiceKey()
        {
            return GogInstallPath + "|" + UWUserSettings.GogInstallPath + "|" + UWUserSettings.GogInstallPathUw2
                + (ForceFirstRunSetup && string.IsNullOrEmpty(UWUserSettings.GogInstallPath) ? "|setup" : string.Empty);
        }

        /// <summary>The game.gog pOGame comes from: the folder chosen for it, else FindGogImage's. Every
        /// image holds both games, the folder matters for the saves.</summary>
        public string FindGogImage(IUWGameProfile pOGame)
        {
            return UWDataImport.Install.UWGogInstall.FindImage(fOwnFolder(pOGame)) ?? FindGogImage();
        }

        /// <summary>The folder chosen for the second game alone (the Game window, per user, 2026-10-31),
        /// empty when there is none; the first game has the installation folder itself.</summary>
        private static string fOwnFolder(IUWGameProfile pOGame)
        {
            return pOGame.Game == UWGame.Uw1 ? string.Empty : UWUserSettings.GogInstallPathUw2;
        }

        /// <summary>The first game.gog of the common folders (GetCandidateGogPaths), or null. ONCE PER RUN (issue 49): the
        /// Game window asked at every build, and every ask looked in every folder of the list, on every drive; the image
        /// an installation holds does not move while the program runs. A folder chosen in the Game window is looked at
        /// before this (FindGogImage).</summary>
        private static string fFindImageInCandidates()
        {
            lock (PrepareLock)
                return fFindImageInCandidatesLocked();
        }

        private static string fFindImageInCandidatesLocked()
        {
            if (mbCandidatesSearched)
                return msCandidateImage;

            mbCandidatesSearched = true;

            // THE LAST FIND FIRST (issue 49 follow-up, 2026-12-05): an installation found here is kept in the
            // settings, so a later start looks in that one folder and searches the drives only when it is gone.
            msCandidateImage = UWDataImport.Install.UWGogInstall.FindImage(UWUserSettings.FoundInstallPath);

            if (msCandidateImage != null)
                return msCandidateImage;

            CandidateSearches++;
            UWBusy.SetPhase(UWBusy.PhaseEnum.SearchingGame);

            foreach (string lsCandidate in GetCandidateGogPaths())
            {
                string lsImage = UWDataImport.Install.UWGogInstall.FindImage(lsCandidate);

                if (lsImage != null)
                {
                    msCandidateImage = lsImage;

                    // settings.json is written on the main thread (UWUserSettings.Save goes through JsonUtility): from
                    // the worker the find waits for ApplyFromBackground.
                    if (UWUserSettings.FoundInstallPath != lsCandidate)
                    {
                        if (UWBusy.IsMainThread)
                            UWUserSettings.FoundInstallPath = lsCandidate;
                        else
                            msFoundInstallPathPending = lsCandidate;
                    }

                    break;
                }
            }

            UWBusy.SetPhase(UWBusy.PhaseEnum.Loading);

            Debug.Log("[Settings] Searched the common folders for the game: " + (msCandidateImage ?? "none"));

            return msCandidateImage;
        }

        /// <summary>How often the common folders were searched for the game in this run (0 or 1): none when the
        /// folder chosen or found before still holds it - the smoke run checks it at the start (issue 49).</summary>
        public static int CandidateSearches { get; private set; }

        private static bool mbCandidatesSearched;

        private static string msCandidateImage;

        /// <summary>Why the running game's GOG image could not be used, or null - for the setup screen.</summary>
        public static string LastGogError => fResolved().Error;

        /// <summary>Finds game.gog (GogInstallPath or the common folders), extracts the running
        /// game's data into its own cache (GameData/UW1, GameData/UW2) on first use and returns its
        /// DATA folder, or null.</summary>
        private string fResolveGogDataPath()
        {
            lock (PrepareLock)
                return fResolveGogDataPathLocked();
        }

        private string fResolveGogDataPathLocked()
        {
            // The asset's path first (set by a developer), then the folder the player chose in the
            // setup screen (UWUserSettings, kept outside the asset), then the common folders.
            string lsInstall = !string.IsNullOrEmpty(GogInstallPath) ? GogInstallPath : UWUserSettings.GogInstallPath;
            string lsOwn = fOwnFolder(Game);
            // The editor's packages fixed at this game's start are part of the key: other packages, other files.
            string lsKey = (lsInstall ?? string.Empty) + "|" + lsOwn + (ForceFirstRunSetup ? "|setup" : string.Empty) + "|" + UWMods.PinnedKey(Game);
            Resolved lOResolved = fResolved();

            if (lOResolved.For == lsKey)
                return lOResolved.DataPath;

            lOResolved.For = lsKey;
            lOResolved.DataPath = null;
            lOResolved.OriginalDataPath = null;
            lOResolved.ImagePath = null;
            lOResolved.Error = null;

            // For testing the setup screen on a machine where the game would be found anyway.
            if (ForceFirstRunSetup && string.IsNullOrEmpty(UWUserSettings.GogInstallPath))
                return null;

            string lsImage = UWDataImport.Install.UWGogInstall.FindImage(lsOwn) ?? UWDataImport.Install.UWGogInstall.FindImage(lsInstall);

            if (lsImage == null && string.IsNullOrEmpty(lsInstall))
            {
                // UW_DATA naming an extracted DATA folder: used as it is, with the save games
                // above it as in an installed game (cleanup 9.2, 2026-10-25). The first game's: a
                // DATA folder is one game's, and the variable named the first game's before there
                // was a second.
                string lsEnvironment = UWDataImport.Install.UWGogInstall.GetEnvironmentPath();

                if (fIsFirstGame() && IsValidDataPath(lsEnvironment))
                {
                    lOResolved.DataPath = lsEnvironment;

                    return lOResolved.DataPath;
                }

                lsImage = fFindImageInCandidates();
            }

            if (lsImage == null)
                return null;

            string lsCache = UWUserFolder.Combine("GameData");
            string lsError;

            fMoveSavesOutOfCache(lsCache, Game);
            // The extraction's share for the busy line (UWBusy; a cache already in place reports nothing).
            string lsData = UWDataImport.Install.UWGogInstall.EnsureExtracted(lsImage, lsCache, Game, out lsError,
                (plDone, plTotal) => UWBusy.SetProgress(UWBusy.PhaseEnum.Extracting, plDone, plTotal));

            UWBusy.SetPhase(UWBusy.PhaseEnum.Loading);

            if (lsData == null)
            {
                Debug.LogError("UWSettings: " + lsError);
                lOResolved.Error = lsError;
                return null;
            }

            // THE EDITOR'S PACKAGES (.uwmod, Docs/MOD-SUPPORT-PLAN.md, 2026-11-09): applied to a copy of the
            // extraction (GameData/UW1-mods), which the game then reads as its data; the extraction itself where none
            // is pinned or none applies. The supported-program check above was the original's.
            string lsData0 = lsData.TrimEnd('\\', '/');
            string lsExtraction = Path.GetDirectoryName(lsData0);
            UWBusy.SetPhase(UWBusy.PhaseEnum.BuildingMods);
            string lsRoot = lsExtraction != null ? UWMods.BuildGameFiles(lsExtraction, Game) : null;
            UWBusy.SetPhase(UWBusy.PhaseEnum.Loading);

            if (lsRoot != null && lsRoot != lsExtraction)
            {
                lOResolved.OriginalDataPath = lsData;
                lsData = Path.Combine(lsRoot, Path.GetFileName(lsData0));
            }

            lOResolved.DataPath = lsData;
            lOResolved.ImagePath = lsImage;
            GogImagePath = lsImage;

            return lOResolved.DataPath;
        }
    }
}

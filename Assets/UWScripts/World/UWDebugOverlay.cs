using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Overlay with location and look target. Meant for screenshots: it names the
    /// tile the player stands on and what lies under the crosshair - for
    /// geometry the tile with its texture number, for objects the id and texture source.
    ///
    /// This makes it possible to find a conspicuous spot again later.
    ///
    /// This component fills a plain snapshot of the scene once a frame (UWDebugSnapshot - the camera, the
    /// character, the tile, the creature, the game variables, the trap log), the engine-free report turns it
    /// into sections of rows (UWDebugReport) and the debug panel draws them on the kit (UWDebugPanel), with the
    /// debug tools as its second tab (UWDebugTools). Shift+F1 toggles the panel; the game's buttons stay off the
    /// panel while the pointer is on it.
    /// </summary>
    public class UWDebugOverlay : UWSceneBehaviour
    {
        /// <summary>Hidden until F1 is pressed - after loading a game the overlay must not cover
        /// the picture. The component is added at runtime, so this default
        /// is what every start gets.</summary>
        [SerializeField]
        private bool _visible;

        [SerializeField]
        [Tooltip("Range of the ray for the look target.")]
        private float _lookRange = 4000f;

        private UWControls _controls;
        private UWInventory _inventory;
        private UWCharacter _character;
        private UWDebugPanel _panel;

        protected override void Entered()
        {
            _controls = new UWControls(Scene);
            _controls.Enable();
            JoinPointer(UWPointerLayer.DebugPanel, at => _panel != null && _panel.IsShown && _panel.ScreenRect.Contains(at));
        }

        private void OnDestroy()
        {
            _controls?.Dispose();

            if (_panel != null)
                _panel.Dispose();

            if (_marks != null)
                _marks.Dispose();
        }

        private void OnDisable()
        {
            // The panel's canvas goes dark with the component.
            if (_panel != null)
                _panel.Draw(false, null, null);

            if (_marks != null)
                _marks.Draw(false, null);
        }

        /// <summary>The test marks of test-focus.json (UWTestMarkView), drawn whether the panel is open or not.</summary>
        private UWTestMarkView _marks;

        private void Update()
        {
            // Shift+F1 (UWHotkeys).
            if (_keys == null)
                _keys = new OverlayKeys(this);

            // The debug keys are switched off: the panel goes with them.
            if (_visible && !Settings.DebugKeys)
                _visible = false;

            UWHotkeys.Route(UWHotkeySite.DebugOverlay, _keys);
        }

        private OverlayKeys _keys;

        /// <summary>The overlay's hotkey (UWHotkeys), on this component's own controls.</summary>
        private sealed class OverlayKeys : UWHotkeyPort
        {
            private readonly UWDebugOverlay _overlay;

            public OverlayKeys(UWDebugOverlay overlay)
                : base(overlay.Scene)
            {
                _overlay = overlay;
            }

            protected override UWControls Controls => _overlay._controls;

            public override bool Gate(UWHotkeyGate gate, UWHotkeyRow row)
            {
                return false;
            }

            public override bool Run(UWHotkeyHandler handler)
            {
                if (handler != UWHotkeyHandler.ToggleOverlay)
                    return false;

                _overlay._visible = !_overlay._visible;
                return true;
            }
        }

        private void LateUpdate()
        {
            bool ready = Scene.Data != null;
            UWDebugTools tools = Scene.IsDebugToolsOpen ? Scene.DebugTools : null;
            bool shown = ready && (_visible || tools != null);

            // The test marks: the file read when it changed, the numbers over their squares with the debug keys on.
            if (_marks == null)
                _marks = new UWTestMarkView(Scene, transform);

            // Looked for only with the debug keys on, when they can show: otherwise every player's game would ask for the
            // file once a second.
            if (Settings.DebugKeys)
                _marks.Poll();
            _marks.Draw(ready && Settings.DebugKeys, ready ? GetActiveCamera() : null);

            if (_panel == null)
            {
                if (!shown)
                    return;

                _panel = new UWDebugPanel(Scene, transform);
            }

            UWDebugReport report = shown && tools == null ? UWDebugReport.Build(Snapshot()) : null;

            switch (_panel.Draw(shown, report, tools))
            {
                case UWDebugPanel.ActionEnum.ShowReport:
                    _visible = true;

                    if (Scene.DebugTools != null)
                        Scene.DebugTools.Close();

                    break;

                case UWDebugPanel.ActionEnum.ShowTools:
                    if (Scene.DebugTools != null)
                        Scene.DebugTools.Open();

                    break;
            }
        }

        // ------------------------------------------------- The snapshot

        /// <summary>What the report shows this frame, read from the scene.</summary>
        private UWDebugSnapshot Snapshot()
        {
            UWDebugSnapshot snapshot = new UWDebugSnapshot
            {
                Level = Scene.LevelIndex + 1,
                HideKey = _controls.Debug.ToggleOverlay.GetBindingDisplayString(),
                Now = Time.time
            };

            // The player's rules.json, when this game has one (UWSceneStart applies it).
            UWRulesReport rules = Scene.Session.RulesReport;

            if (rules != null && rules.Found)
            {
                snapshot.Rules = rules.Summary;
                snapshot.RulesProblem = rules.HasProblems;
            }

            // The mod folder (UWMods), as scanned at the game's start: the ids loaded, a mark where some were not.
            UWDataImport.UWData.UWModCatalog mods = Scene.Mods.Catalog;

            if (mods.Loaded.Count > 0 || mods.Refused.Count > 0)
            {
                System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();

                foreach (UWDataImport.UWData.UWModCatalog.Entry entry in mods.Loaded)
                    ids.Add(entry.Id);

                snapshot.Mods = (ids.Count > 0 ? string.Join(", ", ids) : "none") + (mods.Refused.Count > 0 ? " (" + mods.Refused.Count + " not loaded)" : string.Empty);
                snapshot.ModsProblem = mods.Refused.Count > 0;

                // The pictures' credit, as the pack asks to be named while it is in force (WIDESCREEN-WEAPONS-PLAN.md 1).
                UWDataImport.UWData.UWPictureExtensions pictures = Scene.Mods.Pictures;

                if (pictures != null)
                {
                    int problems = pictures.Problems.Count;

                    snapshot.Mods += "; pictures by " + string.Join(", ", pictures.Credits) + (problems > 0 ? " (" + problems + " not used)" : string.Empty);
                    snapshot.ModsProblem |= problems > 0;
                }

                // The editor's packages: which game files they changed, and how many could not be applied.
                UWDataImport.UWData.UWModGameFiles files = Scene.Mods.GameFiles(Scene.Installation.Game);

                if (files != null)
                {
                    snapshot.Mods += "; game files: " + (files.Changed.Count > 0 ? string.Join(", ", files.Changed) : "none")
                        + (files.Refused.Count > 0 ? " (" + files.Refused.Count + " not applied)" : string.Empty)
                        + (files.Problem != null ? " (not written)" : string.Empty);
                    snapshot.ModsProblem |= files.Refused.Count > 0 || files.Problem != null;
                }
            }

            // CREATURES ONLY: while a creature's behaviour is being hunted down, everything else
            // is in the way. The switch sits next to the trace it belongs to,
            // UWSettings.CritterTrace.
            UWSettings settings = Scene.Tuning;

            if (settings != null && settings.CritterTrace)
            {
                snapshot.CritterTrace = true;
                FillCritter(snapshot);

                return snapshot;
            }

            // Backpack fill level, originally added for testing the inventory setup (step 1/2 of the
            // inventory plan).
            if (_inventory == null)
                _inventory = Scene.Inventory;

            // The second game's pack is its screen's model: the idle first game's parts would not show it.
            UWObject[] backpack = Scene.Game.IsSecondGameWorld
                ? (Scene.Session.PlayerState.Inventory != null ? Scene.Session.PlayerState.Inventory.Backpack : null)
                : _inventory != null ? _inventory.Model.Backpack : null;

            if (backpack != null)
            {
                int count = 0;

                foreach (UWObject item in backpack)
                    if (item != null)
                        count++;

                snapshot.HasBackpack = true;
                snapshot.BackpackCount = count;
                snapshot.BackpackSize = UWInventoryModel.BackpackSize;
            }

            // The camera is attached to the player or to the noclip camera; its position is enough
            // for the tile.
            Camera camera = GetActiveCamera();

            if (camera != null)
            {
                Vector3 position = camera.transform.position;

                snapshot.HasPlace = true;
                snapshot.X = position.x;
                snapshot.Y = position.y;
                snapshot.Z = position.z;
                snapshot.TileX = UWUnits.WorldAxisToTile(position.x);
                snapshot.TileZ = UWUnits.WorldAxisToTile(position.z);

                UWTile tile = GetTile(snapshot.TileX, snapshot.TileZ);

                if (tile != null)
                {
                    snapshot.HasTile = true;
                    snapshot.TileType = tile.TileType.ToString();
                    snapshot.FloorHeight = tile.FloorHeight;
                }

                FillCharacter(snapshot);
                FillTileTraps(snapshot, tile);

                snapshot.Yaw = camera.transform.eulerAngles.y;
                FillOriginalUnits(snapshot, position, snapshot.Yaw);
            }

            FillLookTarget(snapshot.Look, camera);
            FillCritter(snapshot);

            // The game variables (the report shows the set ones) and the most recently triggered traps.
            foreach (KeyValuePair<int, int> pair in Scene.Session.Variables.All)
                snapshot.Variables.Add(pair);

            foreach (UWTrapLog.Entry entry in Scene.Session.TrapLog.Entries)
                snapshot.Traps.Add(entry);

            // The prepared test's marks and their chains' lines (UWTestMarks).
            if (_marks != null)
                _marks.Fill(snapshot);

            return snapshot;
        }

        /// <summary>The creatures of FillCritter, kept between frames.</summary>
        private readonly List<UWCritter> _critters = new List<UWCritter>();

        /// <summary>
        /// What the nearest creature is currently up to.
        ///
        /// WHY IT IS HERE: from the outside you can read almost nothing off a creature.
        /// Whether a fire elemental throws no fireball because it never enters the spell branch,
        /// because its roll fails, or because the projectile does not appear, you cannot tell
        /// by looking at it - and when in doubt you guess.
        ///
        /// Shown are the numbers from the creature table that determine its behaviour,
        /// and what it is currently doing with them (UWCritter.FillDebug).
        /// </summary>
        private void FillCritter(UWDebugSnapshot snapshot)
        {
            // THE LOOKED-AT CREATURE FIRST. The nearest enemy is not necessarily the one
            // that matters right now - with the fire elemental the line could show a spider instead,
            // which happened to be closer.
            // The creatures come from the world's search.
            List<UWCritter> critters = _critters;
            UWWorld world = Scene.World;

            if (world == null || world.FindCritters(UWTileArea.WholeLevel, UWCreatureFilter.Any, critters) == 0)
            {
                snapshot.CreatureCount = 0;

                return;
            }

            snapshot.CreatureCount = critters.Count;

            UWCritter shown = GetLookedAtCritter();
            bool lookedAt = shown != null;
            float distanceToShown = float.MaxValue;

            foreach (UWCritter critter in critters)
            {
                if (critter == null)
                    continue;

                // MEASURED FROM THE EYE, not from this component's own object - the overlay hangs
                // on a UI object that does not move with the player, which would report a lurker
                // standing right in front of the player as 31 tiles away. Horizontally, like the creatures
                // themselves measure, so a shore above the water does not inflate the number.
                Camera eye = GetActiveCamera();
                Vector3 from = eye != null ? eye.transform.position : transform.position;
                Vector3 apart = critter.transform.position - from;
                apart.y = 0f;

                float distance = apart.magnitude;

                if (lookedAt)
                {
                    if (critter != shown)
                        continue;

                    distanceToShown = distance;

                    break;
                }

                if (distance >= distanceToShown)
                    continue;

                distanceToShown = distance;
                shown = critter;
            }

            if (shown == null)
                return;

            UWDebugCreature view = new UWDebugCreature
            {
                Name = shown.name,
                LookedAt = lookedAt,
                Distance = distanceToShown,
                State = shown.State.ToString(),
                AttackKind = shown.AttackKind.ToString()
            };

            shown.FillDebug(view);
            snapshot.Creature = view;
        }

        /// <summary>The creature under the crosshair, if there is one.</summary>
        private UWCritter GetLookedAtCritter()
        {
            Camera camera = GetActiveCamera();

            if (camera == null)
                return null;

            return FirstAlongTheCrosshair(camera, out UWWorldPicker.Hit hit) ? hit.Body.GetComponentInParent<UWCritter>() : null;
        }

        /// <summary>
        /// The first body along the crosshair's ray, by the pointer's own picker (UWWorldPicker):
        /// what the pointer meets - a sprite where its picture is drawn, a logic volume looked through.
        /// </summary>
        private bool FirstAlongTheCrosshair(Camera camera, out UWWorldPicker.Hit hit)
        {
            UWWorldPicker.Measurement found = UWWorldPicker.Measure(UWWorldPicker.CrosshairRay(camera), _lookRange);

            hit = found.Hits.Count > 0 ? found.Hits[0] : default(UWWorldPicker.Hit);

            return found.Hits.Count > 0 && hit.Body != null;
        }

        /// <summary>Hit points, mana and poison - so a hit can be attributed.
        /// Without this you see the flask twitch while testing, but no number.</summary>
        private void FillCharacter(UWDebugSnapshot snapshot)
        {
            if (Scene.Game.IsSecondGameWorld)
            {
                FillCharacterUw2(snapshot);

                return;
            }

            if (_character == null)
                _character = Scene.Character;

            // The numbers are the session's player's, the last hit's stamps the character's.
            UWSessionPlayer session = Scene.Session.PlayerState;
            UWPlayerVitals vitals = session != null ? session.Vitals : null;

            if (_character == null || vitals == null)
                return;

            UWDebugPlayer player = new UWDebugPlayer
            {
                HitPoints = vitals.CurrentHP,
                MaxHitPoints = vitals.MaxHP,
                Mana = vitals.CurrentMana,
                MaxMana = vitals.MaxMana,
                Poison = vitals.Poison
            };

            snapshot.Player = player;

            // WHERE THE LAST HIT CAME FROM, and the combat shake of that hit, if it shook at all.
            if (_character.LastDamageTime >= 0f)
            {
                player.HasLastHit = true;
                player.LastDamage = vitals.LastDamage;
                player.LastDamageType = vitals.LastDamageType;
                player.LastHitAge = Time.time - _character.LastDamageTime;
                player.Shook = _character.LastShakeTime >= 0f && Mathf.Abs(_character.LastShakeTime - _character.LastDamageTime) < 0.1f;
                player.ShakeLevel = _character.LastShakeLevel;
            }

            FillArmour(player, session, vitals);
        }

        /// <summary>
        /// THE SECOND GAME'S PLAYER: the numbers from UWVitalsUw2, the armour from its status AS THE LAST STATUS PASS LEFT
        /// IT - not computed anew as the first game's branch does, so a piece put on shows at once only if the pass ran.
        /// The last hit is the first game's bookkeeping and stays out.
        /// </summary>
        private void FillCharacterUw2(UWDebugSnapshot snapshot)
        {
            UWSessionPlayer session = Scene.Session.PlayerState;
            UWPlayerVitals vitals = session != null ? session.Vitals : null;

            if (vitals == null)
                return;

            UWArmourProtection.Status status = session.Status;
            UWDebugPlayer player = new UWDebugPlayer
            {
                HitPoints = vitals.CurrentHP,
                MaxHitPoints = vitals.MaxHP,
                Mana = vitals.CurrentMana,
                MaxMana = vitals.MaxMana,
                Poison = vitals.Poison
            };

            snapshot.Player = player;

            for (int part = 0; part < s_armourParts.Length; part++)
            {
                int at = s_armourParts[part];

                player.Armour[part] = at < status.Armour.Length ? status.Armour[at] : 0;
                player.Protection[part] = at < status.Protection.Length ? status.Protection[at] : 0;
            }

            player.DefenceCheck = session.Defender.Defence;
            player.Defence = vitals.Skills.Defence;
            player.DefenceSkill = status.WeaponSkill.ToString();
            player.Resistance = status.DamageResistance;
            player.Proof = status.DamageTypeProof;
            player.Stealth = status.StealthBonus;
            player.DragonSkinBoots = status.HasDragonSkinBoots;

            UWInventoryModel inventory = Scene.Session.PlayerState.Inventory;

            if (inventory == null)
                return;

            foreach (UWArmorItemMap.BodySlot slot in s_armourSlots)
            {
                UWObject item = inventory.GetEquipped(slot);

                if (item == null || !UWArmourProtection.TryGetWearableEnchantment(item, out int major, out int minor))
                    continue;

                player.Enchantments.Add(new UWDebugEnchantment
                {
                    Slot = slot.ToString(),
                    ObjectId = item.ID,
                    Major = major,
                    Minor = minor,
                    Protection = UWArmourProtection.GetProtectionEnchantment(item)
                });
            }
        }

        /// <summary>
        /// Armour and enchantments of the equipment worn.
        ///
        /// WHY IT IS HERE: the original shows NO NUMBER for any of this.
        /// Looking at an item tells you THAT it is enchanted, and with enough
        /// lore also what the spell is called - but neither the armour value nor the strength of
        /// the enchantment (see UWLoreCheck). When rebuilding, those are the decisive numbers,
        /// and without a display you cannot tell whether a hit failed because of the armour
        /// or for another reason.
        /// </summary>
        private void FillArmour(UWDebugPlayer player, UWSessionPlayer session, UWPlayerVitals vitals)
        {
            if (session.Host == null)
                return;

            session.Host.RefreshStatus();

            UWArmourProtection.Status status = session.Host.Status;

            for (int part = 0; part < s_armourParts.Length; part++)
            {
                int at = s_armourParts[part];

                player.Armour[part] = session.Host.GetArmourAt(at);
                player.Protection[part] = at >= 0 && at < status.Protection.Length ? status.Protection[at] : 0;
            }

            player.DefenceCheck = session.Defender.Defence;
            player.Defence = vitals.Skills.Defence;
            player.DefenceSkill = status.WeaponSkill.ToString();
            player.Resistance = status.DamageResistance;
            player.Proof = status.DamageTypeProof;
            player.Stealth = status.StealthBonus;
            player.DragonSkinBoots = status.HasDragonSkinBoots;

            if (_inventory == null)
                return;

            foreach (UWArmorItemMap.BodySlot slot in s_armourSlots)
            {
                UWObject item = _inventory.Model.GetEquipped(slot);

                if (item == null)
                    continue;

                int major;
                int minor;

                if (!UWArmourProtection.TryGetWearableEnchantment(item, out major, out minor))
                    continue;

                player.Enchantments.Add(new UWDebugEnchantment
                {
                    Slot = slot.ToString(),
                    ObjectId = item.ID,
                    Major = major,
                    Minor = minor,
                    Protection = UWArmourProtection.GetProtectionEnchantment(item)
                });
            }
        }

        /// <summary>The armour parts in the snapshot's order: body, hands, legs, head.</summary>
        private static readonly int[] s_armourParts =
        {
            UWArmourProtection.PartBody,
            UWArmourProtection.PartHands,
            UWArmourProtection.PartLegs,
            UWArmourProtection.PartHead
        };

        /// <summary>The slots from which an enchantment takes effect: the five armour pieces and
        /// the two rings. The hands are left out on purpose - nothing takes effect from there as long
        /// as you only hold it (see UWArmourProtection).</summary>
        private static readonly UWArmorItemMap.BodySlot[] s_armourSlots =
        {
            UWArmorItemMap.BodySlot.Helmet,
            UWArmorItemMap.BodySlot.Chest,
            UWArmorItemMap.BodySlot.Gloves,
            UWArmorItemMap.BodySlot.Legs,
            UWArmorItemMap.BodySlot.Boots,
            UWArmorItemMap.BodySlot.LeftRing,
            UWArmorItemMap.BodySlot.RightRing
        };

        /// <summary>
        /// Which traps and triggers lie on the player's own tile.
        ///
        /// Major class 6 is objects 384 to 447 - traps and triggers. They have no
        /// representation in the world, so you cannot tell that you are standing on them.
        /// </summary>
        private void FillTileTraps(UWDebugSnapshot snapshot, UWTile tile)
        {
            if (tile == null || tile.ObjectsInTile == null)
                return;

            foreach (UWObject trap in tile.ObjectsInTile)
            {
                if (trap == null || trap.ID < 384 || trap.ID > 447)
                    continue;

                UWObject linked = UWObjectMechanics.GetLinkedObject(trap, Scene.Level.Masterlist);

                snapshot.TileTraps.Add(new UWDebugTileTrap
                {
                    Name = Scene.Session.TrapLog.GetName(trap.ID),
                    Quality = trap.Quality,
                    Owner = trap.Owner,
                    LinkedName = linked != null && linked.ID >= 384 && linked.ID <= 447
                        ? Scene.Session.TrapLog.GetName(linked.ID)
                        : null
                });
            }
        }

        /// <summary>
        /// The same spot once more in the ORIGINAL'S UNITS - so that what is in the save game
        /// and what the reference outputs can be compared without calculating.
        ///
        /// Our world scale is a quarter of the original, consistently: tile 64 versus
        /// 256, sub-tile step 8 versus 32, zpos step 2 versus 8, ceiling height 256 versus 1024.
        /// The axes swap as well - the original counts Y towards north, we count Z.
        ///
        /// THIS IS EXACTLY HOW IT IS STORED IN THE SAVE GAME: the fields at 0x54 and 0x56 hold the fine
        /// position X and Y, whose upper byte is the tile, the field at 0x58 holds zpos times eight, and
        /// the one at 0x5A the heading as a full circle in 16 bits (see UWPlayerFile.WritePosition).
        /// </summary>
        private void FillOriginalUnits(UWDebugSnapshot snapshot, Vector3 position, float yaw)
        {
            snapshot.OriginalX = UWViewpoint.WorldToOriginalX(position.x);
            snapshot.OriginalY = UWViewpoint.WorldToOriginalY(position.z);
            snapshot.OriginalZ = UWViewpoint.WorldToOriginalZ(position.y);
            snapshot.OriginalHeading = (ushort)UWViewpoint.DegreesToAngle(yaw);

            // THE MOTION CORE'S OWN VIEW: the params block, the contact state
            // and what the last step found under and around the player (UWDebugMotion.From).
            UWPlayerMovement movement = Scene.PlayerMovement;

            if (movement != null && movement.UsesMotionCore)
                snapshot.Motion = UWDebugMotion.From(movement.Motion);
        }

        /// <summary>
        /// Camera.main only finds an active camera tagged "MainCamera" - the
        /// noclip camera, however, carries the tag "SpectatorCam" and becomes the only active
        /// camera while noclip is on, with the player camera deactivated. Without
        /// this fallback the overlay shows "no camera" there instead of location and
        /// look target.
        /// </summary>
        private Camera GetActiveCamera()
        {
            return Scene.ActiveCamera;
        }

        private UWTile GetTile(int tileX, int tileZ)
        {
            UWLevel level = Scene.Level;

            return level != null ? level.GetTile(tileX, tileZ) : null;
        }

        /// <summary>
        /// Determines what lies in the view direction. For geometry the table in
        /// UWLevelChunk is used to work back which tile was hit; the surface normal
        /// distinguishes floor, ceiling and wall. For objects the id and texture source are
        /// given - exactly the details needed for debugging.
        /// </summary>
        private void FillLookTarget(UWDebugLook look, Camera camera)
        {
            if (camera == null)
            {
                look.Kind = UWDebugLookKind.NoCamera;

                return;
            }

            if (!FirstAlongTheCrosshair(camera, out UWWorldPicker.Hit hit))
            {
                look.Kind = UWDebugLookKind.Nothing;

                return;
            }

            UWEntityInfo entity = hit.Entity;

            if (entity != null && entity.ObjectData != null)
            {
                UWObject obj = entity.ObjectData;

                look.Kind = UWDebugLookKind.Object;
                look.ObjectId = obj.ID;
                look.Category = obj.GetCategory().ToString();
                look.Texture = obj.Texture != null
                    ? string.Format("{0} {1}", obj.Texture.TextureType, obj.Texture.Index)
                    : "?";
                look.TileX = obj.TileX;
                look.TileY = obj.TileY;
                look.Height = obj.ZPos;
                look.Heading = obj.Heading;
                look.Flags = obj.Flags;
                look.Description = string.IsNullOrEmpty(entity.Description) ? "-" : entity.Description;

                return;
            }

            UWLevelChunk chunk = hit.Raw.Chunk;

            if (chunk != null)
            {
                int tileIndex = chunk.GetTileIndex(hit.Raw.Triangle);

                if (tileIndex >= 0)
                {
                    int tileX = tileIndex % UWWorldScale.TilesPerAxis;
                    int tileZ = tileIndex / UWWorldScale.TilesPerAxis;

                    UWTile tile = GetTile(tileX, tileZ);

                    float up = Vector3.Dot(hit.Raw.Normal, Vector3.up);

                    look.Kind = UWDebugLookKind.Surface;
                    look.TileX = tileX;
                    look.TileY = tileZ;
                    look.TileType = tile != null ? tile.TileType.ToString() : "?";

                    if (up > 0.5f)
                    {
                        look.Surface = "floor";
                        look.TextureIndex = tile != null ? tile.TextureFloor : -1;
                    }
                    else if (up < -0.5f)
                    {
                        look.Surface = "ceiling";
                        look.TextureIndex = tile != null ? tile.TextureCeiling : -1;
                    }
                    else
                    {
                        look.Surface = "wall";
                        look.TextureIndex = tile != null ? tile.TextureWall : -1;
                    }

                    return;
                }
            }

            look.Kind = UWDebugLookKind.Collider;
            look.ColliderName = hit.Body.name;
            look.HasEntity = entity != null;

            if (entity != null)
                look.Description = string.IsNullOrEmpty(entity.Description) ? "-" : entity.Description;
        }
    }
}

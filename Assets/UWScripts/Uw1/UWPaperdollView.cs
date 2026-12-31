using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The paper doll as textures: the body and the five armour slots, rebuilt whenever the
    /// inventory changes. Which picture
    /// a slot shows is UWPaperdollRules'. The classic HUD, the modern inventory page and the modern
    /// panel read it through UWCharacter.Paperdoll.
    ///
    /// THE COLOUR HELP: the body and the armour are built through it like every other
    /// picture and built anew when UWColourVision.Version changes - the texture properties look at
    /// it when they are read, so whoever shows them gets the new pictures the same frame.
    ///
    /// ONE TEXTURE PER SLOT: each slot keeps its picture with a stamp of what it shows
    /// (UWVersionedTexture: the colour help, material, condition, type) and builds only when that
    /// changes; the picture it replaces is destroyed.
    /// </summary>
    public sealed class UWPaperdollView
    {
        private DataImport _uwData;

        private UWInventory _inventory;

        private UWWearables.Sex _sex;

        private FilterMode _filterMode = FilterMode.Point;

        private int _bodyIndex;

        private readonly UWVersionedTexture _body = new UWVersionedTexture();

        /// <summary>The five armour slots in the order of UWArmorItemMap.BodySlot (Helmet to Boots).</summary>
        private readonly UWVersionedTexture[] _slots =
        {
            new UWVersionedTexture(), new UWVersionedTexture(), new UWVersionedTexture(), new UWVersionedTexture(), new UWVersionedTexture()
        };

        /// <summary>The colour help the pictures were last built with (UWColourVision.Version).</summary>
        private int _builtColours = -1;

        /// <summary>Counts every change of the pictures across all paperdolls, so a reader that
        /// composes them anew (the modern panel's figure) can stamp what it built with.</summary>
        private static int s_looks;

        /// <summary>Changes whenever the body or an armour picture is built anew - not when only the
        /// colour help changes (that is the stamp's own part).</summary>
        public int LookVersion { get; private set; }

        public Texture2D CharTexture => Texture(_body);

        public Texture2D HelmetTexture => Texture(_slots[(int)UWArmorItemMap.BodySlot.Helmet]);

        public Texture2D GlovesTexture => Texture(_slots[(int)UWArmorItemMap.BodySlot.Gloves]);

        public Texture2D ChestArmorTexture => Texture(_slots[(int)UWArmorItemMap.BodySlot.Chest]);

        public Texture2D LegsArmorTexture => Texture(_slots[(int)UWArmorItemMap.BodySlot.Legs]);

        public Texture2D BootsTexture => Texture(_slots[(int)UWArmorItemMap.BodySlot.Boots]);

        /// <summary>The armour pictures as the data has them (null when nothing is worn there), for the
        /// modern panel's figure on a back of its own (UWHudArt.ComposePaperdoll).</summary>
        public UWTexture HelmetSource { get; private set; }

        public UWTexture ChestSource { get; private set; }

        public UWTexture GlovesSource { get; private set; }

        public UWTexture LegsSource { get; private set; }

        public UWTexture BootsSource { get; private set; }

        /// <summary>How many rows lower the legs' picture is drawn (UWWearables.GetArmorDrop) - already
        /// moved inside LegsArmorTexture, to be added where LegsSource is drawn.</summary>
        public int LegsDrop { get; private set; }

        /// <summary>The body picture and the armour of what is worn now; from then on it follows the
        /// inventory.</summary>
        public void Init(DataImport data, int bodyIndex, FilterMode filterMode, UWInventory inventory)
        {
            // Another game's data or filter mode: everything is built anew.
            Release();

            _uwData = data;
            _filterMode = filterMode;
            _sex = UWPaperdollRules.GetSex(bodyIndex);
            _bodyIndex = bodyIndex;

            RebuildBody();

            Detach();

            _inventory = inventory;

            if (_inventory != null)
                _inventory.Model.InventoryChanged += RebuildAllArmorSlots;

            RebuildAllArmorSlots();
        }

        /// <summary>Stops following the inventory (the character is destroyed).</summary>
        public void Detach()
        {
            if (_inventory != null)
                _inventory.Model.InventoryChanged -= RebuildAllArmorSlots;
        }

        /// <summary>Destroys the pictures (the character is destroyed, or Init starts anew). Nothing
        /// is built again until the next Init.</summary>
        public void Release()
        {
            _uwData = null;
            _body.Release();

            foreach (UWVersionedTexture slot in _slots)
                slot.Release();

            _builtColours = -1;
        }

        /// <summary>A picture as it is to be shown now: built anew first when the colour help changed
        /// since the last build (the one place the paperdoll looks at it).</summary>
        private Texture2D Texture(UWVersionedTexture picture)
        {
            if (_uwData != null && _builtColours != UWColourVision.Version)
            {
                RebuildBody();
                RebuildAllArmorSlots();
            }

            return picture.Texture;
        }

        private void RebuildBody()
        {
            UWArtStamp stamp = Stamp(_bodyIndex);

            if (_body.IsCurrent(stamp))
                return;

            UWTexture charTex = _uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.BODIES, _bodyIndex);
            _body.Set(stamp, UWTextureFactory.FromTexture(charTex, _filterMode, "UWPaperdollView body"));
            LookVersion = ++s_looks;
        }

        /// <summary>The stamp of a picture built now, which is also the colour help the paperdoll
        /// was built with. The filter is read first: its first reading loads the settings and counts
        /// the version up (UWColourVision).</summary>
        private UWArtStamp Stamp(int a, int b = 0, int c = 0)
        {
            _ = UWColourVision.Filter;
            _builtColours = UWColourVision.Version;

            return UWVersionedTexture.Colours(a, b, c);
        }

        private void RebuildAllArmorSlots()
        {
            RebuildArmorSlot(UWArmorItemMap.BodySlot.Helmet);
            RebuildArmorSlot(UWArmorItemMap.BodySlot.Chest);
            RebuildArmorSlot(UWArmorItemMap.BodySlot.Gloves);
            RebuildArmorSlot(UWArmorItemMap.BodySlot.Legs);
            RebuildArmorSlot(UWArmorItemMap.BodySlot.Boots);
        }

        /// <summary>
        /// Rebuilds the paper doll texture of a body area from the actually
        /// equipped item (UWInventory) - colour/condition/slot via UWPaperdollRules.GetSlotLook. If
        /// nothing is equipped, the slot shows no armour (ArmorTypes.None); the
        /// Material/Condition/Type fields in the Inspector are not used.
        /// </summary>
        private void RebuildArmorSlot(UWArmorItemMap.BodySlot slot)
        {
            UWObject item = _inventory != null ? _inventory.Model.GetEquipped(slot) : null;

            UWPaperdollRules.SlotLook look = UWPaperdollRules.GetSlotLook(item, _sex);
            int drop = look.Drop;

            UWTexture source = look.Type == UWWearables.ArmorTypes.None ? null
                : _uwData.GameData.Wearables.GetArmor(_sex, look.Material, look.Condition, look.Type);

            // Built only when the look or the colour help changed; Set destroys the picture it replaces.
            UWVersionedTexture slotTexture = _slots[(int)slot];
            UWArtStamp stamp = Stamp((int)look.Material, (int)look.Condition, (int)look.Type);

            if (!slotTexture.IsCurrent(stamp))
            {
                slotTexture.Set(stamp, BuildArmorTexture(source, drop));
                LookVersion = ++s_looks;
            }

            switch (slot)
            {
                case UWArmorItemMap.BodySlot.Helmet: HelmetSource = source; break;
                case UWArmorItemMap.BodySlot.Chest: ChestSource = source; break;
                case UWArmorItemMap.BodySlot.Gloves: GlovesSource = source; break;
                case UWArmorItemMap.BodySlot.Legs: LegsSource = source; LegsDrop = drop; break;
                case UWArmorItemMap.BodySlot.Boots: BootsSource = source; break;
            }
        }

        /// <summary>An armour picture with the colour help (UWUploadPixels.FromTexture, the pixels of
        /// UWTextureFactory.FromTexture), or the empty slot's placeholder for none.</summary>
        private Texture2D BuildArmorTexture(UWTexture source, int drop)
        {
            if (source == null)
                return BuildTransparentPlaceholder();

            byte[] pixels = UWUploadPixels.FromTexture(source, UWColourVision.Filter);

            // The men's plate legs sit two rows too high in their picture (UWWearables.GetArmorDrop):
            // the picture's rows moved down here, for the classic scheme and the modern panel alike.
            if (drop > 0)
                pixels = UWUploadPixels.MoveDown(pixels, source.Width, source.Height, drop);

            return UWTextureFactory.Upload(pixels, source.Width, source.Height, _filterMode, TextureWrapMode.Repeat,
                "UWPaperdollView armour");
        }

        // A borrowed texture such as GetArmor(..., ArmorTypes.None) (WeaponAnimations.Black, a real WEAPONS.GR frame)
        // would show up as a visible black spot on empty armour slots, because real black is opaque in UWPalette
        // (see UWPalette.cs). An empty slot needs no borrowed texture, only real transparency.
        // Built through UWTextureFactory (RGBA32, the same one transparent pixel).
        private Texture2D BuildTransparentPlaceholder()
        {
            return UWTextureFactory.Upload(new byte[UWUploadPixels.BytesPerPixel], 1, 1, _filterMode, TextureWrapMode.Repeat,
                "UWPaperdollView empty slot");
        }
    }
}

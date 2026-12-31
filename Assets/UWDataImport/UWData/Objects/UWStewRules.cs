#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ROTWORM STEW (RotwormStew_ovr099_1B2). It is made by
    /// USING THE RECIPE - a readable that is not enchanted, carries no map piece (word 0 bit 10)
    /// and whose text link is 0x100 or higher (UseReadable in seg040 hands those to this routine
    /// instead of showing a text; LOOKING at it still reads the text, as in the original).
    /// UW1 places one such scroll: 0x13E with link 0x301, carried by the goblin on level 1,
    /// 4/56.
    ///
    ///   - the first bowl (0x8E) in the inventory, else "You need a bowl to mix the ingredients.";
    ///   - every object in the bowl must be one of the three of the recipe in UW.EXE (dseg E28:
    ///     the dead rotworm 0xD9, the mushroom 0xB8, the flask of port 0xBE), and each of the
    ///     three must be there at least once - more of one is fine; else "The bowl does not
    ///     contain the correct ingredients." (an empty bowl too);
    ///   - then the bowl is closed if it is the open container, its contents freed, and the bowl
    ///     itself becomes the stew (0x11B, the rest of word 0 kept): "You mix the ingredients
    ///     into a stew."
    ///
    /// THE CARRIED WEIGHT: the contents are freed without the inventory removal and the bowl
    /// changes its id in place, so the original's running total keeps what it had
    /// (UWInventoryModel.WeightOffsetTenthStones).
    /// </summary>
    public sealed class UWStewRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.StewRules).</summary>
        public UWStewRules(UWGameSession session)
        {
            _session = session;
        }

        public const int BowlObjectId = 0x8E;

        public const int RotwormStewObjectId = UWObjectIds.RotwormStew;

        private static readonly int[] s_recipe = { 0xD9, 0xB8, 0xBE };

        /// <summary>Block 1 lines, our numbering (the original's plus one).</summary>
        public const int WrongIngredientsMessage = 149;

        public const int MixedMessage = 150;

        public const int NoBowlMessage = 151;

        /// <summary>Is this readable the recipe (see the class comment)?</summary>
        public bool IsRecipe(UWObject item)
        {
            return item.GetCategory() == UWObject.ObjectCategoryEnum.BooksAndScrolls
                && !item.IsEnchanted
                && UWObjectMechanics.GetBookCutscene(item) < 0
                && !UWObjectMechanics.ReadsWithHeader(item);
        }

        /// <summary>Mixes the stew if the bowl holds the right things. Returns the block 1 line to
        /// print.</summary>
        public int TryMix(UWInventoryModel inventory)
        {
            DataImport? data = _session.World.Data;
            UWCommonObjectProperties? properties = data != null ? data.GameData.CommonObjectProperties : null;

            UWObject? bowl = null;

            if (inventory != null)
            {
                foreach (UWObject item in inventory.EnumerateAll())
                {
                    if (item != null && item.ID == BowlObjectId)
                    {
                        bowl = item;
                        break;
                    }
                }
            }

            if (inventory == null || bowl == null)
                return NoBowlMessage;

            int[] found = new int[s_recipe.Length];

            foreach (UWObject ingredient in bowl.Contents)
            {
                int at = ingredient != null ? System.Array.IndexOf(s_recipe, (int)ingredient.ID) : -1;

                if (at < 0)
                    return WrongIngredientsMessage;

                found[at]++;
            }

            foreach (int count in found)
            {
                if (count == 0)
                    return WrongIngredientsMessage;
            }

            if (inventory.OpenContainer == bowl)
                inventory.CloseContainer();

            int before = properties != null ? properties.WeighTenthStones(bowl) : 0;

            bowl.Contents.Clear();
            // Number, icon and texture together.
            UWObjectMechanics.SetObjectId(bowl, RotwormStewObjectId, data != null ? data.GameData.Textures : null);

            int after = properties != null ? properties.WeighTenthStones(bowl) : 0;

            inventory.KeepWeightChange(before, after);
            inventory.NotifyChanged();

            return MixedMessage;
        }
    }
}

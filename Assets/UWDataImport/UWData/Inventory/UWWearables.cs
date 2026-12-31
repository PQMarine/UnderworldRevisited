#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    public class UWWearables
    {
        public enum Sex
        {
            Male,
            Female
        }

        public enum ArmorConditions
        {
            Damaged,
            Worn,
            Servicable,
            Excellent
        }

        public enum ArmorMaterials
        {
            Leather,
            Chain,
            Plate
        }

        public enum ArmorTypes
        {
            None = -1,
            Chest,
            Legs,
            Gloves,
            Boots,
            Helmet,
            SpecialBoots,
            SpecialBand1,
            Crown,
            SpecialBand2
        }

        private Dictionary<Sex, List<UWTexture>> _armors;

        private UWTexture _none;

        public UWWearables(UWTextures textures, UWTexture none)
        {
            _none = none;
            _armors = new Dictionary<Sex, List<UWTexture>>();
            _armors.Add(Sex.Male, textures.GetTexturesByType(UWTexture.TextureTypes.ARMOR_M));
            _armors.Add(Sex.Female, textures.GetTexturesByType(UWTexture.TextureTypes.ARMOR_F));
        }

        public UWTexture GetArmor(int index, Sex sex)
        {
            return _armors[sex][index];
        }

        public UWTexture GetArmor(Sex sex, ArmorMaterials armorMaterial, ArmorConditions condition, ArmorTypes armorType)
        {
            if (armorType == ArmorTypes.None)
            {
                return _none;
            }
            // Only the special pieces (boots of 60, bands, crown) have a single image. Helmets and
            // boots have four conditions like the rest, so the test is "> Helmet" (the types listed after the helmet),
            // not "> Gloves", which would draw the first row for a helmet whatever its condition.
            if (armorType > ArmorTypes.Helmet)
            {
                return _armors[sex][GetArmorTypeIndex(armorMaterial, armorType)];
            }
            return _armors[sex][GetConditionStartIndex(condition) + GetArmorTypeIndex(armorMaterial, armorType)];
        }

        /// <summary>
        /// How many rows lower a piece belongs than its picture puts it (compared
        /// with leather the plate legs sit two pixels too high, in the original too). The men's plate
        /// legs (ARMOR_M 5, 20, 35, 50) cover rows 23 to 47 of their 19 x 51 picture, leather and chain
        /// legs end at row 49 like the women's plate legs - so they are drawn two rows lower.
        /// </summary>
        public static int GetArmorDrop(Sex sex, ArmorMaterials armorMaterial, ArmorTypes armorType)
        {
            return sex == Sex.Male && armorMaterial == ArmorMaterials.Plate && armorType == ArmorTypes.Legs ? 2 : 0;
        }

        private int GetConditionStartIndex(ArmorConditions condition)
        {
            return condition switch
            {
                ArmorConditions.Damaged => 0, 
                ArmorConditions.Worn => 15, 
                ArmorConditions.Servicable => 30, 
                ArmorConditions.Excellent => 45, 
                _ => 0, 
            };
        }

        private int GetArmorTypeIndex(ArmorMaterials armorMaterial, ArmorTypes armorType)
        {
            int num = 0;
            switch (armorType)
            {
            case ArmorTypes.SpecialBoots:
                return 60;
            case ArmorTypes.SpecialBand1:
                return 61;
            case ArmorTypes.Crown:
                return 62;
            case ArmorTypes.SpecialBand2:
                return 63;
            default:
                num = (int)armorType * 3;
                return armorMaterial switch
                {
                    ArmorMaterials.Leather => num + 0, 
                    ArmorMaterials.Chain => num + 1, 
                    ArmorMaterials.Plate => num + 2, 
                    _ => num + 0, 
                };
            }
        }
    }
}

#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>The eighteen named skills in the save's order, the same in both games. Attack and defence, the other two of
    /// the twenty, lie directly before them (UWPlayerFile.Skill counts all twenty, UWPlayerFile.NamedSkillsFrom).</summary>
    public enum UWSkill
    {
        Unarmed,
        Sword,
        Axe,
        Mace,
        Missile,
        Mana,
        Lore,
        Casting,
        Traps,
        Search,
        Track,
        Sneak,
        Repair,
        Charm,
        Picklock,
        Acrobat,
        Appraise,
        Swimming
    }
}

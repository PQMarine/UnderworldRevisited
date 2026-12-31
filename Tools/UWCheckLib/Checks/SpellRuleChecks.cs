using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Spell rules pinned against the original: how long an
    /// active spell lasts (set_curmagic), each pinned at its lowest and highest roll.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSpellRules(DataImport data)
        {
            Check.Group("Spell rules (reference audit 2026-10-12)");

            CheckSpellStability();

            // move_along: truncated steps, one added away from zero.
            ExpectMoveAlong("north", 0, 4, 0, 4);
            ExpectMoveAlong("east", 64, 4, 4, 0);
            ExpectMoveAlong("south", 128, 4, 0, -4);
            ExpectMoveAlong("west", 192, 4, -4, 0);
            ExpectMoveAlong("north-east", 32, 4, 3, 3);
            ExpectMoveAlong("a little east of north stays on the axis", 8, 4, 0, 4);
            ExpectMoveAlong("heading 20: two sideways, not one", 20, 4, 2, 4);
            ExpectMoveAlong("Tremor, north-west", 224, 5, -4, 4);

            // build_new_obj: a strike's picture between the floor and the ceiling.
            Session.Random.Use(new FixedRandomSource(false));
            int lowStrike = Session.AreaSpellRules.RollStrikeZPos(0x30);
            Session.Random.Use(new FixedRandomSource(true));
            int highStrike = Session.AreaSpellRules.RollStrikeZPos(0x30);
            Session.Random.Use(null);
            ExpectInt("strike picture: on the floor at the lowest", lowStrike, 0x30);
            ExpectInt("strike picture: under the ceiling at the highest", highStrike, 0x7F);

            // missile_newhit: the hit's type is the negated signed third byte of the ranged entry.
            ExpectInt("projectile type: fireball", UWRunicMagic.GetProjectileDamageType(0x14, data.GameData.ObjectProperties), 0x0B);
            ExpectInt("projectile type: lightning bolt", UWRunicMagic.GetProjectileDamageType(0x15, data.GameData.ObjectProperties), 0x23);
            ExpectInt("projectile type: acid", UWRunicMagic.GetProjectileDamageType(0x16, data.GameData.ObjectProperties), 0x10);
            ExpectInt("projectile type: magic missile", UWRunicMagic.GetProjectileDamageType(0x17, data.GameData.ObjectProperties), 0x43);
            ExpectInt("projectile type: an arrow is a missile", UWRunicMagic.GetProjectileDamageType(0x12, data.GameData.ObjectProperties), UWDamageTypes.Missile);

            // mous_in_3d's target mode: game_sprint(0x5E) for an object out of reach.
            Check.Str("message 95", data.GameData.Texts.General(UWMiscSpellRules.TargetOutOfReachMessage), "You cannot reach that.");
        }

        private static void ExpectMoveAlong(string name, int heading, int distance, int dx, int dy)
        {
            UWTilePos at = UWAreaSpellRules.MoveAlong(new UWTilePos(32, 32), heading, distance);

            ExpectInt("move_along " + name + ": x", at.X - 32, dx);
            ExpectInt("move_along " + name + ": y", at.Y - 32, dy);
        }

        /// <summary>set_curmagic (PLAYTIME.C): 0x00 2d3, 0x40 2d8 + 6, 0x80 3d20 + 24, 1 gives 1.</summary>
        private void CheckSpellStability()
        {
            int[] classes = { 0x00, 0x40, 0x80, 0xC0 };
            int[] lowest = { 2, 8, 27, 1 };
            int[] highest = { 6, 22, 84, 1 };

            for (int at = 0; at < classes.Length; at++)
            {
                Session.Random.Use(new FixedRandomSource(false));
                int min = Session.SpellCasting.RollStability(classes[at]);
                Session.Random.Use(new FixedRandomSource(true));
                int max = Session.SpellCasting.RollStability(classes[at]);
                Session.Random.Use(null);

                ExpectInt("stability 0x" + classes[at].ToString("X2") + ": lowest", min, lowest[at]);
                ExpectInt("stability 0x" + classes[at].ToString("X2") + ": highest", max, highest[at]);
            }
        }
    }
}

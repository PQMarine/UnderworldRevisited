#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE THE WORLD'S BLOWS LAND (IUWWorld.Blows): one blow on one target, and the strike on everything of a square.
    /// </summary>
    public interface IUWWorldBlows
    {
        /// <summary>
        /// A blow lands on the player, a creature, an object or a thing in flight: every damage site of
        /// the objects and creatures, and the hosts' damage and curse on the player, end here
        /// (UWBlowRouting). The site keeps its own amount, sounds, pictures and messages around the
        /// call; the blow names the attacker a struck creature records (UWBlow.Attacker).
        /// </summary>
        void Damage(UWDamageTarget target, UWBlow blow);

        /// <summary>Every thing on the tile takes a roll of its own - the player when he stands there,
        /// then the tile's list in its order: creatures, doors and chests, the loose objects
        /// (UWTileBlastRules over UWAreaWalk.DamageSquare, see UWObjectDamageRules) - charged to
        /// attacker (a creature's index or the player's).</summary>
        void StrikeTile(UWTilePos tile, int diceCount, int diceRange, int damageType, int attacker);
    }
}

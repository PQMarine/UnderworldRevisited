using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The spell waiting for its target as UWPendingSpellState -
    /// a projectile for the direction, a target spell for the object, the mana paid only on the
    /// release, Escape letting both go - and one rule with its per-scheme policy: a click into the classic inventory
    /// consumes a waiting target spell even
    /// on no item (the original), the modern bags resolve it only on an item. Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckPendingSpell()
        {
            Check.Group("Pending spell (UWPendingSpellState - cleanup step 5.14, B17)");

            UWPendingSpellState state = new UWPendingSpellState();

            Check.Bool("pending spell: nothing waits at first", state.IsTargeting, false);
            Check.Bool("pending spell: no target spell at first", state.IsTargetSpellPending, false);

            // A projectile: waits for the direction, pays its mana only when taken on the release.
            state.BeginProjectile(0x13, 28, 5, 6);
            Check.Bool("projectile: waits", state.IsTargeting, true);
            Check.Bool("projectile: is no target spell", state.IsTargetSpellPending, false);
            Check.Int("projectile: its object", state.ProjectileId, 0x13);
            Check.Int("projectile: its base damage", state.ProjectileBaseDamage, 28);
            Check.Int("projectile: its speed byte", state.ProjectileSpeedByte, 5);
            Check.Int("projectile: the mana to pay", state.ManaCost, 6);
            Check.Int("projectile: the release pays the mana once", state.TakeManaCost(), 6);
            Check.Int("projectile: and then nothing", state.TakeManaCost(), 0);
            state.ForgetProjectile();
            Check.Bool("projectile: gone after the launch", state.IsTargeting, false);

            // A projectile that found no room keeps its unpaid mana until the next cast replaces it.
            state.BeginProjectile(0x13, 28, 5, 6);
            state.ForgetProjectile();
            Check.Int("projectile: no room, nothing paid", state.ManaCost, 6);

            // A projectile does not count in the inventory.
            Check.Int("projectile: an inventory click leaves the inventory alone",
                (int)UWPendingSpellState.DecideInventoryClick(UWPendingSpellState.InventoryPolicy.Classic, false, true),
                (int)UWPendingSpellState.InventoryClickOutcome.NotWaiting);

            // Escape lets everything go.
            state.BeginProjectile(0x13, 28, 5, 6);
            state.BeginTarget(11, 3);
            state.Cancel();
            Check.Bool("Escape: nothing waits", state.IsTargeting, false);
            Check.Int("Escape: no mana left to pay", state.ManaCost, 0);
            Check.Int("Escape: no target class", state.TargetMajor, UWPendingSpellState.None);

            // B17: the rule.
            Check.Int("B17: classic, item clicked: cast on it",
                (int)UWPendingSpellState.DecideInventoryClick(UWPendingSpellState.InventoryPolicy.Classic, true, true),
                (int)UWPendingSpellState.InventoryClickOutcome.CastOnItem);
            Check.Int("B17: classic, no item: the spell is lost",
                (int)UWPendingSpellState.DecideInventoryClick(UWPendingSpellState.InventoryPolicy.Classic, true, false),
                (int)UWPendingSpellState.InventoryClickOutcome.Lost);
            Check.Int("B17: modern, item clicked: cast on it",
                (int)UWPendingSpellState.DecideInventoryClick(UWPendingSpellState.InventoryPolicy.Modern, true, true),
                (int)UWPendingSpellState.InventoryClickOutcome.CastOnItem);
            Check.Int("B17: modern, no item: it keeps waiting",
                (int)UWPendingSpellState.DecideInventoryClick(UWPendingSpellState.InventoryPolicy.Modern, true, false),
                (int)UWPendingSpellState.InventoryClickOutcome.KeepsWaiting);

            // B17 applied to the state: Name Enchantment (class 11, minor 3 here) on a pack item.
            state.BeginTarget(11, 3);
            Check.Int("B17 classic: empty click consumes",
                (int)state.ResolveInventoryClick(UWPendingSpellState.InventoryPolicy.Classic, false, out int minor, out int major),
                (int)UWPendingSpellState.InventoryClickOutcome.Lost);
            Check.Bool("B17 classic: nothing waits afterwards", state.IsTargetSpellPending, false);
            Check.Int("B17 classic: the lost spell's class comes out", major, 11);

            state.BeginTarget(11, 3);
            Check.Int("B17 modern: empty click waits",
                (int)state.ResolveInventoryClick(UWPendingSpellState.InventoryPolicy.Modern, false, out minor, out major),
                (int)UWPendingSpellState.InventoryClickOutcome.KeepsWaiting);
            Check.Bool("B17 modern: still waiting", state.IsTargetSpellPending, true);
            Check.Int("B17 modern: no class comes out", major, UWPendingSpellState.None);
            Check.Int("B17 modern: item click casts",
                (int)state.ResolveInventoryClick(UWPendingSpellState.InventoryPolicy.Modern, true, out minor, out major),
                (int)UWPendingSpellState.InventoryClickOutcome.CastOnItem);
            Check.Int("B17 modern: the spell's minor class", minor, 3);
            Check.Int("B17 modern: the spell's major class", major, 11);
            Check.Bool("B17 modern: spent", state.IsTargetSpellPending, false);

            // A target spell taken in the world (in reach) is spent the same way.
            state.BeginTarget(7, 1);
            Check.Bool("target spell: waits for an object", state.IsTargetSpellPending, true);
            Check.Bool("target spell: taken", state.TakeTarget(out minor, out major), true);
            Check.Int("target spell: its major class", major, 7);
            Check.Bool("target spell: none left to take", state.TakeTarget(out minor, out major), false);

            // THE SECOND GAME'S HELD MANA AND HOST: nail_1area holds the cost until the handler took; the host that casts it comes along.
            IUWSpellHost host = new FakeSpellHost(null, UWCastContext.ThePlayer);

            state.BeginTarget(7, 2, 5, host);
            Check.Int("held target: the mana it holds", state.TargetManaCost, 5);
            Check.Bool("held target: the host it carries", ReferenceEquals(state.TargetHost, host), true);
            Check.Bool("held target: taken", state.TakeTarget(out minor, out major, out int held, out IUWSpellHost taken), true);
            Check.Int("held target: its minor class", minor, 2);
            Check.Int("held target: the mana to pay when it took", held, 5);
            Check.Bool("held target: the host to cast it", ReferenceEquals(taken, host), true);
            Check.Int("held target: none held afterwards", state.TargetManaCost, 0);
            Check.Bool("held target: no host afterwards", state.TargetHost == null, true);

            // The first game's target spell holds nothing: its cast paid.
            state.BeginTarget(11, 3);
            Check.Int("first game's target: holds no mana", state.TargetManaCost, 0);
            state.Cancel();

            // Escape on one kind leaves the other: the second game lets the missile or the target spell go alone.
            state.BeginProjectile(0x13, 28, 5, 6);
            state.BeginTarget(7, 2, 5, host);
            state.CancelProjectile();
            Check.Int("cancel the missile: no projectile", state.ProjectileId, UWPendingSpellState.None);
            Check.Int("cancel the missile: its mana unpaid and gone", state.ManaCost, 0);
            Check.Bool("cancel the missile: the target spell still waits", state.IsTargetSpellPending, true);
            Check.Int("cancel the missile: the target's held mana kept", state.TargetManaCost, 5);
            state.BeginProjectile(0x13, 28, 5, 6);
            state.CancelTarget();
            Check.Bool("cancel the target: no target spell", state.IsTargetSpellPending, false);
            Check.Int("cancel the target: its held mana gone", state.TargetManaCost, 0);
            Check.Int("cancel the target: the missile still waits", state.ProjectileId, 0x13);
            Check.Int("cancel the target: the missile's mana kept", state.ManaCost, 6);

            // The release forgets the missile alone (FireSpellMissile; Cancel did and would have dropped a
            // waiting target spell with it).
            state.BeginTarget(7, 2, 5, host);
            state.TakeManaCost();
            state.ForgetProjectile();
            Check.Bool("release: the target spell still waits", state.IsTargetSpellPending, true);
            state.Cancel();
            Check.Bool("Escape: both gone", state.IsTargeting, false);
            Check.Int("Escape: no held mana", state.TargetManaCost, 0);
        }
    }
}

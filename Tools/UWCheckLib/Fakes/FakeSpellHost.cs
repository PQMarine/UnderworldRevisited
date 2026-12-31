using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>One cast without a scene: the caster's numbers are fixed, what he does is a
        /// line of the world's log.</summary>
        private class FakeSpellHost : IUWSpellHost
        {
            public readonly FakeWorld Fake;

            public FakeSpellHost(FakeWorld world, UWCastContext cast)
            {
                Fake = world;
                Cast = cast;
            }

            public IUWWorld World => Fake;

            public UWCastContext Cast { get; }

            public DataImport Data { get; set; }

            public bool IsMagicBlocked => false;

            public bool HasPlayer { get; set; } = true;

            public int PlayerLevel { get; set; } = 16;

            public int PlayerMana => 30;

            public int PlayerCastingSkill => 30;

            public bool CanAct => true;

            public void SpendMana(int amount) { Fake.Log.Add("spend " + amount); }

            public long GameTicks { get; set; } = 256000L;

            public void RestoreManaFromSpell(int minorClass) { }

            public void Heal(int amount) { Fake.Log.Add("heal " + amount); }

            public void HealFully() { Fake.Log.Add("heal fully"); }

            public bool TryAddActiveSpell(int majorClass, int minorClass, int stability) { return true; }

            public void BouncePlayerUp() { }

            public void BeginRoamingSightWithoutSpell() { }

            public void CurePoison() { }

            public void StartHallucination() { }

            public void PlaySpellSound() { Fake.Log.Add("spell sound"); }

            public void PlaySpellFailureSound() { Fake.Log.Add("failure sound"); }

            public void RefreshSpellIcons() { }

            public void BeginProjectileSpell(int projectileId, int damage, int speed, int manaCost)
            {
                Fake.Log.Add("projectile 0x" + projectileId.ToString("X"));
            }

            public void BeginTargetSpell(int majorClass, int minorClass, int manaCost = 0) { }

            public void FirePendingSpell() { }

            public void Armageddon() { Fake.Log.Add("armageddon"); }

            public void FireBullfrog(int mode) { }

            public bool FireLookTrigger(UWObject obj, int searchSkill) { return false; }
        }
    }
}

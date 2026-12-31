using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE VIEW OF A BODY: critters, doors, barrels and chests carry it so a ray, a probe or a look finds the body behind the
    /// picture. The body itself - hit points, the rules of a blow, what follows when it breaks - is the core's UWBody, owned by the creature's actor (UWCreatureActor.Body) or by the session world for a thing (UWBodies,
    /// made by the level build); this component shows it (Use).
    /// </summary>
    public class UWDamageable : MonoBehaviour
    {
        private UWBody _body;

        /// <summary>The body this view shows, handed in as the view is made (Use).</summary>
        public UWBody Body => _body;

        /// <summary>The core's body (the actor's, or the thing's from UWBodies) - the view shows it from now on.</summary>
        public void Use(UWBody body)
        {
            if (body != null)
                _body = body;
        }

        /// <summary>The engine-free hit points.</summary>
        public UWHealth Health => Body.Health;

        /// <summary>The spike of a closed door in front of the hit points (UWBody.TakesBlowFirst).</summary>
        public System.Func<int, int, bool> TakesBlowFirst
        {
            get => Body.TakesBlowFirst;
            set => Body.TakesBlowFirst = value;
        }

        /// <summary>A broken door stays a door (UWBody.TakesBlowsWhenBroken).</summary>
        public bool TakesBlowsWhenBroken
        {
            get => Body.TakesBlowsWhenBroken;
            set => Body.TakesBlowsWhenBroken = value;
        }

        public int MaxHealth => Health.MaxHealth;

        public int CurrentHealth => Health.CurrentHealth;

        public int Armour => Health.Armour;

        public int Defence => Health.Defence;

        public int QualityType => Health.QualityType;

        public bool IsDestroyed => Health.IsDestroyed;

        /// <summary>Whether a blow can land on this at all (UWBody.TakesBlows).</summary>
        public bool TakesBlows => Body.TakesBlows;

        public float HealthFraction => Health.HealthFraction;

        public int InitialHealth => Health.InitialHealth;

        public int QualityClass => Health.QualityClass;

        public bool IsIndestructible => Health.IsIndestructible;

        /// <summary>Word 0 bit 13 set - no blow and no blast harms it (UWHealth.IsProtected).</summary>
        public bool IsProtected => Health.IsProtected;

        public int Resistances => Health.Resistances;

        public bool IsUndead => Health.IsUndead;

        /// <summary>The damage type of the last blow that landed (UWBody.LastDamageType).</summary>
        public int LastDamageType => Body.LastDamageType;

        /// <summary>A blow on the body (UWBody.ApplyDamage).</summary>
        public bool ApplyDamage(int damage, int damageType, int attacker)
        {
            return Body.ApplyDamage(damage, damageType, attacker);
        }

        /// <summary>A creature's death is committed (UWBody.MarkDestroyed).</summary>
        public void MarkDestroyed()
        {
            Body.MarkDestroyed();
        }

        public int GetConditionStringIndex()
        {
            return Health.GetConditionStringIndex();
        }
    }
}

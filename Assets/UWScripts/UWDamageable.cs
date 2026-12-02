using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE VIEW OF A BODY (cleanup plan 2, phase D step W8, 2026-12-02): critters, doors, barrels and chests carry it so a ray,
/// a probe or a look finds the body behind the picture. The body itself - hit points, the rules of a blow, the events - is
/// the core's UWBody, owned by the creature's actor (UWCreatureActor.Body) or by the session world for a thing (UWBodies,
/// made by the level build); this component shows it (Use) and raises its events for the Unity listeners (UWDoor,
/// UWContainerDamage). Until W8 the logic was here; until 2026-09-17 the hit points too (UWHealth since P2 of the engine
/// separation).
/// </summary>
public class UWDamageable : MonoBehaviour
{
    /// <summary>Called when the hit points drop to 0 (UWBody.Destroyed). Doors then burst open, a barrel becomes debris -
    /// what happens in each case is decided by the subscriber, not by this class.</summary>
    public System.Action<UWDamageable> Destroyed;

    /// <summary>On every hit, even if it does not kill (UWBody.Damaged) - a door writes its condition into the data
    /// (UWDoor).</summary>
    public System.Action<UWDamageable> Damaged;

    private UWBody mOBody;

    /// <summary>The body this view shows - a body of its own until the core's is handed in (Use).</summary>
    public UWBody Body
    {
        get
        {
            if (mOBody == null)
                fShow(new UWBody(new UWHealth()));

            return mOBody;
        }
    }

    /// <summary>The core's body (the actor's, or the thing's from UWBodies) - the view shows it from now on.</summary>
    public void Use(UWBody pOBody)
    {
        if (pOBody != null && pOBody != mOBody)
            fShow(pOBody);
    }

    private void fShow(UWBody pOBody)
    {
        fHide();
        mOBody = pOBody;
        mOBody.Destroyed += fOnBodyDestroyed;
        mOBody.Damaged += fOnBodyDamaged;
    }

    private void fHide()
    {
        if (mOBody == null)
            return;

        mOBody.Destroyed -= fOnBodyDestroyed;
        mOBody.Damaged -= fOnBodyDamaged;
    }

    private void OnDestroy()
    {
        fHide();
    }

    private void fOnBodyDestroyed(UWBody pOBody)
    {
        Destroyed?.Invoke(this);
    }

    private void fOnBodyDamaged(UWBody pOBody)
    {
        Damaged?.Invoke(this);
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
    public bool ApplyDamage(int piDamage, int piDamageType, int piAttacker)
    {
        return Body.ApplyDamage(piDamage, piDamageType, piAttacker);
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

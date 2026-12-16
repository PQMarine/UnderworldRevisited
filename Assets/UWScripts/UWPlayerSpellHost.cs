using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// WHAT EACH GAME KEEPS OF THE PLAYER'S CAST (cleanup plan 2 phase E2 step E6c, 2026-12-10): the rule of the place that
/// blocks magic, paralysis, where the cast's lines go, the runes' icons, Roaming Sight without a spell, Armageddon's
/// inventory and shelf, the first game's bullfrog, the look trigger, the second game's teleport, and the guards of the
/// one way to cast (UWPlayerCasting, E6d). Everything is read at the call; a seat holds nothing of a scene. The first
/// game's is UWCastSeatUw1, the second game's UWCastSeatUw2.
/// </summary>
public interface IUWCastSeat
{
    /// <summary>The game's player is there to cast (the first game's interaction, character and data; the second game's
    /// vitals, world and sleep) - UWPlayerCasting's guard (E6d).</summary>
    bool IsReady { get; }

    /// <summary>GameInputMode is not 0, where try_cast returns at once: a waiting spell, a thing on the pointer or used on
    /// another, the roaming view (the first game's UWHudRunes.InAnotherInputMode, the second game's screen's).</summary>
    bool InAnotherInputMode { get; }

    /// <summary>The game's rule: magic does not work on this tile (the first game's Void and anti-magic tiles, the second
    /// game's tile bit alone).</summary>
    bool IsMagicBlockedAt(UWLevelLoader pOLoader, UWTilePos pOTile);

    /// <summary>The player may cast (the second game's paralysis).</summary>
    bool CanAct { get; }

    /// <summary>Where a cast's lines go in this world (the first game's message scroll, the second game's night scroll).</summary>
    IUWPresentation PresentationOf(UWWorld pOWorld);

    void RefreshSpellIcons();

    void BeginRoamingSightWithoutSpell();

    /// <summary>Armageddon's part outside the level: the carried things and the rune shelf.</summary>
    void ClearInventoryAndShelf();

    void FireBullfrog(int piMode);

    bool FireLookTrigger(UWObject pOObject, int piSearchSkill);

    /// <summary>do_teleport on the second game; nothing on the first.</summary>
    void MovePlayer(int piLevel, UWTilePos pOTile);
}

/// <summary>
/// THE PLAYER AS A CASTER, ONCE FOR BOTH GAMES (cleanup plan 2 phase E2 step E6c, 2026-12-10, D35 (a); UWSpellHost and
/// UWSpellHostUw2 until then, built per cast at eight places from UWCharacter or UWVitalsUw2): what the engine-free
/// spell rules (UWSpellCasting and the class rules) ask of the player through IUWSpellHost and IUWSpellHostUw2. One host
/// for the run per game (Current); it reads everything at the call - the vitals the session player's
/// (UWSessionPlayer.CurrentVitals), the world the level loader's with the game's presentation (the cast's lines), the
/// waiting spell UWPendingSpell.Current - and the place the core's (D36 (a): magic blocked on the motion core's tile;
/// the first game asked UWCharacter's transform, the camera, the second game UWViewpoint's, 8 units beside the core).
/// What is each game's own is its IUWCastSeat.
/// </summary>
public sealed class UWPlayerSpellHost : IUWSpellHost, IUWSpellHostUw2
{
    private static UWPlayerSpellHost msFirst;

    private static UWPlayerSpellHost msSecond;

    private readonly IUWCastSeat mISeat;

    private UWPlayerSpellHost(IUWCastSeat pISeat)
    {
        mISeat = pISeat;
    }

    /// <summary>The running game's player as a caster.</summary>
    public static UWPlayerSpellHost Current
    {
        get
        {
            if (UWGameSession.Current != null && UWGameSession.Current.Game.Game == UWGame.Uw2)
                return msSecond ?? (msSecond = new UWPlayerSpellHost(new UWCastSeatUw2()));

            return msFirst ?? (msFirst = new UWPlayerSpellHost(new UWCastSeatUw1()));
        }
    }

    private static UWLevelLoader fLoader => UWScene.LevelLoader;

    private static UWPlayerVitals fVitals => UWSessionPlayer.CurrentVitals;

    /// <summary>The world with the game's presentation at this call; null without a level loader.</summary>
    public IUWWorld World
    {
        get
        {
            UWWorld lOWorld = UWWorld.Of(fLoader);

            return lOWorld != null ? UWScopedWorld.With(lOWorld, mISeat.PresentationOf(lOWorld)) : null;
        }
    }

    /// <summary>The player casts (a creature's cast is UWCreatureSpellHost's since cleanup step 4.10, 2026-10-18).</summary>
    public UWCastContext Cast => UWCastContext.ThePlayer;

    public UWDataImport.DataImport Data => fLoader != null ? fLoader.UWDataImporter : null;

    /// <summary>The game's rule on the motion core's tile (D36 (a)); no core, no block.</summary>
    public bool IsMagicBlocked
    {
        get
        {
            UWPlayerMotion lOMotion = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Motion : null;

            return lOMotion != null && fLoader != null && mISeat.IsMagicBlockedAt(fLoader, new UWTilePos(lOMotion.TileX, lOMotion.TileY));
        }
    }

    // ------------------------------------------------- The caster

    public bool HasPlayer => fVitals != null;

    public int PlayerLevel => fVitals != null ? fVitals.Level : 0;

    /// <summary>Mana ROUNDED DOWN for the spell rules (the cost check), where the conversation host rounds to the nearest
    /// (IUWConversationHost.PlayerMana) - two conventions on purpose, kept apart by cleanup step 3.1 (2026-10-17).</summary>
    public int PlayerMana => fVitals != null ? fVitals.CurrentMana : 0;

    public int PlayerCastingSkill => fVitals != null ? fVitals.GetSkill(UWPlayerData.Skill.Casting) : 0;

    public bool CanAct => mISeat.CanAct;

    /// <summary>The seat's guards for UWPlayerCasting (E6d).</summary>
    internal bool IsReady => mISeat.IsReady;

    internal bool InAnotherInputMode => mISeat.InAnotherInputMode;

    public void SpendMana(int piAmount)
    {
        fVitals?.SpendMana(piAmount);
    }

    public long GameTicks => UWGameSession.Current.Schedule.Now;

    public void RestoreManaFromSpell(int piMinorClass)
    {
        fVitals?.RestoreManaFromSpell(piMinorClass);
    }

    public void Heal(int piAmount)
    {
        fVitals?.Heal(piAmount);
    }

    public void HealFully()
    {
        fVitals?.HealFully();
    }

    public bool TryAddActiveSpell(int piMajorClass, int piMinorClass, int piStability)
    {
        return fVitals != null && fVitals.TryAddActiveSpell(piMajorClass, piMinorClass, piStability);
    }

    public void BeginRoamingSightWithoutSpell()
    {
        mISeat.BeginRoamingSightWithoutSpell();
    }

    /// <summary>The spell's hop on the body that walks (UWPlayerMovement.SpellHop), both games'.</summary>
    public void BouncePlayerUp()
    {
        if (UWScene.PlayerMovement != null)
            UWScene.PlayerMovement.SpellHop();
    }

    public void CurePoison()
    {
        fVitals?.CurePoison();
    }

    public void StartHallucination()
    {
        fVitals?.StartHallucination();
    }

    // ------------------------------------------------- Sounds and icons

    public void PlaySpellSound()
    {
        fPresentation.PlaySoundAtPlayer(UWSoundEffectId.Spell);
    }

    public void PlaySpellFailureSound()
    {
        fPresentation.PlaySoundAtPlayer(UWSoundEffectId.SpellFailure);
    }

    /// <summary>The cast's presentation - the world's, or without a level loader the game's own without a world (the
    /// sounds never depended on the loader).</summary>
    private IUWPresentation fPresentation
    {
        get
        {
            IUWWorld lOWorld = World;

            return lOWorld != null ? lOWorld.Presentation : UWPresentation.For(null, UWScene.Interaction);
        }
    }

    public void RefreshSpellIcons()
    {
        mISeat.RefreshSpellIcons();
    }

    // ------------------------------------------------- Pending spells (UWPendingSpell, E6b)

    /// <summary>The missile waits for its aim, asked at once in the modern scheme in both games (D39 (a),
    /// UWPendingSpell.AfterModernCast).</summary>
    public void BeginProjectileSpell(int piProjectileId, int piDamage, int piSpeed, int piManaCost)
    {
        UWPendingSpell lOSpell = UWPendingSpell.Current;

        if (lOSpell == null)
            return;

        lOSpell.BeginProjectile(piProjectileId, piDamage, piSpeed, piManaCost);
        lOSpell.AfterModernCast();
    }

    /// <summary>nail_1area: the spell waits for its clicked target with this host to cast it and the mana it holds (the
    /// second game's; the first game pays a target spell at its cast, UWMagicVariantUw1.PaysOnRelease).</summary>
    public void BeginTargetSpell(int piMajorClass, int piMinorClass, int piManaCost = 0)
    {
        UWPendingSpell lOSpell = UWPendingSpell.Current;

        if (lOSpell == null)
            return;

        lOSpell.BeginTarget(piMajorClass, piMinorClass, piManaCost, this);
        lOSpell.AfterModernCast();
    }

    public void FirePendingSpell()
    {
        UWPendingSpell.Current?.Fire();
    }

    // ------------------------------------------------- What goes through this cast's channel

    /// <summary>Armageddon: the inventory and the rune shelf (the seat's), the whole level cleared (ApplyArmageddon; the
    /// second game's ArmageddonActive reads the record's bit the rule sets), and the status refreshed - without equipment,
    /// armour, light and movement abilities are no longer correct. The rune bag in the record is the rules'.</summary>
    public void Armageddon()
    {
        UWLevelLoader lOLoader = fLoader;

        if (lOLoader == null)
            return;

        mISeat.ClearInventoryAndShelf();
        lOLoader.ApplyArmageddon();

        UWSessionPlayer.Current?.Host?.RefreshStatus();
    }

    public void FireBullfrog(int piMode)
    {
        mISeat.FireBullfrog(piMode);
    }

    /// <summary>sp_true_sight: the first look trigger in the thing's chain, by the game's trigger path.</summary>
    public bool FireLookTrigger(UWObject pOObject, int piSearchSkill)
    {
        return mISeat.FireLookTrigger(pOObject, piSearchSkill);
    }

    // ------------------------------------------------- IUWSpellHostUw2 (the second game's own spells ask it)

    public UWPlayerFile Record => UWPlayerStore.CurrentFileUw2;

    public UWPlayerVitals Vitals => fVitals;

    public bool PlayerFitsAt(UWTilePos pOTile)
    {
        return fLoader != null && fLoader.AdventurerFitsAt(pOTile.X, pOTile.Y);
    }

    public void MovePlayer(int piLevel, UWTilePos pOTile)
    {
        mISeat.MovePlayer(piLevel, pOTile);
    }

    public void SwingView(int piSteps)
    {
        UWPlayerLook lOLook = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerLook>() : null;

        if (lOLook != null)
            lOLook.Swing(piSteps);
    }
}

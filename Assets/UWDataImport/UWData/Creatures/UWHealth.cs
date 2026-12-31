#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE A CREATURE'S HIT POINTS ARE STORED: its record's byte 8 (UWNpc.HitPoints), the one
    /// store. A golem whose death is refused saves with 0 hit points, as his record holds them.
    /// </summary>
    public interface IUWHitPointStore
    {
        int HitPoints { get; set; }
    }

    /// <summary>
    /// Hit points of something that can take damage - critters, doors, barrels and chests - and
    /// the rules for taking damage. Engine-free;
    /// UWDamageable on the Unity side holds one and raises its events.
    ///
    /// The hit points come from the game data, not from an estimate: for critters the vitality from
    /// the critter table in OBJECTS.DAT, for doors the quality of the object, which in the original
    /// also carries the displayed condition (see UWCombat.GetConditionStringIndex).
    /// </summary>
    public sealed class UWHealth
    {
        private readonly UWGameSession _session;

        private int _maxHealth = 1;
        private int _currentHealth = 1;
        private int _initialHealth = 1;

        /// <summary>A creature's record, which holds the hit points instead of _currentHealth (see
        /// KeepHitPointsIn); null for a door, a barrel or a chest.</summary>
        private IUWHitPointStore? _store;

        /// <summary>Hit points in this session, whose rules scale and stop the damage.</summary>
        public UWHealth(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>With a store: the death is committed (see MarkDestroyed).</summary>
        private bool _destroyed;

        public int MaxHealth => _maxHealth;

        public int CurrentHealth => _store != null ? _store.HitPoints : _currentHealth;

        /// <summary>
        /// THE HIT POINTS GO TO THE CREATURE'S RECORD (see
        /// IUWHitPointStore): CurrentHealth reads it, every write goes to it, and destroyed does not
        /// mean "no hit points" but the death committed (MarkDestroyed) - a creature whose death
        /// was refused lives on with 0 hit points, as the golem does until his script sets 125
        /// (UWSpecialDeaths), and still takes blows. MaxHealth and InitialHealth stay as Initialise
        /// set them.
        /// </summary>
        public void KeepHitPointsIn(IUWHitPointStore store)
        {
            _store = store;
        }

        /// <summary>Whether the hit points live in a record (KeepHitPointsIn).</summary>
        public bool HasStore => _store != null;

        /// <summary>The death is committed: with a store the flag, else the hit points go to 0 - the
        /// creature that drowned or loaded dying, and the one a blow killed.</summary>
        public void MarkDestroyed()
        {
            if (_store != null)
                _destroyed = true;
            else
                _currentHealth = 0;
        }

        /// <summary>Armour: subtracted from the damage. For critters taken from the table.</summary>
        public int Armour { get; private set; }

        /// <summary>Defence value from the critter table. Target value of the hit roll - the higher,
        /// the harder to hit.</summary>
        public int Defence { get; private set; }

        /// <summary>Quality type from COMOBJ.DAT byte 10 - it selects the group of six condition
        /// words, see UWCombat.GetConditionStringIndex.</summary>
        public int QualityType { get; private set; }

        /// <summary>
        /// Quality CLASS from COMOBJ.DAT byte 6 (bits 2-3), not to be confused with the quality TYPE.
        /// It is how sturdy a thing is built: every point halves the damage (reference:
        /// damage.DamageOtherObjectTypes, basedamage shifted right by the quality class). A chest is
        /// class 2 and therefore takes a quarter of every blow, a barrel class 1 and half of it -
        /// which is why they hold out so much longer in the original than their 40 quality points
        /// suggest. Class 3 cannot be damaged at all.
        /// </summary>
        public int QualityClass { get; private set; }

        /// <summary>Resistance byte from comobj.dat - see UWDamageTypes.</summary>
        public int Resistances { get; private set; }

        public bool IsDestroyed => _store != null ? _destroyed : _currentHealth <= 0;

        /// <summary>Fraction of the remaining hit points, 0 to 1.</summary>
        public float HealthFraction => _maxHealth <= 0 ? 0f : CurrentHealth / (float)_maxHealth;

        /// <summary>How many points it was created with. Saving writes hit points back only if they
        /// differ from this or the data itself carried some.</summary>
        public int InitialHealth => _initialHealth;

        /// <summary>Quality class 3: takes no damage at all. It still has hit points, because the
        /// look message reads its condition from them.</summary>
        public bool IsIndestructible => _session.ObjectDamageRules.ShrugsOff(IsProtected, QualityClass);

        /// <summary>
        /// WORD 0 BIT 13 PROTECTS: DamageObjectAndDoors, which every blow of the player and of a creature and every blast
        /// runs through for an object that is not a creature, returns at once when that bit is set
        /// - no quality lost, nothing destroyed. In LEV.ARK 48 of 201 doors carry it, wooden ones of
        /// every class among them, and a few barrels and chests. It is
        /// the same bit that turns a door's swing (UWObject.DoorDirection). The condition the look
        /// message names still follows the class and the hit points, as for class 3.
        /// </summary>
        public bool IsProtected { get; set; }

        /// <summary>Whether the target is undead. For Smite Undead and Repel Undead.</summary>
        public bool IsUndead => UWDamageTypes.IsUndead(Resistances);

        /// <summary>Whether a blow can land at all: not yet destroyed and not indestructible.</summary>
        public bool CanTakeDamage => !IsDestroyed && !IsIndestructible;

        /// <summary>Sets hit points, armour, quality type, defence and resistances. currentHealth:
        /// how many points it starts with - for critters those from the object data (npc_hp). Full
        /// if not given.</summary>
        public void Initialise(int maxHealth, int armour, int qualityType, int defence = 0, int resistances = 0,
            int currentHealth = -1, int qualityClass = 0)
        {
            QualityClass = qualityClass < 0 ? 0 : qualityClass > 3 ? 3 : qualityClass;
            _maxHealth = maxHealth < 1 ? 1 : maxHealth;
            _currentHealth = currentHealth > 0 ? (currentHealth < _maxHealth ? currentHealth : _maxHealth) : _maxHealth;
            _initialHealth = _currentHealth;
            Armour = armour;
            QualityType = qualityType;
            Defence = defence;
            Resistances = resistances;
        }

        /// <summary>
        /// Subtracts damage and reports whether the target was destroyed by it. The caller checks
        /// CanTakeDamage first.
        ///
        /// The DAMAGE TYPE decides whether the blow lands at all: a fire elemental is immune to fire,
        /// a ghost to poison (see UWDamageTypes). If not given, nothing is checked.
        /// </summary>
        public bool ApplyDamage(int damage, int damageType = UWDamageTypes.None)
        {
            return TakeScaledDamage(ScaleDamage(damage, damageType));
        }

        /// <summary>
        /// What of a blow reaches the thing: the resistances first (check_res in damage_item),
        /// then halved once per quality class (damage_object, DAMAGE.C). Critters carry class 0.
        /// Rolls for a magic resistance, so it is asked once per blow; ApplyDamage does both
        /// halves, UWDamageable splits them for the spike of a door.
        /// </summary>
        public int ScaleDamage(int damage, int damageType = UWDamageTypes.None)
        {
            damage = _session.DamageTypes.Scale(Resistances, damage, damageType);
            damage >>= QualityClass;

            return damage < 0 ? 0 : damage;
        }

        /// <summary>Takes damage already scaled by ScaleDamage off the hit points and reports
        /// whether the target was destroyed by it. Not for a creature with a store: its mind takes
        /// the blow (DamageNPC, UWCritterBrain.OnDamaged) and commits the death.</summary>
        public bool TakeScaledDamage(int damage)
        {
            int health = CurrentHealth - (damage < 0 ? 0 : damage);

            SetHealth(health > 0 ? health : 0);

            return health <= 0;
        }

        /// <summary>Sets the hit points outright, 1 up to the maximum - for rules that change them
        /// without a blow. Not for a kill.</summary>
        public void SetCurrentHealth(int health)
        {
            SetHealth(System.Math.Max(1, System.Math.Min(_maxHealth, health)));
        }

        private void SetHealth(int health)
        {
            if (_store != null)
                _store.HitPoints = health;
            else
                _currentHealth = health;
        }

        /// <summary>
        /// Index of the condition word in string block 5. For the look message of a door.
        ///
        /// Uses the CURRENT hit points, not the fraction: for a door hit points and quality are the
        /// same number. The fraction would turn every undamaged door into one with quality 63 and thus
        /// massive, although the savegame holds about 40 and the original reports sturdy.
        ///
        /// WITH THE QUALITY CLASS: class 3 - the metal door, the portcullis - always gets the top
        /// word, "massive", whatever its hit points (the reference's look.GetDescriptionString does
        /// the same). So the metal door on level 2, tile 61/6 reads "massive" at quality 40,
        /// as in the original.
        /// </summary>
        public int GetConditionStringIndex()
        {
            return UWCombat.GetConditionStringIndex(QualityType, CurrentHealth, QualityClass);
        }
    }
}

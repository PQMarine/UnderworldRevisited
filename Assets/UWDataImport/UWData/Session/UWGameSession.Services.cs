#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SESSION'S RULES: the rule classes that read the game's state are instances of one session, made on first use
    /// and kept for the session's life. A new game gets new ones with its new session.
    /// </summary>
    public sealed partial class UWGameSession
    {
        // ------------------------------------------------- The save

        private UWLevelWriter? _levelWriter;

        /// <summary>UWLevelWriter on this session.</summary>
        public UWLevelWriter LevelWriter => _levelWriter ?? (_levelWriter = new UWLevelWriter(this));

        // ------------------------------------------------- Combat and damage

        private UWCritterCombat? _critterCombat;

        /// <summary>UWCritterCombat on this session.</summary>
        public UWCritterCombat CritterCombat => _critterCombat ?? (_critterCombat = new UWCritterCombat(this));

        private UWPlayerStrikeRules? _playerStrikeRules;

        /// <summary>UWPlayerStrikeRules on this session.</summary>
        public UWPlayerStrikeRules PlayerStrikeRules => _playerStrikeRules ?? (_playerStrikeRules = new UWPlayerStrikeRules(this));

        private UWWeaponPowersUw2? _weaponPowersUw2;

        /// <summary>UWWeaponPowersUw2 on this session.</summary>
        public UWWeaponPowersUw2 WeaponPowersUw2 => _weaponPowersUw2 ?? (_weaponPowersUw2 = new UWWeaponPowersUw2(this));

        private UWObjectDamageRules? _objectDamageRules;

        /// <summary>UWObjectDamageRules on this session.</summary>
        public UWObjectDamageRules ObjectDamageRules => _objectDamageRules ?? (_objectDamageRules = new UWObjectDamageRules(this));

        private UWArmourProtection? _armourProtection;

        /// <summary>UWArmourProtection on this session.</summary>
        public UWArmourProtection ArmourProtection => _armourProtection ?? (_armourProtection = new UWArmourProtection(this));

        private UWAttackResolution? _attackResolution;

        /// <summary>UWAttackResolution on this session.</summary>
        public UWAttackResolution AttackResolution => _attackResolution ?? (_attackResolution = new UWAttackResolution(this));

        private UWCombat? _combat;

        /// <summary>UWCombat on this session.</summary>
        public UWCombat Combat => _combat ?? (_combat = new UWCombat(this));

        private UWTileBlastRules? _tileBlastRules;

        /// <summary>UWTileBlastRules on this session.</summary>
        public UWTileBlastRules TileBlastRules => _tileBlastRules ?? (_tileBlastRules = new UWTileBlastRules(this));

        private UWDamagePipeline? _damagePipeline;

        /// <summary>UWDamagePipeline on this session.</summary>
        public UWDamagePipeline DamagePipeline => _damagePipeline ?? (_damagePipeline = new UWDamagePipeline(this));

        private UWPlayerAttack? _playerAttack;

        /// <summary>UWPlayerAttack on this session.</summary>
        public UWPlayerAttack PlayerAttack => _playerAttack ?? (_playerAttack = new UWPlayerAttack(this));

        private UWPlayerRangedRules? _playerRangedRules;

        /// <summary>UWPlayerRangedRules on this session.</summary>
        public UWPlayerRangedRules PlayerRangedRules => _playerRangedRules ?? (_playerRangedRules = new UWPlayerRangedRules(this));

        private UWDamageTypes? _damageTypes;

        /// <summary>UWDamageTypes on this session.</summary>
        public UWDamageTypes DamageTypes => _damageTypes ?? (_damageTypes = new UWDamageTypes(this));

        private UWMissileHitRules? _missileHitRules;

        /// <summary>UWMissileHitRules on this session.</summary>
        public UWMissileHitRules MissileHitRules => _missileHitRules ?? (_missileHitRules = new UWMissileHitRules(this));

        // ------------------------------------------------- Traps, triggers, schedules

        private UWTrapTable? _trapKinds;

        private UWDoActionTable? _doActions;

        /// <summary>The game's trap kinds by id, the handlers being this session's rules
        /// (IUWGameProfile.CreateTrapKinds).</summary>
        public UWTrapTable TrapKinds => _trapKinds ?? (_trapKinds = Game.CreateTrapKinds(this));

        /// <summary>The game's a_do actions by quality, on this session's rules (IUWGameProfile.CreateDoActions).</summary>
        public UWDoActionTable DoActions => _doActions ?? (_doActions = Game.CreateDoActions(this));

        private UWTrapRulesUw2? _trapRulesUw2;

        /// <summary>UWTrapRulesUw2 on this session.</summary>
        public UWTrapRulesUw2 TrapRulesUw2 => _trapRulesUw2 ?? (_trapRulesUw2 = new UWTrapRulesUw2(this));

        private UWSpillRules? _spillRules;

        /// <summary>UWSpillRules on this session.</summary>
        public UWSpillRules SpillRules => _spillRules ?? (_spillRules = new UWSpillRules(Game.Facts.Objects));

        private UWDoorUse? _doorUse;

        /// <summary>UWDoorUse on this session.</summary>
        public UWDoorUse DoorUse => _doorUse ?? (_doorUse = new UWDoorUse(this));

        private UWContainerUse? _containerUse;

        /// <summary>UWContainerUse on this session.</summary>
        public UWContainerUse ContainerUse => _containerUse ?? (_containerUse = new UWContainerUse(this));

        private UWThingDestruction? _thingDestruction;

        /// <summary>UWThingDestruction on this session.</summary>
        public UWThingDestruction ThingDestruction => _thingDestruction ?? (_thingDestruction = new UWThingDestruction(this));

        private UWAnvilRepair? _anvilRepair;

        /// <summary>UWAnvilRepair on this session.</summary>
        public UWAnvilRepair AnvilRepair => _anvilRepair ?? (_anvilRepair = new UWAnvilRepair(this));

        private UWStewRules? _stewRules;

        /// <summary>UWStewRules on this session.</summary>
        public UWStewRules StewRules => _stewRules ?? (_stewRules = new UWStewRules(this));

        private UWStatusReport? _statusReport;

        /// <summary>The compass's report in the game's own lines.</summary>
        public UWStatusReport StatusReport => _statusReport ?? (_statusReport = Game.Texts.CreateStatusReport(this));

        private UWTalkRules? _talkRules;

        /// <summary>UWTalkRules on this session.</summary>
        public UWTalkRules TalkRules => _talkRules ?? (_talkRules = new UWTalkRules(Game));

        private UWTrapRules? _trapRules;

        /// <summary>UWTrapRules on this session.</summary>
        public UWTrapRules TrapRules => _trapRules ?? (_trapRules = new UWTrapRules(this));

        private UWEndgameRules? _endgameRules;

        /// <summary>UWEndgameRules on this session.</summary>
        public UWEndgameRules EndgameRules => _endgameRules ?? (_endgameRules = new UWEndgameRules(this));

        private UWTrapLog? _trapLog;

        /// <summary>UWTrapLog on this session.</summary>
        public UWTrapLog TrapLog => _trapLog ?? (_trapLog = new UWTrapLog(this));

        private UWScheduleRulesUw2? _scheduleRulesUw2;

        /// <summary>UWScheduleRulesUw2 on this session.</summary>
        public UWScheduleRulesUw2 ScheduleRulesUw2 => _scheduleRulesUw2 ?? (_scheduleRulesUw2 = new UWScheduleRulesUw2(this));

        private UWArenaRulesUw2? _arenaRulesUw2;

        /// <summary>UWArenaRulesUw2 on this session.</summary>
        public UWArenaRulesUw2 ArenaRulesUw2 => _arenaRulesUw2 ?? (_arenaRulesUw2 = new UWArenaRulesUw2(this));

        private UWTrapDisarming? _trapDisarming;

        /// <summary>UWTrapDisarming on this session.</summary>
        public UWTrapDisarming TrapDisarming => _trapDisarming ?? (_trapDisarming = new UWTrapDisarming(this));

        private UWTrapEffects? _trapEffects;

        /// <summary>UWTrapEffects on this session.</summary>
        public UWTrapEffects TrapEffects => _trapEffects ?? (_trapEffects = new UWTrapEffects(this));

        private UWQuestThingGuard? _questThingGuard;

        /// <summary>UWQuestThingGuard on this session.</summary>
        public UWQuestThingGuard QuestThingGuard => _questThingGuard ?? (_questThingGuard = new UWQuestThingGuard(this));

        private UWLevelHacksUw2? _levelHacksUw2;

        /// <summary>UWLevelHacksUw2 on this session.</summary>
        public UWLevelHacksUw2 LevelHacksUw2 => _levelHacksUw2 ?? (_levelHacksUw2 = new UWLevelHacksUw2(this));

        // ------------------------------------------------- Magic

        private UWSpellCasting? _spellCasting;

        /// <summary>UWSpellCasting on this session.</summary>
        public UWSpellCasting SpellCasting => _spellCasting ?? (_spellCasting = new UWSpellCasting(this));

        private UWRunicMagic? _runicMagic;

        /// <summary>UWRunicMagic on this session.</summary>
        public UWRunicMagic RunicMagic => _runicMagic ?? (_runicMagic = new UWRunicMagic(this));

        private UWAreaSpellRules? _areaSpellRules;

        /// <summary>UWAreaSpellRules on this session.</summary>
        public UWAreaSpellRules AreaSpellRules => _areaSpellRules ?? (_areaSpellRules = new UWAreaSpellRules(this));

        private UWAreaSpellRulesUw2? _areaSpellRulesUw2;

        /// <summary>UWAreaSpellRulesUw2 on this session.</summary>
        public UWAreaSpellRulesUw2 AreaSpellRulesUw2 => _areaSpellRulesUw2 ?? (_areaSpellRulesUw2 = new UWAreaSpellRulesUw2(this));

        private UWSummonSpellRules? _summonSpellRules;

        /// <summary>UWSummonSpellRules on this session.</summary>
        public UWSummonSpellRules SummonSpellRules => _summonSpellRules ?? (_summonSpellRules = new UWSummonSpellRules(this));

        private UWSummonSpellRulesUw2? _summonSpellRulesUw2;

        /// <summary>UWSummonSpellRulesUw2 on this session.</summary>
        public UWSummonSpellRulesUw2 SummonSpellRulesUw2 => _summonSpellRulesUw2 ?? (_summonSpellRulesUw2 = new UWSummonSpellRulesUw2(this));

        private UWTargetSpellRules? _targetSpellRules;

        /// <summary>UWTargetSpellRules on this session.</summary>
        public UWTargetSpellRules TargetSpellRules => _targetSpellRules ?? (_targetSpellRules = new UWTargetSpellRules(this));

        private UWTargetSpellRulesUw2? _targetSpellRulesUw2;

        /// <summary>UWTargetSpellRulesUw2 on this session.</summary>
        public UWTargetSpellRulesUw2 TargetSpellRulesUw2 => _targetSpellRulesUw2 ?? (_targetSpellRulesUw2 = new UWTargetSpellRulesUw2(this));

        private UWObjectSpellRulesUw2? _objectSpellRulesUw2;

        /// <summary>UWObjectSpellRulesUw2 on this session.</summary>
        public UWObjectSpellRulesUw2 ObjectSpellRulesUw2 => _objectSpellRulesUw2 ?? (_objectSpellRulesUw2 = new UWObjectSpellRulesUw2(this));

        private UWObjectSpellCastUw2? _objectSpellCastUw2;

        /// <summary>UWObjectSpellCastUw2 on this session.</summary>
        public UWObjectSpellCastUw2 ObjectSpellCastUw2 => _objectSpellCastUw2 ?? (_objectSpellCastUw2 = new UWObjectSpellCastUw2(this));

        private UWItemSpellRules? _itemSpellRules;

        /// <summary>UWItemSpellRules on this session.</summary>
        public UWItemSpellRules ItemSpellRules => _itemSpellRules ?? (_itemSpellRules = new UWItemSpellRules(this));

        private UWEnchantSpellRulesUw2? _enchantSpellRulesUw2;

        /// <summary>UWEnchantSpellRulesUw2 on this session.</summary>
        public UWEnchantSpellRulesUw2 EnchantSpellRulesUw2 => _enchantSpellRulesUw2 ?? (_enchantSpellRulesUw2 = new UWEnchantSpellRulesUw2(this));

        private UWMiscSpellRules? _miscSpellRules;

        /// <summary>UWMiscSpellRules on this session.</summary>
        public UWMiscSpellRules MiscSpellRules => _miscSpellRules ?? (_miscSpellRules = new UWMiscSpellRules(this));

        private UWSpecialSpellRulesUw2? _specialSpellRulesUw2;

        /// <summary>UWSpecialSpellRulesUw2 on this session.</summary>
        public UWSpecialSpellRulesUw2 SpecialSpellRulesUw2 => _specialSpellRulesUw2 ?? (_specialSpellRulesUw2 = new UWSpecialSpellRulesUw2(this));

        private UWExtraSpellRulesUw2? _extraSpellRulesUw2;

        /// <summary>UWExtraSpellRulesUw2 on this session.</summary>
        public UWExtraSpellRulesUw2 ExtraSpellRulesUw2 => _extraSpellRulesUw2 ?? (_extraSpellRulesUw2 = new UWExtraSpellRulesUw2(this));

        private UWCarriedSpellRulesUw2? _carriedSpellRulesUw2;

        /// <summary>UWCarriedSpellRulesUw2 on this session.</summary>
        public UWCarriedSpellRulesUw2 CarriedSpellRulesUw2 => _carriedSpellRulesUw2 ?? (_carriedSpellRulesUw2 = new UWCarriedSpellRulesUw2(this));

        private UWRuneRulesUw2? _runeRulesUw2;

        /// <summary>UWRuneRulesUw2 on this session.</summary>
        public UWRuneRulesUw2 RuneRulesUw2 => _runeRulesUw2 ?? (_runeRulesUw2 = new UWRuneRulesUw2(this));

        private UWMoonstoneRules? _moonstoneRules;

        /// <summary>UWMoonstoneRules on this session.</summary>
        public UWMoonstoneRules MoonstoneRules => _moonstoneRules ?? (_moonstoneRules = new UWMoonstoneRules(this));

        private UWInstrumentRules? _instrumentRules;

        /// <summary>UWInstrumentRules on this session.</summary>
        public UWInstrumentRules InstrumentRules => _instrumentRules ?? (_instrumentRules = new UWInstrumentRules(this));

        private UWShrineRules? _shrineRules;

        /// <summary>UWShrineRules on this session.</summary>
        public UWShrineRules ShrineRules => _shrineRules ?? (_shrineRules = new UWShrineRules(this));

        private UWTybalOrbRules? _tybalOrbRules;

        /// <summary>UWTybalOrbRules on this session.</summary>
        public UWTybalOrbRules TybalOrbRules => _tybalOrbRules ?? (_tybalOrbRules = new UWTybalOrbRules(this));

        // ------------------------------------------------- Items, use, inventory

        private UWItemUse? _itemUse;

        /// <summary>UWItemUse on this session.</summary>
        public UWItemUse ItemUse => _itemUse ?? (_itemUse = new UWItemUse(this));

        private UWItemDescriptions? _itemDescriptions;

        /// <summary>UWItemDescriptions on this session.</summary>
        public UWItemDescriptions ItemDescriptions => _itemDescriptions ?? (_itemDescriptions = new UWItemDescriptions(this));

        private UWLightSourceTable? _lightSourceTable;

        /// <summary>UWLightSourceTable on this session.</summary>
        public UWLightSourceTable LightSourceTable => _lightSourceTable ?? (_lightSourceTable = new UWLightSourceTable(this));

        private UWLockRules? _lockRules;

        /// <summary>UWLockRules on this session.</summary>
        public UWLockRules LockRules => _lockRules ?? (_lockRules = new UWLockRules(this));

        private UWLoreCheck? _loreCheck;

        /// <summary>UWLoreCheck on this session.</summary>
        public UWLoreCheck LoreCheck => _loreCheck ?? (_loreCheck = new UWLoreCheck(this));

        private UWObjectLightColour? _objectLightColour;

        /// <summary>UWObjectLightColour on this session.</summary>
        public UWObjectLightColour ObjectLightColour => _objectLightColour ?? (_objectLightColour = new UWObjectLightColour(this));

        private UWObjectLimitRules? _objectLimitRules;

        /// <summary>UWObjectLimitRules on this session.</summary>
        public UWObjectLimitRules ObjectLimitRules => _objectLimitRules ?? (_objectLimitRules = new UWObjectLimitRules(this));

        private UWObjectMechanics? _objectMechanics;

        /// <summary>UWObjectMechanics on this session.</summary>
        public UWObjectMechanics ObjectMechanics => _objectMechanics ?? (_objectMechanics = new UWObjectMechanics(this));

        private UWPickupRules? _pickupRules;

        /// <summary>UWPickupRules on this session.</summary>
        public UWPickupRules PickupRules => _pickupRules ?? (_pickupRules = new UWPickupRules(this));

        private UWPlayerReach? _playerReach;

        /// <summary>UWPlayerReach on this session.</summary>
        public UWPlayerReach PlayerReach => _playerReach ?? (_playerReach = new UWPlayerReach(this));

        private UWReachRules? _reachRules;

        /// <summary>UWReachRules on this session.</summary>
        public UWReachRules ReachRules => _reachRules ?? (_reachRules = new UWReachRules(this));

        private UWRepairRules? _repairRules;

        /// <summary>UWRepairRules on this session.</summary>
        public UWRepairRules RepairRules => _repairRules ?? (_repairRules = new UWRepairRules(this));

        private UWScatterRules? _scatterRules;

        /// <summary>UWScatterRules on this session.</summary>
        public UWScatterRules ScatterRules => _scatterRules ?? (_scatterRules = new UWScatterRules(this));

        private UWSilverTreeRules? _silverTreeRules;

        /// <summary>UWSilverTreeRules on this session.</summary>
        public UWSilverTreeRules SilverTreeRules => _silverTreeRules ?? (_silverTreeRules = new UWSilverTreeRules(this));

        private UWTalismans? _talismans;

        /// <summary>UWTalismans on this session.</summary>
        public UWTalismans Talismans => _talismans ?? (_talismans = new UWTalismans(this));

        private UWToolRules? _toolRules;

        /// <summary>UWToolRules on this session.</summary>
        public UWToolRules ToolRules => _toolRules ?? (_toolRules = new UWToolRules(this));

        private UWUseOn? _useOn;

        /// <summary>UWUseOn on this session.</summary>
        public UWUseOn UseOn => _useOn ?? (_useOn = new UWUseOn(this));

        private UWUseRulesUw2? _useRulesUw2;

        /// <summary>UWUseRulesUw2 on this session.</summary>
        public UWUseRulesUw2 UseRulesUw2 => _useRulesUw2 ?? (_useRulesUw2 = new UWUseRulesUw2(this));

        private UWEating? _eating;

        /// <summary>UWEating on this session.</summary>
        public UWEating Eating => _eating ?? (_eating = new UWEating(this));

        private UWEquipmentWear? _equipmentWear;

        /// <summary>UWEquipmentWear on this session.</summary>
        public UWEquipmentWear EquipmentWear => _equipmentWear ?? (_equipmentWear = new UWEquipmentWear(this));

        private UWExplodingBook? _explodingBook;

        /// <summary>UWExplodingBook on this session.</summary>
        public UWExplodingBook ExplodingBook => _explodingBook ?? (_explodingBook = new UWExplodingBook(this));

        private UWCarriedUseUw2? _carriedUseUw2;

        /// <summary>UWCarriedUseUw2 on this session.</summary>
        public UWCarriedUseUw2 CarriedUseUw2 => _carriedUseUw2 ?? (_carriedUseUw2 = new UWCarriedUseUw2(this));

        private UWCarriedSlots? _carriedSlots;

        /// <summary>UWCarriedSlots on this session.</summary>
        public UWCarriedSlots CarriedSlots => _carriedSlots ?? (_carriedSlots = new UWCarriedSlots(this));

        private UWSkillCheck? _skillCheck;

        /// <summary>UWSkillCheck on this session.</summary>
        public UWSkillCheck SkillCheck => _skillCheck ?? (_skillCheck = new UWSkillCheck(this));

        private UWExplosionRules? _explosionRules;

        /// <summary>UWExplosionRules on this session.</summary>
        public UWExplosionRules ExplosionRules => _explosionRules ?? (_explosionRules = new UWExplosionRules(this));

        private UWAreaWalk? _areaWalk;

        /// <summary>UWAreaWalk on this session.</summary>
        public UWAreaWalk AreaWalk => _areaWalk ?? (_areaWalk = new UWAreaWalk(this));

        private UWToolRulesUw2? _toolRulesUw2;

        /// <summary>UWToolRulesUw2 on this session.</summary>
        public UWToolRulesUw2 ToolRulesUw2 => _toolRulesUw2 ?? (_toolRulesUw2 = new UWToolRulesUw2(this));

        private UWLockRulesUw2? _lockRulesUw2;

        /// <summary>UWLockRulesUw2 on this session.</summary>
        public UWLockRulesUw2 LockRulesUw2 => _lockRulesUw2 ?? (_lockRulesUw2 = new UWLockRulesUw2(this));

        private UWFoodUw2? _foodUw2;

        /// <summary>UWFoodUw2 on this session.</summary>
        public UWFoodUw2 FoodUw2 => _foodUw2 ?? (_foodUw2 = new UWFoodUw2(this));

        private UWItemTargetRules? _itemTargetRules;

        /// <summary>UWItemTargetRules on this session.</summary>
        public UWItemTargetRules ItemTargetRules => _itemTargetRules ?? (_itemTargetRules = new UWItemTargetRules(this));

        private UWDjinnRulesUw2? _djinnRulesUw2;

        /// <summary>UWDjinnRulesUw2 on this session.</summary>
        public UWDjinnRulesUw2 DjinnRulesUw2 => _djinnRulesUw2 ?? (_djinnRulesUw2 = new UWDjinnRulesUw2(this));

        private UWGroundShadowRule? _groundShadowRule;

        /// <summary>UWGroundShadowRule on this session.</summary>
        public UWGroundShadowRule GroundShadowRule => _groundShadowRule ?? (_groundShadowRule = new UWGroundShadowRule(this));

        // ------------------------------------------------- Creatures

        private UWCreatureMaking? _creatureMaking;

        /// <summary>UWCreatureMaking on this session.</summary>
        public UWCreatureMaking CreatureMaking => _creatureMaking ?? (_creatureMaking = new UWCreatureMaking(this));

        private UWCreatureRemains? _creatureRemains;

        /// <summary>UWCreatureRemains on this session.</summary>
        public UWCreatureRemains CreatureRemains => _creatureRemains ?? (_creatureRemains = new UWCreatureRemains(this));

        private UWCritterLoot? _critterLoot;

        /// <summary>UWCritterLoot on this session.</summary>
        public UWCritterLoot CritterLoot => _critterLoot ?? (_critterLoot = new UWCritterLoot(this));

        private UWRespawnRules? _respawnRules;

        /// <summary>UWRespawnRules on this session.</summary>
        public UWRespawnRules RespawnRules => _respawnRules ?? (_respawnRules = new UWRespawnRules(this));

        private UWLevelExit? _levelExit;

        /// <summary>UWLevelExit on this session.</summary>
        public UWLevelExit LevelExit => _levelExit ?? (_levelExit = new UWLevelExit(this));

        private UWSpecialDeaths? _specialDeaths;

        /// <summary>UWSpecialDeaths on this session.</summary>
        public UWSpecialDeaths SpecialDeaths => _specialDeaths ?? (_specialDeaths = new UWSpecialDeaths(this));

        private UWSpecialDeathsUw2? _specialDeathsUw2;

        /// <summary>UWSpecialDeathsUw2 on this session.</summary>
        public UWSpecialDeathsUw2 SpecialDeathsUw2 => _specialDeathsUw2 ?? (_specialDeathsUw2 = new UWSpecialDeathsUw2(this));

        private UWBlowRouting? _blowRouting;

        /// <summary>UWBlowRouting on this session.</summary>
        public UWBlowRouting BlowRouting => _blowRouting ?? (_blowRouting = new UWBlowRouting(this));

        // ------------------------------------------------- Player and conversation

        private UWDeathRules? _deathRules;

        /// <summary>UWDeathRules on this session.</summary>
        public UWDeathRules DeathRules => _deathRules ?? (_deathRules = new UWDeathRules(this));

        private UWDeathRulesUw2? _deathRulesUw2;

        /// <summary>UWDeathRulesUw2 on this session.</summary>
        public UWDeathRulesUw2 DeathRulesUw2 => _deathRulesUw2 ?? (_deathRulesUw2 = new UWDeathRulesUw2(this));

        private UWExperience? _experience;

        /// <summary>UWExperience on this session.</summary>
        public UWExperience Experience => _experience ?? (_experience = new UWExperience(this));

        private UWImpactRules? _impactRules;

        /// <summary>UWImpactRules on this session.</summary>
        public UWImpactRules ImpactRules => _impactRules ?? (_impactRules = new UWImpactRules(this));

        private UWPlayerHostRules? _playerHostRules;

        /// <summary>UWPlayerHostRules on this session.</summary>
        public UWPlayerHostRules PlayerHostRules => _playerHostRules ?? (_playerHostRules = new UWPlayerHostRules(this));

        private UWSleepRules? _sleepRules;

        /// <summary>UWSleepRules on this session.</summary>
        public UWSleepRules SleepRules => _sleepRules ?? (_sleepRules = new UWSleepRules(this));

        private UWConversationRulesUw2? _conversationRulesUw2;

        /// <summary>UWConversationRulesUw2 on this session.</summary>
        public UWConversationRulesUw2 ConversationRulesUw2 => _conversationRulesUw2 ?? (_conversationRulesUw2 = new UWConversationRulesUw2(this));

        private UWThingSpellWait? _thingSpellWait;

        /// <summary>UWThingSpellWait on this session.</summary>
        public UWThingSpellWait ThingSpellWait => _thingSpellWait ?? (_thingSpellWait = new UWThingSpellWait(this));

        // ------------------------------------------------- Flow and world

        private UWSessionStart? _start;

        /// <summary>UWSessionStart on this session.</summary>
        public UWSessionStart Start => _start ?? (_start = new UWSessionStart(this));

        private UWSessionSave? _save;

        /// <summary>UWSessionSave on this session.</summary>
        public UWSessionSave Save => _save ?? (_save = new UWSessionSave(this));

        private UWSaveCodec? _saveCodec;

        /// <summary>UWSaveCodec on this session.</summary>
        public UWSaveCodec SaveCodec => _saveCodec ?? (_saveCodec = new UWSaveCodec(this));

        private UWSessionSleep? _sleep;

        /// <summary>UWSessionSleep on this session.</summary>
        public UWSessionSleep Sleep => _sleep ?? (_sleep = new UWSessionSleep(this));

        private UWSessionInventoryUw2? _inventoryUw2;

        /// <summary>UWSessionInventoryUw2 on this session.</summary>
        public UWSessionInventoryUw2 InventoryUw2 => _inventoryUw2 ?? (_inventoryUw2 = new UWSessionInventoryUw2(this));

        private UWLevelBuild? _levelBuild;

        /// <summary>UWLevelBuild on this session.</summary>
        public UWLevelBuild LevelBuild => _levelBuild ?? (_levelBuild = new UWLevelBuild(this));

        private UWWorldCapture? _worldCapture;

        /// <summary>UWWorldCapture on this session.</summary>
        public UWWorldCapture WorldCapture => _worldCapture ?? (_worldCapture = new UWWorldCapture(this));

        private UWConversationEndUw2? _conversationEndUw2;

        /// <summary>UWConversationEndUw2 on this session.</summary>
        public UWConversationEndUw2 ConversationEndUw2 => _conversationEndUw2 ?? (_conversationEndUw2 = new UWConversationEndUw2(this));

        private UWSessionSchedulesUw2? _schedulesUw2;

        /// <summary>UWSessionSchedulesUw2 on this session.</summary>
        public UWSessionSchedulesUw2 SchedulesUw2 => _schedulesUw2 ?? (_schedulesUw2 = new UWSessionSchedulesUw2(this));

        private UWTheftRules? _theftRules;

        /// <summary>UWTheftRules on this session.</summary>
        public UWTheftRules TheftRules => _theftRules ?? (_theftRules = new UWTheftRules(this));

        private UWFishingRules? _fishingRules;

        /// <summary>UWFishingRules on this session.</summary>
        public UWFishingRules FishingRules => _fishingRules ?? (_fishingRules = new UWFishingRules(this));

        private UWGlowingRockRules? _glowingRockRules;

        /// <summary>UWGlowingRockRules on this session.</summary>
        public UWGlowingRockRules GlowingRockRules => _glowingRockRules ?? (_glowingRockRules = new UWGlowingRockRules(this));

        private UWSightBand? _sightBand;

        /// <summary>UWSightBand on this session.</summary>
        public UWSightBand SightBand => _sightBand ?? (_sightBand = new UWSightBand(this));
    }
}

#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>What the player's blow asks of the game around it that the core does not hold: the lines, the attack bonus
    /// and the poison share of the status, and the status pass after a piece wore. The session's attack answers
    /// (UWSessionAttack).</summary>
    public interface IUWStrikeHost : IUWMessageSink
    {
        /// <summary>The status's accuracy bonus for the blow (DoPlayerWeapon's).</summary>
        int MeleeAttackBonus { get; }

        /// <summary>Poison Weapon's share for a sharp weapon on a creature that bleeds.</summary>
        int PoisonWeaponShare { get; }

        /// <summary>A piece of equipment wore: the status pass runs again.</summary>
        void EquipmentWorn();
    }

    /// <summary>THE BLOW'S PROBE in the original's units (resolve_attack): the attacker's eighth cell and the probe's centre
    /// after move_along, the heading in 256ths, the feet's zpos, the weapon's size (the fist's for anything outside class 0),
    /// the avatar's height, the bottom above the feet and the height.</summary>
    public struct UWStrikeProbe
    {
        public UWTilePos From;

        public UWTilePos At;

        public int Heading;

        public int FeetZPos;

        public int Radius;

        public int AvatarHeight;

        /// <summary>The bottom above the feet: the swing's third of the avatar plus the view's pitch over 0x200, truncated as
        /// the original's division.</summary>
        public int OffsetZ;

        /// <summary>OffsetZ with the pitch's fraction kept, for the pictures.</summary>
        public float OffsetExact;

        public int HeightZ;

        public int BottomZ => FeetZPos + OffsetZ;

        public int TopZ => BottomZ + HeightZ;

        /// <summary>hitz above the probe's bottom (COMBAT.C): a sixth of the attacker's height.</summary>
        public int HitAboveBottom => AvatarHeight / 6;
    }

    /// <summary>What became of a blow.</summary>
    public enum UWStrikeKind
    {
        /// <summary>Nothing in the probe and no wall the walk reached: the miss sound.</summary>
        Air,

        /// <summary>Nothing in the probe, a wall the walk reached: the spark and its sound, the miss sound by the game.</summary>
        Wall,

        /// <summary>Things in the probe, none in the blow's height: the miss sound, the terrain is not asked.</summary>
        StruckNothing,

        /// <summary>A target without a body that takes blows: the miss sound.</summary>
        NoBlows,

        /// <summary>The weapon has no row: nothing at all.</summary>
        NoWeapon,

        /// <summary>The check failed: the blocked sound at the target; a creature notices the blow.</summary>
        Blocked,

        /// <summary>The blow landed.</summary>
        Hit
    }

    /// <summary>
    /// THE BLOW FOR THE SHOW: what the pictures and the sounds need, nothing they decide. The
    /// target is the struck object (a creature's own record object, UWCreatureActor.Npc) and the actor when it is one.
    /// </summary>
    public sealed class UWStrikeResult
    {
        public UWStrikeKind Kind;

        public UWStrikeProbe Probe;

        /// <summary>The miss sound (effect 0x0A) after whatever else: always but at a wall, where the game decides.</summary>
        public bool MissSound;

        public int WallX8;

        public int WallY8;

        public int WallZ;

        public int WallSound;

        public UWObject? Target;

        public UWCreatureActor? Actor;

        public UWBody? Body;

        public int Part = UWAttackResolution.NoPart;

        public int Damage;

        public bool Critical;

        /// <summary>The creature bleeds when hit (its row's blood): a critical that draws blood splashes twice.</summary>
        public bool Bleeds;

        public int HitSound;

        public int HitVolume;

        public int BlockedSound;

        public int WeaponPower;

        /// <summary>The special weapon's power fires after the hit (player_attack, COMBAT.C:790).</summary>
        public bool PowerFires;

        /// <summary>The numbers of the check, for the attack log.</summary>
        public UWPlayerAttack.MeleeResult Numbers;
    }

    /// <summary>
    /// THE PLAYER'S BLOW AT ITS HIT FRAME (resolve_attack, AttackerAppliesFinalDamage, find_wall_coll, do_miss; UnderworldExhumed
    /// combat/COMBAT.C). UWPlayerMelee (Unity) asks the pictures' components for the target, the body, the part and the facing.
    ///
    /// (a) THE PROBE AND THE TARGET: the probe from the session player's motion core (his eighth cell, his heading, his feet)
    /// and the look's pitch, the swing's ninth and the weapon's size; the target from the level data's boxes
    /// (UWMobileWorld.FindBlowTarget: the lying objects and the creatures' live records), its body by the data (the actor's,
    /// UWBodies for a thing). Nothing there: find_wall_coll's walk (UWMobileWorld.FindWallImpact).
    /// (b) THE HIT, THE WEAR AND THE DAGGER: the part picked against the probe, the flank from both headings, the weapon's
    /// enchantments and power, the poison share, the check and the dice (UWPlayerAttack.ResolveMelee, whose draws keep the
    /// original's order), the weapon's wear inside the check (frp_check), the blow through the world - a miss as the player's
    /// blow with 0 on a creature -, Altara's dagger broken by the Listener's death while it lands. A critical hit on the
    /// player wears the piece the part picks (WearOnCriticalHit); a destroyed piece lies as debris at his feet.
    /// (c) THE RESULT for the show (UWStrikeResult): sounds, the spark's spot, the target, part, damage, critical, blood,
    /// the power.
    /// </summary>
    public sealed class UWPlayerStrikeRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.PlayerStrikeRules).</summary>
        public UWPlayerStrikeRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Object 127 is the avatar; its height from COMOBJ.DAT is the blow's measure.</summary>
        public const int AvatarObjectId = 127;

        /// <summary>The avatar's height when COMOBJ.DAT has none.</summary>
        public const int FallbackAvatarHeight = 32;

        /// <summary>
        /// THE PROBE as resolve_attack builds it: a box (radius + 1) eighths to each side, (radius * 2 + 1) * 4 high, its bottom
        /// the swing's third of the avatar - towhere / 3 of the clicked ninth, a bash in the top corner above the head - plus the
        /// view's pitch / 0x200, centred (radius + 3) eighths ahead by move_along. False without a session player's motion.
        /// </summary>
        public bool TryGetProbe(DataImport? data, UWInventoryModel? inventory, UWPlayerAttackState? state, out UWStrikeProbe probe)
        {
            probe = default;

            UWSessionPlayer player = _session.PlayerState;
            UWPlayerMotion? motion = player != null ? player.Motion : null;

            if (motion == null || data == null)
                return false;

            UWObject? weapon = inventory != null ? inventory.GetEquipped(inventory.MainHandSlot) : null;
            int weaponId = weapon == null || weapon.ID > UWPlayerCritterRow.MeleeLastId ? UWCombat.FistObjectId : weapon.ID;
            int radius = 0;
            int avatarHeight = FallbackAvatarHeight;

            if (data.GameData.CommonObjectProperties.TryGet(weaponId, out UWCommonObjectProperties.Entry weaponEntry))
                radius = weaponEntry.Radius;

            if (data.GameData.CommonObjectProperties.TryGet(AvatarObjectId, out UWCommonObjectProperties.Entry avatar) && avatar.Height > 0)
                avatarHeight = avatar.Height;

            probe = ProbeAt(new UWTilePos(motion.Params.X >> 5, motion.Params.Y >> 5), (motion.CameraYaw >> 8) & 0xFF, motion.FeetZPos,
                radius, avatarHeight, state != null ? state.PendingNinth : UWPlayerAttackState.MiddleNinth, _session.PlayerState.ViewPitch);

            return true;
        }

        /// <summary>The probe from the attacker's eighth cell, heading (256ths), feet, weapon size, avatar height, the clicked
        /// ninth (1 to 9) and the view's pitch (16 bit units, positive up).</summary>
        public static UWStrikeProbe ProbeAt(UWTilePos from, int heading, int feetZPos, int radius, int avatarHeight, int ninth,
            int pitch)
        {
            return new UWStrikeProbe
            {
                From = from,
                At = UWAreaSpellRules.MoveAlong(from, heading, radius + 3),
                Heading = heading,
                FeetZPos = feetZPos,
                Radius = radius,
                AvatarHeight = avatarHeight,
                OffsetZ = (avatarHeight * (ninth / 3) / 3) + (pitch / 0x200),
                OffsetExact = (avatarHeight * (ninth / 3) / 3) + (pitch / (float)0x200),
                HeightZ = ((radius * 2) + 1) * 4
            };
        }

        /// <summary>find_wall_coll on the probe (UWMobileWorld.FindWallImpact): where the walk first enters a wall, the spark
        /// at the eighth's spot, z + 8; false when the probe touches none or the walk does not reach it.</summary>
        public bool FindWall(UWMobileWorld mobile, UWStrikeProbe probe, out int x8, out int y8, out int z)
        {
            x8 = 0;
            y8 = 0;
            z = 0;

            return mobile.FindWallImpact(probe.At.X, probe.At.Y, probe.BottomZ, probe.Radius, probe.HeightZ,
                probe.From.X, probe.From.Y, probe.Heading, out x8, out y8, out z);
        }

        /// <summary>
        /// THE BLOW at its hit frame. mobile is the level's mobile world (the boxes and the walk), placement the level's
        /// placement (a worn-out piece's debris). The result tells the show what became of it.
        /// </summary>
        public UWStrikeResult Strike(IUWWorld? world, UWMobileWorld? mobile, UWWorldPlacement? placement, DataImport? data,
            UWInventoryModel? inventory, UWPlayerVitals? vitals, UWPlayerAttackState? state, IUWStrikeHost? host)
        {
            UWStrikeResult result = new UWStrikeResult { Kind = UWStrikeKind.Air, MissSound = true };
            IUWCombatVariant combat = _session.Game.Combat;
            UWCombatFacts combatFacts = _session.Game.Facts.Combat;

            if (!TryGetProbe(data, inventory, state, out UWStrikeProbe probe) || data == null || mobile == null)
                return result;

            result.Probe = probe;

            UWObject? foundObject = null;
            UWCreatureActor? actor = null;
            int found = UWPlayerAttack.BlowFoundNothing;

            if (vitals != null)
                found = mobile.FindBlowTarget(probe.At.X, probe.At.Y, probe.BottomZ, probe.Radius + 1, probe.HeightZ,
                    probe.From.X, probe.From.Y, out foundObject, out actor);

            UWObject? target = actor != null ? actor.Npc : foundObject;

            if (target == null)
            {
                // resolve_attack asks the terrain only when its probe met no object at all (find_wall_coll).
                if (found != UWPlayerAttack.BlowFoundNothing)
                {
                    result.Kind = UWStrikeKind.StruckNothing;

                    return result;
                }

                if (FindWall(mobile, probe, out int x8, out int y8, out int z))
                {
                    result.Kind = UWStrikeKind.Wall;
                    result.WallX8 = x8;
                    result.WallY8 = y8;
                    result.WallZ = z;
                    result.WallSound = combat.WallSound(WeaponKind(inventory, combat));
                    result.MissSound = combatFacts.MissSoundsAtWall;
                }

                return result;
            }

            UWSessionWorld? session = world?.Session?.World;
            UWBody? body = actor != null ? actor.Body
                : session != null ? session.Bodies.Of(foundObject, session.Actors, world?.Level) : null;

            result.Target = target;
            result.Actor = actor;
            result.Body = body;

            if (body == null || !body.TakesBlows)
            {
                result.Kind = UWStrikeKind.NoBlows;

                return result;
            }

            ApplyHit(world, placement, data, inventory, vitals, state, host, combat, combatFacts, result);

            return result;
        }

        /// <summary>The kind of the weapon in the hand, as the second game's sounds ask for it.</summary>
        private int WeaponKind(UWInventoryModel? inventory, IUWCombatVariant combat)
        {
            UWObject? weapon = inventory != null ? inventory.GetEquipped(inventory.MainHandSlot) : null;

            return combat.PlayerWeaponKind(weapon != null ? weapon.ID : UWCombat.FistObjectId);
        }

        /// <summary>Whether the creature of this object bleeds when hit (its row's blood).</summary>
        public bool Bleeds(UWObject? target)
        {
            return target != null && _session.Data != null
                && _session.Data.ObjectClassProperties.TryGetCritter(target.ID, out UWObjectClassProperties.Critter critter) && critter.BleedsOnHit;
        }

        private void ApplyHit(IUWWorld? world, UWWorldPlacement? placement, DataImport data, UWInventoryModel? inventory,
            UWPlayerVitals? vitals, UWPlayerAttackState? state, IUWStrikeHost? host, IUWCombatVariant combat, UWCombatFacts combatFacts, UWStrikeResult result)
        {
            UWStrikeProbe probe = result.Probe;
            UWCreatureActor? actor = result.Actor;
            UWObject? target = result.Target;
            UWObject? weapon = inventory != null ? inventory.GetEquipped(inventory.MainHandSlot) : null;
            int weaponId = weapon == null ? UWCombat.FistObjectId : weapon.ID;

            // A CREATURE'S ARMOUR IS THAT OF THE PART HIT, the actor the defender; a thing takes no armour.
            IUWAttackDefender defender = actor != null ? actor : UWAttackResolution.ObjectDefender;
            int flank = 0;
            int part = UWAttackResolution.NoPart;

            if (actor != null && vitals != null)
            {
                // THE PART IS PICKED AGAINST THE BLOW'S PROBE (resolve_attack hands pickloc the probe).
                part = actor.PickPartHitBy(probe.BottomZ, probe.TopZ);

                // CalcFlankingBonus from both headings in eighths: 0 face to face, 4 from behind.
                flank = UWCritterRules.GetFlankingBonus(probe.Heading >> 5, actor.Npc != null ? actor.Npc.FacingEighth : 0);
            }
            else if (vitals != null && target != null)
            {
                // compute_hitangle takes any target's heading - a door or a bench struck from its back takes more.
                flank = UWCritterRules.GetFlankingBonus(probe.Heading >> 5, target.Heading);
            }

            // The wielded weapon's Accuracy or Damage enchantment (DoPlayerWeapon), and a special weapon's power (specweap).
            _session.PlayerAttack.GetWeaponEnchantment(weapon, out int enchantAccuracy, out int enchantDamage);

            int weaponPower = _session.PlayerAttack.GetSpecialWeapon(weapon);
            int weaponKind = WeaponKind(inventory, combat);
            bool bleeds = actor != null && Bleeds(target);

            // Poison Weapon: frp_check adds its share for a sharp weapon on a creature that bleeds.
            int poisonShare = bleeds && weaponKind == UWCombatVariantUw2.SharpWeapon && host != null ? host.PoisonWeaponShare : 0;

            UWPlayerAttack.MeleeResult numbers = _session.PlayerAttack.ResolveMelee(weaponId,
                UWPlayerAttackState.CombatKindOf(state != null ? state.PendingKind : AttackTypes.Ready),
                state != null ? state.PendingCharge : 0f,
                vitals != null ? vitals.Skills.Strength : 0,
                vitals != null ? vitals.Skills.Attack : 0,
                vitals != null ? vitals.Skills.Dexterity : 0,
                vitals != null ? vitals.Skills.GetSkill(UWSkill.Unarmed) : 0,
                vitals != null ? (System.Func<UWSkill, int>)vitals.Skills.GetSkill : null,
                defender, part,
                vitals != null && vitals.IsEasyDifficulty, flank, enchantAccuracy + (host != null ? host.MeleeAttackBonus : 0), enchantDamage,
                target != null ? target.ID : -1, actor != null && actor.WearsWeaponOnCriticalFailure,
                (count, range) => WearWeapon(placement, data, inventory, host, count, range), weaponKind, poisonShare);

            result.Numbers = numbers;
            result.Part = part;
            result.Bleeds = bleeds;
            result.WeaponPower = weaponPower;
            result.MissSound = false;

            if (numbers.NoWeapon)
            {
                result.Kind = UWStrikeKind.NoWeapon;

                return;
            }

            if (!numbers.Hit)
            {
                // Blocked: the sound at the target (do_miss, by the player's own row's kinds); the creature still notices the
                // strike - the player's blow with 0 through the world.
                result.Kind = UWStrikeKind.Blocked;
                result.BlockedSound = numbers.Outcome.BlockedSound;

                if (actor != null && world != null)
                    world.Blows.Damage(UWDamageTarget.Creature(actor.Index, actor.Body), numbers.Outcome.Blow);

                return;
            }

            result.Kind = UWStrikeKind.Hit;
            result.Damage = numbers.Damage;
            result.Critical = numbers.Check == UWSkillCheck.ResultEnum.CriticalSuccess;

            // The hit sound louder by the damage BEFORE the armour (label 938, the armour only at A04-A10).
            result.HitSound = combat.MeleeHitSound(weaponKind);
            result.HitVolume = numbers.Outcome.HitVolume;

            // using_altaras_dagger (uw2 combat/COMBAT.C:625): while a blow with the jewelled dagger lands, the Listener's
            // death_check may break it; cleared after the blow.
            _session.Quirks.AltarasDaggerStrike = weapon != null && weapon.ID == combatFacts.AltarasDaggerId
                ? (System.Action)(() => BreakAltarasDagger(world, data, inventory, weapon))
                : null;

            try
            {
                // The player's own strike is bash damage, through the world: the creature is not told, its damage event
                // charges the player (UWBlow.PlayerBlow).
                if (world != null)
                    world.Blows.Damage(actor != null ? UWDamageTarget.Creature(actor.Index, actor.Body) : UWDamageTarget.ObjectOf(null, result.Body),
                        numbers.Outcome.Blow);
            }
            finally
            {
                _session.Quirks.AltarasDaggerStrike = null;
            }

            // criti as the original keeps it (UWAttackResolution.LastCritical): this blow's against a creature, the last
            // roll's against a thing.
            result.PowerFires = UWCombatVariantUw2.PowerFires(weaponPower, _session.AttackResolution.LastCritical);
        }

        /// <summary>
        /// A critical hit on the player wears the piece the body part picks by 2d4 (UWEquipmentWear) - the creature's blow.
        /// </summary>
        public void WearOnCriticalHit(UWWorldPlacement? placement, DataImport data, UWInventoryModel inventory,
            IUWStrikeHost? host, int part)
        {
            if (inventory == null)
                return;

            int slot = UWCritterCombat.GetCriticalEquipmentSlot(part, !inventory.IsLeftHanded, _session.Random.Next(0, 5));

            WearEquipment(placement, data, inventory, host, UWInventoryModel.FromSavegameSlot(slot),
                _session.Random.RollDice(UWEquipmentWear.CriticalHitDiceCount, UWEquipmentWear.CriticalHitDiceRange), false);
        }

        /// <summary>The weapon hand wears by count d range - only a melee weapon does.</summary>
        private void WearWeapon(UWWorldPlacement? placement, DataImport data, UWInventoryModel? inventory,
            IUWStrikeHost? host, int diceCount, int diceRange)
        {
            if (inventory != null)
                WearEquipment(placement, data, inventory, host, inventory.MainHandSlot, _session.Random.RollDice(diceCount, diceRange),
                    true);
        }

        /// <summary>
        /// ovr120_C0F: the piece in the slot takes the damage, the line goes to the scroll, and a destroyed piece leaves the
        /// inventory and lies as a NEW pile of debris at the player's feet (CreateObj's quality, near_mob_put_at: the tail of
        /// the square's list).
        /// </summary>
        private void WearEquipment(UWWorldPlacement? placement, DataImport data, UWInventoryModel inventory,
            IUWStrikeHost? host, UWArmorItemMap.BodySlot slot, int damage, bool weaponTest)
        {
            if (data == null)
                return;

            UWObject? item = inventory.GetEquipped(slot);

            if (weaponTest ? !UWEquipmentWear.IsWearableWeapon(item) : !UWEquipmentWear.IsWearableArmour(item, slot))
                return;

            UWEquipmentWear.Outcome outcome = _session.EquipmentWear.Wear(item, damage, out string message);

            if (outcome == UWEquipmentWear.Outcome.None)
                return;

            if (host != null)
                host.AddMessage(message);

            if (item != null && outcome == UWEquipmentWear.Outcome.Destroyed)
            {
                inventory.RemoveItem(item);

                UWPlayerMotion? motion = _session.PlayerState != null ? _session.PlayerState.Motion : null;

                if (placement != null && motion != null)
                {
                    int tileX = motion.Params.X >> 8;
                    int tileY = motion.Params.Y >> 8;
                    int xPos = (motion.Params.X >> 5) & 7;
                    int yPos = (motion.Params.Y >> 5) & 7;
                    UWObject? pile = placement.PrepareNew(_session.Game.Combat.DebrisOf(_session, item.ID, UWDamageTypes.Physical, data),
                        tileX, tileY, 0, -1, null);

                    if (pile != null)
                        placement.PlaceAtFloor(pile, tileX, tileY, xPos, yPos, placement.FloorZPosAtPoint(tileX, tileY,
                            UWUnits.SubTileToWorldAxis(tileX, xPos), UWUnits.SubTileToWorldAxis(tileY, yPos)), UWWorldEdit.Arrival.PutDown);
                }
            }

            inventory.NotifyChanged();

            if (host != null)
                host.EquipmentWorn();
        }

        /// <summary>
        /// The Listener's death by Altara's dagger (death_check, uw2 event/WORLDEV.C:834): the dagger leaves the hand, becomes
        /// a broken dagger (0xC7) with its picture from the new id and is put down beside the player (near_mob_put_at with
        /// radius 6, ours DropAroundPlayer's 5).
        /// </summary>
        private void BreakAltarasDagger(IUWWorld? world, DataImport data, UWInventoryModel? inventory, UWObject dagger)
        {
            if (inventory == null)
                return;

            inventory.RemoveItem(dagger);
            dagger.ID = (ushort)UWSpecialDeathsUw2.BrokenDaggerId;

            UWObjectAppearance.Apply(dagger, data.GameData.Textures, world != null && world.Level != null ? world.Level.TextureInfos : null);

            if (world != null)
                world.Objects.DropAroundPlayer(dagger);

            inventory.NotifyChanged();
        }
    }
}

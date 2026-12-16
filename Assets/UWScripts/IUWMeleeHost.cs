using System.Collections;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// WHO STRIKES: what the player's blow (UWPlayerMelee) and what it looks like (UWHitFeedback) ask of the game
/// around them. Interaction answers for the first game, UWAttackUw2 for the second, where Interaction and
/// UWCharacter stand idle (UW2 plan phase 4, list item 2).
/// </summary>
public interface IUWMeleeHost
{
    UWDataImport.DataImport GameData { get; }

    UWLevelLoader LevelLoader { get; }

    // The attacker's place, heading, feet and pitch are the session player's core (cleanup plan 2 phase E2, E5f): the
    // body, the facing, the camera and the feet's zpos were asked here until then.

    UWPlayerVitals MeleeVitals { get; }

    UWInventoryModel MeleeInventory { get; }

    /// <summary>What the attack score gains besides skill and weapon (Valor).</summary>
    int MeleeAttackBonus { get; }

    /// <summary>Poison Weapon's share of the damage, in fortieths; 0 without it.</summary>
    int PoisonWeaponShare { get; }

    void AddMessage(string psMessage);

    /// <summary>A piece of equipment wore: the status pass runs again.</summary>
    void EquipmentWorn();

    Coroutine StartCoroutine(IEnumerator pOWork);

    /// <summary>Whether the eyes above the view can show a creature's condition.</summary>
    bool ShowsFoeCondition { get; }

    void ShowFoeCondition(int piHitPoints, int piTableHitPoints, string psName);

    /// <summary>A special weapon's power after a hit (UWCombatVariantUw2.PowerFires): the second game's; the first has none.
    /// piDamageDone is the damage after the armour.</summary>
    void WeaponPowerOnHit(int piPower, UWEntityInfo pOTarget, int piDamageDone);
}

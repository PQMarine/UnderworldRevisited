#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The player's body as the rules see it: whether there is one, where it stands and which way it
    /// faces. Engine-free: the session's UWSessionAvatar, reached through IUWWorld.Player, answers it
    /// without an engine.
    ///
    /// WHY: the trap, spell, sleep, conversation and shrine hosts would otherwise each work out
    /// "where is the player" for themselves - from Camera.main, from the character's transform, from
    /// the feet of the CharacterController, from the controller's transform - with different
    /// fallbacks. On the Unity side all of these share one horizontal position: UWCharacter sits on
    /// the Main Camera, a child of the controller at local x/z 0 that only ever moves up and down
    /// (head bob, swimming). They differ in the HEIGHT they mean, and that is what the two spots below
    /// keep apart.
    ///
    /// It is also the player as the rules see him altogether - the motion state the sleep asks
    /// (swimming, lava, on the ground) and what he carries - so that a rule that needs the player
    /// takes the world and no host of its own.
    /// </summary>
    public interface IUWPlayerAvatar
    {
        /// <summary>Whether there is a body to ask - false in the main menu or a test without a
        /// scene. Without one the spots are UWSpot.Nowhere.</summary>
        bool HasBody { get; }

        /// <summary>The player's eighth cell - the player object's place, the motion core's, not the view's
        /// beside it - at the height of the FLOOR there (zpos, clamped
        /// to 0..127) - what the trespass trap hands the search as the player's spot, and whose tile
        /// the trap, spell, sleep and shrine hosts call the player's tile.</summary>
        UWSpot FloorSpot { get; }

        /// <summary>The eighth cell of the feet, at the height of the FEET (zpos, not clamped) - the
        /// sleeper's height (UWSleepRules hands its FloorLevel to the ambush).</summary>
        UWSpot FeetSpot { get; }

        /// <summary>Where the player is, east and north in world units - the player object's place as the spots
        /// have it, which the summons measure from; 0/0 without a body.</summary>
        void GetEyePosition(out float x, out float z);

        /// <summary>The player's heading in degrees, 0 north, clockwise - the motion core's camera yaw; 0 without
        /// a body.</summary>
        float ViewYawDegrees { get; }

        // ------------------------------------------------- The motion state

        /// <summary>The original's MS_SWIM: the motion core's swimming state, which it takes in water
        /// and at the water's edge unless the player walks on water; without the core, the terrain's
        /// swimming. False without a body.</summary>
        bool IsSwimming { get; }

        /// <summary>The original's MS_LAVA: standing on lava, not floating above it. False without
        /// a body.</summary>
        bool IsOnLava { get; }

        /// <summary>On the ground: not jumping, falling or hovering. True when there is no movement
        /// to ask (as the sleep's host answered).</summary>
        bool IsOnGround { get; }

        // ------------------------------------------------- What he carries

        /// <summary>The player's inventory, or null without one.</summary>
        UWInventoryModel? Inventory { get; }

        /// <summary>The player's numbers - hit points, mana, skills, experience - or null without a
        /// character.</summary>
        UWPlayerVitals? Vitals { get; }

        /// <summary>EndCombat on the player's side: the combat mode (the drawn weapon) ends - the
        /// golem standing down after his defeat.</summary>
        void LeaveCombatMode();

        /// <summary>The player's damage-type immunities of the moment - worn enchantments and
        /// spells (the status pass), the resist byte check_res reads; 0 without a character.</summary>
        int DamageTypeProof { get; }

        /// <summary>Throws the player up (BouncePlayer_seg008_D9E) - the quake trap's second bit.
        /// Nothing at an intensity of 0 or less.</summary>
        void BounceUp(int intensity);

        /// <summary>The second game's jump trap on the player (set_jmp, uw2 motion/MOTION.C:843): when the horizontal speed
        /// is at least minimum * 0x2F, a take-off of force * 0x2F / 2, the horizontal speed halved or, with stop,
        /// stopped. Nothing without a motion. False when nothing jumped (too slow, or no motion).</summary>
        bool Jump(int force, bool stop, int minimum);

        /// <summary>The floor under the player rose or sank (change_terrain's raise_up and put_down for ThePlayer): on a
        /// rising floor feet below it are set onto it; on a sinking one feet on the old floor go down with it when
        /// setHeight (a step of one), else the player is put in the air and falls. Nothing without a motion.</summary>
        void FollowFloor(int oldZPos, int newZPos, bool setHeight);
    }
}

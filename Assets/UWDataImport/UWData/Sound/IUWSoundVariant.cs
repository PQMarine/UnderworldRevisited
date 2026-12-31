#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE STEPS OF THE SOUND WHERE THE GAMES PART: what the shared sound code would otherwise decide with a game test
    /// (UWAudioService's RemapUw2 is one). The music director is its own interface.
    /// </summary>
    public interface IUWSoundVariant
    {
        /// <summary>The effect a play_effect number plays: itself on the first game; on the second its aliases, 0x5A as
        /// effect 1 and 0x5B as effect 2 (uw2 SOUND.C:1095; UWSoundsDat.AliasOfFirst, AliasOfSecond).</summary>
        int PlayedEffect(int effect);    }

    /// <summary>
    /// The sound facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWSoundVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWSoundFacts
    {
        public UWSoundFacts(int portcullisShutSound)
        {
            PortcullisShutSound = portcullisShutSound;
        }

        /// <summary>The sound of a portcullis come to rest down: the first game's door sound (UWSoundEffectId.DoorShut), the
        /// second game's own (UWSoundEffectId.PortcullisShutUw2).</summary>
        public int PortcullisShutSound { get; }
    }

    /// <summary>The first game's sound steps: no aliases.</summary>
    public sealed class UWSoundVariantUw1 : IUWSoundVariant
    {
        public int PlayedEffect(int effect)
        {
            return effect;
        }

        /// <summary>This game's UWSoundFacts.</summary>
        public static readonly UWSoundFacts Facts = new UWSoundFacts(
            portcullisShutSound: UWSoundEffectId.DoorShut);
    }

    /// <summary>The second game's sound steps (UW2 plan phase 5 part B).</summary>
    public sealed class UWSoundVariantUw2 : IUWSoundVariant
    {
        /// <summary>On the speech card the aliases play as notes, which ours does not tell apart.</summary>
        public int PlayedEffect(int effect)
        {
            return effect == UWSoundsDat.AliasOfFirst ? 1 : effect == UWSoundsDat.AliasOfSecond ? 2 : effect;
        }

        /// <summary>This game's UWSoundFacts.</summary>
        public static readonly UWSoundFacts Facts = new UWSoundFacts(
            portcullisShutSound: UWSoundEffectId.PortcullisShutUw2);
    }
}

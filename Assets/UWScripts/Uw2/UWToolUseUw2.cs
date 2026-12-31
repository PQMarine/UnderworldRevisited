using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S CLASS 0x12 THINGS ON THE UNITY SIDE: the instruments, the oil flask and the rock hammer used from the
    /// pack (UseMagic, uw2 obj/USEITEMS.C:934), and the anvil, the pole, the bottle, the horn and the key gems. The rules and
    /// lines are UWToolRulesUw2's; the leeches, the fishing pole (UWCarriedUseUw2) and the second halves of the tools that ask
    /// for a target (UWUseOn.ActOnUw2) are the core's. Here the begins and the instruments.
    /// </summary>
    public sealed class UWToolUseUw2
    {
        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        private UWSceneUw2 Uw2 => _scene.Uw2;

        public UWToolUseUw2(UWGameSession session, UWSceneObjects scene)
        {
            _session = session;
            _scene = scene;
        }

        /// <summary>UseMagic from the pack. host carries the instrument player; from says where a thing that asks for
        /// its target is used from (UWPlayerUseOn.FromEnum).</summary>
        public void Use(UWObject item, GameObject host, UWPlayerUseOn.FromEnum from)
        {
            switch (item.ID)
            {
                case UWToolRulesUw2.Mandolin:
                case UWToolRulesUw2.Flute:
                    UWInstrumentPlayer.BeginSecondGame(_scene, host, item, Say);
                    break;

                // UseThing: "Use <name> on what?" and the waiting pointer; the click's target comes back to ActOn. The
                // anvil repairs a carried thing, the pole works a switch out of reach (UseUtil, uses part 2).
                case UWToolRulesUw2.OilFlask:
                case UWToolRulesUw2.RockHammer:
                case UWToolRulesUw2.Anvil:
                case UWToolRulesUw2.Pole:
                    UWPlayerUseOn.Of(_session).Begin(item, from);
                    break;

                // UseUnique: the stoppered bottle, the horn, the key gems.
                case UWToolRulesUw2.StopperedBottle:
                    Say(UWToolRulesUw2.StopperString);
                    break;

                case UWToolRulesUw2.Horn:
                    if (_session.ToolRulesUw2.HornSounds(_session.PlayerState.Record.FileUw2))
                        UWInstrumentPlayer.BeginSecondGame(_scene, host, UWToolRulesUw2.HornInstrument, Say, UWToolRulesUw2.HornPlayedString);
                    else
                        Say(UWToolRulesUw2.HornFailsString);
                    break;

                default:
                    if (UWToolRulesUw2.IsKeyGem(item.ID) || UWToolRulesUw2.IsBones(item.ID))
                        UWPlayerUseOn.Of(_session).Begin(item, from);
                    break;
            }
        }

        private void Say(int line)
        {
            _scene.Scroll.AddMessage(_session.Texts.Block(1, line, string.Empty));
        }

        /// <summary>
        /// The carried things whose target stands in the world: a key or a lockpick (a door's or a chest's lock), the rock
        /// hammer (a boulder), the pole (a switch), the bones (a gravestone). The modern action bar applies them to the
        /// crosshair's target at once (UWPlayerUseOn.FromEnum.Crosshair). The oil flask and the anvil work on carried things and the key
        /// gems on the large blackrock gem; they still ask, with the bags opened.
        /// </summary>
        public static bool TargetsWorld(UWObject item)
        {
            return item != null && (UWToolRulesUw2.IsKeyOrLockpick(item) || item.ID == UWToolRulesUw2.RockHammer
                || item.ID == UWToolRulesUw2.Pole || UWToolRulesUw2.IsBones(item.ID));
        }
    }
}

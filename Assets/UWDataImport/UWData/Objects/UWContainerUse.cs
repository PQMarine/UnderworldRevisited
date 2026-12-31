#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A CONTAINER EMPTIED ONTO THE FLOOR: used in the world by the player, smashed or burnt (UWThingDestruction). The
    /// partition and the scatter are UWSpillRules', the lines go where the caller says.
    /// </summary>
    public sealed class UWContainerUse
    {
        private readonly UWGameSession _session;

        /// <summary>The containers' use of one game session (UWGameSession.ContainerUse).</summary>
        public UWContainerUse(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// USING A CONTAINER IN THE WORLD (UseCont with how 0, the same in both originals: uw1 obj/USEITEMS.C:1216, uw2
        /// :579): a barrel, chest or bag puts its contents openly onto the floor instead of opening a panel, as in the
        /// original. A locked one says "The &lt;name&gt; is locked." - also with nobody using it, the smashed chest with a
        /// second lock - else it is emptied (Dump), the player told only when the player did the using. A used container fires
        /// no use trigger of its own here: UseObj's checkTrap comes after the handler, when the chain is already down
        /// (UWSpillRules).
        /// </summary>
        /// <param name="placement">Where the contents go down; null: the session's level (UWSessionWorld.BuiltPlacement).</param>
        public void Use(UWObject bag, bool byPlayer, Action<string> say, UWWorldPlacement? placement = null)
        {
            if (_session.SpillRules.FindLockedLock(bag.Contents) != null)
            {
                say.Invoke(_session.Texts.Items.IsLocked(bag.ID));

                return;
            }

            Dump(bag, byPlayer, say, placement);
        }

        /// <summary>
        /// DumpTheBag (uw1 obj/USEITEMS.C:1198, uw2 :816; no lock test, that is UseCont's): the whole chain goes down around
        /// the bag's own spot (drop_link_chain: 6 eighths each way, which can reach the next tile, and not onto the containers
        /// standing there; UWSpillRules.Spill), the lock and the triggers too in the first game, the locks freed first in the
        /// second (UWObjectFacts.LocksFreedOnSpill). The second game then counts it as a bad deed with the owner of a container
        /// that can have one (UWUseFacts.DumpCountsAsBadDeed). With toPlayer the line: "The &lt;name&gt; is empty." when nothing
        /// came out (the original prints it when an empty chest or barrel is used), and the second game's "You empty the
        /// &lt;name&gt;." when something did. Without toPlayer nothing is said: a bag burnt or struck to pieces.
        /// </summary>
        public void Dump(UWObject bag, bool toPlayer, Action<string> say, UWWorldPlacement? placement = null)
        {
            UWWorldPlacement? floor = placement ?? _session.World.BuiltPlacement;

            if (floor == null)
                return;

            UWCommonObjectProperties? common = _session.Data != null ? _session.Data.CommonObjectProperties : null;
            int owner = common != null && common.TryGet(bag.ID, out UWCommonObjectProperties.Entry entry) && entry.CanHaveOwner
                ? bag.Owner : 0;
            int dumped = _session.SpillRules.Spill(floor, bag, (bag.TileX << 3) + bag.XPos, (bag.TileY << 3) + bag.YPos,
                UWUnits.ZPosToWorld(bag.ZPos), new UWTilePos(bag.TileX, bag.TileY), true, _session.World.HideUnseen);

            if (_session.Game.Facts.Use.DumpCountsAsBadDeed)
                _session.TheftRules.PlayerDidBad(owner, say);

            if (_session.SpillRules.AnnouncesEmptied(dumped, toPlayer))
                say.Invoke(_session.Texts.Items.Emptied(bag.ID));
            else if (_session.SpillRules.AnnouncesEmpty(dumped, toPlayer))
                say.Invoke(_session.Texts.Items.IsEmpty(bag.ID));
        }
    }
}

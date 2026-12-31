using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Snapshots the session's state before a check group and puts it back
    /// afterwards, whatever the group did and whether it threw: the random source (a group may
    /// seed it and forget to unseed), the quest flags and game variables, the story flags, the
    /// armour switch and the creature motion's lava quirk. Each group therefore starts from the
    /// same state and no group inherits another's seed or flag.
    /// </summary>
    public sealed class StateGuard
    {
        private readonly CheckContext _context;
        private readonly IUWRandom _random;
        private readonly Dictionary<int, int> _questFlags;
        private readonly Dictionary<int, int> _variables;
        private readonly bool _talismansDestroyable;
        private readonly bool _garamonBuried;
        private readonly bool _cupOfWonderFound;
        private readonly bool _keyOfTruthGiven;
        private readonly bool _orbDestroyed;
        private readonly int _orbManaBackup;
        private readonly int _silverTreeLevel;
        private readonly int _moonstoneLevel;
        private readonly bool _resistBlowsAddsArmour;

        private UWGameSession Session => _context.Session;

        public StateGuard(CheckContext context)
        {
            _context = context;
            _random = Session.Random.Active;
            _questFlags = new Dictionary<int, int>(Session.Quests.All);
            _variables = new Dictionary<int, int>(Session.Variables.All);
            _talismansDestroyable = Session.Story.TalismansDestroyable;
            _garamonBuried = Session.Story.GaramonBuried;
            _cupOfWonderFound = Session.Story.CupOfWonderFound;
            _keyOfTruthGiven = Session.Story.KeyOfTruthGiven;
            _orbDestroyed = Session.Story.OrbDestroyed;
            _orbManaBackup = Session.Story.OrbManaBackup;
            _silverTreeLevel = Session.Story.SilverTreeLevel;
            _moonstoneLevel = Session.Story.MoonstoneLevel;
            _resistBlowsAddsArmour = Session.ArmourProtection.ResistBlowsAddsArmour;
        }

        public void Restore()
        {
            Session.Random.Use(_random);

            Session.Quests.Clear();
            foreach (KeyValuePair<int, int> flag in _questFlags)
                Session.Quests.Set(flag.Key, flag.Value);

            Session.Variables.Clear();
            foreach (KeyValuePair<int, int> variable in _variables)
                Session.Variables.Set(variable.Key, variable.Value);

            Session.Story.TalismansDestroyable = _talismansDestroyable;
            Session.Story.GaramonBuried = _garamonBuried;
            Session.Story.CupOfWonderFound = _cupOfWonderFound;
            Session.Story.KeyOfTruthGiven = _keyOfTruthGiven;
            Session.Story.OrbDestroyed = _orbDestroyed;
            Session.Story.OrbManaBackup = _orbManaBackup;
            Session.Story.SilverTreeLevel = _silverTreeLevel;
            Session.Story.MoonstoneLevel = _moonstoneLevel;
            Session.ArmourProtection.ResistBlowsAddsArmour = _resistBlowsAddsArmour;

            // The lava quirk is a per-session flag that starts cleared; a group that drops it
            // on purpose must not hand it on.
            Session.Quirks.ResetHandlers();
        }
    }
}

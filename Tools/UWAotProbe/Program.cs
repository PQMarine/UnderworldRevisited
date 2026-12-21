using System;
using System.Runtime.InteropServices;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The probe's exports: C entry points, blittable values only, no exception crosses (each catches and answers -1).
    /// A caller (ctypes, a C test, later Unreal) loads uwaotprobe.dll and asks.
    /// </summary>
    public static class AotProbe
    {
        /// <summary>How many rules the original's set has - read through the generated table, so the answer proves the
        /// rules work without reflection.</summary>
        [UnmanagedCallersOnly(EntryPoint = "ur_rules_count")]
        public static int RulesCount()
        {
            try
            {
                return UWRules.Entries.Count;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        /// <summary>The original's value of one whole-number rule by its index in key order, -1 for another kind.</summary>
        [UnmanagedCallersOnly(EntryPoint = "ur_rule_value")]
        public static int RuleValue(int piIndex)
        {
            try
            {
                object lOValue = UWRules.Entries[piIndex].GetValue(UWRules.CreateOriginal());

                return lOValue is int liValue ? liValue : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }
    }
}

using System.Collections;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// FROM SCHEME TO SCHEME: the classic one for its steps, the modern one for its own with the frame of Classic Wide, then the
    /// scheme the player had.
    /// </summary>
    internal sealed class UWSmokeSchemes : UWSmokeStep
    {
        private readonly UWSmokeFight _fight;

        private UWControlScheme.SchemeEnum _before;

        public UWSmokeSchemes(UWSmokeRun run, UWSmokeFight fight) : base(run)
        {
            _fight = fight;
        }

        /// <summary>The classic scheme, and the one before it kept for the way back.</summary>
        internal IEnumerator ToClassic()
        {
            UWControlScheme scheme = Scene.Scheme;

            _before = scheme.Current;

            if (_before != UWControlScheme.SchemeEnum.Original)
            {
                scheme.Choose(UWControlScheme.SchemeEnum.Original);
                yield return Frames();
            }
        }

        /// <summary>The modern scheme and an easy step in it.</summary>
        internal IEnumerator ToModern()
        {
            UWControlScheme scheme = Scene.Scheme;

            scheme.Choose(UWControlScheme.SchemeEnum.Modern);
            yield return Frames();

            if (!Scene.IsModernScheme)
            {
                Fail("modern", "the scheme did not switch");
                yield break;
            }

            UWPlayerMovement movement = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;
            float until = Time.realtimeSinceStartup + 2f;
            bool stepped = false;

            while (movement != null && !(stepped = movement.TryEasyMovement(UWEasyMovement.CommandTurnLeft)) && Time.realtimeSinceStartup < until)
                yield return null;

            yield return Frames();

            yield return Shot("modern");

            if (stepped && ClockFree("modern"))
                Ok("modern", "switched, a turn taken");
            else if (!stepped)
                Fail("modern", "no easy turn was taken: " + EasyMoveGates(movement));
        }

        /// <summary>Classic Wide's page turn to the statistics and back, then the preset as it was.</summary>
        internal IEnumerator ClassicWide()
        {
            int presetBefore = Scene.Settings.InterfacePreset;

            Modern.Layout.ChoosePreset(UWModernLayout.PresetEnum.Classic);
            yield return Frames();

            if (!Modern.Layout.IsClassic)
            {
                Skip("classic wide", "the preset is not active in this game");
            }
            else
            {
                yield return Shot("classicwide");

                UWCritter near = NearestCreature(c => !c.IsDead);

                if (near != null)
                {
                    _fight.ReportHit(near);
                    yield return Until("the eyes lit", () => Scene.Session.Eyes.Alpha >= 1f);
                    yield return Shot("classicwide-eyes");
                }

                Modern.ClassicArea.TurnTo(UWModernClassicArea.PageEnum.Stats);
                yield return WaitForPanel(() => Modern.ClassicArea.IsTurning);

                UWModernClassicArea.PageEnum first = Modern.ClassicArea.Page;

                Modern.ClassicArea.TurnTo(UWModernClassicArea.PageEnum.Inventory);
                yield return WaitForPanel(() => Modern.ClassicArea.IsTurning);

                if (first != UWModernClassicArea.PageEnum.Stats || Modern.ClassicArea.Page != UWModernClassicArea.PageEnum.Inventory)
                    Fail("classic wide", "turned to " + first + " and back to " + Modern.ClassicArea.Page);
                else if (ClockFree("classic wide"))
                    Ok("classic wide", "the frame's panel to the statistics and back");
            }

            Modern.Layout.ChoosePreset(presetBefore >= 0 && presetBefore <= (int)UWModernLayout.PresetEnum.Classic
                ? (UWModernLayout.PresetEnum)presetBefore : UWModernLayout.PresetEnum.Modern);
            yield return Frames();
        }

        /// <summary>The scheme as it was.</summary>
        internal IEnumerator Back()
        {
            UWControlScheme scheme = Scene.Scheme;

            if (scheme.Current != _before)
            {
                scheme.Choose(_before);
                yield return Frames();
            }

            if (scheme.Current == _before)
                Ok("scheme", "back to " + _before);
            else
                Fail("scheme", "wanted " + _before + " back, is " + scheme.Current);
        }

        /// <summary>What the easy movement's gates say now (UWSessionMovement.EasyMove): the scheme's holds, the motion's
        /// gravity, speed and weight (MayEasyMove: no gravity and a speed below the weight), its state.</summary>
        private string EasyMoveGates(UWPlayerMovement movement)
        {
            UWControlScheme scheme = Scene.Scheme;
            UWPlayerMotion motion = movement != null ? movement.Motion : null;
            string schemeText = scheme != null ? "world input " + (scheme.IsWorldInputBlocked ? "BLOCKED" : "free") + " (" + scheme.HoldsText + ")"
                : "no scheme";
            string motionText = motion != null ? "the motion " + motion.CurrentState + ", gravity " + motion.Params.Gravity + ", speed "
                + motion.Params.Speed + " of weight " + motion.MotionWeight + (motion.MayEasyMove ? "" : ", MAY NOT EASY MOVE")
                : "no motion";

            return schemeText + "; " + motionText + "; the clock's holds [" + Scene.Holds.HoldsText + "]";
        }
    }
}

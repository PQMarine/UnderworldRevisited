using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Hosts of single rule classes that only record what they are asked: the cutscene runner's,
    /// the endgame sequence's, the creature time pass's, the dragon animator's pictures and
    /// generator, the weapon hand.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>Records what a runner asks of its host: the cues as short tokens with their
        /// time in milliseconds, the frames and brightness values on their own, and everything
        /// in one log for the digest.</summary>
        private sealed class CutsceneRecorder : IUWCutscenePort
        {
            public readonly List<string> Cues = new List<string>();

            public readonly List<int> Frames = new List<int>();

            public readonly List<float> Brightness = new List<float>();

            public readonly StringBuilder Log = new StringBuilder();

            public readonly List<string> Subtitles = new List<string>();

            /// <summary>Where the animation files lie; null plays without pictures.</summary>
            public string AnimationsFolder;

            /// <summary>The runner's tuning; null for the defaults.</summary>
            public UWCutsceneRunner.Timing Timing;

            public UWCutsceneRunner Runner;

            /// <summary>The recording lengths: even voices speak for 2.5 seconds, odd ones have
            /// no recording - both paths of a line.</summary>
            public bool WithSpeech = true;

            public int Milliseconds
            {
                get { return Runner == null ? 0 : (int)Math.Round(Runner.Now * 1000.0); }
            }

            private void AppendLog(string entry)
            {
                Log.Append(entry).Append('@').Append(Milliseconds).Append('\n');
            }

            private void Cue(string cue)
            {
                Cues.Add(cue + "@" + Milliseconds);
                AppendLog(cue);
            }

            public UWCutscene OpenAnimation(string fileName)
            {
                string path = AnimationsFolder == null ? null : Path.Combine(AnimationsFolder, fileName);
                if (path == null || !File.Exists(path))
                {
                    Cue("miss " + fileName);

                    return null;
                }

                UWCutscene animation = new UWCutscene(path);

                Cue("open " + fileName);
                ShowFrame(0);

                return animation;
            }

            public void ShowFrame(int frame)
            {
                Frames.Add(frame);
                AppendLog("frame " + frame);
            }

            public void SetBrightness(float brightness)
            {
                Brightness.Add(brightness);
                AppendLog("bright " + brightness.ToString("R", CultureInfo.InvariantCulture));
            }

            public float StartSpeech(int voice)
            {
                float length = WithSpeech && voice % 2 == 0 ? 2.5f : -1f;

                Cue("voice " + voice + (length < 0f ? " none" : string.Empty));

                return length;
            }

            public void ShowLine(int stringIndex, string subtitle, int colourIndex, float seconds)
            {
                Subtitles.Add(subtitle);
                Cue("line " + stringIndex + " c" + colourIndex + " "
                    + seconds.ToString("0.###", CultureInfo.InvariantCulture) + "s" + (subtitle != null ? " text" : string.Empty));
            }

            public void PlayChime()
            {
                Cue("chime");
            }

            public void EraseLine()
            {
                Subtitles.Add(null);
                Cue("erase");
            }

            /// <summary>The cues in one line, for the pins.</summary>
            public string CueLine
            {
                get { return string.Join(" | ", Cues); }
            }

            /// <summary>The digest of the whole log, every frame and brightness value included.</summary>
            public string Digest
            {
                get { return CutsceneDigest(Log.ToString()); }
            }
        }

        /// <summary>The launch's surroundings without a scene: a FakeWorld and the moongate's port writing into one log.</summary>
        private sealed class LoggingEndgame
        {
            public readonly List<string> Log = new List<string>();

            public readonly FakeWorld World;

            public readonly LoggingMoongatePort Port;

            public LoggingEndgame(CheckContext context)
            {
                World = new FakeWorld(context, Log);
                World.Travelled = () => TravelledAt = Clock != null ? Clock.Now : -1;
                Port = new LoggingMoongatePort(Log);
            }

            public long TravelledAt = -1;

            public UWWorldScheduler Clock;
        }

        /// <summary>The moongate's port that writes the view taken over and given back and counts the poses.</summary>
        private sealed class LoggingMoongatePort : IUWMoongatePort
        {
            private readonly List<string> _log;

            public LoggingMoongatePort(List<string> log)
            {
                _log = log;
            }

            public readonly List<int> Poses = new List<int>();

            public readonly List<UWMoongateFlight.Pose> PoseValues = new List<UWMoongateFlight.Pose>();

            public bool HasCamera = true;

            /// <summary>How often a camera was asked for.</summary>
            public int Asked;

            public float StepSeconds { get; set; } = 1f / 15f;

            public bool TryGetCamera(out UWVector3 position, out float yaw)
            {
                Asked++;
                position = new UWVector3(32 * 64f + 256f, 40f, 32 * 64f);
                yaw = 270f;

                return HasCamera;
            }

            public void BeginCamera(UWMoongateFlight.Pose pose) { _log.Add("camera"); }

            public void SetCameraPose(UWMoongateFlight.Pose pose)
            {
                Poses.Add(Poses.Count);
                PoseValues.Add(pose);
            }

            public void EndCamera() { _log.Add("end camera"); }
        }

        /// <summary>A host that records what the pass asked of the scene.</summary>
        private sealed class RecordingTimeHost : IUWCreatureTimeHost
        {
            public readonly UWWorldEdit Edit;

            public readonly List<UWNpc> Removed = new List<UWNpc>();

            public readonly List<UWNpc> Changed = new List<UWNpc>();

            public RecordingTimeHost(UWWorldEdit edit)
            {
                Edit = edit;
            }

            public void RemoveCreature(UWNpc npc)
            {
                Removed.Add(npc);
                Edit?.RemoveCreature(npc);
            }

            public void CreatureChanged(UWNpc npc)
            {
                Changed.Add(npc);
            }

            /// <summary>Where the player stands, Nowhere by default (the level-exit case).</summary>
            public UWSpot PlayerSpot { get; set; } = UWSpot.Nowhere;
        }

        /// <summary>Records what the animator tells the pictures, one token per call.</summary>
        private sealed class RecordingDragonPictures : IUWDragonPort
        {
            public readonly StringBuilder Log = new StringBuilder();

            private void Add(string token)
            {
                if (Log.Length > 0)
                    Log.Append(' ');

                Log.Append(token);
            }

            public string Take()
            {
                string log = Log.ToString();

                Log.Clear();

                return log;
            }

            public void ShowTail(int side, int image) { Add("T" + side + ":" + image); }

            public void ShowOverlay(int side, int image) { Add("O" + side + ":" + image); }

            public void HideOverlay(int side) { Add("X" + side); }

            public void PlaceOverlay(int side, int x, int y) { Add("P" + side + ":" + x + "," + y); }

            public void ShowHead(int side, int image) { Add("H" + side + ":" + image); }

            public void HideHead(int side) { Add("H" + side + "-"); }
        }

        /// <summary>A scripted generator: the values in order, each with the bound it was asked for.</summary>
        private sealed class ScriptedDragonRandom
        {
            private readonly Queue<int> _values = new Queue<int>();

            public readonly List<int> Bounds = new List<int>();

            public int Fallback = 32767;

            public void Push(params int[] values)
            {
                foreach (int value in values)
                    _values.Enqueue(value);
            }

            public int Next(int bound)
            {
                Bounds.Add(bound);

                return _values.Count > 0 ? _values.Dequeue() : Fallback % bound;
            }
        }

        private sealed class FakeWeaponHand : IUWWeaponHand
        {
            public bool IsCombatModeActive { get; set; }
        }

        /// <summary>The game around the attack (IUWAttackHost), recording what the attack did.</summary>
        private sealed class FakeAttackHost : IUWAttackHost
        {
            public readonly List<string> Told = new List<string>();

            public bool Launcher;

            public bool Ammunition = true;

            public bool Busy;

            public int Speed = 15;

            public bool IsBusy => Busy;

            public bool PressAimed(in UWAttackFrameInput frame) => frame.AimsAtWorld;

            public bool CanBegin(in UWAttackFrameInput frame) => true;

            public bool HoldsLauncher() => Launcher;

            public bool CheckAmmunitionToBegin() => Ammunition;

            public int ChargeSpeed() => Speed;

            public void OnBegin(bool fireMode, bool refused) => Told.Add(refused ? "refused" : fireMode ? "begin shot" : "begin");

            public void MakeNoise(int level) => Told.Add("noise " + level);

            public void Strike() => Told.Add("strike");

            public void Shoot() => Told.Add("shot");

            public void OnLetGo() => Told.Add("letgo");
        }
    }
}

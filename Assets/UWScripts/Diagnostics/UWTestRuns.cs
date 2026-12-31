using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.Scripting;

// Nothing refers to this assembly, so a build that strips code would leave it out.
[assembly: AlwaysLinkAssembly]

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE TEST RUNS' WAY INTO THE PROGRAM: hands the smoke run and the session trace to the program's start (IUWTestRuns),
    /// after its first moment, which empties the scene's objects, and before the second, which calls them.
    /// </summary>
    internal sealed class UWTestRuns : IUWTestRuns
    {
        private readonly UWSceneObjects _scene;

        private UWTestRuns(UWSceneObjects scene)
        {
            _scene = scene;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void HandIn()
        {
            UWSceneObjects scene = UWProgramStart.Scene;

            scene.TestRuns = new UWTestRuns(scene);
        }

        public void BeforeFirstScene()
        {
            UWSmokeRun.BeforeFirstScene(_scene);
        }

        /// <summary>One of the two at most: each has its own switch on the command line.</summary>
        public void AfterFirstScene()
        {
            UWSessionTraceRun.Begin(_scene);
            UWSmokeRun.Begin(_scene);
        }
    }
}

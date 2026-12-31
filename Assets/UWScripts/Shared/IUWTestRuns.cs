namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE TEST RUNS AS THE PROGRAM'S START KNOWS THEM: they are in an assembly of their own (UnderworldRevisited.Diagnostics)
    /// that uses the game and that the game does not use. They hand themselves in (UWSceneObjects.TestRuns) before the first
    /// scene; UWProgramStart calls them at their two places in its order. Each looks at the command line and does nothing
    /// when that asks for no run.
    /// </summary>
    public interface IUWTestRuns
    {
        /// <summary>Before the first scene, with the clock there: what a run wants to find in place when the scene loads.</summary>
        void BeforeFirstScene();

        /// <summary>After the first scene, with the input and the pointer there: a run that is asked for begins.</summary>
        void AfterFirstScene();
    }
}

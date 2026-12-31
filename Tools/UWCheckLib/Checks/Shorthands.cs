namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The short forms the older checks call; each hands on to Check.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void ExpectBool(string name, bool actual, bool expected)
        {
            Check.Bool(name, actual, expected);
        }

        private static void ExpectInt(string name, int actual, int expected)
        {
            Check.Int(name, actual, expected);
        }

        private static void Pass(string name, string detail)
        {
            Check.Pass(name, detail);
        }

        private static void Fail(string name, string detail)
        {
            Check.Fail(name, detail);
        }
    }
}

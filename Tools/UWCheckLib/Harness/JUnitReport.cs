using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The run as a JUnit XML report (--junit), for a build server: one test suite, one test case
    /// per group with its time, a failure carrying the group's FAIL lines, a group skipped for want
    /// of the data as skipped. The expectations inside a group are counted, not listed - there are
    /// some six thousand of them, and the group is what a run selects and reports.
    /// </summary>
    public static class JUnitReport
    {
        public static void Write(string path, string suite, IReadOnlyList<CheckRunner.GroupResult> results,
            long totalMilliseconds)
        {
            int failed = 0;
            int skipped = 0;

            foreach (CheckRunner.GroupResult result in results)
            {
                if (result.Skipped)
                    skipped++;
                else if (result.Failures > 0)
                    failed++;
            }

            XmlWriterSettings settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };

            using (XmlWriter writer = XmlWriter.Create(path, settings))
            {
                writer.WriteStartDocument();
                writer.WriteStartElement("testsuites");
                writer.WriteStartElement("testsuite");
                writer.WriteAttributeString("name", suite);
                writer.WriteAttributeString("tests", results.Count.ToString(CultureInfo.InvariantCulture));
                writer.WriteAttributeString("failures", failed.ToString(CultureInfo.InvariantCulture));
                writer.WriteAttributeString("errors", "0");
                writer.WriteAttributeString("skipped", skipped.ToString(CultureInfo.InvariantCulture));
                writer.WriteAttributeString("time", Seconds(totalMilliseconds));

                foreach (CheckRunner.GroupResult result in results)
                {
                    string[] tags = result.Entry.Tags;

                    writer.WriteStartElement("testcase");
                    writer.WriteAttributeString("classname", suite + "." + (tags.Length > 0 ? tags[0] : "misc"));
                    writer.WriteAttributeString("name", result.Name);
                    writer.WriteAttributeString("time", Seconds(result.Milliseconds));

                    if (result.Skipped)
                    {
                        writer.WriteStartElement("skipped");
                        writer.WriteAttributeString("message", "needs the game data");
                        writer.WriteEndElement();
                    }
                    else if (result.Failures > 0)
                    {
                        writer.WriteStartElement("failure");
                        writer.WriteAttributeString("message", result.Failures + " of "
                            + (result.Passes + result.Failures) + " check(s) failed");
                        writer.WriteString(XmlSafe(string.Join("\n", result.FailLines)));
                        writer.WriteEndElement();
                    }

                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
                writer.WriteEndElement();
                writer.WriteEndDocument();
            }
        }

        private static string Seconds(long milliseconds)
        {
            return (milliseconds / 1000.0).ToString("0.000", CultureInfo.InvariantCulture);
        }

        /// <summary>A check's detail may quote raw bytes; XML has no place for control characters.</summary>
        private static string XmlSafe(string text)
        {
            StringBuilder safeText = new StringBuilder(text.Length);

            foreach (char at in text)
                safeText.Append(at < 0x20 && at != '\n' && at != '\t' ? '?' : at);

            return safeText.ToString();
        }
    }
}

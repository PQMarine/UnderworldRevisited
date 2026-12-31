using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// A LONG TEXT ON THE SCROLL: it waits with [MORE] and goes on by the keys, and the clock is free afterwards.
    /// </summary>
    internal sealed class UWSmokePaging : UWSmokeStep
    {
        public UWSmokePaging(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>One paragraph, about three pages of the classic scroll at the original's 320.</summary>
        private const string PagedParagraph = "The smoke run reads a long text to see the scroll wait. It tells of a gate, a stair and a hall, "
            + "of a lantern that went out, of a door that would not open and of a key found under a stone. It goes on about the "
            + "water that ran along the walls, the bats above, the rats below and the long way back to the light, and it ends "
            + "only when everything has been said twice over, the gate, the stair, the hall and the lantern once more. ";

        /// <summary>
        /// The paragraph four times, its last word marking the end: several pages in any window. Classic Wide widens the first
        /// game's scroll by the window's shape, not its pixels (UWClassicWide: columns = width / height X 240 - 320, 4K at 16:9
        /// as 1080p), 1.4 times at 16:9 and 2.8 at 32:9, so a single paragraph can fit in less than two pages there and never
        /// wait with [MORE].
        /// </summary>
        internal const string PagedText = PagedParagraph + PagedParagraph + PagedParagraph + PagedParagraph + "PAGEEND";

        internal void ShowPaged(string text)
        {
            Scene.Scroll.ShowPagedText(text);
        }

        internal bool PageWaiting() => Scene.Scroll.IsWaitingForPage;

        private string LastShownLine()
        {
            IReadOnlyList<string> lines = Scene.Scroll.Lines;

            return lines != null && lines.Count > 0 ? lines[lines.Count - 1] : "";
        }

        /// <summary>
        /// [MORE]: a long text stops with [MORE] in the scroll shown (the classic box, or the modern scroll), the clock stands
        /// while it waits, one scripted press a frame pages on (UWInputScript.PagePress, the routine's own way in), the
        /// text's last line comes on the last page, and the clock stands free once the buttons are up.
        /// </summary>
        internal IEnumerator Paging(string step)
        {
            ShowPaged(PagedText);
            yield return null;

            if (!PageWaiting())
            {
                Fail(step, "the long text did not wait with [MORE] (last line '" + LastShownLine() + "')");
                yield break;
            }

            if (!Scene.Holds.IsHeldBy(UWClockHolds.PagingHold))
            {
                Fail(step, "[MORE] waits but the clock does not stand: " + Scene.Holds.HoldsText);
                yield break;
            }

            int[] pages = { 1 };
            bool[] untaken = { false };

            yield return PressPages(PageWaiting, pages, untaken);

            if (PageWaiting())
                Fail(step, "still waiting after " + pages[0] + " pages" + (untaken[0] ? ", the last press not taken" + WhatHolds() : string.Empty));
            else if (!LastShownLine().Contains("PAGEEND"))
                Fail(step, "the last page did not end the text (last line '" + LastShownLine() + "')");
            else if (pages[0] < 2)
                Fail(step, "the text came in one page");
            else if (ClockFree(step))
                Ok(step, pages[0] + " pages, the clock held while [MORE] waited and free after");
        }

        /// <summary>
        /// Pages with scripted presses while waiting holds, at most ten seconds and 60 pages: a page is counted when the
        /// press was taken (UWInputScript.PagePress cleared by TryConfirm), not once per frame. pages[0] counts on from the
        /// first page; untaken[0] says whether the last press lay untaken when the wait ended; then five quiet frames.
        /// </summary>
        internal IEnumerator PressPages(Func<bool> waiting, int[] pages, bool[] untaken)
        {
            float until = Time.realtimeSinceStartup + 10f;

            while (waiting() && pages[0] < 60 && Time.realtimeSinceStartup < until)
            {
                Scene.Input.Script.PagePress = true;
                yield return null;

                if (!Scene.Input.Script.PagePress)
                    pages[0]++;
            }

            untaken[0] = Scene.Input.Script.PagePress;
            Scene.Input.Script.PagePress = false;

            for (int frame = 0; frame < 5; frame++)
                yield return null;
        }

        /// <summary>What a [MORE] that takes no press waits for, for the failure's line: the mouse buttons that count as held
        /// (and on which device), the pointer's block, the focus, and whether a conversation still has its session.</summary>
        internal string WhatHolds()
        {
            StringBuilder text = new StringBuilder(" (left held ");

            text.Append(Scene.Input.Mouse.LeftHeld).Append(", right held ").Append(Scene.Input.Mouse.RightHeld)
                .Append(", blocked ").Append(Scene.Input.Mouse.IsBlocked).Append(", focus ").Append(Application.isFocused);

            foreach (UnityEngine.InputSystem.InputDevice device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (device is UnityEngine.InputSystem.Mouse mouse)
                {
                    text.Append(", ").Append(mouse.name).Append(mouse.native ? " native " : " made ")
                        .Append(mouse.leftButton.isPressed ? "L" : "-").Append(mouse.rightButton.isPressed ? "R" : "-");
                }
            }

            UWConversationScreen talk = Scene.Conversation;

            return text.Append(", talk session ").Append(talk != null && talk.Session != null).Append(')').ToString();
        }
    }
}

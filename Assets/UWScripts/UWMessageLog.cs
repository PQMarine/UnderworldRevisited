using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

/// <summary>
/// THE MESSAGE LIST OF THE GAME (cleanup step 5.13, 2026-10-22: out of Interaction, which keeps
/// AddMessage, AddGeneralMessage and the rest of the surface as forwarders for its about 110
/// callers): the lines both schemes draw (Interaction.ActiveStrings, read by UWHudMessageLog,
/// UWModernScroll and UWModernHud), the running line a prompt keeps replacing, the paging of a
/// long text on UWMessageLogModel with the clock held while it waits, and the capping of the
/// list. The sink the rules and hosts write to is IUWMessageSink.
///
/// ONE LOG FOR BOTH GAMES (cleanup plan 2, phase F step F-a, D68): what the log asks of the game around it - its text,
/// the scroll shown, the wrapping, the conversation that covers the scroll, the dragon - is IUWMessageLogHost; the first
/// game's is Interaction's (UWMessageLogHostUw1).
/// </summary>
public sealed class UWMessageLog : IUWMessageSink
{
    /// <summary>
    /// THE MESSAGES' CLOCK (fewer hand tests T3, 2026-12-16): when a line was written and how far it has faded in the
    /// modern box (UWModernMessageBox), and the input box's blink - the real time, as the lines fade during a paused
    /// sleep too, or the session trace's own (ScriptedNow, its frames at its fixed rate): in real time its pictures
    /// caught the box at another stage of the fade in every run.
    /// </summary>
    public static float Now => ScriptedNow ?? Time.unscaledTime;

    /// <summary>The session trace's clock for the messages (Now), null for the real time.</summary>
    internal static float? ScriptedNow;

    /// <summary>Messages the list keeps: as many as the modern scroll's tallest setting
    /// (UWModernScroll.MaxLines).</summary>
    public const int HistoryCount = UWModernScroll.MaxLines;

    /// <summary>Messages the modern message box shows: the original's five, or the layout editor's
    /// Lines (UWUserSettings.ModernMessageLines; issue 4, 2026-10-21), as few as the scroll's
    /// fewest and as many as the list keeps.</summary>
    public static int ModernShownCount => Mathf.Clamp(
        UWUserSettings.ModernMessageLines > 0 ? UWUserSettings.ModernMessageLines : DefaultModernShownCount,
        UWModernScroll.MinLines, HistoryCount);

    public const int DefaultModernShownCount = 5;

    private readonly IUWMessageLogHost mOHost;

    private readonly List<string> mOLines = new List<string>();

    /// <summary>The lines the list ever took (a page's lines one each) and the times it was wiped, only growing: the
    /// scroll's edges turn by them (UWMessageLogModel.Update's plSaid and plCleared, 2026-11-25).</summary>
    public long SaidCount { get; private set; }

    public long ClearedCount { get; private set; }

    /// <summary>When each line of mOLines was written (Now), for the modern box's fade
    /// (GitHub issue 18, 2026-11-07). Kept beside the list at every change; a page shown sets all anew,
    /// and LineTimes mends a count that drifted.</summary>
    private readonly List<float> mOTimes = new List<float>();

    /// <summary>Line in the message box that keeps changing - for the quantity question
    /// when dragging. -1 means: none at the moment.</summary>
    private int miPromptLine = -1;

    /// <summary>
    /// THE SECOND GAME'S POLICY (F-a, D68: its scroll as it was before the one log): the list keeps its history - the
    /// oldest go as a line comes (no trim a frame, no dragon), and a page is appended to it, its lines alone stamped. The
    /// first game's list trims one line a frame where Interaction.Update ends (Trim), and a page writes it anew as the
    /// scroll's last lines, all stamped (UWMessageLogModel.ShowNextPage).
    /// </summary>
    private readonly bool mbKeepsHistory;

    public UWMessageLog(IUWMessageLogHost pOHost, bool pbKeepsHistory = false)
    {
        mOHost = pOHost;
        mbKeepsHistory = pbKeepsHistory;
    }

    /// <summary>For UWGameUI (Original: message log in the lower frame box, see
    /// fBuildCanvas/MessageLog) - the same list that AddMessage fills.</summary>
    public IReadOnlyList<string> Lines => mOLines;

    /// <summary>When each of Lines was written (Now), index for index.</summary>
    public IReadOnlyList<float> LineTimes
    {
        get
        {
            while (mOTimes.Count < mOLines.Count)
                mOTimes.Add(Now);

            if (mOTimes.Count > mOLines.Count)
                mOTimes.RemoveRange(0, mOTimes.Count - mOLines.Count);

            return mOTimes;
        }
    }

    private void fStamp()
    {
        mOTimes.Add(Now);

        if (mbKeepsHistory)
            fTrimAtOnce();
    }

    /// <summary>The second game's policy: the list keeps HistoryCount, the oldest leave as the new come.</summary>
    private void fTrimAtOnce()
    {
        while (mOLines.Count > HistoryCount)
        {
            mOLines.RemoveAt(0);

            if (mOTimes.Count > 0)
                mOTimes.RemoveAt(0);

            if (miPromptLine >= 0)
                miPromptLine--;
        }
    }

    private UWDataImport.DataImport fData()
    {
        return mOHost != null ? mOHost.Data : null;
    }

    // ------------------------------------------------- the sink

    /// <summary>A general message as text, without adding it to the box right
    /// away - for messages assembled from several pieces (see
    /// UWMiscSpell.fDetectMonsters). Empty if the number does not exist.</summary>
    public string GetGeneralMessage(int piIndex)
    {
        return UWText.General(fData(), piIndex);
    }

    /// <summary>A missing entry is not an error (UWText gives nothing for it), and nothing
    /// is added for it.</summary>
    public void AddGeneralMessage(int piIndex)
    {
        string lsMessage = UWText.General(fData(), piIndex);

        if (!string.IsNullOrWhiteSpace(lsMessage) && fToConversation(lsMessage))
            return;

        if (!string.IsNullOrWhiteSpace(lsMessage))
        {
            mOLines.Add(lsMessage);
            SaidCount++;
            fStamp();
        }
    }

    public void AddMessage(string psMessage)
    {
        if (!string.IsNullOrEmpty(psMessage) && fToConversation(psMessage))
            return;

        if (!string.IsNullOrEmpty(psMessage))
        {
            mOLines.Add(psMessage);
            SaidCount++;
            fStamp();
        }
    }

    /// <summary>The line as it is, an empty one too - the look wrote its lines straight into the
    /// list (Interaction.LookAtTarget until 2026-10-22), and does so still through this.</summary>
    public void AddLine(string psLine)
    {
        if (!string.IsNullOrEmpty(psLine) && fToConversation(psLine))
            return;

        mOLines.Add(psLine);
        SaidCount++;
        fStamp();
    }

    /// <summary>
    /// IN A CONVERSATION THE SCROLL IS ITS ANSWER SCROLL (cleanup plan 2, U8, 2026-11-27): the original's scroll_print writes
    /// into the scroll of the moment, the conversation's menu scroll while one runs (uw1 obj/LOOK.C:53-133 LookAt, then
    /// SpecialLook - a book's text with [MORE]). A line said then stands in place of the answers for the look's moment,
    /// joined with what else is said in that frame (UWConversationController.ShowLookText) - as the second game's
    /// UWGameScreenUw2.Say. Until then it went into the message box behind the parchment, unseen.
    /// </summary>
    private bool fToConversation(string psLine)
    {
        return mOHost != null && mOHost.ShowInConversation(psLine);
    }

    /// <summary>
    /// Wipes the message box and starts with a blank line.
    ///
    /// That is what the original does before the compass text (uimanager_compass: first scroll.Clear,
    /// then a line break). The point is that nothing from before remains - the
    /// user noticed it at the same place (2026-09-07).
    ///
    /// The blank line is a SPACE, not an empty string: AddMessage deliberately drops empty
    /// messages, and the display would otherwise have nothing to draw.
    /// </summary>
    public void ClearMessages()
    {
        mOLines.Clear();
        mOTimes.Clear();
        ClearedCount++;
        mOLines.Add(" ");
        SaidCount++;
        fStamp();
    }

    /// <summary>Wipes the box WITHOUT the blank line: the original's save game messages
    /// ("Restoring Game ...", the name prompt, "Save Game Succeeded.") appear in the
    /// top line (per user, 2026-09-12).</summary>
    public void ResetMessages()
    {
        mOLines.Clear();
        mOTimes.Clear();
        ClearedCount++;
        miPromptLine = -1;
    }

    /// <summary>
    /// Original: the log in the lower frame box shows the last 5 messages, new ones
    /// appended at the bottom, old ones dropped at the top (see UWGameUI.fRefreshMessageLog for the
    /// actual Original display - here only the capping of the list itself). The list keeps
    /// HistoryCount, as many as the modern interface's scroll can be made tall
    /// (per user, 2026-10-09: eight lines showed only five); the classic box keeps the newest
    /// that fit, the modern message box the newest ModernShownCount.
    ///
    /// Called where Interaction.Update ends - not while a modal gate (a conversation, a question,
    /// a page) returns early, as before.
    /// </summary>
    public void Trim()
    {
        if (mOLines.Count <= HistoryCount)
            return;

        mOLines.RemoveAt(0);

        if (mOTimes.Count > 0)
            mOTimes.RemoveAt(0);

        // A running input line moves up with the rest. Until 2026-09-26 its index stayed,
        // so with a full scroll it pointed past the end, the next refresh appended a new
        // line and the old one stayed behind - "Move how many? 1" repeated line after line
        // while a stack was dragged (per user with a screenshot).
        if (miPromptLine >= 0)
            miPromptLine--;

        // The message scroll moves on: a dragon scrolls along (UW.EXE seg043_37F0_1CA).
        if (mOHost != null)
            mOHost.Scrolled();
    }

    // ------------------------------------------------- the running line

    public bool IsPromptActive
    {
        get { return miPromptLine >= 0; }
    }

    /// <summary>The running line's index in Lines, -1 for none (the modern box keeps it while it runs).</summary>
    public int PromptLine => miPromptLine;

    /// <summary>Sets the running line, or creates it. Unlike AddMessage this does not stack
    /// but replaces - otherwise the box would be full after typing three times.</summary>
    public void SetPromptMessage(string psMessage)
    {
        if (miPromptLine >= 0 && miPromptLine < mOLines.Count)
        {
            mOLines[miPromptLine] = psMessage;

            if (miPromptLine < mOTimes.Count)
                mOTimes[miPromptLine] = Now;

            return;
        }

        mOLines.Add(psMessage);
        SaidCount++;
        fStamp();
        miPromptLine = mOLines.Count - 1;
    }

    /// <summary>Ends the running line. The text stays, it is just no longer
    /// replaced from now on.</summary>
    public void EndPromptMessage()
    {
        miPromptLine = -1;
    }

    /// <summary>Takes the running line out of the messages altogether - the modern scheme's
    /// cancelled mantra leaves no trace (UWPromptController).</summary>
    public void DropPromptMessage()
    {
        if (miPromptLine >= 0 && miPromptLine < mOLines.Count)
        {
            mOLines.RemoveAt(miPromptLine);

            if (miPromptLine < mOTimes.Count)
                mOTimes.RemoveAt(miPromptLine);
        }

        miPromptLine = -1;
    }

    // ------------------------------------------------- paging a long text

    /// <summary>
    /// What is still pending of a long text.
    ///
    /// The original shows a text that does not fit into the box at once in steps
    /// and waits for a confirmation in between (per user, 2026-09-03).
    /// </summary>
    private readonly List<string> mOPendingPageLines = new List<string>();

    public bool IsWaitingForPage
    {
        get { return mOPendingPageLines.Count > 0; }
    }

    /// <summary>The frame in which the page-forward input was swallowed. UWItemDrag
    /// queries this because the order of the Update calls is not fixed: otherwise
    /// the same click that confirms the last page would immediately start a drag.</summary>
    private int miPageInputFrame = -1;

    /// <summary>The frame a long text came: the press of that frame does not page it (the second game's msiPageStartFrame
    /// until F-a; the first game's text comes after its UpdatePaging in Interaction.Update, so no page came then either).
    /// </summary>
    private int miPageStartFrame = -1;

    public bool PageInputConsumedThisFrame
    {
        get { return miPageInputFrame == Time.frameCount; }
    }

    /// <summary>
    /// Shows a text page by page, BELOW what the box already holds: the box is not cleared
    /// (per user on the original, 2026-09-25, reading a scroll - ours cleared it until then),
    /// the old lines count as printed and scroll up as the text comes in.
    ///
    /// psLeading are lines that come BEFORE the text and count as already printed - they
    /// do not count as a pending page. With a short text they therefore stay, with
    /// a long one the text pushes them out right away, without a confirmation being
    /// needed (observed by user on the original with throttled CPU speed,
    /// 2026-09-03).
    /// </summary>
    public void ShowPagedText(string psText, params string[] psLeading)
    {
        // In a conversation the text goes to its answer scroll and pages there (U8).
        if (!string.IsNullOrEmpty(psText) && mOHost != null && mOHost.ShowPagedInConversation(psText, psLeading))
            return;

        mOPendingPageLines.Clear();
        mOPrintedPageLines.Clear();

        if (miPromptLine >= 0 && miPromptLine < mOLines.Count)
        {
            mOLines.RemoveAt(miPromptLine);

            if (miPromptLine < mOTimes.Count)
                mOTimes.RemoveAt(miPromptLine);
        }

        if (!mbKeepsHistory)
            mOPrintedPageLines.AddRange(mOLines);

        miPromptLine = -1;

        if (mOHost == null || !mOHost.CanWrap || string.IsNullOrEmpty(psText))
            return;

        if (psLeading != null)
        {
            foreach (string lsLeading in psLeading)
            {
                if (string.IsNullOrEmpty(lsLeading))
                    continue;

                foreach (string lsLine in mOHost.Wrap(mOHost.Clean(lsLeading)))
                {
                    if (mbKeepsHistory)
                        fAddPageLine(lsLine);
                    else
                        mOPrintedPageLines.Add(lsLine);
                }
            }
        }

        msPagedText = mOHost.Clean(psText);
        mOPendingPageLines.AddRange(mOHost.Wrap(msPagedText));
        miPageStartFrame = Time.frameCount;

        fShowNextPage();
    }

    /// <summary>A page's line appended (the second game's policy), stamped and counted.</summary>
    private void fAddPageLine(string psLine)
    {
        mOLines.Add(psLine);
        SaidCount++;
        fStamp();
    }

    /// <summary>Drops a long text's rest and the wait for the buttons (the second game's scroll_clear, ClearScroll) - the
    /// clock's hold stays as it was before F-a.</summary>
    public void ClearPaging()
    {
        mOPendingPageLines.Clear();
        mbPageRelease = false;
    }

    /// <summary>
    /// Prints the next page (UWMessageLogModel.ShowNextPage, cleanup step 5.7, 2026-10-20: the
    /// log scrolls, it is not cleared - per page the scroll's lines less one for [MORE], four in
    /// the classic box, as measured by the user on the Lakshi letter).
    ///
    /// The page follows the scroll shown NOW (decision 17, UWGameUI.ShownLogLines): the classic box,
    /// the modern scroll at its size or the modern message box - asked per page, so a scheme switch
    /// in the middle of a text pages the rest by the new one (B28: the classic five held for all).
    /// </summary>
    private void fShowNextPage()
    {
        int liCapacity = mOHost != null ? mOHost.ShownLogLines : UWMessageLogModel.FallbackCapacity;

        int liPendingBefore = mOPendingPageLines.Count;

        if (mbKeepsHistory)
        {
            // The second game's page: appended, the older lines scroll away (the same lines per page and the last line
            // joining it, UWMessageLogModel.LinesAboveMore and LastLineJoinsPage).
            int liPerPage = UWMessageLogModel.LinesAboveMore(liCapacity);

            for (int liAt = 0; liAt < liPerPage && mOPendingPageLines.Count > 0; liAt++)
            {
                fAddPageLine(mOPendingPageLines[0]);
                mOPendingPageLines.RemoveAt(0);
            }

            if (mOPendingPageLines.Count == 1 && UWMessageLogModel.LastLineJoinsPage(msPagedText, mOPendingPageLines[0]))
            {
                fAddPageLine(mOPendingPageLines[0]);
                mOPendingPageLines.RemoveAt(0);
            }
        }
        else
        {
            // Paging moves the message scroll too (UW.EXE seg043_37F0_8EB).
            bool lbScrolled = UWMessageLogModel.ShowNextPage(mOPrintedPageLines, mOPendingPageLines, liCapacity, mOLines, msPagedText);

            // The page's lines count as said, one each (the edges turn by them, UWMessageLogModel.Update).
            SaidCount += liPendingBefore - mOPendingPageLines.Count;

            if (lbScrolled && mOHost != null)
                mOHost.Scrolled();

            // The page's lines are all new now (the list was written anew).
            mOTimes.Clear();

            for (int liAt = 0; liAt < mOLines.Count; liAt++)
                fStamp();
        }

        fUpdatePagedTimeScale();
    }

    /// <summary>The text being paged, as wrapped - its last piece decides whether the last line joins a page (U1).</summary>
    private string msPagedText;

    /// <summary>After the last page the buttons must come up first (scroll_wait's mouse_release, uw1 SCROLLIO.C:102-121;
    /// cleanup plan 2, U2, 2026-11-27): the click that paged neither walks nor strikes when it is held on - the second
    /// game's msbPageRelease.</summary>
    private bool mbPageRelease;

    /// <summary>The paging's click is still held after the last page (U2).</summary>
    public bool IsWaitingForRelease => mbPageRelease;

    /// <summary>What has already been printed of this text - the scroll from which the box
    /// shows its last lines.</summary>
    private readonly List<string> mOPrintedPageLines = new List<string>();

    /// <summary>
    /// While the game waits for paging, time stands still: in the original
    /// the water animation stops and the creatures do not move (per user,
    /// 2026-09-03).
    ///
    /// A named hold on UWGameClock, so that another pause is not overwritten.
    /// </summary>
    private void fUpdatePagedTimeScale()
    {
        bool lbWaiting = IsWaitingForPage;

        if (lbWaiting == mbPagingHoldsTime)
            return;

        mbPagingHoldsTime = lbWaiting;

        if (lbWaiting)
            UWGameClock.Hold(UWGameClock.PagingHold);
        else
            UWGameClock.Release(UWGameClock.PagingHold);

        if (mOHost != null)
            mOHost.PagingHolds(lbWaiting);
    }

    private bool mbPagingHoldsTime;

    /// <summary>While pages are still pending, nothing happens in the world - every key and every
    /// click only pages forward. True while pages are pending (Interaction.Update returns then).</summary>
    public bool UpdatePaging()
    {
        if (!IsWaitingForPage)
        {
            if (mbPageRelease && !UWMouseButtons.LeftHeld && !UWMouseButtons.RightHeld)
                mbPageRelease = false;

            return mbPageRelease;
        }

        if (Time.frameCount == miPageStartFrame)
            return true;

        // Any key, mouse or pad button (UWGamepad), one page a frame and a click's release no second one - the one
        // routine of both games (UWPageInput, 2026-11-24). The press is the paging's: the pad's pointer does not click
        // with it (UWPadOwners asks Interaction.PagingTakesKeys when the frame begins).
        if (UWPageInput.TryConfirm())
        {
            miPageInputFrame = Time.frameCount;
            fShowNextPage();

            if (!IsWaitingForPage)
                mbPageRelease = true;
        }

        return true;
    }
}

/// <summary>
/// WHAT THE MESSAGE LOG ASKS OF ITS GAME (cleanup plan 2, phase F step F-a, D68): the game's text for the general
/// messages, whether and how a long text is wrapped for the scroll shown, the scroll's lines now, the conversation that
/// covers the scroll (a line or a long text goes to its answer scroll then, true when taken), and the dragon that turns
/// when the scroll moves.
/// </summary>
public interface IUWMessageLogHost
{
    UWDataImport.DataImport Data { get; }

    /// <summary>Whether a long text can be wrapped now (the interface is up).</summary>
    bool CanWrap { get; }

    /// <summary>A text wrapped into the scroll's lines.</summary>
    List<string> Wrap(string psText);

    /// <summary>The lines of the scroll shown now (decision 17).</summary>
    int ShownLogLines { get; }

    /// <summary>A long text as the scroll pages it (the first game cleans its quotes and marks, UWFontRenderer.CleanText;
    /// the second game's text goes as it is).</summary>
    string Clean(string psText);

    /// <summary>[MORE] waits (true) or no longer: the second game holds its scheme's input too.</summary>
    void PagingHolds(bool pbHeld);

    bool ShowInConversation(string psLine);

    bool ShowPagedInConversation(string psText, string[] psLeading);

    void Scrolled();
}

/// <summary>The first game's log host: Interaction's text and interface, the first game's conversation, the dragons
/// (what UWMessageLog read itself until F-a).</summary>
public sealed class UWMessageLogHostUw1 : IUWMessageLogHost
{
    private readonly Interaction mOInteraction;

    public UWMessageLogHostUw1(Interaction pOInteraction)
    {
        mOInteraction = pOInteraction;
    }

    public UWDataImport.DataImport Data => mOInteraction != null ? mOInteraction.GameData : null;

    private UWGameUI fUi() => mOInteraction != null ? mOInteraction.GameUi : null;

    public bool CanWrap => fUi() != null;

    public List<string> Wrap(string psText) => fUi().MessageLog.WrapLogText(psText);

    public int ShownLogLines
    {
        get
        {
            UWGameUI lOUi = fUi();

            return lOUi != null ? lOUi.ShownLogLines : UWMessageLogModel.FallbackCapacity;
        }
    }

    public string Clean(string psText) => UWFontRenderer.CleanText(psText);

    public void PagingHolds(bool pbHeld)
    {
    }

    public bool ShowInConversation(string psLine)
    {
        UWConversationController lOConversation = fOpenConversation();

        if (lOConversation == null)
            return false;

        lOConversation.ShowLookText(UWFontRenderer.CleanText(psLine));

        return true;
    }

    public bool ShowPagedInConversation(string psText, string[] psLeading)
    {
        UWConversationController lOConversation = fOpenConversation();

        if (lOConversation == null)
            return false;

        lOConversation.ShowLookPaged(UWFontRenderer.CleanText(psText), psLeading);

        return true;
    }

    public void Scrolled()
    {
        UWHudDragons.Request(UWHudDragons.ScrollAnimation);
    }

    /// <summary>The first game's conversation that is open and not closing, else null.</summary>
    private static UWConversationController fOpenConversation()
    {
        if (!UWConversationController.IsAnyOpen || UWGameRun.IsSecondGame)
            return null;

        UWConversationController lOConversation = UWScene.ConversationController;

        return lOConversation != null && !lOConversation.IsClosing ? lOConversation : null;
    }
}

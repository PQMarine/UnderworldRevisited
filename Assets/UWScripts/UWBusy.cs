using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// WHAT THE PORT IS BUSY WITH WHILE THE SCREEN IS BLACK (2026-12-06, per user: "Wir brauchen einen Indikator wenn etwas
/// potentiell länger dauern kann. Die Ordnersuche und beim Laden und Cache erstellen."). A forum report had taken the first
/// start's extraction, about 15 s of black, for a crash.
///
///   - THE LINE ON THE COVER (step 1): UWScreenUi.ShowLoadingCover(true) puts a line under the black - "Loading..." for a
///     load, a new character, a switch of game, a new installation - before the work starts, so the frame that shows it is
///     drawn before the program stops to load.
///   - THE START'S SLOW PART IN THE BACKGROUND (step 2): the search for the game in the common folders, the extraction of
///     game.gog, the copy with the mods and the search for the saves run on a worker thread (Begin), the level loader waits
///     for it frame by frame (UWLevelLoader.Start) and the line says which of them runs, the extraction with its share
///     done. What is done within WaitBeforeCover is waited for at once, so a start that finds everything in place keeps
///     its frames as before.
///
/// The worker touches no Unity call that is the main thread's: WarmUp asks those first (the settings asset, the user
/// folder, the program folder, the platform, settings.json), the settings' writing waits for the main thread
/// (UWSettings.ApplyFromBackground), and the resolution's caches are kept under UWSettings.PrepareLock, so the main
/// thread asking for the same at the same time waits for the worker's answer rather than doing the work beside it.
/// </summary>
public static class UWBusy
{
    public enum PhaseEnum
    {
        Loading,
        SearchingGame,
        Extracting,
        BuildingMods,
        SearchingSaves
    }

    /// <summary>How long the main thread waits for the worker before the cover with its line goes up and the frames run.</summary>
    public const int WaitBeforeCover = 100;

    private static int miPhase;

    private static long mlDone;

    private static long mlTotal;

    private static int miMainThread = -1;

    /// <summary>What the worker does now (any thread may set it, the cover's line reads it).</summary>
    public static PhaseEnum Phase => (PhaseEnum)Volatile.Read(ref miPhase);

    public static void SetPhase(PhaseEnum pePhase)
    {
        Interlocked.Exchange(ref mlDone, 0L);
        Interlocked.Exchange(ref mlTotal, 0L);
        Volatile.Write(ref miPhase, (int)pePhase);
    }

    /// <summary>The share done of a phase that knows its size (the extraction's bytes).</summary>
    public static void SetProgress(PhaseEnum pePhase, long plDone, long plTotal)
    {
        Interlocked.Exchange(ref mlTotal, plTotal);
        Interlocked.Exchange(ref mlDone, plDone);
        Volatile.Write(ref miPhase, (int)pePhase);
    }

    /// <summary>0 to 100, or -1 where the phase has no size.</summary>
    public static int Percent
    {
        get
        {
            long llTotal = Interlocked.Read(ref mlTotal);

            return llTotal <= 0L ? -1 : (int)Math.Min(100L, Interlocked.Read(ref mlDone) * 100L / llTotal);
        }
    }

    /// <summary>Called on the main thread, or before any work went to a worker.</summary>
    public static bool IsMainThread => miMainThread < 0 || Thread.CurrentThread.ManagedThreadId == miMainThread;

    /// <summary>The main thread's values the worker reads, asked here on the main thread.</summary>
    public static void WarmUp()
    {
        miMainThread = Thread.CurrentThread.ManagedThreadId;
        UnderworldRevisited.UWSettings.WarmUpForBackground();
    }

    /// <summary>Starts pOWork on a worker thread (main thread only). A failure is logged; the caller then asks for the same
    /// on the main thread as before.</summary>
    public static Task Begin(Action pOWork)
    {
        WarmUp();
        SetPhase(PhaseEnum.Loading);

        return Task.Run(() =>
        {
            try
            {
                pOWork();
            }
            catch (Exception lOError)
            {
                Debug.LogException(lOError);
            }
        });
    }

    /// <summary>After the worker: what it left for the main thread, and the line back to "Loading".</summary>
    public static void End()
    {
        UnderworldRevisited.UWSettings.ApplyFromBackground();
        SetPhase(PhaseEnum.Loading);
    }

    /// <summary>The cover's line for the phase, the extraction with its share; piDots of the three dots that move while
    /// the main thread is free (0 to 3), all three where it is not.</summary>
    public static string Text(int piDots)
    {
        string lsDots = new string('.', Mathf.Clamp(piDots, 0, 3)) + new string(' ', 3 - Mathf.Clamp(piDots, 0, 3));

        switch (Phase)
        {
            case PhaseEnum.SearchingGame:
                return UWText.T("menu.busy.searching_game") + lsDots;
            case PhaseEnum.Extracting:
                int liPercent = Percent;

                return UWText.T("menu.busy.extracting") + lsDots + (liPercent >= 0 ? " " + liPercent + " %" : string.Empty);
            case PhaseEnum.BuildingMods:
                return UWText.T("menu.busy.mods") + lsDots;
            case PhaseEnum.SearchingSaves:
                return UWText.T("menu.busy.searching_saves") + lsDots;
            default:
                return UWText.T("menu.busy.loading") + lsDots;
        }
    }
}

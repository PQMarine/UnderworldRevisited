using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHAT THE PORT IS BUSY WITH WHILE THE SCREEN IS BLACK: an indicator for work that can take long, the search for the
    /// game's folder, loading and building the cache. The first start's extraction takes about 15 s of black.
    ///
    ///   - THE LINE ON THE COVER: UWLoadingCover.Show(true) puts a line under the black - "Loading..." for a
    ///     load, a new character, a switch of game, a new installation - before the work starts, so the frame that shows it is
    ///     drawn before the program stops to load.
    ///   - THE START'S SLOW PART IN THE BACKGROUND: the search for the game in the common folders, the extraction of
    ///     game.gog, the copy with the mods and the search for the saves run on a worker thread (Begin), the scene's start waits
    ///     for it frame by frame (UWSceneStart) and the line says which of them runs, the extraction with its share
    ///     done. What is done within WaitBeforeCover is waited for at once, so a start that finds everything in place keeps
    ///     its frames.
    ///
    /// The worker touches no Unity call that is the main thread's: WarmUp asks those first (the settings asset, the user
    /// folder, the program folder, the platform, settings.json), the settings' writing waits for the main thread
    /// (UWInstallation.ApplyFromBackground), and what is worked out is kept under the installation's lock, so the main
    /// thread asking for the same at the same time waits for the worker's answer rather than doing the work beside it.
    ///
    /// ONE FOR THE PROGRAM (UWSceneObjects.Busy); the installation writes the phase through its port, the cover reads it.
    /// </summary>
    public sealed class UWBusy
    {
        /// <summary>How long the main thread waits for the worker before the cover with its line goes up and the frames run.</summary>
        public const int WaitBeforeCover = 100;

        private int _phase;

        private long _done;

        private long _total;

        private int _mainThread = -1;

        /// <summary>What the worker does now (any thread may set it, the cover's line reads it).</summary>
        public UWInstallationWorkEnum Phase => (UWInstallationWorkEnum)Volatile.Read(ref _phase);

        public void SetPhase(UWInstallationWorkEnum phase)
        {
            Interlocked.Exchange(ref _done, 0L);
            Interlocked.Exchange(ref _total, 0L);
            Volatile.Write(ref _phase, (int)phase);
        }

        /// <summary>The share done of a phase that knows its size (the extraction's bytes).</summary>
        public void SetProgress(UWInstallationWorkEnum phase, long done, long total)
        {
            Interlocked.Exchange(ref _total, total);
            Interlocked.Exchange(ref _done, done);
            Volatile.Write(ref _phase, (int)phase);
        }

        /// <summary>0 to 100, or -1 where the phase has no size.</summary>
        public int Percent
        {
            get
            {
                long total = Interlocked.Read(ref _total);

                return total <= 0L ? -1 : (int)Math.Min(100L, Interlocked.Read(ref _done) * 100L / total);
            }
        }

        /// <summary>Called on the main thread, or before any work went to a worker.</summary>
        public bool IsMainThread => _mainThread < 0 || Thread.CurrentThread.ManagedThreadId == _mainThread;

        /// <summary>The main thread's values the worker reads, asked here on the main thread.</summary>
        public void WarmUp(UWInstallation installation)
        {
            _mainThread = Thread.CurrentThread.ManagedThreadId;
            installation.WarmUp();
        }

        /// <summary>Starts work on a worker thread (main thread only). A failure is logged; the caller then asks for the same
        /// on the main thread as before.</summary>
        public Task Begin(UWInstallation installation, Action work)
        {
            WarmUp(installation);
            SetPhase(UWInstallationWorkEnum.Loading);

            return Task.Run(() =>
            {
                try
                {
                    work();
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                }
            });
        }

        /// <summary>After the worker: what it left for the main thread, and the line back to "Loading".</summary>
        public void End(UWInstallation installation)
        {
            installation.ApplyFromBackground();
            SetPhase(UWInstallationWorkEnum.Loading);
        }

        /// <summary>The cover's line for the phase, the extraction with its share; dots of the three dots that move while
        /// the main thread is free (0 to 3), all three where it is not.</summary>
        public string Text(int dots)
        {
            string dotText = new string('.', Mathf.Clamp(dots, 0, 3)) + new string(' ', 3 - Mathf.Clamp(dots, 0, 3));

            switch (Phase)
            {
                case UWInstallationWorkEnum.SearchingGame:
                    return UWText.T("menu.busy.searching_game") + dotText;
                case UWInstallationWorkEnum.Extracting:
                    int percent = Percent;

                    return UWText.T("menu.busy.extracting") + dotText + (percent >= 0 ? " " + percent + " %" : string.Empty);
                case UWInstallationWorkEnum.BuildingMods:
                    return UWText.T("menu.busy.mods") + dotText;
                case UWInstallationWorkEnum.SearchingSaves:
                    return UWText.T("menu.busy.searching_saves") + dotText;
                default:
                    return UWText.T("menu.busy.loading") + dotText;
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S SLEEP (UW2 plan phase 4; player_sleep, uw2 game/SKILLS.C:421): the night is UWSleepRules', the
/// one the first game runs. This is its host on the session's side: the three ways in (the sleep key and the pack's
/// bedroll, the bed in the world, passing out drunk), the numbers into the record at once, and the night's
/// presentation. The view goes black on a canvas of its own over the view window, the scene's UWGameUI stands idle.
/// The night's music comes from UWAudioService (phase 5 part A); the dreams are cutscenes of phase 5 part D, until then
/// the night shows its black.
/// </summary>
public sealed class UWSleepUw2 : MonoBehaviour
{
    public static UWSleepUw2 Current { get; private set; }

    /// <summary>The surface of the view's black (UWViewBlack, E10a): the night's, the move's blink and the flashes over the
    /// second game's view, drawn on this component's canvas. The black is the session's since G-f3a (UWSessionBlack, stepped
    /// by the core at the stage this loop stepped it; the look - the night's fades, a move taking the night's black - is
    /// the game's travel variant).</summary>
    public UWViewBlack Black { get; private set; }

    private GameObject mOBlack;

    private RawImage mOBlackImage;

    private void Awake()
    {
        Current = this;
        Black = new UWViewBlack(new ViewSurface(this), null);
    }

    private void OnDestroy()
    {
        if (Current == this)
            Current = null;
    }

    /// <summary>player_sleep(0): camping on the ground (player_key_sleep without a bedroll, UWSessionUse.Camp; the sleep
    /// trap, hack 44).</summary>
    public void OnTheGround()
    {
        fSleep(false, false, false);
    }

    public void InBedroll()
    {
        fSleep(false, true, false);
    }

    public void InBed()
    {
        fSleep(false, true, true);
    }

    /// <summary>player_sleep set off by the sleep trap (hack 44), its how mapped by the core (UWSleepRules.TrapSleep).</summary>
    public void ByTrap(bool pbBedroll, bool pbBed)
    {
        fSleep(false, pbBedroll, pbBed);
    }

    /// <summary>player_sleep(-2): the alcohol asks nobody.</summary>
    public void PassOut()
    {
        fSleep(true, false, false);
    }

    /// <summary>player_sleep: the night is UWSleepRules.Night's for both games since cleanup plan 2 step E10d (the Void's
    /// wake, Killorn, the music, the day clock and the dreams with go_void were this method's until then); its lines go to
    /// the second game's scroll, its black to the view (NightPresentation).</summary>
    private void fSleep(bool pbPassedOut, bool pbBedroll, bool pbBed)
    {
        UWPlayerPolicyUw2 lOPlayer = UWPlayerPolicyUw2.Current;

        if (lOPlayer == null || lOPlayer.Vitals == null || UWWorld.Of(UWScene.LevelLoader) == null)
            return;

        // The session's night (UWSessionSleep, G-f4c-1; the held night refuses there): its lines to this scroll.
        UWSessionSleep.Night(UWGameSession.Current, NightLines, pbPassedOut, pbBedroll, pbBed);
    }

    /// <summary>The night's lines and black: the sleep scroll (IUWNightScene.NightLines).</summary>
    internal IUWPresentation NightLines
    {
        get
        {
            UWWorld lOWorld = UWWorld.Of(UWScene.LevelLoader);

            return lOWorld != null ? new NightPresentation(this, lOWorld.Presentation, lOWorld.Data) : null;
        }
    }

    /// <summary>
    /// punt_void (UWVoidRulesUw2.PuntVoid, the core's since phase G step G-b7): the record, the pointer's thing dropped, the
    /// move back as a faded request with do_dreamret's theme, the line. From the countdown of sleepbits, sleeping in the
    /// Void and dying there.
    /// </summary>
    public static void WakeFromVoid()
    {
        UWVoidRulesUw2.PuntVoid(UWPlayerStore.CurrentFileUw2, UWGameSession.Current.World.LevelWorld, VoidHost.Instance, out _);
    }

    /// <summary>What punt_void asks of the engine: the second game's pointer, scroll and music director.</summary>
    private sealed class VoidHost : IUWVoidHost
    {
        public static readonly VoidHost Instance = new VoidHost();

        public void DropCursorThing()
        {
            if (UWWorldViewUw2.Current != null)
                UWWorldViewUw2.Current.DropCursorItem();
        }

        public void Say(string psLine)
        {
            UWGameScreenUw2.Say(psLine);
        }

        public IUWMusicDirector Music => UWAudioService.MusicUw2;
    }

    /// <summary>The second game's surface for the view's black: a canvas of its own over the view window - the whole screen in
    /// the modern scheme, whose view it is, the frame's hole in the classic one -, placed on the view each frame it shows.</summary>
    private sealed class ViewSurface : UWViewBlack.IUWViewBlackSurface
    {
        private readonly UWSleepUw2 mOOwner;

        public ViewSurface(UWSleepUw2 pOOwner)
        {
            mOOwner = pOOwner;
        }

        public bool CanShow => mOOwner != null;

        public void Show(Color pOColour)
        {
            if (mOOwner.mOBlack == null)
                mOOwner.fBuildBlack();

            Camera lOCamera = UWGameScreenUw2.Current != null ? UWGameScreenUw2.Current.ViewCamera : null;
            Rect lOView = lOCamera != null ? lOCamera.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
            RectTransform lOImage = (RectTransform)mOOwner.mOBlackImage.transform;

            lOImage.anchorMin = Vector2.zero;
            lOImage.anchorMax = Vector2.zero;
            lOImage.pivot = Vector2.zero;
            lOImage.anchoredPosition = lOView.position;
            lOImage.sizeDelta = lOView.size;
            mOOwner.mOBlackImage.color = pOColour;
            mOOwner.mOBlack.SetActive(true);
        }

        public void Hide()
        {
            if (mOOwner.mOBlack != null)
                mOOwner.mOBlack.SetActive(false);
        }

        public Color32? PaletteColour(int piIndex)
        {
            DataImport lOData = UWScene.LevelLoader != null ? UWScene.LevelLoader.UWDataImporter : null;

            if (lOData == null || lOData.Palettes == null)
                return null;

            UWDataImport.UWData.UWColor32 lOColour = lOData.Palettes.GetPalette(0).GetUWColor(piIndex);

            return new Color32(lOColour.R, lOColour.G, lOColour.B, 255);
        }
    }

    private void fBuildBlack()
    {
        mOBlack = new GameObject("Night", typeof(Canvas));

        Canvas lOCanvas = mOBlack.GetComponent<Canvas>();

        lOCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        lOCanvas.sortingOrder = UWUiSorting.NightUw2;
        mOBlack.transform.SetParent(transform, false);

        GameObject lOImage = new GameObject("Black", typeof(RawImage));

        lOImage.transform.SetParent(mOBlack.transform, false);
        mOBlackImage = lOImage.GetComponent<RawImage>();
        mOBlackImage.raycastTarget = false;
    }


    /// <summary>The scroll's presentation of the second game for a cast as well.</summary>
    public IUWPresentation ScrollPresentation(UWWorld pOWorld)
    {
        return new NightPresentation(this, pOWorld.Presentation, pOWorld.Data);
    }

    /// <summary>
    /// The second game's scroll for a world's lines, wherever a host is made: the world's own presentation writes to the
    /// first game's Interaction, idle in the second (duplication audit G24, 2026-11-26: the tym rune's "You feel your
    /// limbs stiffen." went there and was lost, so did the lines of a rune touched in the motion host and of a spell trap).
    /// </summary>
    public static IUWPresentation ScrollOf(UWWorld pOWorld)
    {
        return Current != null ? Current.ScrollPresentation(pOWorld) : pOWorld.Presentation;
    }

    /// <summary>The night's lines go to the second game's scroll by its own block, the black to the session's view; a
    /// cutscene to the world's presentation; the first game's night theme is dropped, the second's comes from fSleep. The rest is the world's.</summary>
    private sealed class NightPresentation : IUWPresentation
    {
        private readonly UWSleepUw2 mOOwner;

        private readonly IUWPresentation mOInner;

        private readonly DataImport mOData;

        public NightPresentation(UWSleepUw2 pOOwner, IUWPresentation pOInner, DataImport pOData)
        {
            mOOwner = pOOwner;
            mOInner = pOInner;
            mOData = pOData;
        }

        public bool ShowsMessages => true;

        public void AddMessage(string psMessage)
        {
            UWGameScreenUw2.Say(psMessage);
        }

        public void AddGeneralMessage(int piIndex)
        {
            UWGameScreenUw2.Say(UWText.General(mOData, piIndex));
        }

        public string GetGeneralMessage(int piIndex)
        {
            return UWText.General(mOData, piIndex);
        }

        public void PlaySoundAtPlayer(int piEffect, int piVolume = 0)
        {
            mOInner.PlaySoundAtPlayer(piEffect, piVolume);
        }

        public void ShowEffect(int piEffectObjectId, UWSpot pOAt, float pfSeconds, int piStartFrame = 0)
        {
            mOInner.ShowEffect(piEffectObjectId, pOAt, pfSeconds, piStartFrame);
        }

        public void ShakeScreen(int piDuration)
        {
            mOInner.ShakeScreen(piDuration);
        }

        public void FlashWindow(int piPaletteColour, float pfSeconds)
        {
            UWGameSession.Current.Black.Flash(piPaletteColour, pfSeconds);
        }

        public void ShowNightBlack(float pfSeconds)
        {
            UWGameSession.Current.Black.Night(pfSeconds);
        }

        /// <summary>
        /// A cutscene goes to the world's presentation (per user 2026-11-18: the Guardian's speech on level 26, a spell
        /// trap of class 14 behind an enter trigger, logged "NOT BUILT" while the original plays it). Every trap host of
        /// the second game takes this presentation while the sleep component is there, which is the whole session, so the
        /// "no cutscene yet" of before phase 5 part D swallowed them all.
        /// </summary>
        public bool PlayCutscene(int piCutscene)
        {
            return mOInner.PlayCutscene(piCutscene);
        }

        public void ChangeMusicTheme(int piTheme)
        {
        }
    }
}

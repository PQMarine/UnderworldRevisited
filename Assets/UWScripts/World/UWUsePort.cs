using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF A USE AND A LOOK, what both games share of it: what each game's front end gives the
    /// session's use (UWSessionUse) - what a use opens (the use-on mode, a picture's look,
    /// the incense's vision) or still reaches in the scene (the door's key and lock, the container's dump). The
    /// dispatch is the core's for both games; the picture picks the target and hands it to the session.
    ///
    /// THE USE-ON MODE'S PRESENTATION (UWPlayerUseOn) belongs to the port and asks it for the game's pointer, its bag windows
    /// and the thing under a point.
    /// </summary>
    public abstract class UWUsePort : IUWUsePort
    {
        protected UWUsePort(UWGameSession session, UWSceneObjects scene)
        {
            Session = session;
            Scene = scene;
            UseOn = new UWPlayerUseOn(session, scene, this);
            Look = new UWLookService(session, scene, this);
        }

        /// <summary>A game's use port, its session's.</summary>
        public static UWUsePort Of(UWGameSession session) => (UWUsePort)session.Ports.Use;

        /// <summary>The session this port is registered with.</summary>
        protected UWGameSession Session { get; }

        /// <summary>The scene's objects, those of the scene that is loaded.</summary>
        protected UWSceneObjects Scene { get; }

        /// <summary>This session's use-on mode.</summary>
        public UWPlayerUseOn UseOn { get; }

        /// <summary>This session's look texts.</summary>
        public UWLookService Look { get; }

        public void PlaySoundAt(int effect, UWObject obj)
        {
            UWEntityInfo entity = EntityOf(obj);

            if (entity != null)
                Scene.Audio.PlayEffectAt(effect, entity.transform.position);
            else
                Scene.Audio.PlayEffect(effect);
        }

        public bool KeyUsedAutomatically => Scene.WorldInput.Use.KeyUsedAutomatically;

        public abstract void BeginUseOn(UWObject tool);

        public abstract void RectLook(UWObject picture);

        /// <summary>The scheme's way to pick up (UWUiSchemePolicy), both games.</summary>
        public bool PicksUpIntoBags => Scene.UiScheme.Policy.PickupGoesToBags;

        // ------------------------------------------------- The carried use

        public abstract void OpenContainer(UWObject bag);

        public abstract void OpenRuneBag(UWObject runeBag);

        public abstract void BeginUseOnCarried(UWObject tool);

        public abstract void OpenMap();

        public abstract bool ReadBook(UWObject book);

        public abstract void ShowReading(UWObject book, UWReadRulesUw2.Reading read);

        /// <summary>Used from the modern scheme the piece leaves from wherever it lies, else from the classic click's source
        /// slot.</summary>
        public UWUsedFrom UsedFrom => UseOn.IsFromAnywhere ? UWUsedFrom.Pack : UWUsedFrom.ClickedSlot;

        public abstract void UseUpClicked(UWObject item);

        public abstract bool UseTool(UWObject tool);

        // ------------------------------------------------- Look

        /// <summary>The pictures a look shows in the view window (a window's, a gravestone's, a scroll's); null in a game or a
        /// scene that shows none.</summary>
        public abstract UWHudPictures LookPictures { get; }

        public void SayLook(UWObject obj)
        {
            UWEntityInfo entity = EntityOf(obj);

            if (entity != null)
                Look.SayLook(entity);
        }

        /// <summary>A carried thing is described as an item, one in the world by its picture there.</summary>
        public void SayPlainLook(UWObject obj, bool carried)
        {
            UWEntityInfo entity = carried ? null : EntityOf(obj);

            if (entity != null)
                Look.SayPlainLook(entity);
            else
                Look.AddItemLookMessages(obj);
        }

        public abstract void SayCarriedLook(UWObject obj);

        // ------------------------------------------------- Use-on

        /// <summary>The wait ended in the core: the classic pointer lets go (UWPlayerUseOn.OnEnded).</summary>
        public void UseOnEnded()
        {
            UseOn.OnEnded();
        }

        /// <summary>The thing's picture in the level, null without one.</summary>
        protected UWEntityInfo EntityOf(UWObject obj)
        {
            return Scene.PictureOf(obj);
        }

        // ------------------------------------------------- What the use-on mode's presentation asks

        /// <summary>The modern scheme's bag windows, which show the waiting thing and take its click there; null where the
        /// game's own pointer does (the classic scheme).</summary>
        public abstract UWModernBags BagsForUse { get; }

        /// <summary>The classic scheme's take: the thing from the world onto the pointer, a stack asked for its count. False when
        /// the game's pointer cannot take one now.</summary>
        public abstract bool TakeOntoPointer(UWEntityInfo thing);

        /// <summary>The classic pointer becomes the thing (UseThing's force_mouse_cursor(item)).</summary>
        public abstract void HoldOnPointer(UWObject item);

        public abstract void ReleasePointer();

        /// <summary>
        /// The thing under the point, null for a surface too - a wall shows no message at all in use mode, unlike the normal
        /// look. The same aim as the pointer's own (UWClassicWorldGesture), the frontmost thing by what is drawn - a model's
        /// shape, a sprite's pixels -, past spell effects and pure logic volumes (UWWorldPicker), so a blood stain beside a
        /// boulder does not get the rock hammer. THE RAY REACHES AS FAR AS LOOKING: whether the thing can be used from here is
        /// decided afterwards on the tile grid (UWReachMeasure.ForUse), which is also what lets the refusal be spoken at all.
        /// </summary>
        public UWEntityInfo TargetAt(Vector2 screenPoint) => Scene.Sight.MeasureAt(screenPoint).Frontmost;

        /// <summary>The same through the crosshair.</summary>
        public UWEntityInfo TargetAtCrosshair() => UWWorldPicker.Measure(Scene.Sight.CrosshairRay).Frontmost;
    }
}

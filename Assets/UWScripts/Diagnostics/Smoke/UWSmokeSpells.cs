using System;
using System.Collections;
using System.Collections.Generic;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// SPELLS: a cast, the ways a cast is asked for, the aim of a missile spell, Roaming Sight; and the flasks with the view's shake.
    /// </summary>
    internal sealed class UWSmokeSpells : UWSmokeStep
    {
        public UWSmokeSpells(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// ROAMING SIGHT BY ITS SPELL: the effect into the active spells as a cast puts it, the view must leave within a
        /// second (the first game at once, the second at its next frame's ticks); the effect ended, the view must come back.
        /// The start without a spell (a cast with every slot taken) is not driven here: only Escape or a level change ends it.
        /// </summary>
        internal IEnumerator RoamingSight()
        {
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;

            if (vitals == null || Scene.IsRoaming)
            {
                Fail("roaming sight", vitals == null ? "no vitals" : "a view roams already");
                yield break;
            }

            Scene.Holds.ReleaseAll();

            if (!vitals.Spells.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, 3))
            {
                Skip("roaming sight", "no free slot for the effect");
                yield break;
            }

            float until = Time.realtimeSinceStartup + 1f;

            while (!Scene.IsRoaming && Time.realtimeSinceStartup < until)
                yield return null;

            bool left = Scene.IsRoaming;

            // THE VIEW TRAVELS, THE BODY STAYS: half a second of scripted forward travel (UWInputScript.RoamingForward, added
            // to the keys' in both schemes) moves the view.
            if (left)
                yield return RoamingSightMoves();

            vitals.Spells.EndSpellEffect(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor);
            until = Time.realtimeSinceStartup + 1f;

            while (Scene.IsRoaming && Time.realtimeSinceStartup < until)
                yield return null;

            bool back = !Scene.IsRoaming;

            if (left && back && !vitals.Spells.HasRoamingSight)
                Ok("roaming sight", "the view left with the effect and came back when it ended");
            else
                Fail("roaming sight", "left " + left + ", back " + back + ", effect still on " + vitals.Spells.HasRoamingSight);
        }

        private IEnumerator RoamingSightMoves()
        {
            UWRoamingSight sight = UnityEngine.Object.FindAnyObjectByType<UWRoamingSight>();
            GameObject body = Scene.Player;

            if (sight == null || body == null || !sight.TryGetViewPosition(out Vector3 viewBefore))
            {
                Fail("roaming sight moves", "no roaming view to move");
                yield break;
            }

            Vector3 bodyBefore = body.transform.position;

            Scene.Input.Script.RoamingForward = 1f;

            try
            {
                yield return Stay(0.5f, "the view's walk");
            }
            finally
            {
                Scene.Input.Script.RoamingForward = 0f;
            }

            sight.TryGetViewPosition(out Vector3 viewAfter);

            float view = Vector3.Distance(viewBefore, viewAfter);
            float bodyDistance = Vector3.Distance(bodyBefore, body.transform.position);
            string text = "the view travelled " + view.ToString("0.00") + ", the body " + bodyDistance.ToString("0.000");

            if (view > 0.1f && bodyDistance < 0.01f)
                Ok("roaming sight moves", text);
            else
                Fail("roaming sight moves", text);
        }

        /// <summary>
        /// THE FLASKS AND THE SHAKE AFTER A BLOW (through the player host): a creature's blow through the damage pipeline must
        /// shake the view and bring the health flask down to the vitals' level (UWFlasks.GetLevel) within three seconds of its
        /// steps; the hit points set back, the flask must climb back. The first game's flask view, the second game's gauge
        /// (which reads the record the host writes).
        /// </summary>
        internal IEnumerator FlasksAndShake()
        {
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;

            if (vitals == null || vitals.CurrentHP < 12)
            {
                Skip("flasks and shake", "no vitals or too few hit points");
                yield break;
            }

            Scene.Holds.ReleaseAll();

            int before = vitals.CurrentHP;
            UWDamageOutcome outcome = Scene.Session.DamagePipeline.Apply(vitals, Scene.Session.DamagePipeline.CreatureBlow(Math.Min(before - 2, 24), 0, false));
            UWScreenShake shake = UWScreenShake.Ensure(Scene);
            bool shook = false;

            for (int frame = 0; frame < 10 && !shook; frame++)
            {
                yield return null;
                shook = shake != null && shake.IsShaking;
            }

            int hurt = vitals.CurrentHP;
            bool down = false;

            yield return FlaskReaches(vitals, hurt, reached => down = reached);

            int shownDown = ShownHealthLevel();

            vitals.ApplyConversationValues(vitals.Needs.Hunger, before, vitals.CurrentMana, vitals.Poison);

            bool up = false;

            yield return FlaskReaches(vitals, before, reached => up = reached);

            string text = "a blow of " + outcome.Requested + " (" + outcome.Applied + " after the armour, shake level " + outcome.ShakeLevel
                + "): hit points " + before + " -> " + hurt + " of " + vitals.MaxHP + ", the flask showed " + shownDown + " (wanted "
                + UWFlasks.GetLevel(hurt, vitals.MaxHP) + "), back up to " + ShownHealthLevel() + " (wanted "
                + UWFlasks.GetLevel(before, vitals.MaxHP) + "), the view shook " + shook;

            if (outcome.Applied <= 0)
                Skip("flasks and shake", text + "; the armour took the whole blow");
            else if (down && up && (shook || outcome.ShakeLevel <= 0))
                Ok("flasks and shake", text);
            else
                Fail("flasks and shake", text);
        }

        /// <summary>Waits up to three seconds for the health flask to show the level of hitPoints.</summary>
        private IEnumerator FlaskReaches(UWPlayerVitals vitals, int hitPoints, Action<bool> reached)
        {
            int wanted = UWFlasks.GetLevel(hitPoints, vitals.MaxHP);
            float until = Time.realtimeSinceStartup + 3f;

            while (ShownHealthLevel() != wanted && Time.realtimeSinceStartup < until)
                yield return null;

            reached(ShownHealthLevel() == wanted);
        }

        /// <summary>The health level the flask shows: the first game's flask view, the second game's gauge.</summary>
        private int ShownHealthLevel()
        {
            if (IsUw2)
                return Scene.Session.PlayerState.Flasks.ShownHealthLevel;

            return Scene.Character != null ? Scene.Character.Flasks.ShownHealthLevel : -1;
        }

        /// <summary>With -smoke-shots the mark in both picture modes; the player's mode after it, the graphics file
        /// left alone.</summary>
        private IEnumerator WardRuneShots()
        {
            if (string.IsNullOrEmpty(Run.ShotsFolder))
                yield break;

            UWGraphicsDetail.ModeEnum mode = Scene.Graphics.Mode;
            UWRunScript script = Scene.Program.Script;
            bool ignored = script.IgnoresGraphicsFile;

            script.IgnoresGraphicsFile = true;

            foreach (UWGraphicsDetail.ModeEnum shown in new[] { UWGraphicsDetail.ModeEnum.Palette, UWGraphicsDetail.ModeEnum.Remastered })
            {
                Scene.Graphics.SetMode(shown);
                yield return Stay(0.5f, "the picture mode");
                yield return Shot("ward-rune-" + shown.ToString().ToLowerInvariant());
            }

            Scene.Graphics.SetMode(mode);
            script.IgnoresGraphicsFile = ignored;
        }

        /// <summary>
        /// A LAID RUNE OF WARDING IS MARKED (UWWardRuneMarks) in the modern scheme: laid on the square before the player as the
        /// spell lays it, it must bring one mark that shows; the player's switch off, the mark must hide, and on again show; the
        /// rune out of its square's list, as the clean-up takes it, the mark must go.
        /// </summary>
        internal IEnumerator WardRune()
        {
            UWWardRuneMarks marks = Scene.LevelPicture.WardRunes;
            Vector3 ahead = Scene.PlayerEye.position + (Vector3.ProjectOnPlane(Scene.PlayerEye.forward, Vector3.up).normalized * (1.6f * UWWorldScale.TileSize));
            UWTilePos at = TileOf(ahead);
            UWTile tile = Scene.Level.GetTile(at.X, at.Y);

            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
            {
                at = PlayerTile();
                tile = Scene.Level.GetTile(at.X, at.Y);
            }

            bool switchedOn = Scene.Settings.ShowWardRunes;
            int before = marks.Count;

            Scene.Settings.ShowWardRunes = true;

            if (!Scene.Session.World.OwnWorld.Objects.SpawnWardRune(at.X, at.Y))
            {
                Scene.Settings.ShowWardRunes = switchedOn;
                Skip("ward rune", "no free slot for the rune");
                yield break;
            }

            yield return Frames();

            bool shown = marks.Count == before + 1 && marks.IsShown;

            yield return WardRuneShots();

            Scene.Settings.ShowWardRunes = false;
            yield return Frames();

            bool hidden = !marks.IsShown;

            Scene.Settings.ShowWardRunes = true;
            yield return Frames();

            bool again = marks.IsShown;

            // The rune lies at the head of the list, its trigger behind it. Out without an event, then both out for good.
            UWObject rune = tile.ObjectsInTile[0];
            UWObject trigger = tile.ObjectsInTile[1];

            tile.ObjectsInTile.RemoveAt(0);
            yield return Frames();

            bool gone = marks.Count == before;

            tile.ObjectsInTile.Insert(0, rune);
            Scene.Session.World.OwnWorld.Objects.Remove(rune);
            Scene.Session.World.OwnWorld.Objects.Remove(trigger);

            Scene.Settings.ShowWardRunes = switchedOn;

            string text = "on " + at.X + "/" + at.Y + ": shown " + shown + ", hidden by the switch " + hidden + ", shown again " + again
                + ", gone with the rune " + gone;

            if (shown && hidden && again && gone)
                Ok("ward rune", text);
            else
                Fail("ward rune", text);
        }

        /// <summary>Nothing flies any more: the next step must not meet this one's missile.</summary>
        private IEnumerator Landed()
        {
            yield return Until("nothing in flight", () => Scene.Session.World.Motion == null || Scene.Session.World.Motion.Mobile.FlightCount == 0);
        }

        internal IEnumerator Cast()
        {
            // The first game's step always fired a missile at once; the second game's let it wait.
            bool cast = Scene.Session.Casting.CastFromObject(0, !IsUw2);

            yield return Landed();

            if (cast)
                Ok("cast", "the spell list's first spell");
            else
                Fail("cast", "the spell list's first spell was refused");
        }

        /// <summary>
        /// THE PLAYER'S WAYS TO CAST: a heal by its classes (the fountain's, the spell trap's and an item's class spell) and a
        /// heal by its number in the spell list on the player (an item's rune spell; the second game's inanimate_spell with a
        /// major of -1), each on a wounded player through its own entry; each must heal and leave the mana alone (no rune cast
        /// pays). The vitality is set back afterwards. The runes are not cast here: their skill check is a die.
        /// </summary>
        internal IEnumerator CastWays()
        {
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;
            int byNumber = -1;

            for (int at = 0; at < Scene.Session.RunicMagic.AllSpells.Count && byNumber < 0; at++)
            {
                UWRunicMagic.Spell spell = Scene.Session.RunicMagic.AllSpells[at];

                if (spell.MajorClass == SmokeHealClass && spell.MinorClass > 0 && spell.MinorClass < SmokeFullHealMinor)
                    byNumber = at;
            }

            if (vitals == null || vitals.MaxHP < 4 || byNumber < 0)
            {
                Fail("cast ways", "no vitals, too few hit points or no heal in the spell list");
                yield break;
            }

            int hp = vitals.CurrentHP;
            int mana = vitals.CurrentMana;
            List<string> problems = new List<string>();

            // By class.
            SmokeWound(vitals);
            int before = vitals.CurrentHP;
            bool byClass = Scene.Session.Casting.CastByClass(SmokeHealClass, SmokeHealMinor);

            bool healedClass = vitals.CurrentHP > before;

            yield return Frames();

            if (!byClass)
                problems.Add("the heal by class was refused");
            else if (!healedClass)
                problems.Add("the heal by class did not heal");

            // By number, on the player.
            SmokeWound(vitals);
            before = vitals.CurrentHP;
            bool castByNumber = Scene.Session.Casting.CastOnPlayer(-1, byNumber);

            bool healedNumber = vitals.CurrentHP > before;

            yield return Frames();

            if (!castByNumber)
                problems.Add("the heal by number was refused");
            else if (!healedNumber)
                problems.Add("the heal by number did not heal");

            if (vitals.CurrentMana != mana)
                problems.Add("the mana moved by " + (vitals.CurrentMana - mana));

            vitals.ApplyConversationValues(vitals.Needs.Hunger, hp, vitals.CurrentMana, vitals.Poison);

            string said = "a heal by class (" + SmokeHealClass + ", " + SmokeHealMinor + ") and spell " + byNumber
                + " by number on the player healed, the mana left alone";

            if (problems.Count == 0)
                Ok("cast ways", said);
            else
                Fail("cast ways", string.Join("; ", problems));
        }

        /// <summary>The heal spells' class (SPELLC_HEAL) and a small heal's minor (two dice); 15 heals fully.</summary>
        private const int SmokeHealClass = 4;

        private const int SmokeHealMinor = 2;

        private const int SmokeFullHealMinor = 15;

        /// <summary>The player down to a quarter of the hit points, so a heal shows.</summary>
        private static void SmokeWound(UWPlayerVitals vitals)
        {
            vitals.ApplyConversationValues(vitals.Needs.Hunger, Math.Max(1, vitals.MaxHP / 4), vitals.CurrentMana, vitals.Poison);
        }

        /// <summary>
        /// A SPELL WAITING IN THE HAND: the game's first missile (the magic variant's projectile of minor 1) begins to wait
        /// with a mana cost of 1 - waiting, the mana is not paid; released, the missile flies and the mana is paid, or there is
        /// no room in front and nothing is paid (release_missile in both games). The body is turned through the eight eighths
        /// until one release finds room (the walk may end facing a wall), then back. The modern scheme with the look locked
        /// sends the missile off at once, as the original's aim has no pointer then. Then a target spell (the
        /// first game's class 11, the second game's class 7 with its mana held) waits and Escape lets it go, the second game's
        /// mana unpaid. Through the player as the rules' caster (UWPlayerCaster) and the game's port.
        /// </summary>
        internal IEnumerator SpellAim()
        {
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;
            UWDataImport.DataImport data = Scene.Data;
            UWPendingSpell spell = UWPendingSpell.Of(Scene.Session);
            UWPlayerCaster caster = Scene.Session.Casting.Caster;

            if (vitals == null || data == null || data.GameData.ObjectProperties == null || caster == null)
            {
                Fail("spell aim", "no vitals, data or caster");
                yield break;
            }

            if (vitals.CurrentMana < 2)
                vitals.SetMana(Math.Max(vitals.MaxMana, 2), Math.Max(vitals.MaxMana, 2));

            int projectile = Scene.Session.Game.Magic.GetProjectileId(1);
            int damage = data.GameData.ObjectProperties.GetRangedDamage(projectile);
            int speed = data.GameData.ObjectProperties.GetRangedSpeed(projectile);
            List<string> problems = new List<string>();
            string waited = "did not wait";
            UWPlayerMovement movement = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;
            int headingBefore = movement != null && movement.Motion != null ? movement.Motion.CameraYaw : 0;
            int noRoom = 0;
            int paid = 0;

            // The second game's classic missile aims by the pointer in player_settr's window: the middle of it, straight
            // ahead, whatever the desktop's mouse does while the run goes minimized (a mouse standing high would send the
            // missile into the low ceiling of the walk's end).
            if (IsUw2 && Uw2.Screen != null)
                Scene.Input.Script.PointerAt = ScreenOfMissileWindow(Uw2.Screen.Viewport.Camera, UWClassicLayoutUw2.MissileAim.CentreX,
                    UWClassicLayoutUw2.MissileAim.CentreY);

            for (int eighth = 0; eighth < 8 && paid == 0; eighth++)
            {
                if (movement != null && movement.Motion != null)
                    movement.SetHeading(headingBefore + (eighth << 13));

                int manaBefore = vitals.CurrentMana;

                // As the rule begins it: the modern scheme's aim follows at once (UWPendingSpell.Begin).
                bool flies = Scene.UiScheme.Policy.ProjectileFliesWhenPointerLocked
                    && ((UWCastPort)Scene.Session.Ports.Cast).AimIsLocked;

                caster.BeginProjectileSpell(projectile, damage, speed, 1);

                if (spell.IsProjectileWaiting)
                {
                    waited = "waited with its mana unpaid";

                    if (vitals.CurrentMana != manaBefore)
                        problems.Add("the waiting missile paid its mana already");

                    spell.Fire();
                }
                else if (flies)
                    waited = "flew at once (modern, the look locked)";
                else
                    problems.Add("the missile did not wait for its aim");

                if (spell.IsTargeting)
                    problems.Add("the missile still waits after its release");

                paid = manaBefore - vitals.CurrentMana;

                if (paid == 0)
                    noRoom++;
                else if (paid != 1)
                    problems.Add("the release paid " + paid + " mana for a cost of 1");

                if (problems.Count > 0)
                    break;
            }

            Scene.Input.Script.PointerAt = null;

            if (movement != null && movement.Motion != null)
                movement.SetHeading(headingBefore);

            string released = (paid == 1 ? "flew with 1 mana paid" : "found no room in eight eighths") + " after " + noRoom
                + " eighth(s) without room, nothing paid there";

            if (paid != 1 && problems.Count == 0)
                problems.Add("no eighth had room for the missile");

            yield return Landed();

            // The target spell: begins, waits, Escape lets it go.
            int manaTarget = vitals.CurrentMana;

            if (IsUw2)
                caster.BeginTargetSpell(UWSpellCasting.TargetMajorClass, 0, 1);
            else
                caster.BeginTargetSpell(UWMiscSpellRules.MajorClass, 0);

            bool targetWaits = spell.IsTargetSpellPending;

            if (!targetWaits)
                problems.Add("the target spell did not wait");

            spell.Cancel();

            if (spell.IsTargeting)
                problems.Add("the target spell still waits after Escape");

            if (vitals.CurrentMana != manaTarget)
                problems.Add("the target spell let go paid " + (manaTarget - vitals.CurrentMana) + " mana");

            string said = "missile 0x" + projectile.ToString("X") + " " + waited + ", " + released + "; a target spell ("
                + (IsUw2 ? "class 7, mana held" : "class 11") + ") " + (targetWaits ? "waited" : "did not wait") + ", Escape let it go";

            if (problems.Count == 0)
                Ok("spell aim", said);
            else
                Fail("spell aim", said + "; " + string.Join("; ", problems));
        }

        /// <summary>The screen point of a point in player_settr's window, the middle of its pixel (the
        /// inverse of UWViewportCameraUw2.PointerInMissileWindow).</summary>
        private static Vector2 ScreenOfMissileWindow(Camera camera, int x, int y)
        {
            if (camera == null)
                return Vector2.zero;

            Rect rect = camera.pixelRect;
            float across = (x + 0.5f) / UWClassicLayoutUw2.Frame.ViewWindowWidth;
            float height = (y - UWClassicLayoutUw2.MissileAim.RowsUnderView + 0.5f) / UWClassicLayoutUw2.Frame.ViewWindowHeight;

            return new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, across), Mathf.Lerp(rect.yMin, rect.yMax, height));
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE FIGHT: the player's blow until the creature is dead, what the combat log says of it, the gargoyle's eyes, who defends
    /// himself, and a creature made.
    /// </summary>
    internal sealed class UWSmokeFight : UWSmokeStep
    {
        public UWSmokeFight(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// THE PLAYER AS A BLOW'S DEFENDER IS THE SESSION'S: what a flight is handed for the player
        /// (UWSessionMotion.TryGetPlayerDefender, as a creature's blow gets it) is the session's player's one defender, its
        /// check value is Defence and half the skill of the weapon in hand from the session's vitals and status, its armour of
        /// every part the status's, and the game has given it the wear of a critical hit.
        /// </summary>
        internal void Defender()
        {
            UWSessionMotion missiles = Scene.Session.World.Motion;
            UWSessionPlayer state = Scene.Session.PlayerState;

            if (missiles == null || state.Vitals == null || state.Status == null)
            {
                Fail("defender", "no flights, no vitals or no status");
                return;
            }

            if (!missiles.TryGetPlayerDefender(out IUWAttackDefender defender, out int feet, out int height))
            {
                Fail("defender", "the flights find no player to defend");
                return;
            }

            int defence = UWPlayerCritterRow.GetDefence(state.Vitals.Skills.Defence, state.Vitals.Skills.GetSkill(state.Status.WeaponSkill));
            string armourText = "";
            bool armour = true;

            for (int part = 0; part < state.Status.Armour.Length; part++)
            {
                armourText += (part > 0 ? "/" : "") + defender.ArmourAt(part);
                armour &= defender.ArmourAt(part) == state.Status.Armour[part] && defender.ProtectionAt(part) == state.Status.Protection[part];
            }

            string text = "check value " + defender.Defence + " (Defence " + state.Vitals.Skills.Defence + ", the weapon's skill " + state.Status.WeaponSkill
                + "), armour " + armourText + ", feet at " + feet + ", " + height + " high";

            if (ReferenceEquals(defender, state.Defender) && defender.Defence == defence && armour && state.Defender.WearOnCriticalHit != null)
                Ok("defender", text);
            else
                Fail("defender", text + (ReferenceEquals(defender, state.Defender) ? "" : "; not the session's defender")
                    + (defender.Defence == defence ? "" : "; the check value should be " + defence) + (armour ? "" : "; not the status's armour")
                    + (state.Defender.WearOnCriticalHit != null ? "" : "; no wear given"));
        }

        /// <summary>
        /// THE GARGOYLE'S EYES ON THE CLASSIC FRAME: a hit reported as the player's blow reports it (UWHitFeedback.ShowEyes)
        /// opens them to their widest in the creature's condition, they hold it, and close to the rest picture.
        /// </summary>
        internal IEnumerator Eyes()
        {
            UWCritter target = NearestCreature(c => !c.IsDead);

            if (target == null)
            {
                Skip("eyes", "no living creature on this level");
                yield break;
            }

            UWControlScheme.SchemeEnum before = Scene.Scheme.Current;

            Scene.Scheme.Choose(UWControlScheme.SchemeEnum.Original);
            yield return Frames();

            UWHudEyes hud = HudEyes;
            UWGargoyleEyes eyes = Scene.Session.Eyes;

            ReportHit(target);
            yield return Until("the eyes wide open", () => eyes.Picture == WidestEyes(eyes), 4f);

            int widest = WidestEyes(eyes);
            int open = eyes.Picture;
            bool shown = hud.IsShown;

            yield return Shot("eyes");
            yield return Until("the eyes at rest again", () => eyes.Picture == UWGargoyleEyes.RestPicture, 10f);

            Scene.Scheme.Choose(before);
            yield return Frames();

            string text = "condition " + eyes.Group + ", picture " + open + " as the widest, " + eyes.Picture + " after the course";

            if (shown && open == widest && eyes.Picture == UWGargoyleEyes.RestPicture)
                Ok("eyes", text);
            else
                Fail("eyes", text + (shown ? "" : ", not shown on the frame") + "; the widest is " + widest);
        }

        private UWHudEyes HudEyes => IsUw2 ? Scene.Uw2.Screen.Hud.Eyes : Scene.GameUi.Classic.Eyes;

        /// <summary>The widest picture of the condition the eyes show.</summary>
        private static int WidestEyes(UWGargoyleEyes eyes)
        {
            return (eyes.Group * UWGargoyleEyes.PicturesPerCondition) + UWGargoyleEyes.PicturesPerCondition;
        }

        internal void ReportHit(UWCritter target)
        {
            UWAttackPort.Of(Scene.Session).Feedback.ShowEyes(target.GetComponentInParent<UWEntityInfo>(), target.GetComponent<UWDamageable>());
        }

        /// <summary>The eyes in the heading strip: lit and faded in, a further hit leaves them lit; then on Classic Wide's
        /// frame (the shot with it).</summary>
        internal IEnumerator EyesInStrip()
        {
            UWCritter target = NearestCreature(c => !c.IsDead);

            if (target == null)
            {
                Skip("eyes in the strip", "no living creature on this level");
                yield break;
            }

            UWGargoyleEyes eyes = Scene.Session.Eyes;

            ReportHit(target);
            yield return Until("the eyes lit in the strip", () => eyes.Alpha >= 1f);

            float before = eyes.Alpha;

            ReportHit(target);
            yield return null;
            yield return null;

            float after = eyes.Alpha;
            UWModernFoeEyes shown = Modern.Session.World.FoeEyes;

            yield return Shot("eyes-strip");

            string text = "alpha " + before + " before and " + after + " after a further hit, " + shown.Name;

            if (before >= 1f && after >= 1f && shown.IsLit && shown.Picture != null)
                Ok("eyes in the strip", text);
            else
                Fail("eyes in the strip", text + (shown.IsLit ? "" : ", not lit") + (shown.Picture != null ? "" : ", no picture"));
        }

        internal IEnumerator Fight()
        {
            UWCritter target = NearestCreature(c => !c.IsDead);

            if (target == null)
            {
                Skip("fight", "no living creature on this level");
                yield break;
            }

            UWPlayerVitals vitals = Scene.World != null ? Scene.Session.World.LevelWorld.Player.Vitals : null;
            int experienceBefore = vitals != null ? vitals.Skills.Experience : 0;
            string name = target.Npc != null ? "id 0x" + target.Npc.ID.ToString("X") : "?";

            UWCombatLog log = Scene.Session.CombatLog;
            int linesBefore = log.Count;
            int targetIndex = target.Actor != null ? target.Actor.Index : -1;

            for (int blow = 0; blow < 8 && !target.IsDead; blow++)
            {
                Scene.Session.World.LevelWorld.Blows.Damage(target.DamageTarget, UWBlow.PlayerBlow(60));

                yield return UpTo(0.3f, () => target.IsDead);
            }

            float until = Time.realtimeSinceStartup + 5f;

            while (!target.IsDead && Time.realtimeSinceStartup < until)
                yield return null;

            // The death animation runs, then the corpse and the belongings: until the creature has left the world (its view
            // gone from the core's list), at most 10 s - the time it took is reported.
            float diedAt = Time.realtimeSinceStartup;
            UWCreatureActor dying = target != null ? target.Actor : null;

            while (dying != null && Scene.Session.World.Actors.Contains(dying)
                && Time.realtimeSinceStartup - diedAt < 10f)
                yield return null;

            float goneAfter = Time.realtimeSinceStartup - diedAt;
            bool gone = dying == null || !Scene.Session.World.Actors.Contains(dying);

            yield return Frames();

            int experienceAfter = vitals != null ? vitals.Skills.Experience : 0;

            // A dying creature ends only on its own updates, and the distance cull freezes one more than ten tiles from the player
            // and the view (UWCritterRules.IsFarFromBoth, the original's rule): such a one stays dying, as in the original.
            UWNpc dyingNpc = dying != null ? dying.Npc : null;
            UWTilePos playerTile = Scene.PlayerMovement != null && Scene.PlayerMovement.UsesMotionCore
                ? new UWTilePos(Scene.PlayerMovement.Motion.TileX, Scene.PlayerMovement.Motion.TileY) : PlayerTile();
            int dx = dyingNpc != null ? dyingNpc.RecordTileX - playerTile.X : 0;
            int dy = dyingNpc != null ? dyingNpc.RecordTileY - playerTile.Y : 0;
            bool culled = dyingNpc != null && UWCritterRules.IsFarFromBoth(dx, dy, dx, dy, Scene.Session.Rules.Critter.Sense.FarTilesSquared);

            if (target.IsDead && !gone && culled)
                Ok("fight", name + " killed by the player's blows, experience " + experienceBefore + " -> " + experienceAfter
                    + ", stays dying " + dx + "/" + dy + " tiles away (beyond the distance cull, as in the original)");
            else if (target.IsDead && !gone)
                Fail("fight", name + " died but was still in the world 10 s later, " + dx + "/" + dy + " tiles from the player");
            else if (target.IsDead)
                Ok("fight", name + " killed by the player's blows, experience " + experienceBefore + " -> " + experienceAfter
                    + ", gone from the world " + goneAfter.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " s after its death");
            else
                Fail("fight", name + " did not die from eight blows of 60");

            CombatLogOfFight(log, linesBefore, targetIndex, target.IsDead);
        }

        /// <summary>THE COMBAT LOG TOOK THE FIGHT'S BLOWS: the player's lines on the creature since the
        /// fight began, with their damage, and the death in one of them when it died.</summary>
        private void CombatLogOfFight(UWCombatLog log, int linesBefore, int targetIndex, bool died)
        {
            int blows = 0;
            int damage = 0;
            bool death = false;

            for (int at = linesBefore; at < log.Count; at++)
            {
                UWCombatEntry entry = log.Entries[at];

                if (entry.Kind != UWCombatKind.PlayerBlow || entry.Target.Index != targetIndex)
                    continue;

                blows++;
                damage += System.Math.Max(0, entry.Damage);
                death |= entry.Death;
            }

            string text = blows + " line(s) of the player's blows on it, " + damage + " damage" + (death ? ", the death" : "")
                + "; " + (log.Count - linesBefore) + " line(s) in all";

            if (blows > 0 && damage > 0 && death == died)
                Ok("combat log", text);
            else
                Fail("combat log", text + (died ? "; it died" : "; it lived"));
        }

        /// <summary>
        /// A CREATURE PUT INTO THE WORLD JOINS AT ONCE: a copy of the nearest living creature, put as a creation trap puts its
        /// copy (UWObject.Clone, UWWorldPlacement.PutAtTemplate with put_at's range 4) on the nearest open tile within
        /// three of it with no body in it (a trap's template lies out of the way; the living one would fill every spot in
        /// reach), is in the core's actor list and among the motion world's bodies of its tile in the same frame. Taken out
        /// again, it leaves the list.
        /// </summary>
        internal IEnumerator Create()
        {
            UWSessionMotion host = Scene.Session.World.Motion;
            UWCritter template = NearestCreature(c => !c.IsDead && c.Npc != null);

            if (template == null || host == null || Scene.Level == null)
            {
                Skip("create", "no living creature on this level");
                yield break;
            }

            UWNpc npc = template.Npc;
            UWTilePos free = UWSpot.Nowhere.Tile;
            int floor = 0;
            List<UWMotionBody> inTile = new List<UWMotionBody>();

            for (int ring = 1; ring <= 3 && !free.IsOnMap; ring++)
            {
                for (int dy = -ring; dy <= ring && !free.IsOnMap; dy++)
                {
                    for (int dx = -ring; dx <= ring && !free.IsOnMap; dx++)
                    {
                        int x = npc.TileX + dx;
                        int y = npc.TileY + dy;

                        inTile.Clear();
                        host.Mobile.GetBodiesInTile(x, y, inTile);

                        if (inTile.Count == 0 && host.Mobile.TryGetTile(x, y, out int type, out int nibble, out int terrain)
                            && type == 1 && terrain == 0)
                        {
                            free = new UWTilePos(x, y);
                            floor = nibble << 3;
                        }
                    }
                }
            }

            if (!free.IsOnMap)
            {
                Skip("create", "no empty open tile within three of 0x" + npc.ID.ToString("X") + " on " + npc.TileX + "/" + npc.TileY);
                yield break;
            }

            UWObject copy = UWObject.Clone(npc, Scene.Level.Masterlist);

            if (copy == null)
            {
                Fail("create", "no copy of 0x" + npc.ID.ToString("X"));
                yield break;
            }

            copy.XPos = 4;
            copy.YPos = 4;
            copy.ZPos = floor;

            if (!Scene.Session.World.OwnWorld.Objects.PutAt(copy, free, 4))
            {
                Fail("create", "the copy of 0x" + npc.ID.ToString("X") + " found no spot on the empty tile " + free.X + "/" + free.Y);
                yield break;
            }

            UWLevelActors actors = Scene.Session.World.Actors;
            UWCreatureActor actor = actors.ActorOf(copy);
            List<UWMotionBody> bodies = new List<UWMotionBody>();

            host.Mobile.GetBodiesInTile(copy.TileX, copy.TileY, bodies);

            bool body = actor != null && bodies.Exists(b => b.IsCreature && b.Index == actor.Index);
            string where = "0x" + copy.ID.ToString("X") + " on " + copy.TileX + "/" + copy.TileY;

            Scene.Session.World.OwnWorld.Objects.Remove(copy);

            yield return null;
            yield return null;

            bool left = actor == null || !actors.Contains(actor);

            if (actor == null)
                Fail("create", where + " was placed but is not in the core's actor list in the same frame");
            else if (!body)
                Fail("create", where + " is in the actor list but not among the bodies of its tile");
            else if (!left)
                Fail("create", where + " was taken out again but is still in the actor list");
            else
                Ok("create", where + " joined the actors and the tile's bodies in the same frame, left them when taken out");
        }
    }
}

using System;
using System.Collections.Generic;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE PICK: rays through single pixels of the nearest creature's frame. Every drawn pixel must give the creature, beside its
    /// body's box too, and no empty one.
    /// </summary>
    internal sealed class UWSmokePick : UWSmokeStep
    {
        public UWSmokePick(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>How many of the nearest creatures the pick step tries until one's picture reaches beside its body.</summary>
        private const int PickCandidates = 8;

        /// <summary>The most pixels across and up that the pick step aims at in one frame.</summary>
        private const int PickSamplesPerAxis = 24;

        /// <summary>
        /// THE POINTER PICKS A CREATURE BY ITS PICTURE (UWWorldPicker): the camera turned level towards one of the nearest
        /// living creatures, rays from the eye through single pixels of its current frame as drawn. Every opaque pixel must
        /// give the creature among the measurement's hits - also where the ray passes beside its body's box, which is the
        /// rule's point - and no transparent pixel may. The pixels are read here from the frame itself, not through the
        /// picker. Nothing moves: the camera's rotation is put back in the same frame.
        /// </summary>
        internal void Pick()
        {
            Camera camera = Camera.main;

            if (camera == null)
            {
                Fail("pick", "no camera");
                return;
            }

            List<UWCritter> near = new List<UWCritter>();

            foreach (UWCritter critter in Scene.World.Critters)
            {
                if (critter != null && !critter.IsDead)
                    near.Add(critter);
            }

            if (near.Count == 0)
            {
                Skip("pick", "no living creature on this level");
                return;
            }

            Vector3 eye = camera.transform.position;

            near.Sort((a, b) => Vector3.Distance(eye, a.BodyPosition).CompareTo(Vector3.Distance(eye, b.BodyPosition)));

            Quaternion before = camera.transform.rotation;
            string last = "none of the nearest " + Mathf.Min(PickCandidates, near.Count) + " shows a picture";

            try
            {
                for (int at = 0; at < near.Count && at < PickCandidates; at++)
                {
                    UWCritterAnimator picture = near[at].GetComponent<UWCritterAnimator>();

                    if (picture == null || !picture.IsShown || picture.Body == null || !picture.Body.Met || picture.Entity == null)
                        continue;

                    Vector3 towards = picture.transform.position - eye;

                    towards.y = 0f;

                    if (towards.sqrMagnitude < 1f)
                        continue;

                    camera.transform.rotation = Quaternion.LookRotation(towards);

                    string name = picture.Entity.ObjectData != null ? "id 0x" + picture.Entity.ObjectData.ID.ToString("X") : "?";

                    if (!PickPixels(camera, picture, out int drawn, out int drawnMissed, out int beside, out int empty,
                            out int emptyPicked))
                    {
                        last = name + ": its frame could not be read";
                        continue;
                    }

                    if (drawnMissed > 0 || emptyPicked > 0)
                    {
                        Fail("pick", name + ": " + drawnMissed + " of " + drawn + " drawn pixels not picked, " + emptyPicked + " of "
                            + empty + " empty pixels picked");
                        return;
                    }

                    last = name + ": " + drawn + " drawn pixels picked, but none of them beside its body's box";

                    if (beside > 0)
                    {
                        if (!PickShortcutsHold(out string shortcuts))
                        {
                            Fail("pick", shortcuts);
                            return;
                        }

                        Ok("pick", name + ": " + drawn + " drawn pixels all picked, " + beside + " of them beside its body's box; "
                            + empty + " empty pixels, none picked; " + shortcuts + "; " + PickCost());
                        return;
                    }
                }
            }
            finally
            {
                camera.transform.rotation = before;
            }

            Fail("pick", last);
        }

        /// <summary>Rays through a grid of the frame's pixels; false when the frame cannot be read.</summary>
        private static bool PickPixels(Camera camera, UWCritterAnimator picture, out int drawn, out int drawnMissed,
            out int beside, out int empty, out int emptyPicked)
        {
            drawn = 0;
            drawnMissed = 0;
            beside = 0;
            empty = 0;
            emptyPicked = 0;

            MeshFilter filter = picture.GetComponent<MeshFilter>();
            MeshRenderer renderer = picture.GetComponent<MeshRenderer>();
            Material material = renderer != null ? renderer.sharedMaterial : null;

            if (filter == null || filter.sharedMesh == null || material == null)
                return false;

            Texture2D texture = material.HasProperty(UWShaderIds.MainTex) ? material.mainTexture as Texture2D : null;

            if (texture == null && material.HasProperty(UWShaderIds.IndexTex))
                texture = material.GetTexture(UWShaderIds.IndexTex) as Texture2D;

            Vector3[] vertices = filter.sharedMesh.vertices;
            Vector2[] uvs = filter.sharedMesh.uv;

            if (texture == null || !texture.isReadable || vertices.Length < 4 || uvs.Length < 4)
                return false;

            // The frame's place in the atlas, in its pixels: 0 bottom left, 1 bottom right, 3 top left (UWCritterAnimator.BuildMesh).
            int left = Mathf.RoundToInt(uvs[0].x * texture.width);
            int right = Mathf.RoundToInt(uvs[1].x * texture.width);
            int bottom = Mathf.RoundToInt(uvs[0].y * texture.height);
            int top = Mathf.RoundToInt(uvs[3].y * texture.height);

            if (right <= left || top <= bottom)
                return false;

            float cutoff = material.HasProperty(UWShaderIds.Cutoff) ? material.GetFloat(UWShaderIds.Cutoff) : 0.5f;
            int stepX = Mathf.Max(1, (right - left) / PickSamplesPerAxis);
            int stepY = Mathf.Max(1, (top - bottom) / PickSamplesPerAxis);
            Vector3 eye = camera.transform.position;
            UWPickTarget target = picture.GetComponent<UWPickTarget>();

            for (int y = bottom; y < top; y += stepY)
            {
                for (int x = left; x < right; x += stepX)
                {
                    bool isDrawn = texture.GetPixel(x, y).a >= cutoff;

                    // The pixel's middle on the quad, and where the shader draws it.
                    float across = Mathf.Lerp(vertices[0].x, vertices[1].x, (x + 0.5f - left) / (right - left));
                    float up = Mathf.Lerp(vertices[0].y, vertices[3].y, (y + 0.5f - bottom) / (top - bottom));

                    if (!TryGetSpritePoint(picture.transform, across, up, out Vector3 world))
                        return false;

                    Ray ray = new Ray(eye, world - eye);
                    bool picked = false;

                    foreach (UWWorldPicker.Hit hit in UWWorldPicker.Measure(ray).Hits)
                    {
                        if (hit.Entity == picture.Entity)
                        {
                            picked = true;
                            break;
                        }
                    }

                    if (isDrawn)
                    {
                        drawn++;

                        if (!picked)
                            drawnMissed++;
                        else if (target != null && !UWPicker.MeetBody(target.Body, new UWVector3(ray.origin.x, ray.origin.y, ray.origin.z),
                            new UWVector3(ray.direction.x, ray.direction.y, ray.direction.z), UWWorldPicker.Range, out UWPickHit _))
                            beside++;
                    }
                    else
                    {
                        empty++;

                        if (picked)
                            emptyPicked++;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Where a point of a sprite's quad (in the quad's own units from its pivot) is drawn in the world - the other way
        /// round of the pixel test.
        /// </summary>
        private static bool TryGetSpritePoint(Transform sprite, float x, float y, out Vector3 world)
        {
            world = sprite != null ? sprite.position : Vector3.zero;

            if (sprite == null || !UWPicker.TryGetSpritePoint(UWWorldPicker.View(), UWWorldPicker.ToCore(sprite.position), x, y, out UWVector3 corePoint))
                return false;

            world = UWWorldPicker.ToEngine(corePoint);

            return true;
        }

        /// <summary>
        /// THE PICKER'S SHORT CUTS CHANGE NO ANSWER, IN THE RUNNING GAME (the first look by a body's ball and the squares along
        /// the ray, UWPicker.Shortcuts): a fan of rays from the eye all round and up and down, each measured with the short
        /// cuts and without - the same hits to the bit, the same two answers.
        /// </summary>
        private static bool PickShortcutsHold(out string text)
        {
            Camera camera = Camera.main;

            if (camera == null)
            {
                text = "no camera for the short cuts' comparison";
                return false;
            }

            Vector3 eye = camera.transform.position;
            int rays = 0;
            int hits = 0;

            // What a body keeps from an earlier frame (its pose, box and ball, set anew only when the object changed) is
            // what a full reading gives now.
            UWWorldPicker.Invalidate();
            UWWorldPicker.Measure(new Ray(eye, Vector3.down));

            int kept = 0;
            string stale = null;
            string shapeless = null;

            foreach (UWPickTarget target in UWPickTarget.Live)
            {
                if (target == null)
                    continue;

                kept++;

                if (!target.IsCurrent() && stale == null)
                    stale = target.name;

                if (!target.HasShape && shapeless == null)
                    shapeless = target.name;
            }

            if (stale != null)
            {
                text = "a pick body is not where its object stands: " + stale;
                return false;
            }

            if (shapeless != null)
            {
                text = "a pick body without a shape: " + shapeless;
                return false;
            }

            // THE ENGINE'S PHYSICS HAS NOTHING TO WORK ON: every shape is a pick body's own. A collider that comes back would be
            // met by nothing and read by nobody.
            Collider[] colliders = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (colliders.Length > 0)
            {
                text = colliders.Length + " engine colliders in the scene, the first on " + colliders[0].name;
                return false;
            }

            try
            {
                for (int yaw = 0; yaw < 360; yaw += 9)
                {
                    for (int pitch = -70; pitch <= 70; pitch += 14)
                    {
                        Ray ray = new Ray(eye, Quaternion.Euler(pitch + 0.37f, yaw + 0.61f, 0f) * Vector3.forward);

                        UWWorldPicker.Shortcuts = true;

                        UWWorldPicker.Measurement shortMeasure = UWWorldPicker.Measure(ray);

                        UWWorldPicker.Shortcuts = false;

                        UWWorldPicker.Measurement longMeasure = UWWorldPicker.Measure(ray);
                        bool same = shortMeasure.Hits.Count == longMeasure.Hits.Count && shortMeasure.HasFrontmost == longMeasure.HasFrontmost
                            && shortMeasure.Frontmost == longMeasure.Frontmost && shortMeasure.Pickable == longMeasure.Pickable;

                        for (int at = 0; same && at < shortMeasure.Hits.Count; at++)
                        {
                            UWWorldPicker.Hit a = shortMeasure.Hits[at];
                            UWWorldPicker.Hit b = longMeasure.Hits[at];

                            same = a.Body == b.Body && a.Kind == b.Kind && a.Distance == b.Distance && a.Raw.Triangle == b.Raw.Triangle
                                && a.Raw.Point == b.Raw.Point;
                        }

                        rays++;
                        hits += shortMeasure.Hits.Count;

                        if (!same)
                        {
                            text = "the picker's short cuts change an answer: from " + eye.ToString("F2") + " along " + ray.direction.ToString("F4")
                                + " " + shortMeasure.Hits.Count + " hits with them, " + longMeasure.Hits.Count + " without";
                            return false;
                        }
                    }
                }
            }
            finally
            {
                UWWorldPicker.Shortcuts = true;
            }

            text = kept + " bodies, each with its shape, stand where their objects stand, no engine collider in the scene; " + rays + " rays all round (" + hits
                + " hits) the same with the picker's short cuts and without";

            return true;
        }

        /// <summary>
        /// What the pointer's ray costs, for the report (the core's picker brings every body up to date once a frame and runs
        /// its own ray over them): the crosshair's ray with the state read anew, the quickest of five, and the same
        /// ray again within the frame.
        /// </summary>
        private static string PickCost()
        {
            Ray ray = UWWorldPicker.CrosshairRay();
            double anew = double.MaxValue;
            double again = double.MaxValue;

            for (int at = 0; at < 5; at++)
            {
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

                UWWorldPicker.Invalidate();
                UWWorldPicker.Measure(ray);
                anew = Math.Min(anew, watch.Elapsed.TotalMilliseconds);
                watch.Restart();
                UWWorldPicker.Measure(ray);
                again = Math.Min(again, watch.Elapsed.TotalMilliseconds);
            }

            return "a ray over " + UWWorldPicker.Bodies.Count + " bodies takes " + anew.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
                + " ms with their state read anew, " + again.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " ms again within the frame";
        }
    }
}

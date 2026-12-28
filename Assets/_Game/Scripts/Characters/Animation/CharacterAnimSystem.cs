using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// Animates every character in one place, after all movement of the frame: picks the distance level, updates near
    /// people every frame and medium ones at a lower rate, hides far ones (with a fade) and places the body (turned to its
    /// own yaw, or on its seat). Allocation free in steady state; measures its own time for the performance notes.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class CharacterAnimSystem : MonoBehaviour
    {
        private sealed class Entry
        {
            public IAnimSource source;
            public CharacterAnimator animator;
            public CharacterModel model;
            public AnimLevel level;
            public float fade;
            public float pending;
            public bool fresh = true;
            public float distance;
        }

        private static CharacterAnimSystem instance;
        private static readonly List<Entry> Entries = new List<Entry>(64);
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();

        /// <summary>The camera the distance levels are measured from (the own player's camera); falls back to the main camera.</summary>
        public static Camera ViewCamera { get; set; }

        /// <summary>Bytes the last frame's animation allocated on the managed heap (should stay 0).</summary>
        public static long LastAllocatedBytes { get; private set; }

        /// <summary>Milliseconds the last frame's animation took (all characters together).</summary>
        public static double LastMilliseconds { get; private set; }

        public static int NearCount { get; private set; }
        public static int MediumCount { get; private set; }
        public static int FarCount { get; private set; }

        public static int Count => Entries.Count;

        public static void Register(IAnimSource source)
        {
            if (instance == null)
            {
                GameObject go = new GameObject("CharacterAnimSystem");
                instance = go.AddComponent<CharacterAnimSystem>();
            }
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].source == source)
                {
                    return;
                }
            }
            Entries.Add(new Entry { source = source, animator = new CharacterAnimator(1f) });
        }

        public static void Unregister(IAnimSource source)
        {
            for (int i = Entries.Count - 1; i >= 0; i--)
            {
                if (Entries[i].source == source)
                {
                    if (Entries[i].model != null)
                    {
                        Entries[i].model.SetHidden(false);
                        Entries[i].model.SetFade(1f);
                    }
                    Entries.RemoveAt(i);
                }
            }
        }

        /// <summary>The animator of a source (tests, extra pose layers). Null when not registered.</summary>
        public static CharacterAnimator AnimatorOf(IAnimSource source)
        {
            Entry entry = Find(source);
            return entry != null ? entry.animator : null;
        }

        public static AnimLevel LevelOf(IAnimSource source)
        {
            Entry entry = Find(source);
            return entry != null ? entry.level : AnimLevel.Far;
        }

        private static Entry Find(IAnimSource source)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].source == source)
                {
                    return Entries[i];
                }
            }
            return null;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                Entries.Clear();
            }
        }

        private void LateUpdate()
        {
            long allocatedBefore = System.GC.GetAllocatedBytesForCurrentThread();
            watch.Restart();
            Camera view = ViewCamera != null && ViewCamera.isActiveAndEnabled ? ViewCamera : Camera.main;
            Vector3 eye = view != null ? view.transform.position : Vector3.zero;
            float medium = AnimDistanceSettings.Medium;
            float far = AnimDistanceSettings.Far;
            float dt = Time.deltaTime;
            int near = 0, mid = 0, gone = 0;
            for (int i = 0; i < Entries.Count; i++)
            {
                Entry e = Entries[i];
                CharacterModel model = e.source.Model;
                if (model == null || e.source.Anchor == null)
                {
                    continue;
                }
                if (model != e.model)
                {
                    e.model = model;
                    e.fresh = true;
                }
                float distance = view == null || e.source.IsLocal ? 0f : Vector3.Distance(eye, e.source.Anchor.position);
                e.level = PickLevel(e.level, distance, medium, far);
                e.distance = distance;
                switch (e.level)
                {
                    case AnimLevel.Near: near++; break;
                    case AnimLevel.Medium: mid++; break;
                    default: gone++; break;
                }
                Step(e, i, dt);
            }
            NearCount = near;
            MediumCount = mid;
            FarCount = gone;
            LastMilliseconds = watch.Elapsed.TotalMilliseconds;
            LastAllocatedBytes = System.GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
        }

        /// <summary>Distance level with a margin, so people at the edge do not flicker between two levels.</summary>
        public static AnimLevel PickLevel(AnimLevel current, float distance, float medium, float far)
        {
            float h = AnimDistanceSettings.Hysteresis;
            if (distance >= far + (current == AnimLevel.Far ? -h : 0f))
            {
                return AnimLevel.Far;
            }
            if (distance >= medium + (current >= AnimLevel.Medium ? -h : 0f))
            {
                return AnimLevel.Medium;
            }
            return AnimLevel.Near;
        }

        private static void Step(Entry e, int index, float dt)
        {
            CharacterModel model = e.model;
            bool show = e.level != AnimLevel.Far;
            float fadeStep = dt / AnimDistanceSettings.FadeSeconds;
            if (!show)
            {
                if (e.fade > 0f)
                {
                    e.fade = Mathf.Max(0f, e.fade - fadeStep);
                    model.SetFade(e.fade);
                    if (e.fade <= 0f)
                    {
                        model.SetHidden(true);
                    }
                }
                else if (!model.Hidden)
                {
                    model.SetHidden(true);
                }
                if (model.Hidden)
                {
                    e.fresh = true;
                    return;
                }
            }
            else
            {
                if (model.Hidden)
                {
                    model.SetHidden(false);
                }
                if (e.fade < 1f)
                {
                    e.fade = e.source.IsLocal ? 1f : Mathf.Min(1f, e.fade + fadeStep);
                    model.SetFade(e.fade);
                }
            }

            model.Refine(e.level == AnimLevel.Near && (e.source.IsLocal || e.distance < AnimDistanceSettings.Fine));
            CharacterAnimator animator = e.animator;
            e.source.FillInputs(ref animator.Inputs);
            animator.HeightScale = model.HeightScale;
            if (e.fresh)
            {
                // Just appeared (or came back into range): start from the current state, no blending from old poses.
                e.fresh = false;
                animator.Snap();
                animator.Update(0f, false);
                e.pending = 0f;
            }
            else if (!e.source.IsLocal && !model.Seen && e.pending + dt < AnimDistanceSettings.UnseenSeconds)
            {
                e.pending += dt;
                Place(e, model);
                return;
            }
            else if (e.level == AnimLevel.Medium)
            {
                // Spread the cheaper updates over the frames: each person's first update is offset by its index.
                e.pending += dt;
                float interval = 1f / AnimDistanceSettings.Rate;
                if (e.pending < interval + (index % 4) * 0.004f)
                {
                    Place(e, model);
                    return;
                }
                animator.Update(e.pending, true);
                e.pending = 0f;
            }
            else
            {
                animator.Update(dt + e.pending, false);
                e.pending = 0f;
            }
            model.Rig.Apply(animator.Pose);
            Place(e, model);
        }

        /// <summary>The body faces its own yaw and, while sitting, slides from the standing spot onto the seat.</summary>
        private static void Place(Entry e, CharacterModel model)
        {
            CharacterAnimator animator = e.animator;
            Transform t = model.transform;
            Transform parent = t.parent;
            float sit = animator.SitWeight;
            Vector3 position = parent != null ? parent.position : t.position;
            if (sit > 0f)
            {
                float w = sit * sit * (3f - 2f * sit);
                position = Vector3.Lerp(position, animator.Inputs.seatPosition, w);
            }
            Quaternion turn = Quaternion.Euler(0f, animator.BodyYaw, 0f);
            turn = animator.Inputs.carried ? animator.Inputs.carryTilt * turn : turn;
            Vector3 size = model.BaseScale;
            SeatPose fit = animator.Inputs.fit;
            if (sit > 0f && fit != null)
            {
                float w = sit * sit * (3f - 2f * sit);
                turn = Quaternion.Slerp(turn, animator.Inputs.seatTurn, w);
                size = Vector3.Scale(size, Vector3.Lerp(Vector3.one, fit.squeeze, w));
            }
            t.SetPositionAndRotation(position, turn);
            if (t.localScale != size)
            {
                t.localScale = size;
            }
        }
    }
}

using System.Globalization;
using CityGame.Characters.Animation;
using CityGame.Characters.Seats;
using CityGame.Player;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CityGame.Characters.EditorTools
{
    /// <summary>
    /// City/Run Animation Play Test: enters Play mode, starts a host and checks the own player's animation, sitting and
    /// standing up through the server, emotes (cooldown, cancel by walking), the distance levels with a stand-in moving
    /// away and back, and then measures 32 animated characters at Low (fps, animation time, allocations, draw calls).
    /// Prints "ANIM PLAYTEST PASS/FAIL" and an "ANIM PERF" line, then leaves Play mode.
    /// </summary>
    [InitializeOnLoad]
    public static class AnimationPlayTest
    {
        private const string RunningKey = "CityGame.AnimationPlayTest.Running";
        private const float StepTimeout = 30f;
        private const int MeasureFrames = 400;

        private static int step;
        private static double stepStart;
        private static int checks;
        private static string failures = string.Empty;
        private static int seat;
        private static AnimCrowd.Member mover;
        private static int frames;
        private static double frameSeconds;
        private static double animMilliseconds;
        private static long allocated;
        private static int batches;
        private static int triangles;
        private static string baseline;

        static AnimationPlayTest()
        {
            if (SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("City/Run Animation Play Test", priority = 103)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the animation play test.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static float Waited => (float)(EditorApplication.timeSinceStartup - stepStart);

        private static void Next()
        {
            step++;
            stepStart = EditorApplication.timeSinceStartup;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                return;
            }
            if (!EditorApplication.isPlaying)
            {
                return;
            }
            try
            {
                Advance();
            }
            catch (System.Exception e)
            {
                Check(false, "test threw " + e.GetType().Name + ": " + e.Message);
                Finish();
            }
        }

        private static PlayerPose Own => PlayerPose.Local;

        private static void Advance()
        {
            switch (step)
            {
                case 0:
                    checks = 0;
                    failures = string.Empty;
                    stepStart = EditorApplication.timeSinceStartup;
                    step = 1;
                    break;
                case 1:
                    if (NetworkManager.Singleton != null && Waited > 1f)
                    {
                        NetworkManager.Singleton.StartHost();
                        Next();
                    }
                    break;
                case 2:
                    if (Own != null && Own.Model != null && Own.Model.Visible || Waited > 2f && Own != null && Own.Model != null)
                    {
                        StartSitting();
                        Next();
                    }
                    else if (Waited > StepTimeout)
                    {
                        Check(false, "host and own player spawn");
                        Finish();
                    }
                    break;
                case 3:
                    if (Waited > 0.8f)
                    {
                        CharacterAnimator own = CharacterAnimSystem.AnimatorOf(Own);
                        SeatRegistry.TryGet(seat, out SeatInfo info);
                        Check(own.State == AnimState.Sit && own.SitWeight >= 0.99f, "sit: the own body sits (" + own.State + ")");
                        Check(Vector3.Distance(Own.Model.transform.position, info.position) < 0.05f, "sit: the body is on the seat");
                        PlayerController.TestMove = new Vector2(0f, 1f);
                        Next();
                    }
                    break;
                case 4:
                    if (Waited > 0.4f)
                    {
                        PlayerController.TestMove = Vector2.zero;
                        Check(Own.Seat < 0 && SeatService.IsFree(seat), "sit: walking stands up and frees the seat");
                        Check(Own.ServerEmote(Emotes.Wave), "emote: the first emote plays");
                        Check(!Own.ServerEmote(Emotes.Nod) && Own.RefusedEmotes == 1, "emote: a second one right after is refused (cooldown)");
                        Next();
                    }
                    break;
                case 5:
                    if (Waited > 0.6f)
                    {
                        Check(CharacterAnimSystem.AnimatorOf(Own).PlayingEmote == Emotes.Wave, "emote: the own body waves");
                        PlayerController.TestMove = new Vector2(0f, 1f);
                        Next();
                    }
                    break;
                case 6:
                    if (Waited > 0.3f)
                    {
                        PlayerController.TestMove = Vector2.zero;
                        Check(Own.Emote == Emotes.None, "emote: walking cancels it");
                        StartLevels();
                        Next();
                    }
                    break;
                case 7:
                    if (Waited > 0.5f)
                    {
                        Check(CharacterAnimSystem.LevelOf(mover) == AnimLevel.Near && !mover.model.Hidden, "levels: close by is near and drawn");
                        MoveMover(25f);
                        Next();
                    }
                    break;
                case 8:
                    if (Waited > 0.5f)
                    {
                        Check(CharacterAnimSystem.LevelOf(mover) == AnimLevel.Medium && !mover.model.Hidden, "levels: at 25 m on Low it is medium and still drawn");
                        MoveMover(55f);
                        Next();
                    }
                    break;
                case 9:
                    if (Waited > AnimDistanceSettings.FadeSeconds + 0.3f)
                    {
                        Check(CharacterAnimSystem.LevelOf(mover) == AnimLevel.Far && mover.model.Hidden, "levels: at 55 m on Low it is far, faded out and not drawn");
                        MoveMover(6f);
                        Next();
                    }
                    break;
                case 10:
                    if (Waited > 0.1f && Waited < 0.3f && !mover.model.Hidden)
                    {
                        Check(mover.model.BodyRenderer.sharedMaterial != Body.CharacterMeshCache.WorldMaterial, "levels: coming back it fades in (no pop)");
                        Next();
                    }
                    else if (Waited >= 0.3f)
                    {
                        Check(false, "levels: coming back it fades in (no pop)");
                        Next();
                    }
                    break;
                case 11:
                    if (Waited > AnimDistanceSettings.FadeSeconds + 0.2f)
                    {
                        Check(CharacterAnimSystem.LevelOf(mover) == AnimLevel.Near && !mover.model.Hidden
                            && mover.model.BodyRenderer.sharedMaterial == Body.CharacterMeshCache.WorldMaterial, "levels: back close by it is near and fully drawn");
                        AnimCrowd.Clear();
                        ResetMeasure();
                        Next();
                    }
                    break;
                case 12:
                    if (Measure())
                    {
                        baseline = Summary(false);
                        SpawnMeasureCrowd();
                        ResetMeasure();
                        Next();
                    }
                    break;
                case 13:
                    // The first frames build the meshes; measure the steady state after that.
                    if (Waited > 1f && Measure())
                    {
                        Check(allocated == 0, "allocations: animating 32 characters allocates nothing per frame (" + allocated + " bytes in " + frames + " frames)");
                        Debug.Log("ANIM PERF Low, 32 characters: " + Summary(true) + " | without characters: " + baseline);
                        AnimCrowd.Clear();
                        Finish();
                    }
                    break;
            }
        }

        private static void StartSitting()
        {
            Check(CharacterAnimSystem.AnimatorOf(Own) != null, "own player: registered for animation");
            SkinnedMeshRenderer skin = Own.Model.BodyRenderer as SkinnedMeshRenderer;
            Check(skin != null && skin.bones.Length == CharacterBones.Count && skin.sharedMesh != null, "own player: a skinned body with 11 bones");
            Vector3 at = Own.transform.position;
            seat = 0;
            float best = float.MaxValue;
            for (int i = 0; i < SeatRegistry.Count; i++)
            {
                SeatRegistry.TryGet(i, out SeatInfo s);
                float d = (s.standSpot - at).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    seat = i;
                }
            }
            SeatRegistry.TryGet(seat, out SeatInfo info);
            Check(Own.ServerSit(seat) == "That seat is too far away." || best < 9f, "sit: refused from far away");
            Own.GetComponent<PlayerController>().ServerTeleport(info.standSpot + (info.standSpot - info.position).normalized, info.yaw);
            Check(Own.ServerSit(seat) == null && Own.Seat == seat && SeatService.OccupantOf(seat) == NetworkManager.ServerClientId, "sit: the server seats the own player");
        }

        private static void StartLevels()
        {
            QualitySettings.SetQualityLevel(Settings.GraphicsSettings.QualityLevelIndex(Settings.GraphicsPreset.Low), true);
            Transform eye = CharacterAnimSystem.ViewCamera != null ? CharacterAnimSystem.ViewCamera.transform : Own.transform;
            mover = AnimCrowd.Add(Own.transform.position + Flat(eye.forward) * 6f, 0f, AnimCrowd.RandomLooks(3), AnimCrowd.Act.Idle);
        }

        private static void MoveMover(float distance)
        {
            Transform eye = CharacterAnimSystem.ViewCamera.transform;
            Vector3 p = eye.position + Flat(eye.forward) * distance;
            mover.root.transform.position = new Vector3(p.x, Own.transform.position.y, p.z);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.001f ? v.normalized : Vector3.forward;
        }

        private static void SpawnMeasureCrowd()
        {
            Transform eye = CharacterAnimSystem.ViewCamera.transform;
            Vector3 origin = Own.transform.position + Flat(eye.forward) * 5f;
            float yaw = Mathf.Atan2(eye.forward.x, eye.forward.z) * Mathf.Rad2Deg;
            AnimCrowd.Spawn(32, origin, yaw, 1.6f, AnimCrowd.Act.Mixed, 1);
        }

        private static void ResetMeasure()
        {
            frames = 0;
            frameSeconds = 0d;
            animMilliseconds = 0d;
            allocated = 0;
            batches = 0;
            triangles = 0;
        }

        private static bool Measure()
        {
            frames++;
            frameSeconds += Time.unscaledDeltaTime;
            animMilliseconds += CharacterAnimSystem.LastMilliseconds;
            allocated += CharacterAnimSystem.LastAllocatedBytes;
            batches += UnityStats.batches;
            triangles += UnityStats.triangles;
            return frames >= MeasureFrames;
        }

        private static string Summary(bool withAnimation)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            string text = (frames / frameSeconds).ToString("F0", c) + " fps, " + (batches / frames) + " batches, " + (triangles / frames / 1000) + "k triangles";
            if (withAnimation)
            {
                text += ", animation " + (animMilliseconds / frames).ToString("F3", c) + " ms/frame, GC " + (allocated / frames) + " B/frame, near "
                    + CharacterAnimSystem.NearCount + " medium " + CharacterAnimSystem.MediumCount + " far " + CharacterAnimSystem.FarCount;
            }
            return text;
        }

        private static void Check(bool condition, string description)
        {
            checks++;
            if (!condition)
            {
                failures += "\n - " + description;
            }
        }

        private static void Finish()
        {
            PlayerController.TestMove = Vector2.zero;
            SessionState.SetBool(RunningKey, false);
            EditorApplication.update -= Tick;
            step = 0;
            string text = (failures.Length == 0 ? "ANIM PLAYTEST PASS (" : "ANIM PLAYTEST FAIL (") + checks + " checks)";
            if (failures.Length == 0)
            {
                Debug.Log(text);
            }
            else
            {
                Debug.LogError(text + failures);
            }
            EditorApplication.isPlaying = false;
        }
    }
}

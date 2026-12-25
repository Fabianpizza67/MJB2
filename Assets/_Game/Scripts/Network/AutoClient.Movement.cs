#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Player;
using CityGame.Player.Movement;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>The steps of the automatic client that measure movement: own starts, corrections and how others look.</summary>
    public partial class AutoClient
    {
        private const float WalkSpeed = 4f;

        private static int Corrections => PlayerController.LocalPredictor != null ? PlayerController.LocalPredictor.Corrections : 0;

        /// <summary>Walks a few times from standing still and logs how late the player starts and how far it lags behind.</summary>
        private static IEnumerator MeasureStarts(int times)
        {
            const float WalkSeconds = 1.5f;
            MoveDelayMeter meter = MoveDelayMeter.Local;
            Transform player = NetworkManager.Singleton.LocalClient.PlayerObject.transform;
            int corrections = Corrections;
            float milliseconds = 0f;
            float lag = 0f;
            int frames = 0;
            int worst = 0;
            for (int i = 0; i < times; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                int before = meter.Count;
                Vector3 from = player.position;
                float begin = Time.unscaledTime;
                PlayerController.TestMove = new Vector2(0f, i % 2 == 0 ? 1f : -1f);
                while (Time.unscaledTime - begin < WalkSeconds)
                {
                    yield return null;
                }
                // What is missing compared to a player that walked at full speed from the first moment.
                lag += (Time.unscaledTime - begin - Vector3.Distance(from, player.position) / WalkSpeed) * 1000f;
                PlayerController.TestMove = Vector2.zero;
                if (meter.Count == before)
                {
                    worst = 999;
                    continue;
                }
                milliseconds += meter.Milliseconds;
                frames += meter.Frames;
                worst = Mathf.Max(worst, meter.Frames);
            }
            Say(string.Format(CultureInfo.InvariantCulture,
                "starts {0}: first movement after {1:F0} ms, {2:F1} frames (worst {3}), full-speed lag {4:F0} ms, ping {5} ms, {6} corrections, server {7} fps",
                times, milliseconds / times, (float)frames / times, worst, lag / times, PlayerController.Ping, Corrections - corrections, PlayerController.ServerFrameRate));
        }

        /// <summary>"goto x z seconds" or "goto player seconds": walks straight towards a place or the other player and keeps pushing.</summary>
        private static IEnumerator GoTo(string[] words)
        {
            int corrections = Corrections;
            NetworkObject self = NetworkManager.Singleton.LocalClient.PlayerObject;
            PlayerView view = self.GetComponent<PlayerView>();
            bool toPlayer = words[1] == "player";
            // Without a number of seconds: until it is there, or cannot get any further.
            bool arrives = !toPlayer && words.Length < 4;
            float until = Time.unscaledTime + (arrives ? 12f : Number(words, toPlayer ? 2 : 3));
            float left = 0f;
            while (Time.unscaledTime < until)
            {
                Transform other = toPlayer ? FindOther() : null;
                Vector3 target = other != null ? other.position : toPlayer ? self.transform.position : new Vector3(Number(words, 1), 0f, Number(words, 2));
                Vector3 way = target - self.transform.position;
                way.y = 0f;
                Vector3 keys = Quaternion.Euler(0f, -view.WorldYaw, 0f) * way.normalized;
                left = way.magnitude;
                if (arrives && left < 0.25f)
                {
                    break;
                }
                PlayerController.TestMove = left > 0.1f ? new Vector2(keys.x, keys.z) : Vector2.zero;
                yield return null;
            }
            PlayerController.TestMove = Vector2.zero;
            yield return new WaitForSecondsRealtime(arrives ? 0.3f : 1.5f);
            Say("went to " + words[1] + (left > 0.6f ? " BUT " + left.ToString("F1", CultureInfo.InvariantCulture) + " m short" : string.Empty) + ", " + (Corrections - corrections) + " corrections, largest "
                + (PlayerController.LargestCorrection * 100f).ToString("F0", CultureInfo.InvariantCulture) + " cm");
        }

        /// <summary>The nearest other player, or null.</summary>
        private static Transform FindOther()
        {
            NetworkObject self = NetworkManager.Singleton.LocalClient.PlayerObject;
            Transform nearest = null;
            foreach (NetworkObject spawned in NetworkManager.Singleton.SpawnManager.SpawnedObjectsList)
            {
                if (spawned.IsPlayerObject && !spawned.IsOwner && self != null
                    && (nearest == null || (spawned.transform.position - self.transform.position).sqrMagnitude < (nearest.position - self.transform.position).sqrMagnitude))
                {
                    nearest = spawned.transform;
                }
            }
            return nearest;
        }

        /// <summary>Runs around with many changes of direction and speed, then stands still.</summary>
        private static IEnumerator Zigzag(float seconds)
        {
            Vector2[] directions = { new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(-1f, 0f), new Vector2(0.4f, -1f), new Vector2(-0.6f, 0.2f), new Vector2(0f, -1f) };
            int corrections = Corrections;
            float until = Time.unscaledTime + seconds;
            for (int i = 0; Time.unscaledTime < until; i++)
            {
                PlayerController.TestMove = directions[i % directions.Length];
                PlayerController.TestSprint = i % 3 == 0;
                PlayerController.TestJump = i % 4 == 1;
                yield return new WaitForSecondsRealtime(0.37f);
            }
            PlayerController.TestMove = Vector2.zero;
            PlayerController.TestSprint = false;
            yield return new WaitForSecondsRealtime(1.5f);
            Say("zigzag done, " + (Corrections - corrections) + " corrections");
        }

        /// <summary>Looks at another player who walks in straight lines and logs how evenly it moves on this screen.</summary>
        private static IEnumerator Watch(float seconds)
        {
            Transform other = null;
            List<Vector3> places = new List<Vector3>();
            List<float> times = new List<float>();
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until)
            {
                if (other == null)
                {
                    other = FindOther();
                }
                else
                {
                    places.Add(other.position);
                    times.Add(Time.unscaledTime);
                }
                yield return null;
            }
            Say(Judge(places, times));
        }

        /// <summary>Compares every frame of steady walking (0.3 s after a start until 0.3 s before a stop) with an even speed.</summary>
        public static string Judge(List<Vector3> places, List<float> times)
        {
            int moving = 0;
            float worst = 0f;
            float sum = 0f;
            float distance = 0f;
            float duration = 0f;
            for (int i = 1; i < places.Count; i++)
            {
                if (!Walks(places, times, i, -0.3f) || !Walks(places, times, i, 0.3f))
                {
                    continue;
                }
                float time = times[i] - times[i - 1];
                float step = Vector3.Distance(places[i], places[i - 1]);
                float error = Mathf.Abs(step - WalkSpeed * time) * 1000f;
                moving++;
                worst = Mathf.Max(worst, error);
                sum += error;
                distance += step;
                duration += time;
            }
            return moving == 0 ? "watched: nobody walked" : string.Format(CultureInfo.InvariantCulture,
                "watched {0} frames: speed {1:F2} m/s, step error average {2:F1} mm, worst {3:F1} mm", moving, distance / duration, sum / moving, worst);
        }

        /// <summary>True when the other player walks without stopping between frame i and some seconds before or after it.</summary>
        private static bool Walks(List<Vector3> places, List<float> times, int i, float seconds)
        {
            int direction = seconds < 0f ? -1 : 1;
            for (int j = i; j > 0 && j < places.Count; j += direction)
            {
                if (Mathf.Abs(times[j] - times[i]) >= Mathf.Abs(seconds))
                {
                    return Vector3.Distance(places[j], places[i]) > Mathf.Abs(seconds) * WalkSpeed * 0.85f;
                }
            }
            return false;
        }
    }
}
#endif

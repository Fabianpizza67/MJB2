#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Globalization;
using CityGame.Player;
using CityGame.Player.Deck;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for walking on board: deckwalk seconds (runs around at random), deckstand seconds (does anything move?), deckwatch seconds (the others on
    /// board as they are seen here), deckto x z (walks there, in the space of the vehicle), deckuse number (looks at something and uses it), deckat (where am I), vandoors, vanclimb and vanleave (the nearest van).
    /// </summary>
    public partial class AutoClient
    {
        private static DeckMount Deck => Self.GetComponent<PlayerController>().OnDeck;

        private static string Cm(float metres)
        {
            return (metres * 100f).ToString("F2", CultureInfo.InvariantCulture) + " cm";
        }

        private static IEnumerator DeckStep(string[] words)
        {
            switch (words[0])
            {
                case "deckwalk":
                    yield return DeckWalk(Number(words, 1), true, words.Length > 2 ? Number(words, 2) : -99f);
                    break;
                case "deckstand":
                    yield return DeckWalk(Number(words, 1), false);
                    break;
                case "deckwatch":
                    yield return DeckWatch(Number(words, 1));
                    break;
                case "deckto":
                    yield return DeckTo(new Vector2(Number(words, 1), Number(words, 2)));
                    break;
                case "decklook":
                    // decklook x y z: a point in the space of the vehicle one is in.
                    Transform root = Self.GetComponent<PlayerController>().Mount?.Vehicle;
                    if (root != null)
                    {
                        Self.GetComponent<PlayerView>().TestLookAt(root.TransformPoint(new Vector3(Number(words, 1), Number(words, 2), Number(words, 3))));
                    }
                    yield return new WaitForSecondsRealtime(0.4f);
                    break;
                case "deckuse":
                    yield return DeckUseStep((int)Number(words, 1));
                    break;
                case "vandoors":
                    NearVan()?.RequestDoors();
                    yield return new WaitForSecondsRealtime(1.2f);
                    Say("vandoors open " + NearVan()?.RearOpen + ", '" + Core.GameMessages.Last + "'");
                    break;
                case "vanclimb":
                    NearVan()?.RequestClimb();
                    yield return new WaitForSecondsRealtime(1f);
                    Say("vanclimb " + (Deck != null ? "in, at " + Deck.Local.ToString("F2") : "NOT in") + ", crates " + NearVan()?.Crates + " people " + NearVan()?.Cargo.Count + ", '" + Core.GameMessages.Last + "'");
                    break;
                case "vanleave":
                    Vehicles.VehicleNet.LocalCargo?.RequestLeaveCargo();
                    yield return new WaitForSecondsRealtime(1f);
                    Say("vanleave " + (Deck == null ? "out" : "still in") + " at " + Self.position + ", '" + Core.GameMessages.Last + "'");
                    break;
                case "deckat":
                    Say("deckat " + (Deck != null ? Deck.Local.ToString("F2") + " yaw " + F(Deck.Yaw) + " world " + Self.position : "not on a deck, mount " + Self.GetComponent<PlayerController>().Mount));
                    break;
                default:
                    yield return RideStep(words);
                    break;
            }
        }

        private static Vehicles.VehicleNet NearVan()
        {
            Vehicles.VehicleNet best = Vehicles.VehicleNet.LocalCargo;
            for (int i = 0; Vehicles.VehicleNet.LocalCargo == null && i < Vehicles.VehicleNet.All.Count; i++)
            {
                Vehicles.VehicleNet v = Vehicles.VehicleNet.All[i];
                bool nearer = best == null || (v.transform.position - Self.position).sqrMagnitude < (best.transform.position - Self.position).sqrMagnitude;
                best = v.HasCargoSpace && nearer ? v : best;
            }
            return best;
        }

        private static IEnumerator DeckWalk(float seconds, bool walks, float back = -99f)
        {
            DeckMount deck = Deck;
            if (deck == null)
            {
                Say("deckwalk: not on a deck");
                yield break;
            }
            PlayerView view = Self.GetComponent<PlayerView>();
            Transform root = deck.Vehicle;
            int corrections = PlayerController.LocalPredictor.Corrections;
            float until = Time.unscaledTime + seconds;
            float turn = 0f;
            float inside = 0f;
            float outside = 0f;
            float top = 0f;
            float body = 0f;
            float shake = 0f;
            int wrong = 0;
            Vector3 last = deck.Local;
            Vector3 lastRoot = root.position;
            Vector3 first = root.InverseTransformPoint(view.TestEye.position);
            Vector2 keys = Vector2.up;
            int frames = 0;
            while (Time.unscaledTime < until && Deck == deck)
            {
                if (walks && Time.unscaledTime > turn)
                {
                    turn = Time.unscaledTime + Random.Range(0.2f, 0.9f);
                    float a = Random.value * 2f * Mathf.PI;
                    keys = Random.value < 0.15f ? Vector2.zero : new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    PlayerController.TestSprint = Random.value < 0.4f;
                    PlayerController.TestJump = Random.value < 0.15f;
                }
                if (deck.Local.z < back)
                {
                    // Away from the open stern.
                    float yaw = deck.Yaw * Mathf.Deg2Rad;
                    keys = new Vector2(-Mathf.Sin(yaw), Mathf.Cos(yaw));
                }
                PlayerController.TestMove = walks ? keys : Vector2.zero;
                yield return new WaitForEndOfFrame();
                frames++;
                float dt = Mathf.Max(Time.deltaTime, 0.001f);
                inside += Vector3.Distance(deck.Local, last);
                last = deck.Local;
                float way = Vector3.Distance(root.position, lastRoot);
                lastRoot = root.position;
                outside += way;
                top = Mathf.Max(top, way / dt);
                // The body must be where the vehicle is drawn in this same frame.
                body = Mathf.Max(body, Vector3.Distance(Self.position, root.TransformPoint(deck.Local)));
                shake = walks ? shake : Mathf.Max(shake, Vector3.Distance(root.InverseTransformPoint(view.TestEye.position), first));
                wrong += deck.Deck.Shape.inside.Contains(deck.Local) ? 0 : 1;
            }
            PlayerController.TestMove = Vector2.zero;
            PlayerController.TestSprint = false;
            Say((walks ? "deckwalk " : "deckstand ") + F(inside) + " m on board over " + F(outside) + " m of road, " + frames + " frames, body off by " + Cm(body) + (walks ? string.Empty : ", eyes moved " + Cm(shake))
                + ", outside " + wrong + ", corrections " + (PlayerController.LocalPredictor.Corrections - corrections) + " largest " + Cm(PlayerController.LargestCorrection) + ", " + (Deck == deck ? "still aboard" : "NO LONGER aboard, last at " + last.ToString("F2")));
        }

        /// <summary>The others: how far off the vehicle they are drawn, and the largest step between two frames that is more than running.</summary>
        private static IEnumerator DeckWatch(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            float jump = 0f;
            float walked = 0f;
            float road = 0f;
            float body = 0f;
            int seen = 0;
            int wrong = 0;
            Vector3 last = Vector3.zero;
            Vector3 lastWorld = Vector3.zero;
            PlayerController was = null;
            while (Time.unscaledTime < until)
            {
                yield return new WaitForEndOfFrame();
                PlayerController other = null;
                foreach (NetworkObject o in PlayerRegistry.All.Values)
                {
                    PlayerController c = o != null ? o.GetComponent<PlayerController>() : null;
                    other = c != null && !c.IsOwner && c.OnDeck != null ? c : other;
                }
                if (other == null || other != was)
                {
                    was = other;
                    last = other != null ? other.OnDeck.Local : last;
                    lastWorld = other != null ? other.transform.position : lastWorld;
                    continue;
                }
                seen++;
                Vector3 local = other.OnDeck.Vehicle.InverseTransformPoint(other.transform.position);
                float step = Vector3.Distance(local, last);
                walked += step;
                jump = Mathf.Max(jump, step - 8f * Time.unscaledDeltaTime);
                road += Vector3.Distance(other.transform.position, lastWorld);
                body = Mathf.Max(body, Vector3.Distance(local, other.OnDeck.Local));
                last = local;
                lastWorld = other.transform.position;
                wrong += other.OnDeck.Deck.Shape.inside.Contains(local) ? 0 : 1;
            }
            Say("deckwatch " + seen + " frames, walked " + F(walked) + " m on board over " + F(road) + " m, off the vehicle " + Cm(body) + ", largest jump beyond running " + Cm(Mathf.Max(0f, jump)) + ", outside " + wrong);
        }

        private static IEnumerator DeckTo(Vector2 to)
        {
            float until = Time.unscaledTime + 8f;
            PlayerView view = Self.GetComponent<PlayerView>();
            while (Deck != null && Time.unscaledTime < until)
            {
                Vector3 way = new Vector3(to.x - Deck.Local.x, 0f, to.y - Deck.Local.z);
                if (way.magnitude < 0.12f)
                {
                    break;
                }
                Vector3 keys = Quaternion.Euler(0f, -view.Yaw, 0f) * way.normalized * Mathf.Clamp01(way.magnitude * 2f);
                PlayerController.TestMove = new Vector2(keys.x, keys.z);
                yield return null;
            }
            PlayerController.TestMove = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.4f);
            Say("deckto " + (Deck != null ? "at " + Deck.Local.ToString("F2") : "no longer on the deck, at " + Self.position + ", '" + Core.GameMessages.Last + "'"));
        }

        private static IEnumerator DeckUseStep(int id)
        {
            DeckMount deck = Deck;
            DeckUse use = deck != null ? DeckMount.Find(deck.Deck, id) : null;
            if (use == null)
            {
                Say("deckuse " + id + ": there is none here");
                yield break;
            }
            PlayerView view = Self.GetComponent<PlayerView>();
            float until = Time.unscaledTime + 1.5f;
            DeckUse seen = null;
            while (Time.unscaledTime < until && seen != use)
            {
                view.TestLookAt(deck.Vehicle.TransformPoint((use.min + use.max) * 0.5f));
                yield return null;
                yield return null;
                Transform eye = view.TestEye;
                seen = DeckMount.Aim(deck.Deck, deck.Vehicle.InverseTransformPoint(eye.position), deck.Vehicle.InverseTransformDirection(eye.forward), PlayerInteractor.Reach);
            }
            Core.GameMessages.Show("-");
            string prompt = seen?.prompt();
            if (seen == use)
            {
                deck.Deck.LocalUse(id);
            }
            yield return new WaitForSecondsRealtime(1.3f);
            PlayerController me = Self.GetComponent<PlayerController>();
            Say("deckuse " + id + ": " + (seen == use ? "used '" + prompt + "'" : "FAILED, sees " + (seen != null ? seen.id + " '" + prompt + "'" : "nothing") + " from " + deck.Local.ToString("F2")) + ", now "
                + (me.OnDeck != null ? "walking" : me.Mount != null ? "seated" : "off") + ", '" + Core.GameMessages.Last + "'");
        }
    }
}
#endif

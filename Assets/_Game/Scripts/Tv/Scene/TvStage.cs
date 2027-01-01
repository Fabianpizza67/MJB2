using System.Collections.Generic;
using CityGame.Bikes;
using CityGame.Characters;
using CityGame.Pictures.Scene;
using CityGame.Player;
using CityGame.Settings;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Tv.Scene
{
    /// <summary>
    /// Makes the picture of one channel out of its steps. What is fixed is built again around the camera (rooms) or asked from the island (streets); people and vehicles are
    /// stand-ins on a layer that only this camera draws. Nothing moves and nothing is drawn while nobody looks.
    /// </summary>
    internal sealed class TvStage
    {
        /// <summary>The layer of the character studio: every camera that looks at the world leaves it out already.</summary>
        public const int Layer = CharacterStudio.Layer;

        private const float Behind = 0.16f;
        private const int Kept = 6;
        private const int Lights = 3;
        private const float RoomFar = 40f;

        private readonly TvStep[] steps = new TvStep[Kept];
        private readonly Dictionary<ushort, TvActor> actors = new Dictionary<ushort, TvActor>();
        private readonly Dictionary<ushort, TvFigure> figures = new Dictionary<ushort, TvFigure>();
        private readonly Dictionary<ushort, TvVehicle> vehicles = new Dictionary<ushort, TvVehicle>();
        private readonly HashSet<ushort> changed = new HashSet<ushort>();
        private readonly Vector3[] near = new Vector3[Lights];
        private readonly Transform root;
        private readonly TvRooms rooms;
        private TvScene scene;
        private int count;
        private double clock = -1d;
        private float lastShot;
        private float lastStep;

        private static readonly List<Renderer> Hidden = new List<Renderer>();
        private static readonly List<Renderer> Found = new List<Renderer>();
        private static Light[] lamps;

        public TvStage(long channel)
        {
            root = new GameObject("Television " + channel).transform;
            Object.DontDestroyOnLoad(root.gameObject);
            rooms = new TvRooms(root);
            for (int i = 0; i < Kept; i++)
            {
                steps[i] = new TvStep();
            }
        }

        /// <summary>Something came in the last seconds.</summary>
        public bool Runs => count > 0 && Time.unscaledTime - lastStep < 4f;

        // ---------------------------------------------------------------- the parts

        public void Begin(TvScene now)
        {
            scene = now;
            count = 0;
            clock = -1d;
            Forget();
            rooms.Begin(now);
            if (now.place != 0)
            {
                FarViews.Drop(this);
            }
        }

        private void Forget()
        {
            foreach (TvFigure f in figures.Values)
            {
                f.Free();
            }
            foreach (TvVehicle v in vehicles.Values)
            {
                v.Free();
            }
            figures.Clear();
            vehicles.Clear();
            actors.Clear();
            changed.Clear();
        }

        public void Actor(in TvActor a)
        {
            actors[a.id] = a;
            changed.Add(a.id);
        }

        public void Gone(ushort id)
        {
            actors.Remove(id);
            if (figures.TryGetValue(id, out TvFigure f))
            {
                f.Free();
                figures.Remove(id);
            }
            if (vehicles.TryGetValue(id, out TvVehicle v))
            {
                v.Free();
                vehicles.Remove(id);
            }
        }

        public void Step(ref TvReader r)
        {
            TvStep s = steps[Kept - 1];
            if (!s.Read(ref r) || scene == null || s.serial != scene.serial || count > 0 && s.time <= steps[count - 1].time)
            {
                // Of another camera, or later than one that came already.
                return;
            }
            lastStep = Time.unscaledTime;
            if (count == Kept - 1)
            {
                TvStep oldest = steps[0];
                System.Array.Copy(steps, 1, steps, 0, Kept - 2);
                steps[Kept - 1] = oldest;
                steps[count - 1] = s;
            }
            else
            {
                steps[Kept - 1] = steps[count];
                steps[count] = s;
                count++;
            }
        }

        // ---------------------------------------------------------------- one picture

        /// <summary>Draws the show as it is now. False when it is not ready yet.</summary>
        public bool Shoot(CameraFeeds feeds, RenderTexture into)
        {
            if (count == 0 || scene == null)
            {
                return false;
            }
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - lastShot, 0f, 0.25f);
            double newest = steps[count - 1].time * 0.001d;
            double passed = now - lastShot;
            lastShot = now;
            double aim = newest + Mathf.Min(now - lastStep, 0.1f) - Behind;
            clock = clock < 0d || System.Math.Abs(clock + passed - aim) > 0.6d ? aim : clock + passed + (aim - clock - passed) * 0.1d;
            TvStep b = steps[count - 1];
            TvStep a = b;
            for (int i = count - 2; i >= 0 && b.time * 0.001d > clock; i--)
            {
                a = steps[i];
                if (a.time * 0.001d <= clock)
                {
                    break;
                }
                b = a;
            }
            float t = a == b ? 1f : Mathf.Clamp01((float)((clock - a.time * 0.001d) / ((b.time - a.time) * 0.001d)));
            Vector3 eye = scene.from + ((b.eye - a.eye).sqrMagnitude > 25f ? b.eye : Vector3.Lerp(a.eye, b.eye, t));
            Quaternion way = Quaternion.Euler(Mathf.LerpAngle(a.pitch, b.pitch, t), Mathf.LerpAngle(a.yaw, b.yaw, t), 0f);
            rooms.Step(eye, now);
            if (!rooms.Ready)
            {
                return false;
            }
            bool inside = rooms.Inside || scene.place != 0;
            float far = inside ? RoomFar : Street(eye);
            People(a, b, t, dt);
            Cars(a, b, t, dt, now);
            int lit = inside ? rooms.Lamps(eye, near) : StreetLamps(eye);
            Light(lit, inside);
            if (!inside)
            {
                HideReal(eye, far);
            }
            root.gameObject.SetActive(true);
            feeds.Draw(eye, way, scene.angle, far, inside, into);
            // Outside a picture none of it is there, also not for the lights of the player's own street.
            Light(0, inside);
            for (int i = 0; i < Hidden.Count; i++)
            {
                if (Hidden[i] != null)
                {
                    Hidden[i].forceRenderingOff = false;
                }
            }
            Hidden.Clear();
            return true;
        }

        private static float RadiusOf(GraphicsPreset level)
        {
            return level == GraphicsPreset.Low ? 50f : level == GraphicsPreset.Medium ? 75f : 100f;
        }

        private float Street(Vector3 eye)
        {
            float radius = RadiusOf(QualityTier.Exact);
            FarViews.Set(this, eye, radius);
            return radius + 25f;
        }

        private void People(TvStep a, TvStep b, float t, float dt)
        {
            int made = 0;
            foreach (KeyValuePair<ushort, TvFigure> pair in figures)
            {
                pair.Value.Show(false);
            }
            for (int i = 0; i < b.people.Count; i++)
            {
                TvPersonStep step = b.people[i];
                if (!actors.TryGetValue(step.id, out TvActor actor) || actor.kind != ActorKind.Person && actor.kind != ActorKind.TownPerson)
                {
                    continue;
                }
                if (!figures.TryGetValue(step.id, out TvFigure f))
                {
                    // A new body takes time: a few in one picture, the nearest first.
                    if (made++ >= 2)
                    {
                        continue;
                    }
                    figures.Add(step.id, f = new TvFigure(root, actor));
                    changed.Remove(step.id);
                }
                else if (changed.Remove(step.id))
                {
                    f.Wear(actor);
                }
                f.Show(true);
                f.Move(Before(a, step), step, t, scene.from, dt, i > 8);
            }
        }

        private static TvPersonStep Before(TvStep a, in TvPersonStep step)
        {
            for (int i = 0; i < a.people.Count; i++)
            {
                if (a.people[i].id == step.id)
                {
                    return a.people[i];
                }
            }
            return step;
        }

        private void Cars(TvStep a, TvStep b, float t, float dt, float now)
        {
            foreach (KeyValuePair<ushort, TvVehicle> pair in vehicles)
            {
                pair.Value.Show(false);
            }
            bool made = false;
            for (int i = 0; i < b.vehicles.Count; i++)
            {
                TvVehicleStep step = b.vehicles[i];
                if (!actors.TryGetValue(step.id, out TvActor actor) || actor.kind == ActorKind.Person || actor.kind == ActorKind.TownPerson)
                {
                    continue;
                }
                bool known = vehicles.TryGetValue(step.id, out TvVehicle v);
                if (known && changed.Contains(step.id) && !made)
                {
                    v.Free();
                    vehicles.Remove(step.id);
                    known = false;
                }
                if (!known)
                {
                    if (made)
                    {
                        continue;
                    }
                    made = true;
                    vehicles.Add(step.id, v = new TvVehicle(root, actor));
                    changed.Remove(step.id);
                }
                TvVehicleStep before = step;
                for (int k = 0; k < a.vehicles.Count; k++)
                {
                    before = a.vehicles[k].id == step.id ? a.vehicles[k] : before;
                }
                v.Show(true);
                v.Move(before, step, t, scene.from, dt, now);
            }
        }

        // ---------------------------------------------------------------- light

        private int StreetLamps(Vector3 eye)
        {
            if (VehicleVisual.Night < VehicleLamps.DarkFrom)
            {
                return 0;
            }
            // The lamp on the video camera itself first, then the nearest street lamps.
            int n = 0;
            if (scene.hand)
            {
                near[n++] = eye;
            }
            IReadOnlyList<Vector3> all = LampRegistry.Positions;
            for (; n < Lights; n++)
            {
                float best = 900f;
                int which = -1;
                for (int i = 0; i < all.Count; i++)
                {
                    float d = (all[i] - eye).sqrMagnitude;
                    bool used = false;
                    for (int k = 0; k < n; k++)
                    {
                        used |= near[k] == all[i];
                    }
                    if (d < best && !used)
                    {
                        best = d;
                        which = i;
                    }
                }
                if (which < 0)
                {
                    break;
                }
                near[n] = all[which];
            }
            return n;
        }

        private void Light(int lit, bool inside)
        {
            if (lamps == null || lamps[0] == null)
            {
                lamps = new Light[Lights];
                for (int i = 0; i < Lights; i++)
                {
                    GameObject go = new GameObject("TelevisionLight");
                    Object.DontDestroyOnLoad(go);
                    lamps[i] = go.AddComponent<Light>();
                    lamps[i].type = LightType.Point;
                    lamps[i].shadows = LightShadows.None;
                    lamps[i].color = new Color(1f, 0.88f, 0.72f);
                }
            }
            for (int i = 0; i < Lights; i++)
            {
                lamps[i].enabled = i < lit;
                if (i < lit)
                {
                    lamps[i].transform.position = near[i];
                    lamps[i].range = inside ? 7f : 13f;
                    lamps[i].intensity = inside ? 5f : scene.hand && i == 0 ? 6f : 14f;
                }
            }
        }

        // ---------------------------------------------------------------- the real people and vehicles there

        /// <summary>Who is really there now has a stand-in already, or belongs to another moment.</summary>
        private static void HideReal(Vector3 eye, float far)
        {
            Camera view = Camera.main;
            if (view == null || (view.transform.position - eye).sqrMagnitude > 400f * 400f)
            {
                return;
            }
            foreach (KeyValuePair<ulong, NetworkObject> pair in PlayerRegistry.All)
            {
                Hide(pair.Value != null ? pair.Value.transform : null, eye, far);
            }
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                Hide(VehicleNet.All[i].transform, eye, far);
            }
            for (int i = 0; i < BikeNet.All.Count; i++)
            {
                Hide(BikeNet.All[i].transform, eye, far);
            }
        }

        private static void Hide(Transform what, Vector3 eye, float far)
        {
            if (what == null || (what.position - eye).sqrMagnitude > far * far)
            {
                return;
            }
            what.GetComponentsInChildren(false, Found);
            for (int i = 0; i < Found.Count; i++)
            {
                if (!Found[i].forceRenderingOff)
                {
                    Found[i].forceRenderingOff = true;
                    Hidden.Add(Found[i]);
                }
            }
        }

        public void Clear()
        {
            Forget();
            rooms.Clear();
            FarViews.Drop(this);
            scene = null;
            count = 0;
        }

        public void Free()
        {
            Clear();
            Object.Destroy(root.gameObject);
        }
    }
}

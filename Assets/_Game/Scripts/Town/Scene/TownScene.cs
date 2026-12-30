using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Settings;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>Client: everybody of the town this computer knows about. Figures and cars that go away are kept for the next one, so walking around makes no garbage.</summary>
    public sealed class TownScene : MonoBehaviour
    {
        private const int KeepSpare = 12;
        private const float ChooseSeconds = 0.3f;
        private static readonly int[] MostTalk = { 2, 3, 4 };
        private static readonly int[] MostEngines = { 2, 4, 6 };

        private const int DressPerFrame = 2;

        private static TownScene instance;
        private static int dressFrame;
        private static int dressed;
        private readonly Dictionary<ushort, TownView> shown = new Dictionary<ushort, TownView>();
        private readonly List<TownView> list = new List<TownView>(200);
        private readonly List<TownFigure> spareFigures = new List<TownFigure>();
        private readonly List<TownCar> spareCars = new List<TownCar>();
        private readonly List<TownBike> spareBikes = new List<TownBike>();
        private float chooseIn;

        /// <summary>Low has spots instead of shadows, see TownBlobs.</summary>
        private bool realShadows = true;
        private bool shadowsKnown;

        public static int Count => instance != null ? instance.list.Count : 0;

        public static TownScene Current
        {
            get
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("Town");
                    instance = go.AddComponent<TownScene>();
                }
                return instance;
            }
        }

        public static void Came(in TownLook look, in TownMove move)
        {
            Current.Add(look, move);
        }

        public static void Moved(ushort id, in TownMove move, int beat)
        {
            if (instance != null && instance.shown.TryGetValue(id, out TownView view))
            {
                view.Moved(move, beat);
            }
        }

        /// <summary>The picture of somebody or something of the town, or null when this computer does not know it (yet).</summary>
        public static TownView Find(ushort id)
        {
            return instance != null && instance.shown.TryGetValue(id, out TownView view) ? view : null;
        }

        public static void Went(ushort id)
        {
            if (instance != null && instance.shown.TryGetValue(id, out TownView view))
            {
                instance.shown.Remove(id);
                instance.list.Remove(view);
                instance.Spare(view);
            }
        }

        public static void Clear()
        {
            if (instance != null)
            {
                Destroy(instance.gameObject);
                instance = null;
            }
        }

        /// <summary>Making a body takes a moment. When a whole street appears at once it is spread over some frames.</summary>
        public static bool MayDress()
        {
            if (dressFrame != Time.frameCount)
            {
                dressFrame = Time.frameCount;
                dressed = 0;
            }
            return dressed++ < DressPerFrame;
        }

        /// <summary>One line for test logs.</summary>
        public static string Describe()
        {
            if (instance == null)
            {
                return "town: nothing";
            }
            int people = 0;
            int cars = 0;
            int bikes = 0;
            for (int i = 0; i < instance.list.Count; i++)
            {
                TownLook look = instance.list[i].Look;
                people += look.IsPerson ? 1 : 0;
                cars += look.IsCar ? 1 : 0;
                bikes += look.kind == TownKind.Bike ? 1 : 0;
            }
            int officers = 0;
            int police = 0;
            string more = string.Empty;
            for (int i = 0; i < instance.list.Count; i++)
            {
                TownKind kind = instance.list[i].Look.kind;
                officers += kind == TownKind.Officer ? 1 : 0;
                police += kind == TownKind.PoliceCar ? 1 : 0;
                more += kind > TownKind.Bike ? ", " + kind : string.Empty;
            }
            return "town: " + people + " people, " + cars + " cars, " + bikes + " bikes; police: " + police + " cars, " + officers + " officers" + more;
        }

        /// <summary>The nearest of a kind that is shown, for the test client. False when there is none.</summary>
        public static bool Nearest(TownKind kind, Vector3 from, out Vector3 at)
        {
            at = Vector3.zero;
            float least = float.MaxValue;
            for (int i = 0; instance != null && i < instance.list.Count; i++)
            {
                TownView v = instance.list[i];
                float far = (v.transform.position - from).sqrMagnitude;
                if (v.Look.kind == kind && far < least)
                {
                    least = far;
                    at = v.transform.position;
                }
            }
            return least < float.MaxValue;
        }

        private void Add(in TownLook look, in TownMove move)
        {
            if (shown.ContainsKey(look.id))
            {
                Went(look.id);
            }
            TownView view = look.IsPerson ? Take(spareFigures) : look.IsCar ? (TownView)Take(spareCars) : look.kind == TownKind.Bike ? Take(spareBikes) : Special(look.kind);
            view.transform.SetParent(transform, false);
            view.gameObject.SetActive(true);
            view.Begin(look, move);
            Shadows(view);
            shown[look.id] = view;
            list.Add(view);
        }

        /// <summary>What is only there in a big chase is made when it is needed.</summary>
        private static TownView Special(TownKind kind)
        {
            GameObject go = new GameObject(kind.ToString());
            return kind == TownKind.Dog ? go.AddComponent<TownDog>() : kind == TownKind.Helicopter ? (TownView)go.AddComponent<TownHelicopter>() : go.AddComponent<TownSpikes>();
        }

        private void Shadows(TownView view)
        {
            if (view is TownFigure figure)
            {
                figure.Shadows(realShadows);
            }
            else if (view is TownCar car)
            {
                car.Shadows(realShadows);
            }
            else if (view is TownBike bike)
            {
                bike.Shadows(realShadows);
            }
        }

        private static T Take<T>(List<T> spare) where T : TownView
        {
            if (spare.Count > 0)
            {
                T last = spare[spare.Count - 1];
                spare.RemoveAt(spare.Count - 1);
                return last;
            }
            return new GameObject(typeof(T).Name).AddComponent<T>();
        }

        private void Spare(TownView view)
        {
            view.End();
            view.gameObject.SetActive(false);
            if (view is TownFigure figure && spareFigures.Count < KeepSpare)
            {
                spareFigures.Add(figure);
            }
            else if (view is TownCar car && spareCars.Count < KeepSpare)
            {
                spareCars.Add(car);
            }
            else if (view is TownBike bike && spareBikes.Count < KeepSpare)
            {
                spareBikes.Add(bike);
            }
            else
            {
                Destroy(view.gameObject);
            }
        }

        private void Update()
        {
            Camera view = CharacterAnimSystem.ViewCamera != null ? CharacterAnimSystem.ViewCamera : Camera.main;
            Vector3 eye = view != null ? view.transform.position : Vector3.zero;
            float dt = Time.deltaTime;
            bool low = QualityTier.Current == GraphicsPreset.Low;
            float spots = low ? AnimDistanceSettings.Far : 0f;
            TownBlobs.Begin();
            for (int i = 0; i < list.Count; i++)
            {
                TownView v = list[i];
                v.Frame(eye, dt);
                if (low && v.Distance < spots && v.Footprint.x > 0f)
                {
                    TownBlobs.Add(v.transform.position, v.transform.eulerAngles.y, v.Footprint.x, v.Footprint.y);
                    TownTrailer behind = v is TownCar car ? car.Trailer : null;
                    if (behind != null)
                    {
                        TownBlobs.Add(behind.Place.position, behind.Place.eulerAngles.y, behind.Footprint.x, behind.Footprint.y);
                    }
                }
            }
            TownBlobs.Draw();
            if (!shadowsKnown || low == realShadows)
            {
                shadowsKnown = true;
                realShadows = !low;
                for (int i = 0; i < list.Count; i++)
                {
                    Shadows(list[i]);
                }
            }
            if ((chooseIn -= dt) <= 0f)
            {
                chooseIn = ChooseSeconds;
                CarSoundBank.Warm();
                CarSoundBank.Tick();
                int quality = (int)QualityTier.Current;
                Choose(true, MostTalk[quality]);
                Choose(false, MostEngines[quality]);
            }
        }

        /// <summary>Only the nearest few may be heard.</summary>
        private void Choose(bool people, int most)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Look.IsPerson == people)
                {
                    list[i].Heard = false;
                }
            }
            for (int k = 0; k < most; k++)
            {
                TownView best = null;
                for (int i = 0; i < list.Count; i++)
                {
                    TownView v = list[i];
                    if (v.Look.IsPerson == people && !v.Heard && v.MakesSound && (best == null || v.Distance < best.Distance))
                    {
                        best = v;
                    }
                }
                if (best == null)
                {
                    return;
                }
                best.Heard = true;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < list.Count; i++)
            {
                list[i].End();
            }
            if (instance == this)
            {
                instance = null;
            }
        }
    }
}

using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Settings;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Road and weather checks. <see cref="Run"/> (edit mode): crack-free asphalt, dry materials, weather maths,
    /// the Weather object and its debug key. <see cref="RunPlay"/> (Play mode as Host): dry start, wetness rising
    /// and falling, the synced values a client reads, and no extra draw work on Low.
    /// </summary>
    public static class SelfTestsWeather
    {
        private const int AsphaltSamples = 256;
        private const float DryMaxSmoothness = 0.35f;

        public static void Run()
        {
            Asphalt();
            DryMaterials();
            Rules();
            Roofs();
            Cars();
            SceneObject();
        }

        /// <summary>The asphalt pattern has no dark crack lines or tar patches left: every sample stays bright.</summary>
        private static void Asphalt()
        {
            float min = 1f;
            float max = 0f;
            for (int y = 0; y < AsphaltSamples; y++)
            {
                for (int x = 0; x < AsphaltSamples; x++)
                {
                    SurfaceTextures.Asphalt((x + 0.5f) / AsphaltSamples, (y + 0.5f) / AsphaltSamples, out Color albedo, out float _);
                    min = Mathf.Min(min, albedo.r);
                    max = Mathf.Max(max, albedo.r);
                }
            }
            // Cracks pulled values to 0.5 and tar to 0.62; clean asphalt stays within a narrow band around 0.86.
            SelfTests.Check(min > 0.75f && max - min < 0.2f, "asphalt has no cracks or patches (albedo " + min.ToString("F2") + " .. " + max.ToString("F2") + ")");
            SelfTests.Check(BumpOf("Asphalt") <= 1.5f, "asphalt grain is gentle (normal strength " + BumpOf("Asphalt") + ")");
            SelfTests.Check(BumpOf("Cobbles") >= 5f && BumpOf("Paving") >= 3f, "cobbles and paving keep their relief");
        }

        private static float BumpOf(string id)
        {
            for (int i = 0; i < SurfaceTextures.All.Length; i++)
            {
                if (SurfaceTextures.All[i].id == id)
                {
                    return SurfaceTextures.All[i].bump;
                }
            }
            return -1f;
        }

        /// <summary>No wettable material asset carries a wet look (gloss) by default.</summary>
        private static void DryMaterials()
        {
            QualityMaterialLibrary library = AssetDatabase.LoadAssetAtPath<QualityMaterialLibrary>(MaterialLibraryBuilder.LibraryPath);
            int wettable = 0;
            int glossy = 0;
            string first = null;
            for (int i = 0; library != null && i < library.Entries.Count; i++)
            {
                QualityMaterialLibrary.Entry e = library.Entries[i];
                if (e.low == null || !WetSurfaces.IsWettable(e.low.name))
                {
                    continue;
                }
                Material[] tiers = { e.low, e.medium, e.high };
                for (int t = 0; t < tiers.Length; t++)
                {
                    if (tiers[t] == null)
                    {
                        continue;
                    }
                    wettable++;
                    if (tiers[t].GetFloat("_Smoothness") > DryMaxSmoothness)
                    {
                        glossy++;
                        first = first ?? tiers[t].name;
                    }
                }
            }
            SelfTests.Check(wettable == 15, "15 road, pavement and cobble materials are wettable (" + wettable + ")");
            SelfTests.Check(glossy == 0, "roads, pavements and cobbles are dry by default (" + glossy + " glossy" + (first != null ? ", e.g. " + first : "") + ")");
            SelfTests.Check(WetSurfaces.IsWettable("Asphalt_High") && WetSurfaces.IsWettable("Cobble_Square") && !WetSurfaces.IsWettable("Brick_Red")
                && !WetSurfaces.IsWettable("Road_Paint"), "wettable names: roads and pavements yes, bricks and lane paint no");
        }

        private static void Rules()
        {
            float w = WeatherRules.Step(0f, true, 10f);
            SelfTests.Check(Mathf.Abs(w - 10f / WeatherRules.RiseSeconds) < 0.001f, "wetness rises while raining");
            SelfTests.Check(WeatherRules.Step(0f, true, WeatherRules.RiseSeconds) >= 1f, "soaked after " + WeatherRules.RiseSeconds + " s of rain");
            SelfTests.Check(WeatherRules.RiseSeconds * 4f < WeatherRules.DrySeconds, "wetness rises quickly and falls slowly");
            SelfTests.Check(Mathf.Abs(WeatherRules.Step(1f, false, 90f) - 0.5f) < 0.001f, "half dry after 90 s");
            SelfTests.Check(WeatherRules.Step(1f, false, WeatherRules.DrySeconds) <= 0f && Mathf.Approximately(WeatherRules.DrySeconds, 180f),
                "dry again after 3 in-game minutes");
            SelfTests.Check(WeatherRules.StateFor(true, 0f) == WeatherKind.Raining && WeatherRules.StateFor(false, 0.3f) == WeatherKind.Wet
                && WeatherRules.StateFor(false, 0f) == WeatherKind.Dry, "states: Raining, then Wet, then Dry");
        }

        /// <summary>No rain in any building, on any of its floors, and none kept away outside of it.</summary>
        private static void Roofs()
        {
            Island.IslandBuilding[] all = Island.IslandData.Current.buildings;
            int wetInside = 0;
            int dryOutside = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Island.IslandBuilding b = all[i];
                for (int floor = 0; floor < b.floors; floor++)
                {
                    for (int k = 0; k < 9; k++)
                    {
                        Vector3 at = new Vector3((k % 3 - 1) * (b.width * 0.5f - 0.3f), floor * b.floorHeight + 1.2f, -0.3f - k / 3 * 0.5f * (b.depth - 0.6f));
                        wetInside += RainRoofs.Covers(b.World(at)) ? 0 : 1;
                    }
                }
                dryOutside += RainRoofs.Covers(b.World(new Vector3(0f, b.Height + 1f, -b.depth * 0.5f))) ? 1 : 0;
            }
            SelfTests.Check(all.Length > 100 && wetInside == 0, "no rain in any of the " + all.Length + " buildings (" + wetInside + " wet places)");
            SelfTests.Check(dryOutside == 0, "rain does fall on the roofs (" + dryOutside + " stay dry)");
            IReadOnlyList<Transit.BusStop> stops = Transit.BusLine.City.stops;
            SelfTests.Check(stops.Count > 0 && !RainRoofs.Covers(stops[0].Waiting + Vector3.up * 5f), "rain falls in the street");
        }

        /// <summary>A car stays dry indoors, stays wet for a while when it drives in wet, and dries as before in the open air.</summary>
        private static void Cars()
        {
            CarRain dry = CarRain.Now(true, 1f, true);
            Steps(ref dry, true, true, 60f);
            SelfTests.Check(dry.glass == 0f && dry.paint == 0f, "a car in a garage gets no rain");
            CarRain car = CarRain.Now(false, 0f, false);
            Steps(ref car, true, false, 30f);
            SelfTests.Check(car.glass >= 1f && car.paint >= 1f, "a car in the rain gets wet all over");
            CarRain inside = car;
            float clock = inside.falling;
            Steps(ref inside, true, true, 30f);
            SelfTests.Check(inside.glass > 0.7f && inside.paint > 0.8f && inside.falling == clock, "driven in wet it stays wet, without new drops (" + inside.glass.ToString("F2") + ")");
            Steps(ref inside, true, true, 160f);
            SelfTests.Check(inside.glass == 0f && inside.paint == 0f, "and dries slowly");
            Steps(ref car, false, false, 24f);
            SelfTests.Check(car.glass > 0f && Mathf.Abs(car.paint - (1f - 24f / WeatherRules.DrySeconds)) < 0.02f, "outside the paint dries as slowly as the street");
            Steps(ref car, false, false, 3f);
            SelfTests.Check(car.glass == 0f, "outside the windows are dry after " + CarRain.GlassDry + " s");
            CarRain fast = CarRain.Now(true, 1f, false);
            CarRain still = fast;
            for (int i = 0; i < 100; i++)
            {
                fast.Step(true, false, 30f, 0.05f);
                still.Step(true, false, 0f, 0.05f);
            }
            SelfTests.Check(fast.up > 1f && fast.side > still.side * 3f && fast.down < still.down && still.up == 0f, "wind at speed pushes the drops up the windscreen and back along the sides");
        }

        private static void Steps(ref CarRain rain, bool raining, bool covered, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f)
            {
                rain.Step(raining, covered, 0f, 0.05f);
            }
        }

        private static void SceneObject()
        {
            GameObject root = GameObject.Find(WeatherSetup.RootName);
            SelfTests.Check(root != null, "Weather object in the scene (City/Weather/Build Weather)");
            if (root == null)
            {
                return;
            }
            SelfTests.Check(root.GetComponent<NetworkObject>() != null && root.GetComponent<WeatherState>() != null, "weather is an in-scene NetworkObject");
            SelfTests.Check(root.GetComponent<WetSurfaces>() != null && root.GetComponent<RainEffect>() != null, "wet surfaces and rain components present");

            SerializedObject state = new SerializedObject(root.GetComponent<WeatherState>());
            InputActionAsset controls = state.FindProperty("controls").objectReferenceValue as InputActionAsset;
            InputAction toggle = controls != null ? controls.FindAction("System/DebugToggleRain", false) : null;
            bool f8 = false;
            for (int i = 0; toggle != null && i < toggle.bindings.Count; i++)
            {
                f8 |= toggle.bindings[i].path == "<Keyboard>/f8";
            }
            SelfTests.Check(f8, "F8 toggles rain through the Input Actions asset");

            SerializedObject rain = new SerializedObject(root.GetComponent<RainEffect>());
            Material drop = rain.FindProperty("dropMaterial").objectReferenceValue as Material;
            SelfTests.Check(drop != null && !SelfTestsMap.IsBroken(drop) && drop.GetTexture("_BaseMap") != null, "rain material generated and compiling");
            SelfTests.Check(RainEffect.MaxDrops[0] == 0 && RainEffect.MaxDrops[1] > 0 && RainEffect.MaxDrops[2] <= 1000, "no rain particles on Low, a cheap amount on Medium/High");
        }

        /// <summary>Play mode, as Host. Leaves the weather dry and the quality level as it was.</summary>
        public static void RunPlay()
        {
            WeatherState weather = WeatherState.Instance;
            WetSurfaces surfaces = Object.FindAnyObjectByType<WetSurfaces>();
            RainEffect rain = Object.FindAnyObjectByType<RainEffect>();
            SelfTests.Check(weather != null && surfaces != null && rain != null, "weather, wet surfaces and rain running");
            if (weather == null || surfaces == null || rain == null)
            {
                return;
            }
            SelfTests.Check(weather.IsSpawned && weather.IsServer, "weather is spawned and this machine is the server");
            SelfTests.Check(ReferenceEquals(WeatherService.Current, weather), "WeatherService points at the synced weather");

            if (!weather.IsRaining && weather.Wetness == 0f)
            {
                SelfTests.Check(surfaces.AppliedWetness == 0f && Shader.GetGlobalFloat(WetSurfaces.CityWetnessId) == 0f, "roads are dry at the start");
            }
            Material road = HighAsphalt();
            Color dryColor = road != null ? road.GetColor("_BaseColor") : Color.black;
            float drySmooth = road != null ? road.GetFloat("_Smoothness") : 0f;
            SelfTests.Check(road != null && drySmooth <= DryMaxSmoothness, "High asphalt has its dry gloss (" + drySmooth.ToString("F2") + ")");

            // Rain: wetness rises quickly, the road darkens and shines (High).
            weather.SetRaining(true);
            weather.Advance(10f);
            float rising = weather.Wetness;
            weather.Advance(WeatherRules.RiseSeconds);
            surfaces.Apply(weather.Wetness);
            SelfTests.Check(rising > 0.3f && weather.Wetness >= 1f && weather.State == WeatherKind.Raining, "wetness rises while raining (" + rising.ToString("F2") + " after 10 s, then 1)");
            SelfTests.Check(road != null && road.GetColor("_BaseColor").r < dryColor.r * 0.8f && road.GetFloat("_Smoothness") > drySmooth + 0.1f, "wet High road is darker and glossier");
            Agree(weather, "raining");

            // After the rain: Wet, falling slowly, then Dry with the original look back.
            weather.SetRaining(false);
            weather.Advance(60f);
            float falling = weather.Wetness;
            SelfTests.Check(weather.State == WeatherKind.Wet && falling > 0.5f && falling < 1f, "wetness falls slowly after the rain (" + falling.ToString("F2") + " after 60 s)");
            Agree(weather, "drying");
            weather.Advance(WeatherRules.DrySeconds);
            surfaces.Apply(weather.Wetness);
            SelfTests.Check(weather.State == WeatherKind.Dry && weather.Wetness == 0f, "dry again after the rain");
            SelfTests.Check(road != null && road.GetColor("_BaseColor") == dryColor && Mathf.Approximately(road.GetFloat("_Smoothness"), drySmooth), "dry road looks exactly as before");
            Agree(weather, "dry");

            LowCosts(weather, surfaces, rain);
        }

        /// <summary>
        /// A client shows <c>StateFor(synced raining, synced wetness)</c>: it must equal the host's state, and the
        /// synced wetness must be within one sync step of the host's.
        /// </summary>
        private static void Agree(WeatherState weather, string when)
        {
            WeatherKind client = WeatherRules.StateFor(weather.SyncedRaining, weather.SyncedWetness);
            bool close = Mathf.Abs(weather.SyncedWetness - weather.Wetness) < WeatherState.SyncStep;
            SelfTests.Check(client == weather.State && close, "host and client agree while " + when + " (" + weather.State + " / " + client + ")");
        }

        /// <summary>Raining on Low adds no particles, materials or meshes.</summary>
        private static void LowCosts(WeatherState weather, WetSurfaces surfaces, RainEffect rain)
        {
            int original = QualitySettings.GetQualityLevel();
            QualityMaterials swapper = Object.FindAnyObjectByType<QualityMaterials>();
            QualitySettings.SetQualityLevel(0, true);
            if (swapper != null)
            {
                swapper.Apply(QualityTier.Current);
            }
            int materials = Resources.FindObjectsOfTypeAll<Material>().Length;
            int combined = LowCombined.Count;
            weather.SetRaining(true);
            weather.Advance(WeatherRules.RiseSeconds);
            surfaces.Apply(weather.Wetness);
            InvokeLateUpdate(rain);
            SelfTests.Check(!rain.Emitting && (rain.System == null || rain.System.particleCount == 0), "no rain particles on Low");
            SelfTests.Check(Resources.FindObjectsOfTypeAll<Material>().Length == materials && LowCombined.Count == combined,
                "wet Low adds no materials or meshes (only the shader tint)");
            SelfTests.Check(Mathf.Approximately(Shader.GetGlobalFloat(WetSurfaces.CityWetnessId), 1f), "Low combined meshes get the wet tint");

            weather.SetRaining(false);
            weather.Advance(WeatherRules.DrySeconds);
            surfaces.Apply(0f);
            QualitySettings.SetQualityLevel(original, true);
            if (swapper != null)
            {
                swapper.Apply(QualityTier.Current);
            }
        }

        private static void InvokeLateUpdate(RainEffect rain)
        {
            System.Reflection.MethodInfo late = typeof(RainEffect).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            late.Invoke(rain, null);
        }

        private static Material HighAsphalt()
        {
            QualityMaterials swapper = Object.FindAnyObjectByType<QualityMaterials>();
            if (swapper == null || swapper.Library == null)
            {
                return null;
            }
            for (int i = 0; i < swapper.Library.Entries.Count; i++)
            {
                QualityMaterialLibrary.Entry e = swapper.Library.Entries[i];
                if (e.low != null && e.low.name == "Asphalt")
                {
                    return e.high;
                }
            }
            return null;
        }
    }
}

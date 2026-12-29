using System.Globalization;
using CityGame.Core.EditorTools;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>The outside of every model: sizes, wheels inside the arches, levels of detail and their triangles, dents and paint.</summary>
    public static class SelfTestsCarBodies
    {
        private const int MostHigh = 9000;
        private const int MostSimple = 2600;
        private const int MostFar = 1000;

        public static void Run()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            for (int i = 0; i < config.models.Length; i++)
            {
                VehicleModelConfig model = config.models[i];
                VehicleModelMeshes meshes = VehicleModelMeshes.Get(i, VehiclePaints.Default(model));
                Sizes(model, meshes);
                Wheels(model, meshes);
                Triangles(model, meshes);
                Dents(model, meshes);
            }
            Levels();
            SelfTests.Check(VehiclePaints.Count == VehiclePaints.Names.Length && VehiclePaints.Count >= 16, "paint: " + VehiclePaints.Count + " colours, each with a name");
            SelfTests.Check(VehiclePaints.Name(6) == "Red" && VehiclePaints.Default(config.Model(config.ModelIndex("velcore_fulmine"))) == 6, "paint: stored numbers did not move, the supercar is red by itself");
        }

        private static void Sizes(VehicleModelConfig model, VehicleModelMeshes meshes)
        {
            for (int d = 0; d < VehicleModelMeshes.Details; d++)
            {
                CarBodyMesh body = meshes.Body((CarDetail)d);
                float half = WheelFitCheck.HalfWidth(body);
                Bounds b = body.mesh.bounds;
                bool whole = true;
                for (int i = 0; i < body.vertices.Length; i++)
                {
                    Vector3 v = body.vertices[i];
                    whole &= !float.IsNaN(v.x + v.y + v.z) && !float.IsInfinity(v.x + v.y + v.z);
                }
                bool size = Mathf.Abs(half * 2f - model.width) < 0.04f && Mathf.Abs(b.size.z - model.length) < 0.12f && b.max.y > model.height - 0.02f && b.max.y < model.height + 0.14f;
                SelfTests.Check(whole && size, "bodies: " + model.id + " " + (CarDetail)d + " is as large as the config says (" + (half * 2f).ToString("0.00", CultureInfo.InvariantCulture) + " x "
                    + b.size.z.ToString("0.00", CultureInfo.InvariantCulture) + " x " + b.max.y.ToString("0.00", CultureInfo.InvariantCulture) + " m)");
            }
            VehicleStyle s = meshes.style;
            SelfTests.Check((model.IsTrailer || Mathf.Abs((s.frontAxleZ - s.rearAxleZ) / model.wheelbase - 1f) < 0.01f) && Mathf.Abs(s.wheelX * 2f / model.track - 1f) < 0.05f,
                "bodies: " + model.id + " is drawn with the wheelbase and, within 5 %, the track of the config (" + (s.wheelX * 2f).ToString("0.00", CultureInfo.InvariantCulture) + " m)");
        }

        private static void Wheels(VehicleModelConfig model, VehicleModelMeshes meshes)
        {
            float[] steers = { 0f, 0.5f, 1f, -1f };
            float[] travels = { 0f, CarBodyShape.Travel, -CarBodyShape.Travel };
            for (int d = (int)CarDetail.Simple; d <= (int)CarDetail.High; d++)
            {
                WheelFitCheck.Result worst = new WheelFitCheck.Result { sideways = 1f, above = 1f, hood = 1f };
                for (int i = 0; i < steers.Length; i++)
                {
                    for (int k = 0; k < travels.Length; k++)
                    {
                        WheelFitCheck.Result r = WheelFitCheck.Measure(meshes, (CarDetail)d, steers[i], model.max_steer_deg, travels[k]);
                        worst.sideways = Mathf.Min(worst.sideways, r.sideways);
                        worst.above = Mathf.Min(worst.above, r.above);
                        worst.hood = Mathf.Min(worst.hood, r.hood);
                    }
                }
                // The wheels of a tractor turn beside its body, not in an arch.
                SelfTests.Check(meshes.style.Open ? worst.sideways >= 0f : worst.Fits, "wheels: " + model.id + " " + (CarDetail)d + " stay inside the body at rest, pushed in and at full lock (" + Cm(worst.sideways) + " beside, " + Cm(worst.above)
                    + " under the arch, " + Cm(worst.hood) + " under the hood)");
            }
        }

        private static string Cm(float metres)
        {
            return (metres * 100f).ToString("0.0", CultureInfo.InvariantCulture) + " cm";
        }

        private static void Triangles(VehicleModelConfig model, VehicleModelMeshes meshes)
        {
            int high = meshes.TrianglesAt(CarDetail.High);
            int simple = meshes.TrianglesAt(CarDetail.Simple);
            int far = meshes.TrianglesAt(CarDetail.Far);
            SelfTests.Check(high <= MostHigh && simple <= MostSimple && far <= MostFar && far < simple && simple < high, "bodies: " + model.id + " has " + high + " / " + simple + " / " + far + " triangles");
        }

        /// <summary>A dent moves points that lie together by the same amount, and never outwards.</summary>
        private static void Dents(VehicleModelConfig model, VehicleModelMeshes meshes)
        {
            VehicleStyle s = meshes.style;
            CarBodyMesh body = meshes.Body(CarDetail.Simple);
            bool inwards = true;
            for (int i = 0; i < body.vertices.Length; i++)
            {
                Vector3 v = body.vertices[i];
                Vector3 hit = VehicleVisual.Dented(v, s, 1f, 1f, 1f, 1f);
                inwards &= Mathf.Abs(hit.x) <= Mathf.Abs(v.x) + 1e-4f && Mathf.Abs(hit.z) <= Mathf.Abs(v.z) + 1e-4f && hit.y <= v.y + 1e-4f;
            }
            Vector3 door = new Vector3(s.halfWidth - 0.01f, (s.bottomY + s.beltY) * 0.5f, 0f);
            Vector3 nose = new Vector3(0f, 0.5f, s.halfLength);
            bool deep = door.x - VehicleVisual.Dented(door, s, 0f, 0f, 0f, 1f).x > 0.02f && nose.z - VehicleVisual.Dented(nose, s, 1f, 0f, 0f, 0f).z > 0.04f;
            SelfTests.Check(inwards && deep, "dents: the body of " + model.id + " is pushed in where it was hit, never out");
        }

        private static void Levels()
        {
            SelfTests.Check(CarDrawRules.Detail(GraphicsPreset.High, 5f) == CarDetail.High && CarDrawRules.Detail(GraphicsPreset.High, 50f) == CarDetail.Simple && CarDrawRules.Detail(GraphicsPreset.High, 200f) == CarDetail.Far,
                "detail: High has all three shapes, by distance");
            bool never = true;
            for (float d = 0f; d < 300f; d += 1f)
            {
                never &= CarDrawRules.Detail(GraphicsPreset.Low, d) != CarDetail.High && CarDrawRules.Detail(GraphicsPreset.Medium, d) != CarDetail.High;
            }
            SelfTests.Check(never && CarDrawRules.Detail(GraphicsPreset.Low, 5f) == CarDetail.Simple && CarDrawRules.Detail(GraphicsPreset.Medium, 5f) == CarDetail.Simple,
                "detail: Low and Medium never draw the detailed shape");
            SelfTests.Check(CarDrawRules.FarFrom(GraphicsPreset.Low) < CarDrawRules.FarFrom(GraphicsPreset.Medium) && CarDrawRules.FarFrom(GraphicsPreset.Medium) < CarDrawRules.FarFrom(GraphicsPreset.High),
                "detail: the lower the quality, the sooner a car gets its simplest shape");
            float edge = CarDrawRules.HighDistance - 0.3f;
            SelfTests.Check(CarDrawRules.Detail(GraphicsPreset.High, edge, CarDetail.Simple) == CarDetail.Simple && CarDrawRules.Detail(GraphicsPreset.High, edge, CarDetail.High) == CarDetail.High,
                "detail: a car on the edge keeps the shape it has");
            SelfTests.Check(CarDrawRules.SteerDegrees(1f, 36f) <= CarBodyShape.DrawnLock && Mathf.Approximately(CarDrawRules.SteerDegrees(0.5f, 20f), 10f), "wheels: drawn lock is at most " + CarBodyShape.DrawnLock + " degrees");
        }
    }
}

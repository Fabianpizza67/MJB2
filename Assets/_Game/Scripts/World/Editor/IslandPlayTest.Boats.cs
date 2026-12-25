using System;
using System.Threading.Tasks;
using CityGame.Boats;
using CityGame.Life;
using CityGame.Settings;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>With ISLAND_SPOTS=boats in the environment: gets three boats, sits in them, sails, bumps into a pier and gets off again, with pictures.</summary>
    public static partial class IslandPlayTest
    {
        private static bool OnlyBoats => Environment.GetEnvironmentVariable("ISLAND_SPOTS") == "boats";

        private static async Task Sail(float push, float turn, float seconds)
        {
            BoatControls.TestHelm = new Vector2(push, turn);
            await Task.Delay((int)(seconds * 1000f));
            BoatControls.TestHelm = null;
        }

        /// <summary>A real car on the drag strip, driven by the test: the server sees it stand still, turns the lights on, and times it.</summary>
        private static async Task TryDragStrip(LifeWorld life)
        {
            CoastData d = CoastData.Current;
            Vehicles.VehicleService service = Vehicles.VehicleService.Current;
            Vehicles.VehicleEntry car = service.Create(life.Player(Me).owner, string.Empty, 0, 0, new Vector3(d.stripStart - 5f, 0.4f, d.stripZ - 3f), 90f, false);
            await Go(new Vector3(d.stripStart - 5f, 0.3f, d.stripZ - 0.8f), 180f);
            await Task.Delay(1000);
            string no = service.TryEnter(car.net, Me, 1);
            await Task.Delay(4000);
            Check(life.Races.StripLights > 0, "races: the lights of the drag strip (" + no + ") car at " + car.net.transform.position + ", " + car.net.Authority.State.SpeedKmh + " km/h, driver " + car.net.Seats.Driver + ", me " + Me);
            await Picture("drag-amber");
            await Until(() => life.Races.StripLights == Races.DragStrip.Green, "green", 9f);
            await Picture("drag-green");
            service.TryExit(car.net, Me, true);
            service.Remove(car);
            await Go(new Vector3(872f, 0.3f, -437f), 330f);
            await Picture("race-pits");
            Camera above = new GameObject("Above").AddComponent<Camera>();
            above.transform.SetPositionAndRotation(new Vector3(890f, 75f, -418f), Quaternion.Euler(90f, 0f, 0f));
            above.depth = 50f;
            await Task.Delay(300);
            await Picture("race-above");
            UnityEngine.Object.Destroy(above.gameObject);
            await Go(new Vector3(950f, 0.3f, -411f), 180f);
            await Picture("race-signs");
        }

        private static async Task TryBoats()
        {
            GraphicsSettings.Instance.SetPreset(GraphicsPreset.High);
            await Go(new Vector3(684f, 0.3f, 168f), 270f);
            await Task.Delay(1500);
            await Picture("boat-huts");
            LifeWorld life = LifeWorld.Current;
            await TryDragStrip(life);
            LifePlayer me = life.Player(Me);
            foreach (BoatSpec spec in BoatSpec.All)
            {
                Check(life.Boats.FreeBerth(spec, null, out BoatPose berth), "boats: a berth for " + spec.id);
                BoatEntry b = new BoatEntry { id = -900 - BoatSpec.IndexOf(spec.id), model = spec.id, paint = 1, owner = me.owner, fuel = spec.fuelLitres, pose = berth };
                b.net = BoatSpawning.Spawn(b);
                Check(b.net != null && b.net.IsSpawned, "boats: " + spec.id + " is in the world");
                Vector3 pier = BoatWorld.OutSpot(b);
                Check(pier.y > MapLayout.WaterLevel, "boats: from its berth one steps onto the pier (" + spec.id + ") " + pier);
                Vector3 look = b.At - pier;
                await Go(pier, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
                await Task.Delay(400);
                await Picture("boat-" + spec.id);
                string no = life.Boats.Enter(Me, b);
                await Task.Delay(500);
                if (spec.walkers > 0)
                {
                    await Picture("boat-" + spec.id + "-deck");
                    no = life.Boats.Use(Me, b, YachtPlan.Helm);
                    await Task.Delay(500);
                }
                Check(Player.Mount is BoatMount && BoatNet.Local == b.net, "boats: sits at the helm of " + spec.id + ": " + no);
                await Picture("boat-" + spec.id + "-aboard");
                Vector3 from = b.At;
                await Sail(-1f, 0f, 4f);
                Check((b.At - from).magnitude > 0.4f, "boats: " + spec.id + " leaves the berth: " + (b.At - from).magnitude + " m");
                BoatPose sea = new BoatPose { x = 0f, z = CoastData.Limits.yMin + 40f, yaw = 90f };
                b.net.ServerPlace(sea);
                await Sail(1f, 0.3f, 6f);
                Check((b.At - new Vector3(sea.x, b.At.y, sea.z)).magnitude > spec.topSpeed * 1.5f, "boats: " + spec.id + " sails: " + (b.At - new Vector3(sea.x, b.At.y, sea.z)).magnitude + " m");
                Check((Player.transform.position - b.net.transform.position).magnitude < spec.length, "boats: the player is on board of " + spec.id);
                await Picture("boat-" + spec.id + "-sea");
                // Straight at a pier from the side: it never comes on the other side.
                b.net.ServerPlace(new BoatPose { x = 715f, z = 194f, yaw = 180f });
                await Sail(1f, 0f, 8f);
                Check(b.pose.z > 180.5f, "boats: a pier stops " + spec.id + ": z " + b.pose.z);
                b.pose.speed = 0f;
                b.net.ServerPlace(berth);
                await Task.Delay(300);
                b.crew = b.net.Crew;
                life.PutBeside(Me, BoatWorld.OutSpot(b));
                b.net.ServerCrew(BoatCrew.None);
                await Task.Delay(700);
                Check(Player.Mount == null && Player.transform.position.y > MapLayout.WaterLevel - 0.1f, "boats: stands on the pier again: " + Player.transform.position);
                if (spec.id == "rowboat")
                {
                    b.net.ServerPlace(new BoatPose { x = 745f, z = 168f });
                    b.net.ServerCapsize();
                    await Task.Delay(3000);
                    Check(Vector3.Dot(b.net.transform.up, Vector3.down) > 0.8f, "boats: a capsized boat lies upside down");
                }
                b.net.NetworkObject.Despawn(true);
            }
        }
    }
}

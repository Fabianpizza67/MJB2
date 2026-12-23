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

        private static async Task TryBoats()
        {
            GraphicsSettings.Instance.SetPreset(GraphicsPreset.High);
            await Go(new Vector3(684f, 0.3f, 168f), 270f);
            await Task.Delay(1500);
            await Picture("boat-huts");
            LifeWorld life = LifeWorld.Current;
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
                b.seats = b.net.Seats;
                life.PutBeside(Me, BoatWorld.OutSpot(b));
                b.net.ServerSeats(Vehicles.VehicleSeats.None);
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

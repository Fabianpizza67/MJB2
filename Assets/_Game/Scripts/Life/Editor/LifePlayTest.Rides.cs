using System.Threading.Tasks;
using CityGame.Medical;
using CityGame.Player;
using CityGame.Town;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>A whole ride to the prison and one to the hospital as the passenger sees them: the view hangs still in the car, and there is an inside.</summary>
    public static partial class LifePlayTest
    {
        private static async Task Rides()
        {
            Vector3 street = new Vector3(231f, 0.3f, 24f);
            Life.config.law.new_player_minutes = 0;
            Life.config.medical.new_player_minutes = 0;
            Life.Of(Mine.owner).onlineSeconds = 100000d;
            await GoTo(street, 0f);
            await Task.Delay(1500);
            Life.Detain(Mine.owner, "play test", 30f, "test", false);
            Check(Mine.Riding, "ride: the police take somebody along");
            await Until(() => Mine.rideSeat == RideSeat.Beside, "an officer beside them", 90f);
            await Task.Delay(600);
            await Picture("ride-beside");
            await Until(() => Mine.rideSeat == RideSeat.Back, "in the police car", 60f);
            await Task.Delay(5000);
            await InCar("police");
            await Hurry(() => !Mine.Riding, "at the prison");
            await Task.Delay(1200);
            Check(LawRooms.InPrisonBlock(Player.transform.position) && !Mine.cuffed, "ride: in the cell afterwards");
            Life.Release(Mine.owner, "You are free to go.");
        }

        private static async Task ByAmbulance()
        {
            Life.config.medical.new_player_minutes = 0;
            Life.config.medical.npc_ambulance_after_seconds = 1f;
            Life.Of(Mine.owner).onlineSeconds = 100000d;
            await GoTo(new Vector3(300f, 0.3f, 24f), 0f);
            await Task.Delay(1500);
            CityGame.Health.PlayerHealth.Hurt(Me, 500f, "test");
            await Until(() => Life.Medical.BodyOf(Me).down, "on the ground", 10f);
            string was = string.Empty;
            await Until(() =>
            {
                TownRide r = Life.Town.RideOf(Me);
                string now = (r != null ? r.step + ", car " + (r.car != null) + ", medic " + (r.leader != null) : "no ride") + ", " + Mine.rideSeat + ", ready " + Life.Town.AmbulanceReady(Me) + ", down " + Life.Medical.BodyOf(Me).down;
                if (now != was)
                {
                    Debug.Log("RIDE " + Time.time.ToString("0.0") + " " + now);
                    was = now;
                }
                return Mine.rideSeat == RideSeat.Rolled;
            }, "on the stretcher", 100f);
            await Task.Delay(700);
            Transform root = Player.Mount.Vehicle;
            Debug.Log("RIDE rolled on " + (root.parent != null ? root.parent.name : "nothing") + ", eye " + root.InverseTransformPoint(Player.Mount.EyeAnchor.position) + ", camera " + root.InverseTransformPoint(Camera.main.transform.position)
                + ", yaw " + root.eulerAngles.y + " and camera " + Camera.main.transform.eulerAngles.y + ", medic " + root.InverseTransformPoint(Life.Town.Find(Mine.rideId).now.at) + ", " + Player.Mount.GetType().Name);
            await Picture("ride-stretcher");
            await Until(() => Mine.rideSeat == RideSeat.Stretcher, "in the ambulance", 60f);
            await Task.Delay(5000);
            await InCar("ambulance");
            await Hurry(() => Mine.bed >= 0, "in a hospital bed");
            Check(!Life.Medical.BodyOf(Me).down, "ride: helped in the hospital");
            Life.Medical.LeaveBed(Mine);
        }

        /// <summary>The rest of the way, faster than real.</summary>
        private static async Task Hurry(System.Func<bool> until, string what)
        {
            float from = Time.time;
            Time.timeScale = 4f;
            try
            {
                await Until(until, what, 150f);
            }
            finally
            {
                Time.timeScale = 1f;
            }
            Debug.Log("RIDE " + what + " after " + (Time.time - from).ToString("0") + " more seconds");
        }

        /// <summary>Straight on and to both sides, and how much the eye moves against the car in a few seconds.</summary>
        private static async Task InCar(string name)
        {
            PlayerView view = Player.GetComponent<PlayerView>();
            System.Reflection.FieldInfo turn = typeof(PlayerView).GetField("mountYaw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            float shakes = 0f;
            float metres = 0f;
            Vector3 was = Player.transform.position;
            Transform car = Player.Mount.Vehicle;
            Vector3 eye = car.InverseTransformPoint(Camera.main.transform.position);
            for (int i = 0; i < 120 && Mine.Riding; i++)
            {
                await Frames(1);
                shakes = Mathf.Max(shakes, Vector3.Distance(eye, car.InverseTransformPoint(Player.Mount.EyeAnchor.position)));
                metres += Vector3.Distance(was, Player.transform.position);
                was = Player.transform.position;
            }
            Check(shakes < 0.02f && metres > 1f, "ride: the view hangs still in the " + name + " car (" + shakes.ToString("0.000") + " m) while it drives (" + metres.ToString("0") + " m)");
            Check(Vector3.Distance(Player.transform.position, Life.Town.Find(Mine.rideId).now.at) < 6f, "ride: the server has them where the car is");
            foreach (float yaw in new[] { 0f, -70f, 70f, 140f })
            {
                turn.SetValue(view, yaw);
                await Picture("ride-" + name + yaw.ToString("0"));
            }
            turn.SetValue(view, 0f);
        }
    }
}

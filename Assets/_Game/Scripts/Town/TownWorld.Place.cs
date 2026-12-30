using CityGame.Rides;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>Where a vehicle of the town stands: its place along the lanes, on the ground, and the box that others bump into.</summary>
    public sealed partial class TownWorld
    {
        private void MakeBody(TownAgent a, DriveBrain b)
        {
            if (b.bike || !Application.isPlaying)
            {
                return;
            }
            b.body = Box(a, VehicleTuning.Clearance, new Vector3(b.width, b.height, b.length));
        }

        /// <summary>What players and their cars bump into.</summary>
        private BoxCollider Box(TownAgent a, float low, Vector3 size)
        {
            GameObject go = new GameObject("TownVehicle");
            Object.DontDestroyOnLoad(go);
            Rigidbody rigid = go.AddComponent<Rigidbody>();
            rigid.isKinematic = true;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, low + (size.y - low) * 0.5f, 0f);
            box.size = new Vector3(size.x - 0.04f, size.y - low, size.z - 0.04f);
            VehiclePhysicsWorld.RegisterVehicle(box, 0);
            bodies[box.GetInstanceID()] = a;
            return box;
        }

        private void Unbox(ref BoxCollider box)
        {
            if (box != null)
            {
                bodies.Remove(box.GetInstanceID());
                VehiclePhysicsWorld.UnregisterVehicle(box);
                Object.Destroy(box.gameObject);
                box = null;
            }
        }

        private void EndDrive(DriveBrain b)
        {
            b.holds = null;
            b.then = null;
            Unbox(ref b.body);
            if (b.tow != null)
            {
                Unbox(ref b.tow.body);
            }
        }

        // ---------------------------------------------------------------- where the wheels are

        private static Vector2 PointAt(DriveBrain b, float s)
        {
            float from = b.before != null ? b.before.skip : 0f;
            if (s < from && b.before != null)
            {
                return b.before.At(b.before.length + s - from);
            }
            return s > b.on.length && b.next != null ? b.next.At(s - b.on.length + b.on.skip) : b.on.At(s);
        }

        private void Pose(TownAgent a, DriveBrain b, float dt)
        {
            Vector2 front = PointAt(b, b.s - b.frontOver);
            Vector2 rear = PointAt(b, b.s - b.frontOver - b.wheelbase);
            Vector2 way = front - rear;
            way = way.sqrMagnitude > 0.001f ? way.normalized : Vector2.up;
            Vector2 left = new Vector2(-way.y, way.x) * b.aside;
            Vector2 middle = (front + rear) * 0.5f + left;
            a.now.yaw = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg + (b.wantAside - b.aside) * -2.2f * Mathf.Clamp01(b.speed * 0.3f);
            a.now.speed = b.speed;
            a.now.at.x = middle.x;
            a.now.at.z = middle.y;
            Settle(a, b, dt);
            if (b.tow != null)
            {
                Pull(a, b.tow, b.ghost);
            }
        }

        private static void Settle(TownAgent a, DriveBrain b, float dt)
        {
            if ((b.feelIn -= dt) <= 0f)
            {
                b.feelIn = 0.1f;
                if (StandSpots.Floor(new Vector3(a.now.at.x, Mathf.Max(a.now.at.y, 0f), a.now.at.z), 1.3f, 2.5f, out float y))
                {
                    b.floor = y;
                }
            }
            a.now.at.y = dt >= 1f ? b.floor : Mathf.MoveTowards(a.now.at.y, b.floor, Mathf.Max(1f, b.speed * 0.4f) * dt);
            if (b.body != null)
            {
                b.body.enabled = !b.ghost;
                b.body.transform.SetPositionAndRotation(a.now.at, Quaternion.Euler(0f, a.now.yaw, 0f));
            }
        }
    }
}

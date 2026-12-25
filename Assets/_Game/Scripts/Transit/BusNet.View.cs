using CityGame.Audio;
using CityGame.Boats;
using CityGame.Rides;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>How a bus looks and sounds: shared meshes, doors that slide, wheels that turn, signs outside and inside.</summary>
    public sealed partial class BusNet
    {
        private const float DoorSeconds = 1.1f;
        private const float NearMetres = 45f;

        private readonly Transform[] wheels = new Transform[4];
        private Transform frontDoor;
        private Transform middleDoor;
        private GameObject inside;
        private Light cabin;
        private TMPro.TextMeshPro front;
        private TMPro.TextMeshPro side;
        private TMPro.TextMeshPro ceiling;
        private int signFor = -1;
        private int ceilingFor = -1;
        private float open;
        private bool wasOpen;
        private float turned;
        private float slow;
        private CarLoop motor;
        private AudioSource sounds;

        private void BeginView()
        {
            Part("Shell", BusMesh.Shell, true).layer = CityLayers.Props;
            inside = Part("Inside", BusMesh.Inside, false);
            inside.layer = CityLayers.Props;
            Part("Lamps", BusMesh.Lamps, false).layer = CityLayers.Props;
            frontDoor = Part("FrontDoor", BusMesh.FrontDoor, false).transform;
            middleDoor = Part("MiddleDoor", BusMesh.MiddleDoor, false).transform;
            for (int i = 0; i < wheels.Length; i++)
            {
                GameObject wheel = Part("Wheel", BusMesh.Wheel, false);
                wheel.transform.localPosition = new Vector3((i & 1) == 0 ? -1.09f : 1.09f, BusMesh.WheelRadius, i < 2 ? BusBody.Spec.front : BusBody.Spec.rear);
                wheels[i] = wheel.transform;
            }
            front = WorldSign.Make(transform, string.Empty, transform.TransformPoint(new Vector3(0f, 2.62f, 4.63f)), transform.eulerAngles.y, 0.26f);
            side = WorldSign.Make(transform, string.Empty, transform.TransformPoint(new Vector3(1.22f, 2.58f, 1.9f)), transform.eulerAngles.y + 90f, 0.17f);
            ceiling = WorldSign.Make(transform, string.Empty, transform.TransformPoint(new Vector3(0f, 2.5f, 2.6f)), transform.eulerAngles.y + 180f, 0.13f);
            front.color = side.color = ceiling.color = new Color(1f, 0.72f, 0.16f);
            open = doors.Value ? 1f : 0f;
            wasOpen = doors.Value;
            motor = new CarLoop(gameObject, 4f, 55f, 90);
        }

        private GameObject Part(string name, Mesh mesh, bool shadows)
        {
            GameObject part = IslandWorld.MeshObject(transform, name, mesh, IslandWorld.Material, shadows);
            part.layer = CityLayers.Props;
            return part;
        }

        private void Sound(AudioClip clip, float volume)
        {
            if (sounds == null)
            {
                sounds = CarLoop.Make(gameObject, false, 5f, 70f, 95);
            }
            sounds.PlayOneShot(clip, volume * GameAudio.Gain(SoundGroup.Effects));
        }

        protected override void Pose(float dt)
        {
            base.Pose(dt);
            BusDeck.Doors(Shape, doors.Value);
            if (frontDoor == null)
            {
                return;
            }
            if (wasOpen != doors.Value)
            {
                wasOpen = doors.Value;
                Sound(BusSounds.Doors, 0.8f);
            }
            float to = doors.Value ? 1f : 0f;
            if (open != to || dt == 0f)
            {
                open = Mathf.MoveTowards(open, to, dt / DoorSeconds);
                float slid = Mathf.SmoothStep(0f, 1f, open);
                frontDoor.localPosition = new Vector3(0.01f * slid, 0f, -1.02f * slid);
                middleDoor.localPosition = new Vector3(0.01f * slid, 0f, -1.42f * slid);
            }
            float speed = Shown.speed;
            if (Mathf.Abs(speed) > 0.01f)
            {
                turned = Mathf.Repeat(turned + speed * dt / BusMesh.WheelRadius * Mathf.Rad2Deg, 360f);
                Quaternion roll = Quaternion.Euler(turned, 0f, 0f);
                Quaternion steered = Quaternion.Euler(0f, Shown.steer, 0f) * roll;
                wheels[0].localRotation = wheels[1].localRotation = steered;
                wheels[2].localRotation = wheels[3].localRotation = roll;
            }
            motor.Play(BusSounds.Motor, (0.18f + 0.4f * Mathf.Clamp01(Mathf.Abs(speed) / 12f)) * GameAudio.Gain(SoundGroup.OtherEngines), 0.75f + Mathf.Abs(speed) * 0.07f);
            if ((slow -= dt) <= 0f)
            {
                slow = 0.25f;
                Signs();
            }
        }

        /// <summary>A few times per second: the texts, the light in the cabin, and the inside only close by.</summary>
        private void Signs()
        {
            int sign = off.Value ? 1 : 0;
            if (sign != signFor)
            {
                signFor = sign;
                front.text = side.text = off.Value ? "Not in service" : BusLine.Name + "  Island line";
            }
            int say = stopped.Value >= 0 ? stopped.Value : 100 + next.Value;
            if (say != ceilingFor)
            {
                ceilingFor = say;
                ceiling.text = (stopped.Value >= 0 ? "This is " : "Next stop: ") + BusLine.City.stops[say % 100].name;
            }
            bool mine = Local == this;
            Camera eye = Camera.main;
            bool near = mine || eye != null && (eye.transform.position - transform.position).sqrMagnitude < NearMetres * NearMetres;
            if (inside.activeSelf != near)
            {
                inside.SetActive(near);
                ceiling.gameObject.SetActive(near);
            }
            if (mine && cabin == null)
            {
                GameObject go = new GameObject("Cabin");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 2.3f, 0f);
                cabin = go.AddComponent<Light>();
                cabin.type = LightType.Point;
                cabin.range = 7f;
                cabin.intensity = 1.6f;
                cabin.color = new Color(1f, 0.96f, 0.88f);
                cabin.shadows = LightShadows.None;
            }
            if (cabin != null && cabin.enabled != mine)
            {
                cabin.enabled = mine;
            }
        }
    }
}

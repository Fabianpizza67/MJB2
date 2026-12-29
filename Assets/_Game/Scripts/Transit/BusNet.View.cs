using CityGame.Audio;
using CityGame.Boats;
using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.Rides;
using CityGame.Settings;
using CityGame.Town.Scene;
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
        private const float ScreenMetres = 16f;

        /// <summary>From how close the driver of the computer is a real person, and a simple shape: Low, Medium, High.</summary>
        private static readonly float[] PersonMetres = { 13f, 34f, 38f };
        private static readonly float[] ShapeMetres = { 28f, 45f, 45f };

        private readonly Transform[] wheels = new Transform[4];
        private Transform frontDoor;
        private Transform middleDoor;
        private GameObject inside;
        private Light cabin;
        private TMPro.TextMeshPro front;
        private TMPro.TextMeshPro side;
        private BusScreens screens;
        private BusDash dash;
        private SeatedFigure person;
        private bool manned;
        private float eyeMetres = 1000f;
        private int signFor = -1;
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
            screens = new BusScreens(transform);
            dash = new BusDash(transform);
            front.color = side.color = new Color(1f, 0.72f, 0.16f);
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
            dash.Move(this, dt);
            Man();
            motor.Play(BusSounds.Motor, (0.18f + 0.4f * Mathf.Clamp01(Mathf.Abs(speed) / 12f)) * GameAudio.Gain(SoundGroup.OtherEngines), 0.75f + Mathf.Abs(speed) * 0.07f);
            if ((slow -= dt) <= 0f)
            {
                slow = 0.25f;
                Signs();
            }
        }

        /// <summary>While no player drives, somebody of the bus company does. A bus out of service is empty.</summary>
        private void Man()
        {
            bool wanted = Driver == Nobody && !off.Value;
            if (wanted != manned)
            {
                manned = wanted;
                if (wanted)
                {
                    person = person ?? new SeatedFigure(transform, "BusDriver");
                    CharacterLooks looks = CharacterService.RandomLooks(new System.Random(number.Value * 37 + 5));
                    looks.uniform = CharacterMeshBuilder.Bus;
                    person.Sit(looks, BusBody.Driver, 0f, BusMount.AtWheel);
                }
                else
                {
                    person.Leave();
                }
            }
            if (manned)
            {
                int quality = (int)QualityTier.Current;
                float steer = Shown.steer;
                person.Show(eyeMetres, PersonMetres[quality], ShapeMetres[quality], steer > 14f ? 1 : steer < -14f ? -1 : 0);
            }
        }

        /// <summary>No rain falls through the roof around who rides along.</summary>
        private void StayDry()
        {
            if (Local == this)
            {
                RainEffect.DryRoom = transform;
                RainEffect.DryCentre = new Vector3(0f, (BusBody.Floor + BusBody.Roof) * 0.5f, (BusBody.Spec.nose + BusBody.Spec.back) * 0.5f);
                RainEffect.DryHalf = new Vector3(BusBody.HalfWidth, (BusBody.Roof - BusBody.Floor) * 0.5f, (BusBody.Spec.nose - BusBody.Spec.back) * 0.5f);
            }
            else if (RainEffect.DryRoom == transform)
            {
                RainEffect.DryRoom = null;
            }
        }

        /// <summary>A few times per second: the texts, the light in the cabin, and the inside only close by.</summary>
        private void Signs()
        {
            StayDry();
            int sign = off.Value ? -2 : BusLine.City.Destination(next.Value);
            if (sign != signFor)
            {
                signFor = sign;
                front.text = side.text = off.Value ? "Not in service" : BusLine.Name + "  " + BusLine.City.stops[sign].name;
            }
            bool mine = Local == this;
            Camera eye = Camera.main;
            eyeMetres = eye != null ? Vector3.Distance(eye.transform.position, transform.position) : 1000f;
            bool near = mine || eyeMetres < NearMetres;
            if (inside.activeSelf != near)
            {
                inside.SetActive(near);
            }
            bool close = mine || near && eyeMetres < ScreenMetres;
            screens.Show(close);
            screens.Refresh(this);
            dash.Show(close);
            dash.Refresh(this);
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

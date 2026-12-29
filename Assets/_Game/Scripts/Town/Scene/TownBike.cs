using CityGame.Bikes;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Core;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>A bike of the town with somebody on it who pedals.</summary>
    public sealed class TownBike : TownView, IAnimSource
    {
        private readonly SeatPose fit = new SeatPose();
        private MeshFilter frame;
        private Transform pedals;
        private GameObject lamps;
        private Transform tilt;
        private Transform rider;
        private BikeMount saddle;
        private bool sporty;
        private float turned;
        private float down;
        private Glance glance;

        public Transform Anchor => rider;
        public bool IsLocal => false;
        public CharacterModel Model { get; private set; }
        public override bool MakesSound => false;
        protected override float Follow => 9f;
        protected override float IdleFrom => AnimDistanceSettings.Far + 60f;
        public override Vector2 Footprint => new Vector2(0.7f, 1.8f);

        public void Shadows(bool on)
        {
            Model.SetShadows(on);
            frame.GetComponent<MeshRenderer>().shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        protected override void Made()
        {
            BikeSpec spec = BikeSpec.All[Mathf.Min(Look.variant, BikeSpec.All.Length - 1)];
            if (frame == null)
            {
                tilt = new GameObject("Tilt").transform;
                tilt.SetParent(transform, false);
                GameObject body = IslandWorld.MeshObject(tilt, "Bike", BikeMesh.Of(spec, Look.paint), IslandWorld.Material, true);
                body.layer = CityLayers.Props;
                frame = body.GetComponent<MeshFilter>();
                GameObject crank = IslandWorld.MeshObject(tilt, "Pedals", BikeMesh.Pedals, IslandWorld.Material, false);
                crank.layer = CityLayers.DetailSmall;
                crank.transform.localPosition = BikeMesh.Crank;
                pedals = crank.transform;
                lamps = IslandWorld.MeshObject(tilt, "Lamps", BikeMesh.Lamps, IslandWorld.Material, false);
                lamps.layer = CityLayers.Props;
                rider = new GameObject("Rider").transform;
                rider.SetParent(tilt, false);
                Model = CharacterModel.Create(rider, gameObject.layer);
            }
            if (saddle == null || sporty != spec.sporty)
            {
                if (saddle != null)
                {
                    Destroy(saddle.EyeAnchor.gameObject);
                }
                sporty = spec.sporty;
                saddle = new BikeMount(tilt, true, sporty);
            }
            frame.sharedMesh = BikeMesh.Of(spec, Look.paint);
            TownLook person = Look;
            person.variant = (byte)(TownWorld.FirstClothes + Look.seed % 200);
            Model.Show(TownFigure.LooksOf(person), true);
            saddle.Fit(Model.BodyType, Model.BaseScale, fit);
            down = 0f;
            glance.Begin(Time.time);
            CharacterAnimSystem.Register(this);
        }

        protected override void Gone()
        {
            CharacterAnimSystem.Unregister(this);
        }

        protected override void Show(float dt)
        {
            bool lies = Now.pose == TownPose.Down;
            glance.Step(Time.time, 0);
            down = Mathf.MoveTowards(down, lies ? 1f : 0f, dt * 3f);
            tilt.localRotation = Quaternion.Euler(0f, 0f, -78f * down);
            tilt.localPosition = new Vector3(0f, 0.2f * down, 0f);
            float speed = new Vector2(Velocity.x, Velocity.z).magnitude;
            turned = Mathf.Repeat(turned + (lies ? 0f : speed * 62f * dt), 360f);
            pedals.localRotation = Quaternion.Euler(turned, 0f, 0f);
            saddle.Pedal(turned, Mathf.Clamp01(1f - speed * 1.4f));
            bool dark = VehicleVisual.Night > VehicleLamps.DarkFrom;
            if (lamps.activeSelf != dark)
            {
                lamps.SetActive(dark);
            }
        }

        public void FillInputs(ref AnimInputs inputs)
        {
            inputs.grounded = true;
            inputs.lookYaw = transform.eulerAngles.y + glance.Yaw;
            inputs.lookPitch = glance.Pitch;
            inputs.seated = true;
            inputs.seatPosition = saddle.SeatPosition;
            inputs.seatYaw = saddle.SeatYaw;
            inputs.seatTurn = tilt.rotation;
            inputs.fit = fit;
        }
    }
}

using CityGame.World;
using CityGame.World.Coast;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>What a computer with a screen shows of a boat: the hull, and close by the inside, its light and the chain of the anchor.</summary>
    public sealed partial class BoatNet
    {
        private const float NearMetres = 40f;
        private const float DashMetres = 9f;
        private const float LookSeconds = 0.25f;
        private const float BumpSpeed = 1.1f;
        private const float SlapSpeed = 5f;
        private const float SlapRise = 1.1f;
        private const float EngineTurn = 26f;

        private static Mesh inside;
        private static Mesh chain;
        private static Mesh outboard;

        private GameObject insideObject;
        private GameObject chainObject;
        private Light cabin;
        private float lookIn;
        private Transform engine;
        private BoatOars oars;
        private BoatDash dash;
        private BoatVoice voice;
        private bool wasAnchored;
        private float lastSpeed;
        private float lastBow;
        private float slapIn;
        private float knock;

        /// <summary>Where the stroke of the oars is, 0 to 1.</summary>
        public float Stroke => oars != null ? oars.Phase : 0f;

        /// <summary>How fast the engine turns, 0 when it is off, up to 1.</summary>
        public float Revs
        {
            get
            {
                if (!Spec.UsesFuel || crew.Value.Driver == BoatCrew.Empty || helm.Value.fuel == 0 || capsized.Value)
                {
                    return 0f;
                }
                return Mathf.Clamp01(0.14f + 0.46f * Mathf.Abs(helm.Value.Push) + 0.36f * Mathf.Abs(shown.speed) / Spec.topSpeed);
            }
        }

        private void BeginView()
        {
            BoatSpec spec = Spec;
            BoatMesh.Show(transform, spec, paint.Value);
            voice = new BoatVoice(gameObject, spec);
            wasAnchored = anchored.Value;
            if (!spec.UsesFuel)
            {
                oars = new BoatOars(transform);
                return;
            }
            dash = new BoatDash(transform, spec);
            dash.Show(false);
            if (!Walkable)
            {
                outboard = outboard != null ? outboard : SmallBoatMesh.Outboard().ToMesh("Outboard");
                engine = IslandWorld.MeshObject(transform, "Engine", outboard, IslandWorld.Material, true).transform;
                engine.localPosition = SmallBoatMesh.Engine;
            }
            if (Walkable)
            {
                inside = inside != null ? inside : YachtMesh.Inside().ToMesh("Yacht inside");
                insideObject = IslandWorld.MeshObject(transform, "Inside", inside, IslandWorld.Material, false);
                chain = chain != null ? chain : YachtMesh.Chain().ToMesh("Anchor chain");
                chainObject = IslandWorld.MeshObject(transform, "Chain", chain, IslandWorld.Material, false);
                chainObject.SetActive(anchored.Value);
            }
        }

        private void UpdateView(float dt)
        {
            bool mine = Local == this;
            Water(dt);
            if (oars != null && !capsized.Value && oars.Move(transform, helm.Value.Push, helm.Value.Turn, dt))
            {
                voice.Once(BoatSounds.Oar, 0.5f);
            }
            if (engine != null)
            {
                engine.localRotation = Quaternion.Slerp(engine.localRotation, Quaternion.Euler(0f, -helm.Value.Turn * EngineTurn, 0f), 1f - Mathf.Exp(-6f * dt));
            }
            dash?.Move(this, shown.speed, shown.yaw, dt);
            voice.Move(Revs, shown.speed, mine, dt);
            if (wasAnchored != anchored.Value)
            {
                wasAnchored = anchored.Value;
                voice.Once(BoatSounds.Chain, 0.8f);
                if (wasAnchored)
                {
                    WaterEffects.Splash(transform.TransformPoint(new Vector3(0f, 0f, 7f)), 24, 0.4f, 2.6f, 0.2f);
                }
            }
            if ((lookIn -= dt) <= 0f)
            {
                lookIn = LookSeconds;
                Look(mine);
            }
        }

        /// <summary>The wake, the water behind the propeller, the bow that slaps on a wave and a bump against something.</summary>
        private void Water(float dt)
        {
            BoatSpec spec = Spec;
            Vector3 f = shown.Forward;
            Vector3 middle = new Vector3(shown.x, 0f, shown.z);
            Vector3 way = f * shown.speed + new Vector3(f.z, 0f, -f.x) * shown.slip;
            if (shown.speed != 0f)
            {
                WaterEffects.Touch(GetInstanceID(), WaterThing.Boat, middle + way.normalized * (spec.length * 0.36f), way, spec.width * (spec.UsesFuel ? 1f : 0.6f), 0f);
                if (spec.UsesFuel && helm.Value.push > 0 && shown.speed > 1.5f && CityGame.Settings.QualityTier.Current != CityGame.Settings.GraphicsPreset.Low)
                {
                    WaterEffects.Touch(~GetInstanceID(), WaterThing.Propeller, middle - f * (spec.length * 0.5f + 0.3f), way, spec.width * 0.4f, 0f);
                }
            }
            knock = Mathf.MoveTowards(knock, 0f, dt * 3f);
            slapIn -= dt;
            float bow = SeaWaves.At(shown.x + f.x * spec.length * 0.4f, shown.z + f.z * spec.length * 0.4f, SeaWaves.Clock);
            float rise = dt > 0f ? (bow - lastBow) / dt : 0f;
            lastBow = bow;
            if (shown.speed > SlapSpeed && rise > SlapRise && slapIn <= 0f)
            {
                slapIn = 0.7f;
                knock = Mathf.Max(knock, 0.35f);
                voice.Once(BoatSounds.Slap, Mathf.Clamp01(rise * 0.3f));
                WaterEffects.Splash(middle + f * (spec.length * 0.42f), Mathf.RoundToInt(10f * Mathf.Clamp(rise, 1f, 2.5f)), spec.width * 0.5f, 1.4f + rise, 0.2f);
            }
            float speed = pose.Value.speed;
            if (Mathf.Abs(speed - lastSpeed) > BumpSpeed && Mathf.Abs(speed) < Mathf.Abs(lastSpeed))
            {
                float hard = Mathf.Clamp01(Mathf.Abs(speed - lastSpeed) / 7f);
                knock = Mathf.Max(knock, 0.3f + hard);
                voice.Once(BoatSounds.Bump, 0.35f + 0.65f * hard);
                WaterEffects.Splash(middle + f * (spec.length * 0.5f * Mathf.Sign(lastSpeed)), 8 + Mathf.RoundToInt(20f * hard), spec.width * 0.5f, 1.2f + 2f * hard, 0.18f);
            }
            lastSpeed = speed;
        }

        /// <summary>What a steering wheel of the player at the helm feels: heavier with speed, the waves, and the knocks.</summary>
        public Vehicles.WheelForceSituation Feels(float angle, float lockAngle)
        {
            float part = Mathf.Clamp01(Mathf.Abs(shown.speed) / Spec.topSpeed);
            return new Vehicles.WheelForceSituation
            {
                speed = Mathf.Abs(shown.speed), align = -helm.Value.Turn * part * 0.35f, roughness = Mathf.Clamp01(SeaWaves.Height) * part * 0.5f, knock = Mathf.Clamp01(knock), wheelAngle = angle,
                lockAngle = lockAngle
            };
        }

        /// <summary>A few times per second: what is worth drawing from here.</summary>
        private void Look(bool mine)
        {
            Camera eye = Camera.main;
            dash?.Show(eye != null && (eye.transform.position - transform.position).sqrMagnitude < DashMetres * DashMetres);
            if (insideObject == null)
            {
                return;
            }
            bool near = mine || eye != null && (eye.transform.position - transform.position).sqrMagnitude < NearMetres * NearMetres;
            if (insideObject.activeSelf != near)
            {
                insideObject.SetActive(near);
            }
            if (chainObject.activeSelf != anchored.Value)
            {
                chainObject.SetActive(anchored.Value);
            }
            bool dark = DayNightCycle.Instance != null && DayNightCycle.Instance.LampFactor > 0.3f;
            if (mine && dark && cabin == null)
            {
                GameObject go = new GameObject("CabinLight");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0.1f, 2.5f, 0.2f);
                cabin = go.AddComponent<Light>();
                cabin.type = LightType.Point;
                cabin.range = 6f;
                cabin.intensity = 1.5f;
                cabin.color = new Color(1f, 0.93f, 0.8f);
                cabin.shadows = LightShadows.None;
            }
            if (cabin != null && cabin.enabled != (mine && dark))
            {
                cabin.enabled = mine && dark;
            }
        }
    }
}

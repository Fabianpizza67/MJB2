using CityGame.Characters.Animation;
using CityGame.Drugs;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Medical.UI
{
    /// <summary>
    /// What a head injury, shaking hands and the invented drugs do to the picture of the own player: blurred sight, a slowly moving camera and soft colours.
    /// Everything changes slowly: nothing ever flashes. With "less visual effects" in the settings only a little of it is left.
    /// </summary>
    public sealed class Senses : MonoBehaviour, Core.IVisualOnly
    {
        private const string Key = "graphics.reduceEffects";

        /// <summary>Seconds in which an effect comes or goes completely; long enough that nothing jumps.</summary>
        private const float FadeSeconds = 1.6f;

        private static int reduce = -1;

        /// <summary>The setting for people who do not like (or cannot take) moving pictures and strong colours.</summary>
        public static bool Reduce
        {
            get
            {
                reduce = reduce < 0 ? PlayerPrefs.GetInt(Key, 0) : reduce;
                return reduce == 1;
            }
            set
            {
                reduce = value ? 1 : 0;
                PlayerPrefs.SetInt(Key, reduce);
            }
        }

        /// <summary>0 sharp, 1 as blurred as it gets.</summary>
        public static float Blur { get; private set; }

        /// <summary>Added to the look and the field of view of the own camera, degrees.</summary>
        public static Quaternion Turn { get; private set; } = Quaternion.identity;
        public static float Fov { get; private set; }

        /// <summary>For the pictures of the editor: a drug (or minus a drug for the crash after it) without a player.</summary>
        public static int Preview { get; set; }

        private float boost;
        private float crash;
        private float wave;
        private int drug = 1;

        private void OnDisable()
        {
            Blur = 0f;
            Fov = 0f;
            Turn = Quaternion.identity;
        }

        /// <summary>Seconds that are left of something the server told a moment ago.</summary>
        private static float Left(float seconds, float ago)
        {
            return Mathf.Max(0f, seconds - ago);
        }

        private void Update()
        {
            BodyView body = LifeClient.Body;
            float ago = Time.unscaledTime - body.came;
            if (body.drug > 0)
            {
                drug = body.drug;
            }
            bool boosts = Left(body.boost, ago) > 0f || Preview > 0;
            bool crashes = !boosts && Left(body.crash, ago) > 0f || Preview < 0;
            drug = Preview != 0 ? Mathf.Abs(Preview) : drug;
            Step(boosts, crashes, Left(body.wave, ago) > 0f, body.blur * 0.01f, body.shake * 0.1f, Time.deltaTime);
        }

        private void Step(bool boosts, bool crashes, bool waves, float blur, float shake, float dt)
        {
            float step = Preview != 0 ? 1f : dt / FadeSeconds;
            boost = Mathf.MoveTowards(boost, boosts ? 1f : 0f, step);
            crash = Mathf.MoveTowards(crash, crashes ? 1f : 0f, step);
            wave = Mathf.MoveTowards(wave, waves ? 1f : 0f, step);
            float less = Reduce ? 0.35f : 1f;
            float t = Time.unscaledTime;
            // Withdrawal comes and goes like breathing, about once in eight seconds.
            float breathing = waves ? 0.65f + 0.35f * Mathf.Sin(t * 0.8f) : 1f;
            Blur = Mathf.MoveTowards(Blur, Mathf.Clamp01(Mathf.Max(blur * breathing, Preview < 0 ? 0.45f : 0f)) * (Reduce ? 0.6f : 1f), step);

            float sway = (boost * SwayOf(drug) + crash * 1.6f + wave * 1.2f) * less;
            float roll = Mathf.Sin(t * 0.55f) * sway;
            float yaw = Mathf.Sin(t * 0.41f + 1.3f) * sway * 0.35f;
            float pitch = Mathf.Sin(t * 0.63f + 0.4f) * sway * 0.3f;
            // Trembling hands: seen when something is pointed.
            bool aims = PlayerLife.Local != null && PlayerLife.Local.Status.Stance == Stance.Aim;
            float tremble = shake * (aims ? 0.3f : 0.06f) * less;
            pitch += (Mathf.PerlinNoise(t * 3.1f, 0.5f) - 0.5f) * tremble;
            yaw += (Mathf.PerlinNoise(0.5f, t * 2.7f) - 0.5f) * tremble;
            Turn = Quaternion.Euler(pitch, yaw, roll);
            Fov = (boost * WideOf(drug) + Mathf.Sin(t * 0.7f) * (boost * 3f + crash * 1.5f)) * less;
        }

        private static float SwayOf(int drug)
        {
            return drug == 1 ? 5f : drug == 2 ? 1.5f : 3f;
        }

        /// <summary>Zwirl makes everything wide, Grumm narrow like a tunnel, Lumo a bit of both.</summary>
        private static float WideOf(int drug)
        {
            return drug == 1 ? 14f : drug == 2 ? -9f : 6f;
        }

        // ---------------------------------------------------------------- colours

        private static Color ColourOf(int drug, float part)
        {
            switch (drug)
            {
                case 1: return Color.Lerp(new Color(0.95f, 0.3f, 0.65f), new Color(0.45f, 0.35f, 0.95f), part);
                case 2: return Color.Lerp(new Color(0.25f, 0.42f, 0.5f), new Color(0.35f, 0.32f, 0.5f), part);
                default: return Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(0.35f, 0.9f, 0.6f), part);
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || boost + crash + wave + Blur <= 0.01f)
            {
                return;
            }
            GUI.depth = 40;
            Paint();
        }

        /// <summary>Colours and haze over the whole screen.</summary>
        public void Paint()
        {
            float less = Reduce ? 0.35f : 1f;
            float t = Time.unscaledTime;
            if (boost > 0f)
            {
                Color colour = ColourOf(drug, 0.5f + 0.5f * Mathf.Sin(t * 0.6f));
                SoftShapes.Fill(Texture2D.whiteTexture, With(colour, 0.13f * boost * less));
                SoftShapes.Fill(SoftShapes.Frame, With(colour, 0.7f * boost * less));
                if (!Reduce)
                {
                    Bubbles(t, boost);
                }
            }
            float dull = Mathf.Max(crash, wave * 0.7f);
            if (dull > 0f)
            {
                SoftShapes.Fill(Texture2D.whiteTexture, With(new Color(0.32f, 0.34f, 0.3f), 0.2f * dull * less));
                SoftShapes.Fill(SoftShapes.Frame, With(new Color(0.06f, 0.07f, 0.05f), 0.8f * dull * less));
            }
            if (Blur > 0.01f)
            {
                // A thin haze on top of the smaller picture (AutoResolution): together that reads as eyes that cannot focus.
                SoftShapes.Fill(Texture2D.whiteTexture, new Color(0.8f, 0.8f, 0.8f, 0.09f * Blur));
                SoftShapes.Fill(SoftShapes.Frame, new Color(0f, 0f, 0f, 0.45f * Blur));
            }
        }

        private static Color With(Color colour, float alpha)
        {
            colour.a = alpha;
            return colour;
        }

        /// <summary>Big soft spots that drift through the view.</summary>
        private void Bubbles(float t, float strength)
        {
            for (int i = 0; i < 7; i++)
            {
                float size = SoftShapes.High * (0.16f + 0.05f * (i % 4));
                float x = Mathf.Repeat(i * 0.37f + t * (0.018f + 0.006f * (i % 3)), 1.2f) - 0.1f;
                float y = 0.5f + 0.42f * Mathf.Sin(t * (0.21f + 0.03f * i) + i * 1.9f);
                SoftShapes.Draw(new Rect(x * SoftShapes.Wide - size * 0.5f, y * SoftShapes.High - size * 0.5f, size, size), SoftShapes.Spot, With(ColourOf(drug, i / 6f), 0.24f * strength));
            }
        }
    }
}

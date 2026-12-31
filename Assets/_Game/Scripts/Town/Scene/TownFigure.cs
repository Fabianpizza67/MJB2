using CityGame.Audio;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Core;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>A person of the town on screen: the same body and the same movements as a player.</summary>
    public sealed class TownFigure : TownView, IAnimSource
    {
        private const int NaturalHair = 8;
        /// <summary>From this skin tone of the catalogue on.</summary>
        private const int DarkerSkin = 5;
        private CarLoop voice;
        /// <summary>No body yet: only a few are made in one frame.</summary>
        private bool waits = true;

        public Transform Anchor => transform;
        public bool IsLocal => false;
        public CharacterModel Model { get; private set; }
        public override bool MakesSound => Now.pose == TownPose.Talk && Distance < TownSounds.MurmurMetres;
        protected override float Follow => 9f;
        protected override float IdleFrom => AnimDistanceSettings.Far + 6f;
        public override Vector2 Footprint => Now.pose == TownPose.Down ? new Vector2(0.9f, 1.9f) : new Vector2(0.85f, 0.75f);

        /// <summary>
        /// The same choices that a player has, picked by the number of the person: everybody in the street is different, but the same person looks
        /// the same every time and on every computer. Very tall, very wide and dyed hair are rare, as on a real street.
        /// </summary>
        public static CharacterLooks LooksOf(in TownLook look)
        {
            System.Random random = new System.Random(look.seed * 31 + look.id % 97 + look.variant * 7);
            CharacterLooks looks = CharacterService.RandomLooks(random);
            looks.height = (byte)((random.Next(CharacterCatalog.HeightSteps) + random.Next(CharacterCatalog.HeightSteps) + 1) / 2);
            int widths = CharacterCatalog.WidestPercent - CharacterCatalog.NarrowestPercent + 1;
            looks.width = (byte)(CharacterCatalog.NarrowestPercent + (random.Next(widths) + random.Next(widths)) / 2);
            looks.hairColor = looks.hairColor >= NaturalHair && random.Next(12) != 0 ? (byte)random.Next(NaturalHair) : looks.hairColor;
            bool woman = looks.gender == 0;
            if (woman)
            {
                looks.facialHair = 0;
                // Bald and shaved heads are there, but not often.
                looks.hairStyle = looks.hairStyle < 2 && random.Next(8) != 0 ? (byte)(5 + random.Next(4)) : looks.hairStyle;
            }
            else if (looks.gender == 1)
            {
                looks.hairStyle = looks.hairStyle >= 6 && looks.hairStyle <= 8 && random.Next(4) != 0 ? (byte)(1 + random.Next(4)) : looks.hairStyle;
                looks.facialHair = random.Next(3) == 0 ? (byte)0 : looks.facialHair;
            }
            if (looks.skinTone >= DarkerSkin)
            {
                // With darker skin hair and eyes are mostly dark too; grey comes with the years.
                looks.hairColor = random.Next(10) != 0 ? (byte)(random.Next(5) == 0 ? 6 : random.Next(2)) : looks.hairColor;
                looks.eyeColor = random.Next(20) != 0 ? (byte)random.Next(2) : looks.eyeColor;
            }
            if (look.variant < TownWorld.FirstClothes)
            {
                looks.uniform = look.variant;
                return looks;
            }
            looks.clothes = TownWardrobe.Of(random, looks.gender);
            return looks;
        }

        protected override void Made()
        {
            if (Model == null)
            {
                Model = CharacterModel.Create(transform, gameObject.layer);
                voice = new CarLoop(gameObject, 1.5f, TownSounds.MurmurMetres, 170);
            }
            waits = true;
        }

        protected override void Gone()
        {
            voice?.Stop();
            if (!waits)
            {
                CharacterAnimSystem.Unregister(this);
            }
            waits = true;
            Model.gameObject.SetActive(false);
        }

        public void Shadows(bool on)
        {
            Model.SetShadows(on);
        }

        protected override void Show(float dt)
        {
            if (waits && TownScene.MayDress())
            {
                waits = false;
                Model.gameObject.SetActive(true);
                Model.Show(LooksOf(Look), true);
                CharacterAnimSystem.Register(this);
            }
            if (Heard && MakesSound)
            {
                voice.Play(TownSounds.Murmur(Look.id), 0.32f * GameAudio.Gain(SoundGroup.Effects), 0.86f + Look.seed % 9 * 0.045f);
            }
            else
            {
                voice.Stop();
            }
        }

        public void FillInputs(ref AnimInputs inputs)
        {
            TownPose pose = Now.pose;
            Vector3 local = Quaternion.Inverse(transform.rotation) * Velocity;
            bool still = pose == TownPose.Down || pose == TownPose.Sit || pose == TownPose.Bed;
            inputs.velocity = still ? Vector2.zero : new Vector2(local.x, local.z);
            inputs.sprint = Now.speed > 4f;
            inputs.grounded = true;
            inputs.lookYaw = transform.eulerAngles.y;
            inputs.lookPitch = pose == TownPose.Kneel ? 52f : pose == TownPose.Phone ? 14f : 3f;
            inputs.holding = pose == TownPose.Phone;
            inputs.seated = pose == TownPose.Sit;
            inputs.seatPosition = Now.at;
            inputs.seatYaw = Now.yaw;
            inputs.fit = null;
            inputs.stance = pose == TownPose.Down ? Stance.Down : pose == TownPose.Bed ? Stance.Bed : pose == TownPose.HandsUp ? Stance.HandsUp : pose == TownPose.Aim ? Stance.Aim : pose == TownPose.Kneel ? Stance.Carry : Stance.None;
            inputs.emote = Now.Emote;
            inputs.emoteSerial = Now.EmoteSerial;
        }
    }
}

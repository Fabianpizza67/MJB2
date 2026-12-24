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
        private CarLoop voice;

        public Transform Anchor => transform;
        public bool IsLocal => false;
        public CharacterModel Model { get; private set; }
        public override bool MakesSound => Now.pose == TownPose.Talk && Distance < TownSounds.MurmurMetres;
        protected override float Follow => 9f;

        /// <summary>Not every face in the city is different: the same few dozen bodies in other clothes keep the memory small.</summary>
        public static CharacterLooks LooksOf(in TownLook look)
        {
            CharacterLooks looks = CharacterService.RandomLooks(new System.Random(look.seed % 48));
            looks.uniform = look.variant;
            return looks;
        }

        protected override void Made()
        {
            if (Model == null)
            {
                Model = CharacterModel.Create(transform, gameObject.layer);
                voice = new CarLoop(gameObject, 1.5f, TownSounds.MurmurMetres, 170);
            }
            Model.Show(LooksOf(Look), true);
            CharacterAnimSystem.Register(this);
        }

        protected override void Gone()
        {
            voice?.Stop();
            CharacterAnimSystem.Unregister(this);
        }

        protected override void Show(float dt)
        {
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
            bool still = pose == TownPose.Down || pose == TownPose.Sit;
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
            inputs.stance = pose == TownPose.Down ? Stance.Down : pose == TownPose.HandsUp ? Stance.HandsUp : pose == TownPose.Aim ? Stance.Aim : pose == TownPose.Kneel ? Stance.Carry : Stance.None;
            inputs.emote = Now.Emote;
            inputs.emoteSerial = Now.EmoteSerial;
        }
    }
}

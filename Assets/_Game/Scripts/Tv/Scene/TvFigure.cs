using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using CityGame.Crime;
using CityGame.Life;
using CityGame.Town.Scene;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Tv.Scene
{
    /// <summary>
    /// Somebody on television: the same body and movements as in the world, but only on the layer that no other camera draws, and only moved when a picture is made.
    /// </summary>
    internal sealed class TvFigure
    {
        private readonly Transform place;
        private readonly CharacterModel model;
        private readonly CharacterAnimator animator = new CharacterAnimator(1f);
        private MeshRenderer hand;
        private MeshFilter shape;
        private int held = -1;
        private bool fresh = true;

        public TvFigure(Transform parent, in TvActor actor)
        {
            place = new GameObject("Person " + actor.id).transform;
            place.SetParent(parent, false);
            model = CharacterModel.Create(place, TvStage.Layer);
            Wear(actor);
        }

        public void Wear(in TvActor actor)
        {
            model.Show(actor.kind == ActorKind.TownPerson ? TownFigure.LooksOf(actor.town) : actor.looks, true);
            model.SetShadows(false);
        }

        /// <summary>Between two steps of the show. <paramref name="from"/> is the point that the places are measured from.</summary>
        public void Move(in TvPersonStep a, in TvPersonStep b, float t, Vector3 from, float dt, bool simple)
        {
            bool sits = (b.flags & TvPersonStep.Seated) != 0;
            // Somebody who was put somewhere else does not glide there.
            bool jumped = (b.at - a.at).sqrMagnitude > 9f;
            Vector3 at = from + (jumped ? b.at : Vector3.Lerp(a.at, b.at, t));
            float yaw = Mathf.LerpAngle(a.yaw, b.yaw, t);
            ref AnimInputs i = ref animator.Inputs;
            AnimPack.FromUInt(b.anim).ApplyTo(ref i);
            i.lookYaw = yaw;
            i.seated = sits;
            i.seatPosition = at;
            i.seatYaw = yaw;
            i.fit = null;
            i.emote = (byte)(b.emote & 7);
            i.emoteSerial = (byte)(b.emote >> 3);
            i.holding = (b.flags & TvPersonStep.Holding) != 0;
            i.stance = (Stance)b.stance;
            i.blow = (byte)(b.blow & 31);
            i.blowKind = (BlowKind)(b.blow >> 5);
            if (i.climbing && i.stance != Stance.Down)
            {
                i.stance = Stance.Climb;
            }
            animator.HeightScale = model.HeightScale;
            if (fresh)
            {
                fresh = false;
                animator.Snap();
            }
            animator.Update(dt, simple);
            model.Rig.Apply(animator.Pose);
            place.position = at;
            model.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, animator.BodyYaw, 0f));
            model.SetHolding(i.holding && b.item == 0);
            Hold(b.item);
        }

        private void Hold(int item)
        {
            if (item == held)
            {
                return;
            }
            held = item;
            ItemDef def = item == 0 ? null : Items.At(item - 1);
            if (def != null && hand == null)
            {
                GameObject go = new GameObject("Held") { layer = TvStage.Layer };
                go.transform.SetParent(model.Rig[Bone.ForearmRight], false);
                go.transform.localPosition = new Vector3(0f, -0.34f, 0.03f);
                go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                shape = go.AddComponent<MeshFilter>();
                hand = go.AddComponent<MeshRenderer>();
                hand.sharedMaterial = CharacterMeshCache.WorldMaterial;
                hand.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (hand != null)
            {
                hand.enabled = def != null;
                shape.sharedMesh = def != null ? HeldModel.MeshOf(def) : null;
            }
        }

        /// <summary>Somebody who is not in the last step is not in the picture.</summary>
        public void Show(bool on)
        {
            if (place.gameObject.activeSelf != on)
            {
                place.gameObject.SetActive(on);
                fresh |= on;
            }
        }

        public void Free()
        {
            model.Clear();
            Object.Destroy(place.gameObject);
        }
    }
}

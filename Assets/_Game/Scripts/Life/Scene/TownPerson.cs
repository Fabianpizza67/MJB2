using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Life.Scene
{
    /// <summary>
    /// Somebody who works in a shop or stands in a queue: only a figure on this computer, with no part in the game. It looks around, shifts from one foot
    /// to the other, walks to a place and nods. Costs nothing when it is far away (the same animation levels as the players).
    /// </summary>
    public sealed class TownPerson : MonoBehaviour, IAnimSource
    {
        private const float WalkSpeed = 1.3f;

        private float yaw;
        private float turn;
        private float nextLook;
        private byte emote;
        private byte emoteSerial;
        private Vector3 home;
        private float shift;
        private Vector3[] way;
        private int step;
        private bool leaves;
        private Vector2 velocity;
        private bool registered;
        private IPlayerMount seat;
        private readonly SeatPose fit = new SeatPose();
        private bool sits;
        private Vector3 chair;
        private float chairYaw;

        public Transform Anchor => transform;
        public bool IsLocal => false;
        public CharacterModel Model { get; private set; }

        /// <summary>Still on the way.</summary>
        public bool Walking => way != null;

        public static TownPerson Create(Transform parent, Vector3 place, float yaw, int seed, byte uniform)
        {
            GameObject go = new GameObject("TownPerson");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
            TownPerson person = go.AddComponent<TownPerson>();
            person.home = place;
            person.yaw = yaw;
            System.Random random = new System.Random(seed);
            CharacterLooks looks = CharacterService.RandomLooks(random);
            looks.uniform = uniform;
            looks.clothes = TownWardrobe.Of(random, looks.gender);
            person.Model = CharacterModel.Create(go.transform, go.layer);
            person.Model.Show(looks, true);
            CharacterAnimSystem.Register(person);
            person.registered = true;
            return person;
        }

        /// <summary>Walks along these points; at the end it stands still, or disappears.</summary>
        public void Walk(Vector3[] points, float endYaw, bool disappear)
        {
            way = points;
            step = 0;
            yaw = endYaw;
            leaves = disappear;
            sits = false;
        }

        /// <summary>Sits down on a chair (its place on the floor) until the next walk.</summary>
        public void SitOn(Vector3 place, float turned)
        {
            way = null;
            sits = true;
            chair = place;
            chairYaw = turned;
        }

        /// <summary>Sits down in a car and stays there. The figure has to be a part of that car.</summary>
        public void Sit(IPlayerMount place)
        {
            seat = place;
            place.Fit(Model.BodyType, Model.BaseScale, fit);
        }

        public void Nod()
        {
            emote = Emotes.Nod;
            emoteSerial++;
        }

        private void OnDestroy()
        {
            if (registered)
            {
                CharacterAnimSystem.Unregister(this);
            }
        }

        private void Update()
        {
            velocity = Vector2.zero;
            if (seat != null || sits)
            {
                return;
            }
            if (way != null)
            {
                Vector3 to = way[step] - transform.position;
                to.y = 0f;
                float left = to.magnitude;
                float go = WalkSpeed * Time.deltaTime;
                if (left <= go)
                {
                    transform.position = way[step];
                    step++;
                    if (step >= way.Length)
                    {
                        way = null;
                        home = transform.position;
                        if (leaves)
                        {
                            Destroy(gameObject);
                        }
                    }
                    return;
                }
                transform.position += to / left * go;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 400f * Time.deltaTime);
                velocity = new Vector2(0f, WalkSpeed);
                return;
            }
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + Random.Range(3f, 8f);
                turn = Random.value < 0.5f ? 0f : Random.Range(-38f, 38f);
                shift = Random.value < 0.6f ? 0f : Random.Range(-0.45f, 0.45f);
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, yaw + turn, 0f), 90f * Time.deltaTime);
            Vector3 place = home + Quaternion.Euler(0f, yaw, 0f) * new Vector3(shift, 0f, 0f);
            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(before, place, 0.5f * Time.deltaTime);
            Vector3 moved = Quaternion.Inverse(transform.rotation) * (transform.position - before) / Mathf.Max(0.0001f, Time.deltaTime);
            velocity = new Vector2(moved.x, moved.z);
        }

        public void FillInputs(ref AnimInputs inputs)
        {
            inputs.lookYaw = transform.eulerAngles.y;
            inputs.lookPitch = 4f;
            inputs.velocity = velocity;
            inputs.grounded = true;
            if (seat != null)
            {
                inputs.seated = true;
                inputs.seatPosition = seat.SeatPosition;
                inputs.seatYaw = seat.SeatYaw;
                inputs.seatTurn = seat.Vehicle.rotation;
                inputs.fit = fit;
            }
            else
            {
                inputs.seated = sits;
                inputs.seatPosition = chair;
                inputs.seatYaw = chairYaw;
            }
            inputs.emote = emote;
            inputs.emoteSerial = emoteSerial;
        }
    }
}

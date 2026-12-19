using System.Collections.Generic;
using CityGame.Core;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Car parts lying on the road, on this computer only: they fall, come to rest, and disappear after loose_parts.keep_seconds. There
    /// are never more than loose_parts.most_on_the_road. They do not block cars or people. A part that lies still has no physics left, so
    /// it costs one draw call and nothing else.
    /// </summary>
    public sealed class VehicleLoosePieces : MonoBehaviour, IVisualOnly
    {
        private const float CheckSeconds = 0.5f;
        private const float MostFallSeconds = 6f;
        private const float StillSpeed = 0.05f;
        private const float FarAway = 90f;
        private const int MostOnLow = 8;
        private const int PuffParticles = 5;
        private const int IgnoreRaycastLayer = 2;

        private sealed class Piece
        {
            public GameObject go;
            public Rigidbody body;
            public float born;
        }

        private static VehicleLoosePieces instance;

        private readonly List<Piece> pieces = new List<Piece>();
        private ParticleSystem puff;
        private float nextCheck;

        public static int Count => instance != null ? instance.pieces.Count : 0;

        /// <summary>A part came off a car: a small puff, and with Full detail the part itself falls on the road.</summary>
        public static void Drop(VehicleNet car, VehicleModelMeshes meshes, CarDetail detail, int part, VehicleMaterials materials, Vector3 velocity)
        {
            Camera camera = Camera.main;
            if (camera == null || (camera.transform.position - car.transform.position).sqrMagnitude > FarAway * FarAway)
            {
                return;
            }
            if (instance == null)
            {
                instance = new GameObject("LooseCarParts").AddComponent<VehicleLoosePieces>();
            }
            LoosePieceMesh shape = meshes.Loose(part, detail);
            if (shape == null)
            {
                return;
            }
            instance.Puff(car.transform.TransformPoint(shape.centre), materials);
            if (VehicleClientSettings.PartsDetail == LoosePartsDetail.Full)
            {
                instance.Fall(car, shape, materials, velocity);
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void Puff(Vector3 at, VehicleMaterials materials)
        {
            if (materials == null || materials.smoke == null)
            {
                return;
            }
            if (puff == null)
            {
                puff = VehicleSmoke.Create(transform, Vector3.zero, materials.smoke);
                ParticleSystem.EmissionModule emission = puff.emission;
                emission.rateOverTime = 0f;
            }
            puff.transform.position = at;
            puff.Emit(PuffParticles);
        }

        private void Fall(VehicleNet car, LoosePieceMesh shape, VehicleMaterials materials, Vector3 velocity)
        {
            int most = VehicleConfigStore.Current.loose_parts.most_on_the_road;
            if (QualityTier.Current == GraphicsPreset.Low)
            {
                most = Mathf.Min(most, MostOnLow);
            }
            while (pieces.Count > 0 && pieces.Count >= most)
            {
                RemoveAt(0);
            }
            if (most <= 0)
            {
                return;
            }
            GameObject go = new GameObject("CarPart") { layer = IgnoreRaycastLayer };
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(car.transform.TransformPoint(shape.centre), car.transform.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = shape.mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.body;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = shape.size;
            // It may not hold up people or the car it came from.
            CharacterController[] people = FindObjectsByType<CharacterController>(FindObjectsSortMode.None);
            for (int i = 0; i < people.Length; i++)
            {
                Physics.IgnoreCollision(box, people[i]);
            }
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                Physics.IgnoreCollision(box, VehicleNet.All[i].GetComponent<BoxCollider>());
            }
            Rigidbody body = go.AddComponent<Rigidbody>();
            body.mass = 12f;
            body.angularDamping = 0.6f;
            Vector3 outward = car.transform.TransformDirection(new Vector3(shape.centre.x, 0f, shape.centre.z).normalized);
            body.linearVelocity = velocity * 0.6f + outward * 1.4f + Vector3.up * 1.6f;
            body.angularVelocity = car.transform.TransformDirection(new Vector3(1.7f, 0.8f, 1.1f));
            pieces.Add(new Piece { go = go, body = body, born = Time.time });
        }

        private void Update()
        {
            if (Time.time < nextCheck)
            {
                return;
            }
            nextCheck = Time.time + CheckSeconds;
            float keep = VehicleConfigStore.Current.loose_parts.keep_seconds;
            bool wanted = VehicleClientSettings.PartsDetail == LoosePartsDetail.Full;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                Piece piece = pieces[i];
                float age = Time.time - piece.born;
                if (age > keep || !wanted || piece.go.transform.position.y < -5f)
                {
                    RemoveAt(i);
                }
                else if (piece.body != null && (age > MostFallSeconds || (age > 1f && piece.body.linearVelocity.sqrMagnitude < StillSpeed * StillSpeed)))
                {
                    Destroy(piece.body);
                    Destroy(piece.go.GetComponent<BoxCollider>());
                    piece.body = null;
                }
            }
        }

        private void RemoveAt(int i)
        {
            Destroy(pieces[i].go);
            pieces.RemoveAt(i);
        }
    }
}

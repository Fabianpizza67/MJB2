using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.World.Details;
using CityGame.World.Expansion;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Edit-mode checks of the expanded map: re-runnable generators, boundary colliders, no holes in the
    /// ground, NavMesh over the new areas and bridges, no missing scripts or broken (pink) materials.
    /// </summary>
    public static class SelfTestsMap
    {
        public const float GroundStep = 2f;
        public const float LowestGround = -2.6f;

        private static readonly Vector3 Spawn = new Vector3(-7f, 0.2f, 7f);

        /// <summary>Named places that must be on the NavMesh and reachable from the spawn.</summary>
        private static readonly KeyValuePair<string, Vector3>[] Places =
        {
            new KeyValuePair<string, Vector3>("town hall square", new Vector3(MapLayout.TownHallX, 0.2f, 76f)),
            new KeyValuePair<string, Vector3>("shopping street", new Vector3(MapLayout.ShopsStartX + 40f, 0.2f, 67f)),
            new KeyValuePair<string, Vector3>("park main path", new Vector3(0f, 0.2f, -76.5f)),
            new KeyValuePair<string, Vector3>("park west", new Vector3(-80f, 0.2f, -76.5f)),
            new KeyValuePair<string, Vector3>("east district", new Vector3(120f, 0.2f, 20f)),
            new KeyValuePair<string, Vector3>("west district", new Vector3(-120f, 0.2f, -30f))
        };

        public static void Run()
        {
            CityExpansion expansion = Object.FindAnyObjectByType<CityExpansion>();
            SelfTests.Check(expansion != null && expansion.Palette != null, "CityExpansion with a palette in the scene");
            if (expansion == null || expansion.Palette == null)
            {
                return;
            }

            Rerunnable(expansion);
            Physics.SyncTransforms();
            Boundary();
            Ground();
            Navigation();
            Integrity(expansion.gameObject.scene);
        }

        /// <summary>Building the expansion and the details twice gives the same result.</summary>
        private static void Rerunnable(CityExpansion expansion)
        {
            int[] first = Counts(expansion.Build(true));
            int[] second = Counts(expansion.Build(true));
            SelfTests.Check(first[0] > 0 && first[0] == second[0] && first[1] == second[1] && first[2] == second[2],
                "expansion rebuild gives equal counts (renderers " + first[0] + "/" + second[0] + ", colliders " + first[1] + "/" + second[1] + ")");

            DetailsMenu.Preview();
            string a = DetailsBuilder.Last.ToString();
            DetailsMenu.Preview();
            string b = DetailsBuilder.Last.ToString();
            SelfTests.Check(a == b && DetailsBuilder.Last.houses > 0 && DetailsBuilder.Last.marks > 0, "details rebuild gives equal counts (" + b + ")");
            SelfTests.Check(DetailCollidersFree(), "no detail object has a collider");
            DetailsMenu.ClearPreview();
            expansion.Build(true);
        }

        private static bool DetailCollidersFree()
        {
            Collider[] colliders = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
            for (int i = 0; i < colliders.Length; i++)
            {
                int layer = colliders[i].gameObject.layer;
                if (layer == CityLayers.Detail || layer == CityLayers.DetailSmall)
                {
                    return false;
                }
            }
            return true;
        }

        private static int[] Counts(Transform root)
        {
            if (root == null)
            {
                return new int[3];
            }
            return new[]
            {
                root.GetComponentsInChildren<MeshRenderer>(true).Length,
                root.GetComponentsInChildren<Collider>(true).Length,
                root.GetComponentsInChildren<Transform>(true).Length
            };
        }

        /// <summary>Rays from just inside every edge of the old city outwards must hit the hedge, except over the canals, which flow out.</summary>
        private static void Boundary()
        {
            int misses = 0;
            string first = null;
            for (float t = -0.95f; t <= 0.95f; t += 0.05f)
            {
                float x = t * MapLayout.PlayHalfX;
                float z = t * MapLayout.PlayHalfZ;
                misses += Probe(new Vector3(x, 1f, MapLayout.PlayHalfZ - 3f), Vector3.forward, ref first);
                misses += Probe(new Vector3(x, 1f, -MapLayout.PlayHalfZ + 3f), Vector3.back, ref first);
                if (!MapLayout.OnCrossing(MapLayout.PlayHalfX, z) && !MapLayout.OverCanal(0f, z - 0.6f) && !MapLayout.OverCanal(0f, z + 0.6f))
                {
                    misses += Probe(new Vector3(MapLayout.PlayHalfX - 3f, 1f, z), Vector3.right, ref first);
                }
                if (!MapLayout.OverCanal(0f, z - 0.6f) && !MapLayout.OverCanal(0f, z + 0.6f))
                {
                    misses += Probe(new Vector3(-MapLayout.PlayHalfX + 3f, 1f, z), Vector3.left, ref first);
                }
            }
            SelfTests.Check(misses == 0, "the hedge closes the edge of the old city (" + misses + " open spots" + (first != null ? ", first at " + first : "") + ")");
        }

        private static int Probe(Vector3 origin, Vector3 direction, ref string first)
        {
            if (Physics.Raycast(origin, direction, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                return 0;
            }
            if (first == null)
            {
                first = origin.ToString("F0");
            }
            return 1;
        }

        /// <summary>A downward ray every 2 m over the play area must hit a collider above the canal floor.</summary>
        private static void Ground()
        {
            int misses = 0;
            int samples = 0;
            string first = null;
            for (float x = -MapLayout.PlayHalfX + 1f; x < MapLayout.PlayHalfX; x += GroundStep)
            {
                for (float z = -MapLayout.PlayHalfZ + 1f; z < MapLayout.PlayHalfZ; z += GroundStep)
                {
                    samples++;
                    Vector3 origin = new Vector3(x, 40f, z);
                    if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y >= LowestGround)
                    {
                        continue;
                    }
                    misses++;
                    if (first == null)
                    {
                        first = "(" + x.ToString("F0") + ", " + z.ToString("F0") + ")";
                    }
                }
            }
            SelfTests.Check(misses == 0, "no holes in the ground (" + misses + " of " + samples + " samples" + (first != null ? ", first at " + first : "") + ")");
        }

        /// <summary>New areas and every new bridge deck are on the NavMesh and reachable from the spawn.</summary>
        private static void Navigation()
        {
            bool onMesh = NavMesh.SamplePosition(Spawn, out NavMeshHit start, 3f, NavMesh.AllAreas);
            SelfTests.Check(onMesh, "spawn is on the NavMesh (bake with City/Bake NavMesh)");
            if (!onMesh)
            {
                return;
            }
            NavMeshPath path = new NavMeshPath();
            for (int i = 0; i < Places.Length; i++)
            {
                Reachable(start.position, Places[i].Value, Places[i].Key, path, 3f);
            }
            for (int i = 0; i < MapLayout.NewBridges.Length; i++)
            {
                BridgeSpot spot = MapLayout.NewBridges[i];
                Vector3 deck = new Vector3(spot.x, 1.5f, spot.canalZ);
                bool found = NavMesh.SamplePosition(deck, out NavMeshHit hit, 2.5f, NavMesh.AllAreas);
                SelfTests.Check(found && hit.position.y > MapLayout.WaterLevel, "NavMesh on bridge deck " + spot.name);
                if (found)
                {
                    Reachable(start.position, hit.position, "bridge " + spot.name, path, 0.5f);
                }
            }
        }

        private static void Reachable(Vector3 from, Vector3 target, string name, NavMeshPath path, float radius)
        {
            bool found = NavMesh.SamplePosition(target, out NavMeshHit hit, radius, NavMesh.AllAreas);
            bool complete = found && NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            SelfTests.Check(complete, name + " reachable on the NavMesh from the spawn");
        }

        /// <summary>No missing scripts, no empty material slots, no shader errors (pink) in the scene.</summary>
        private static void Integrity(Scene scene)
        {
            int missingScripts = 0;
            int emptySlots = 0;
            int broken = 0;
            string firstBroken = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(all[i].gameObject);
                }
                Renderer[] renderers = roots[r].GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Material[] materials = renderers[i].sharedMaterials;
                    for (int m = 0; m < materials.Length; m++)
                    {
                        if (materials[m] == null)
                        {
                            emptySlots++;
                        }
                        else if (IsBroken(materials[m]))
                        {
                            broken++;
                            firstBroken = firstBroken ?? materials[m].name;
                        }
                    }
                }
            }
            SelfTests.Check(missingScripts == 0, "no missing scripts in the scene (" + missingScripts + ")");
            SelfTests.Check(emptySlots == 0, "no empty material slots (" + emptySlots + ")");
            SelfTests.Check(broken == 0, "no broken shaders (" + broken + (firstBroken != null ? ", e.g. " + firstBroken : "") + ")");
            SelfTests.Check(RenderSettings.skybox != null && !IsBroken(RenderSettings.skybox), "procedural skybox assigned and compiling");
        }

        public static bool IsBroken(Material material)
        {
            Shader shader = material.shader;
            return shader == null || !shader.isSupported || shader.name == "Hidden/InternalErrorShader" || ShaderUtil.ShaderHasError(shader);
        }
    }
}

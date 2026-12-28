using CityGame.Core;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.CarTrade.Scene
{
    /// <summary>A petrol pump or charger to aim at.</summary>
    public sealed class StationPostUse : Interactable
    {
        private string key;
        private string prompt;

        public override string Prompt => prompt;

        public override bool Forgiving => true;

        public void Set(FillingStation station, int post)
        {
            key = "pump:" + station.id + "." + post;
            prompt = station.IsCharger(post) ? "E: Charge the car" : "E: Fill up the car";
        }

        public override void Interact(bool repeat)
        {
            if (!repeat)
            {
                LifeNet.Instance?.OpenPage(key);
            }
        }
    }

    /// <summary>On the computer of a player: a box around every pump and charger of the town, a little bigger than what is drawn.</summary>
    public static class StationPosts
    {
        private static GameObject root;

        public static void Make()
        {
            if (root != null)
            {
                return;
            }
            root = new GameObject("StationPosts");
            FillingStation[] all = IslandData.Current.stations;
            for (int i = 0; i < all.Length; i++)
            {
                for (int p = 0; p < all[i].Posts; p++)
                {
                    GameObject go = new GameObject(all[i].name + " " + p);
                    go.transform.SetParent(root.transform, false);
                    go.transform.SetPositionAndRotation(all[i].PostAt(p) + new Vector3(0f, 0.95f, 0f), Quaternion.Euler(0f, all[i].PostYaw(p), 0f));
                    BoxCollider box = go.AddComponent<BoxCollider>();
                    box.size = all[i].IsCharger(p) ? new Vector3(0.6f, 1.9f, 0.55f) : new Vector3(1.0f, 2.1f, 0.85f);
                    // Only to aim at: nobody bumps into it.
                    box.isTrigger = true;
                    go.AddComponent<StationPostUse>().Set(all[i], p);
                }
            }
        }

        public static void Clear()
        {
            if (root != null)
            {
                Object.Destroy(root);
                root = null;
            }
        }
    }
}

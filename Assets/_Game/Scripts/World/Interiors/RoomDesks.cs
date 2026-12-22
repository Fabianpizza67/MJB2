using System.Collections.Generic;
using CityGame.Characters.World;
using CityGame.Homes.UI;
using CityGame.Network;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Gives the desks, machines and beds in a room the collider that a player aims at and the server measures to.</summary>
    public static class RoomDesks
    {
        /// <summary>A little bigger than the furniture, so the aim finds the desk and not the wood under it.</summary>
        private const float Grow = 0.03f;

        private static readonly List<RoomDesk> Active = new List<RoomDesk>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Active.Clear();
        }

        public static GameObject Create(Transform parent, IslandBuilding building, DeskSpec desk)
        {
            GameObject go = new GameObject("Desk_" + desk.kind);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(building.World((desk.min + desk.max) * 0.5f), Quaternion.Euler(0f, building.yaw, 0f));
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = desk.max - desk.min + Vector3.one * (2f * Grow);
            if (desk.kind == DeskKind.IdDesk)
            {
                go.AddComponent<TownHallCounter>();
            }
            else
            {
                go.AddComponent<CityDeskUse>().Desk = desk;
            }
            RoomDesk entry = go.AddComponent<RoomDesk>();
            entry.kind = desk.kind;
            entry.box = box;
            Active.Add(entry);
            return go;
        }

        internal static void Gone(RoomDesk desk)
        {
            Active.Remove(desk);
        }

        /// <summary>Server: the player stands at one of the desks of this kind.</summary>
        public static bool CanReach(ulong clientId, DeskKind kind)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                if (Active[i] != null && Active[i].kind == kind && ServerChecks.CanReach(clientId, Active[i].box))
                {
                    return true;
                }
            }
            return false;
        }
    }
}

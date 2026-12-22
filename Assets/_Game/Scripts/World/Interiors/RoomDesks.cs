using CityGame.Characters.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Gives the desks, machines and beds in a room the collider that a player aims at and the server measures to.</summary>
    public static class RoomDesks
    {
        /// <summary>A little bigger than the furniture, so the aim finds the desk and not the wood under it.</summary>
        private const float Grow = 0.03f;

        public static GameObject Create(Transform parent, IslandBuilding building, DeskSpec desk)
        {
            GameObject go = new GameObject("Desk_" + desk.kind);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(building.World((desk.min + desk.max) * 0.5f), Quaternion.Euler(0f, building.yaw, 0f));
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = desk.max - desk.min + Vector3.one * (2f * Grow);
            switch (desk.kind)
            {
                case DeskKind.IdDesk:
                    go.AddComponent<TownHallCounter>();
                    break;
            }
            return go;
        }
    }
}

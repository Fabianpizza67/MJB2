using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>
    /// A plain floor far below the city where players stand while their character creator is open, so nobody sees or
    /// bumps into a person that is not finished yet. Built on every peer (the own client predicts standing on it too).
    /// </summary>
    public static class WaitingRoom
    {
        private const float Size = 40f;

        public static void Ensure()
        {
            if (GameObject.Find(CharacterService.WaitingRoomName) != null)
            {
                return;
            }
            GameObject floor = new GameObject(CharacterService.WaitingRoomName);
            floor.transform.position = CharacterService.WaitingRoom + Vector3.down * 0.5f;
            BoxCollider box = floor.AddComponent<BoxCollider>();
            box.size = new Vector3(Size, 1f, Size);
        }
    }
}

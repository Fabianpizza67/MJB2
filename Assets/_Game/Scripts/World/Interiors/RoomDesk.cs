using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>One desk that exists now. It leaves the list when its room goes.</summary>
    public sealed class RoomDesk : MonoBehaviour
    {
        public DeskKind kind;
        public BoxCollider box;

        private void OnDestroy()
        {
            RoomDesks.Gone(this);
        }
    }
}

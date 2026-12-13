using CityGame.Core;
using UnityEngine;

namespace CityGame.Shop
{
    /// <summary>The "Staff only" door leaf. The server decides whether the presser may open it.</summary>
    public class StaffDoorInteractable : Interactable
    {
        private const string OpenPrompt = "[E] Open staff door";
        private const string ClosePrompt = "[E] Close staff door";
        private const string LockedPrompt = "Staff only";

        [SerializeField] private ShopDoors doors;

        /// <summary>Client: true when the local player is staff (set by the shop once ownership exists).</summary>
        public static System.Func<bool> LocalIsStaff { get; set; }

        public override string Prompt
        {
            get
            {
                if (LocalIsStaff == null || !LocalIsStaff())
                {
                    return LockedPrompt;
                }
                return doors.StaffOpen ? ClosePrompt : OpenPrompt;
            }
        }

        public override void Interact(bool repeat)
        {
            doors.RequestToggleStaffDoor();
        }
    }
}

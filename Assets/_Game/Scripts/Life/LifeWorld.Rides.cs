using CityGame.Town;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Prisoners on their way: by police car to the cell, or first to the hospital when they are badly hurt.</summary>
    public sealed partial class LifeWorld
    {
        /// <summary>The police drive somebody who is detained. False when they have to be put in the cell at once.</summary>
        private bool Transport(LifePlayer player, Detention d)
        {
            Vector3? here = Where(player.client);
            if (!here.HasValue || InCell(d, here.Value) || d.place == Detention.AtStation && player.bed < 0 && LawRooms.InStation(here.Value))
            {
                return false;
            }
            bool hospital = config.transport.hospital_first != 0 && player.bed < 0 && Medical.NeedsHospital(player.owner);
            if (!Town.StartRide(player, hospital ? RideGoal.Hospital : d.place == Detention.InPrison ? RideGoal.Prison : RideGoal.Station, false))
            {
                return false;
            }
            player.cuffed = true;
            ShowStatus(player);
            Tell(player.client, hospital ? "You are hurt: the police bring you to the hospital first. Your time already runs." : "The police bring you to your cell. The drive counts as part of your time.");
            return true;
        }

        /// <summary>A ride with the town is over.</summary>
        public void RideDone(LifePlayer player, RideGoal goal)
        {
            FreeBody(player.client);
            if (Medical.ArrivesDown(player))
            {
                return;
            }
            Detention d = DetentionOf(player.owner);
            if (d == null)
            {
                TakeCuffsOff(player, false);
                Place(player.client, TownWorld.DoorOf(goal), 0f);
            }
            else if (goal != RideGoal.Hospital || !Medical.PrisonerArrives(player))
            {
                IntoCell(player, d);
            }
            Notify(player.owner, LifeView.Task);
        }

        private void IntoCell(LifePlayer player, Detention d)
        {
            TakeCuffsOff(player, false);
            if (player.bed >= 0)
            {
                Medical.LeaveBed(player);
            }
            Place(player.client, LawRooms.Cell(d.cell), 0f);
        }

        /// <summary>Somebody whose time runs and who is not in the cell: on the way, in a hospital bed, or gone where they may not be.</summary>
        private void PrisonerSecond(LifePlayer player, Detention d, Vector3 here)
        {
            if (player.Riding || InCell(d, here))
            {
                return;
            }
            if (player.bed >= 0)
            {
                if (!player.cuffed)
                {
                    player.cuffed = true;
                    ShowStatus(player);
                }
                if (!Medical.NeedsDoctor(player.owner) && !Transport(player, d))
                {
                    IntoCell(player, d);
                }
                return;
            }
            IntoCell(player, d);
            Tell(player.client, "You have to stay here until your time is over.");
        }

        /// <summary>The time is over. Where somebody stands then: at the gate, beside the police car they were in, or still in their hospital bed.</summary>
        private void SetFree(LifePlayer player, Detention d)
        {
            Vector3? beside = Town.BesideRide(player.client);
            bool rode = Town.EndRide(player.client);
            TakeCuffsOff(player, false);
            if (player.bed < 0)
            {
                Vector3? here = Where(player.client);
                bool behind = here.HasValue && (LawRooms.InPrisonBlock(here.Value) || LawRooms.StationCellAt(here.Value) > 0);
                Place(player.client, rode && !behind ? beside ?? here ?? LawRooms.StationFront : d.place == Detention.InPrison ? LawRooms.PrisonGate : LawRooms.StationFront, 0f);
            }
        }
    }
}

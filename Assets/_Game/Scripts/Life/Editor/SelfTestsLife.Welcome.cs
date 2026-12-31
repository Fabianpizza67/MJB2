using System;
using CityGame.Economy;
using CityGame.Network.Server;
using CityGame.Server;
using CityGame.World;
using CityGame.World.Interiors;

namespace CityGame.Life.EditorTools
{
    /// <summary>The first hour of a new player and the timetable of the ships.</summary>
    public static partial class SelfTestsLife
    {
        private static void Welcome()
        {
            MemoryStore store = new MemoryStore(() => DateTime.UtcNow);
            WriteQueue queue = new WriteQueue(store);
            try
            {
                long ann = Account(store, "Fann");
                LifeRig.Money(10000, 0);
                LifeRig rig = new LifeRig(new LifeSaver(queue), store.LoadLife());
                rig.owners[Ann] = ann;
                int rides = 0;
                bool home = false;
                rig.life.RideWanted += id => rides++;
                rig.life.IsNewcomer = id => id == Ann;
                rig.life.InOwnFlat = id => home;
                rig.Join(Ann, Bob);
                Check(rides == 1 && rig.life.NextStep(ann) == 0 && rig.life.NextStep(2) == -1, "a new player arrives by ferry, somebody who was here before does not");
                rig.life.Arrived(Ann);
                Check(rig.life.TaskOf(ann).todo[0].Contains("town hall") && rig.life.TaskOf(ann).text.Length == 0 && !rig.life.TaskOf(ann).marker && rig.life.TaskOf(2).todo.Count == 0, "the first thing to do is in the Help app and not on the screen");
                rig.Choose(Ann, "welcome", "Show me where");
                Check(rig.life.TaskOf(ann).marker, "the way to the town hall is shown to who asks for it");
                rig.desk = DeskKind.CafeCounter;
                rig.Choose(Ann, "cafe", "Coffee");
                rig.Pass(1f);
                Check(rig.Read(Ann, "welcome").Contains("[x]  Buy"), "buying something ticks itself");
                rig.desk = DeskKind.IdDesk;
                rig.Pass(1f);
                rig.desk = DeskKind.Atm;
                rig.Pass(1f);
                Check(rig.life.NextStep(ann) == 3, "the desk and a bank machine too");
                rig.Choose(Ann, "welcome", "Put this list away");
                Check(rig.life.NextStep(ann) == -1 && rig.life.TaskOf(ann).todo.Count == 0 && !rig.life.TaskOf(ann).marker, "the list can be put away");
                rig.Choose(Ann, "welcome", "Show the list");
                rig.life.Leave(Ann);
                Flush(queue);
                LifeRig again = new LifeRig(null, store.LoadLife());
                again.owners[Ann] = ann;
                rides = 0;
                again.life.RideWanted += id => rides++;
                again.life.InOwnFlat = id => true;
                again.Join(Ann);
                again.desk = DeskKind.JobBoard;
                again.Pass(2f);
                Check(rides == 0 && again.life.NextStep(ann) == -1, "the ride comes once, and the list goes on where it was until everything is done");
            }
            finally
            {
                queue.Dispose();
            }

            DateTime tuesday = new DateTime(2026, 12, 22, 7, 0, 0);
            Check(Harbour.CargoAway(tuesday.AddMinutes(-5), out _) >= Harbour.CargoFar && Harbour.CargoAway(tuesday.AddMinutes(30), out bool big) == 0f && !big, "a small cargo ship lies at the quay after seven");
            Check(Harbour.CargoAway(tuesday.AddMinutes(1), out _) > 0f && Harbour.CargoAway(tuesday.AddMinutes(113), out _) > 0f, "it can be seen coming and leaving");
            DateTime saturday = new DateTime(2026, 12, 26, 16, 0, 0);
            Check(Harbour.CargoAway(saturday, out big) == 0f && big && Harbour.CargoAway(saturday.AddHours(3.5), out big) == 0f && !big, "the big one comes on Saturday afternoon and is gone in time for the next");
            int there = 0;
            for (int i = 0; i < 1200; i++)
            {
                there += Harbour.FerryAway(new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc).AddSeconds(i)) == 0f ? 1 : 0;
            }
            Check(there >= 299 && there <= 303, "the ferry lies at the terminal for five of every twenty minutes");
        }
    }
}

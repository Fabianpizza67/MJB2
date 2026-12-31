using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Emergency;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Phones;
using UnityEngine;

namespace CityGame.Hailing.EditorTools
{
    /// <summary>112 and 911: the numbers, the dispatcher, choosing without one, and who sees the place.</summary>
    public static class SelfTestsHelp
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "112: " + what);
        }

        public static void Run()
        {
            Check(EmergencyNumbers.Is("112") && EmergencyNumbers.Is("911") && EmergencyNumbers.Is("1 1 2") && EmergencyNumbers.Is("9-1-1") && !EmergencyNumbers.Is("0611291100") && !EmergencyNumbers.Is("1123") && !EmergencyNumbers.Is("") && !EmergencyNumbers.Is(null), "the two numbers and nothing else");
            Check(PhoneNumbers.Parse("112") == null && PhoneNumbers.Parse("911") == null, "nobody can have such a number");
            Alone();
            WithDispatcher();
        }

        private static LifeRig Open(out List<bool> sent)
        {
            LifeRig.Money(10000, 10000);
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            List<bool> cars = new List<bool>();
            sent = cars;
            rig.life.Emergency.SendTown = (police, at) =>
            {
                cars.Add(police);
                return true;
            };
            rig.places[Ann] = new Vector3(50f, 0f, 20f);
            rig.places[Bob] = new Vector3(400f, 0f, 20f);
            rig.places[Cor] = new Vector3(-300f, 0f, 20f);
            return rig;
        }

        private static TaskView Task(LifeRig rig, ulong who)
        {
            TaskView view = new TaskView();
            rig.life.Emergency.FillTask(rig.life.Player(who), view);
            return view;
        }

        private static void Alone()
        {
            LifeRig rig = Open(out List<bool> sent);
            EmergencyWorld help = rig.life.Emergency;
            Check(!help.Dial(Ann).HasValue && help.Calls.Count == 0, "without a dispatcher the caller chooses");
            string said = rig.Choose(Ann, "emergency", "Ambulance");
            Check(sent.Count == 1 && !sent[0] && help.Calls.Count == 1, "nobody at work: the town sends an ambulance: " + said);
            Check(rig.Choose(Ann, "emergency", "Police").Contains("wait"), "not ten times in a row");
            rig.now = rig.now.AddSeconds(30d);
            rig.life.BeginDuty(rig.life.Player(Bob), Jobs.Police, 0);
            rig.Choose(Ann, "emergency", "Police");
            TaskView bob = Task(rig, Bob);
            Check(sent.Count == 1 && bob.marker && Mathf.Abs(bob.x - 50f) < 0.1f && bob.todo.Exists(t => t.Contains("Ann")), "an officer at work sees the place instead: " + string.Join(" ", bob.todo));
            Check(!Task(rig, Cor).marker && !rig.Read(Cor, "emergency").Contains("Ann"), "nobody else sees it");
            rig.places[Bob] = new Vector3(55f, 0f, 20f);
            rig.Pass(1f);
            Check(!Task(rig, Bob).marker && help.Calls.Count == 1, "whoever is there does not need the marker any more");
            rig.Choose(Bob, "emergency", "Close this call");
            Check(help.Calls.Count == 0, "and closes the call");
            rig.now = rig.now.AddSeconds(30d);
            help.Ask(rig.life.Player(Ann), true);
            rig.now = rig.now.AddMinutes(rig.life.config.emergency.open_minutes + 1d);
            rig.Pass(1f);
            Check(help.Calls.Count == 0, "an old call ends by itself");
            Check(rig.life.config.Offence("false_call")?.cents == 10000, "there is a fine for calling for nothing");
        }

        private static void WithDispatcher()
        {
            LifeRig rig = Open(out List<bool> sent);
            EmergencyWorld help = rig.life.Emergency;
            rig.life.BeginDuty(rig.life.Player(Bob), Jobs.Police, 0);
            Check(!rig.Read(Cor, "emergency").Contains("dispatcher)"), "only people at work can take the calls");
            rig.Choose(Bob, "emergency", "Take the 112 calls");
            Check(help.Dial(Ann) == Bob && help.Calls.Count == 1 && help.Calls[0].dispatcher == 2, "the dispatcher is called");
            Check(rig.Read(Bob, "emergency").Contains("Ann") && !rig.Read(Ann, "emergency").Contains("\nPolice\n") && help.Ask(rig.life.Player(Ann), true).Contains("dispatcher"), "they see who and where; the caller tells what is going on");
            rig.Choose(Bob, "emergency", "Send an ambulance");
            Check(sent.Count == 1 && !sent[0] && help.Calls[0].ambulance && !help.Calls[0].police, "no doctor at work: the town sends one");
            rig.Choose(Bob, "emergency", "Send the police");
            Check(sent.Count == 1 && Task(rig, Bob).marker, "the police is at work already");
            help.Dial(Ann);
            Check(help.Calls.Count == 1, "calling again is the same call");
            rig.Choose(Ann, "emergency", "It is solved");
            Check(help.Calls.Count == 0, "the caller can end it");
            help.Dial(Cor);
            rig.now = rig.now.AddSeconds(40d);
            Check(rig.Read(Cor, "emergency").Contains("\nPolice"), "when the dispatcher does nothing the caller chooses after all");
            rig.life.EndDuty(rig.life.Player(Bob));
            Check(!help.Dial(Ann).HasValue, "after work nobody rings them");
        }
    }
}

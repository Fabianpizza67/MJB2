using System.Collections.Generic;

namespace CityGame.Medical
{
    /// <summary>One thing to do in an operation: what the doctor sees, the tool that belongs to it, and how steady the hands have to be.</summary>
    public sealed class OpStep
    {
        /// <summary>What is seen now. It does not name the tool.</summary>
        public string see;
        public string tool;
        public string did;

        /// <summary>0 no bar, 1 easy, 2 normal, 3 very precise.</summary>
        public int hands;

        /// <summary>Swabs that stay inside until they are counted.</summary>
        public int swabs;

        public OpStep(string see, string tool, string did, int hands, int swabs = 0)
        {
            this.see = see;
            this.tool = tool;
            this.did = did;
            this.hands = hands;
            this.swabs = swabs;
        }
    }

    public sealed class Operation
    {
        public string id;
        public string name;
        public string about;

        /// <summary>On the wristband: what is done to whom. The part of the body comes from the patient when it is an arm or a leg.</summary>
        public string plan;

        /// <summary>Under full sleep; else only a shot where it hurts.</summary>
        public bool sleep = true;
        public string[] uses;
        public OpStep[] steps;
    }

    /// <summary>What can go wrong half-way, and the tool that solves it.</summary>
    public sealed class Trouble
    {
        public string see;
        public string tool;
        public string did;
    }

    public static class OperationBook
    {
        public static readonly string[] Tools =
        {
            "Scalpel", "Scissors", "Forceps", "Clamp", "Retractor", "Suction tube", "Cautery pen", "Needle and thread", "Stapler", "Swabs", "Iodine", "Sterile drapes",
            "Bone drill", "Screwdriver", "Metal plate", "Bone clamp", "Camera", "Drain tube", "Guide wire", "Balloon", "Stent", "Breathing tube", "Wound dressing", "Local anaesthetic", "Salt water rinse"
        };

        public static readonly Trouble[] Troubles =
        {
            new Trouble { see = "Dark blood fills the wound. You cannot see anything any more!", tool = "Suction tube", did = "The wound is dry again. You see where it came from." },
            new Trouble { see = "A small vessel sprays blood with every beat!", tool = "Clamp", did = "The clamp is on. The spraying stops." },
            new Trouble { see = "It oozes from ten little points at once.", tool = "Cautery pen", did = "A hiss, and it is dry." },
            new Trouble { see = "The edge tears a little and bleeds.", tool = "Needle and thread", did = "One extra stitch holds it." }
        };

        /// <summary>Under full sleep, before the first cut.</summary>
        private static readonly OpStep[] Before =
        {
            new OpStep("They sleep and stop breathing by themselves. The machine has to take over.", "Breathing tube", "The machine breathes for them: in, out, in, out.", 2),
            new OpStep("The skin still has bacteria on it.", "Iodine", "The skin is brown and clean, from the middle to the outside.", 1),
            new OpStep("Only the place of the operation may stay free.", "Sterile drapes", "Everything but a small window is green now.", 0)
        };

        private static readonly OpStep[] BeforeAwake =
        {
            new OpStep("The skin still has bacteria on it.", "Iodine", "The skin is brown and clean.", 1),
            new OpStep("Only the place where you work may stay free.", "Sterile drapes", "Everything but a small window is green now.", 0),
            new OpStep("They are awake and would feel everything.", "Local anaesthetic", "\"Do you feel this?\" \"No.\" Good.", 1)
        };

        /// <summary>After the count of the swabs.</summary>
        private static readonly OpStep[] After =
        {
            new OpStep("The inner layers are still open.", "Needle and thread", "Layer after layer is closed.", 2),
            new OpStep("Only the skin is open now.", "Stapler", "A straight row of staples.", 1),
            new OpStep("The wound is closed, but not covered.", "Wound dressing", "A clean dressing on top.", 0)
        };

        public static readonly Operation[] All =
        {
            new Operation
            {
                id = "plate", name = "Fix a broken bone with a plate", plan = "metal plate", about = "Open the skin over the break, clean it, put the pieces together, and screw a plate over them.", uses = new[] { "opset", "plates", "gauze" },
                steps = new[]
                {
                    new OpStep("The break is under the skin and the fat.", "Scalpel", "A long, straight cut. You see the muscle.", 3),
                    new OpStep("The muscle falls back over the bone all the time.", "Retractor", "The bone lies free.", 1, 2),
                    new OpStep("There is sand between the pieces.", "Salt water rinse", "Only clean bone and clean water are left.", 1),
                    new OpStep("The three pieces lie beside each other.", "Bone clamp", "The pieces fit like a puzzle, and the clamp holds them.", 3),
                    new OpStep("The clamp cannot stay there for ever.", "Metal plate", "The plate follows the bone, over the break.", 2),
                    new OpStep("The plate lies loose on the bone.", "Bone drill", "Six straight holes, not too deep.", 3),
                    new OpStep("There are six empty holes.", "Screwdriver", "Six screws, one after the other, all tight.", 2, 1)
                }
            },
            new Operation
            {
                id = "wound", name = "Take something out of a deep wound", plan = "take out the metal", about = "Make the wound wider, find what is in it, close the vessel behind it, and clean everything.", uses = new[] { "opset", "gauze", "stitches" },
                steps = new[]
                {
                    new OpStep("The hole is too small to look into.", "Scalpel", "The wound is a little longer. Now you can see.", 2),
                    new OpStep("Blood stands in it up to the edge.", "Suction tube", "It is empty, and slowly fills again from below.", 1),
                    new OpStep("The edges fall shut.", "Retractor", "The edges stay apart.", 1, 2),
                    new OpStep("Something shines deep down, beside a thick vessel.", "Forceps", "Slowly, slowly... it falls into the metal dish with a click.", 3),
                    new OpStep("Now that it is out, the vessel behind it bleeds.", "Clamp", "The bleeding stops.", 2),
                    new OpStep("There is a small hole in the vessel.", "Needle and thread", "Four tiny stitches. You take off the clamp, and it stays dry.", 3, 1),
                    new OpStep("Threads of cloth and dirt lie in the wound.", "Salt water rinse", "Clean.", 1)
                }
            },
            new Operation
            {
                id = "appendix", name = "Take out the appendix", plan = "take out the appendix", about = "A small cut on the lower right. Find the appendix, tie it off, cut it, and check that nothing leaks.", uses = new[] { "opset", "gauze", "stitches" },
                steps = new[]
                {
                    new OpStep("The brown window on the lower right waits.", "Scalpel", "A cut as long as a finger, through skin and fat.", 3),
                    new OpStep("The muscle has to go apart, not be cut.", "Retractor", "The muscle is open. Behind it shines the thin skin of the belly.", 1, 2),
                    new OpStep("The thin skin of the belly is right on top of the gut.", "Scissors", "A tiny opening, and the gut is not touched.", 3),
                    new OpStep("Loops of gut everywhere. The appendix hides behind them.", "Forceps", "There it is: thick, red and angry.", 2),
                    new OpStep("The small vessel to the appendix still beats.", "Clamp", "The vessel is shut.", 2),
                    new OpStep("The foot of the appendix is still open to the gut.", "Needle and thread", "Two knots at its foot, tight.", 3),
                    new OpStep("The appendix is tied off, but it is still there.", "Scissors", "Cut. It lies in the dish.", 2),
                    new OpStep("The stump is wet and raw.", "Cautery pen", "A hiss. The stump is dry.", 2, 1),
                    new OpStep("Some cloudy fluid is left behind.", "Suction tube", "The belly is clean.", 1)
                }
            },
            new Operation
            {
                id = "gall", name = "Take out the gall bladder", plan = "take out the gall bladder", about = "Through small holes with a camera: free it, shut the duct and the vessel, cut it loose from the liver.", uses = new[] { "opset", "gauze" },
                steps = new[]
                {
                    new OpStep("You need a way in, no bigger than a coin.", "Scalpel", "Four tiny cuts.", 2),
                    new OpStep("It is dark in there.", "Camera", "On the screen: the liver, and under it a thick green bag.", 1),
                    new OpStep("The bag lies flat against its duct.", "Forceps", "You hold it up. Now the duct and the vessel show.", 2),
                    new OpStep("The duct and the vessel run side by side. Both have to be shut.", "Clamp", "A clip on the duct, a clip on the vessel. You check it twice.", 3),
                    new OpStep("Both are shut, but still whole.", "Scissors", "Cut, between the clips.", 3),
                    new OpStep("The bag is still stuck to the liver.", "Cautery pen", "Little by little it comes loose, without a drop of blood.", 3, 1),
                    new OpStep("Some fluid stands under the liver.", "Suction tube", "Dry. The bag comes out through the biggest hole, with three stones in it.", 1)
                }
            },
            new Operation
            {
                id = "gut", name = "Free a blocked gut", plan = "free the gut", about = "Open the belly, find the place where the gut goes from wide to flat, and cut the scar that squeezes it.", uses = new[] { "opset", "gauze", "stitches" },
                steps = new[]
                {
                    new OpStep("The old scar shows the way.", "Scalpel", "A long cut down the middle.", 3),
                    new OpStep("The belly is so full that everything pushes out.", "Retractor", "The belly stays open, the gut lies on warm swabs.", 1, 4),
                    new OpStep("Wide loops, one after the other.", "Forceps", "You follow the gut by hand: wide, wide, wide... flat. Here it is.", 2),
                    new OpStep("A hard string of scar lies around the gut.", "Scissors", "Snip. The gut springs free, and slowly gets its colour back.", 3),
                    new OpStep("The string left a weak spot in the wall of the gut.", "Needle and thread", "A row of fine stitches over the weak spot.", 3),
                    new OpStep("Some fluid leaked into the belly.", "Salt water rinse", "You rinse until the water stays clear.", 1),
                    new OpStep("The water stands between the loops.", "Suction tube", "The belly is dry.", 1)
                }
            },
            new Operation
            {
                id = "spleen", name = "Stop a bleeding in the belly", plan = "stop the bleeding of the spleen", about = "Fast: open the belly, suck out the blood, clamp the vessel, take out the torn spleen.", uses = new[] { "opset", "gauze", "stitches", "blood" },
                steps = new[]
                {
                    new OpStep("The belly is hard and full of blood. There is no time to lose.", "Scalpel", "One long cut. Blood runs over the edge.", 2),
                    new OpStep("You see nothing but blood.", "Suction tube", "The level falls. Behind the stomach it keeps coming.", 2),
                    new OpStep("Your hands need room on the left, under the ribs.", "Retractor", "Now you see the spleen, with a deep tear.", 1, 3),
                    new OpStep("The big vessel to the spleen pumps blood out.", "Clamp", "The clamp bites. The pressure stops falling. Everybody breathes out.", 3),
                    new OpStep("Behind the clamp the vessel has to be shut for good.", "Needle and thread", "Two strong knots.", 3),
                    new OpStep("The torn spleen cannot be saved.", "Scissors", "It comes loose, and out.", 2),
                    new OpStep("The place where it was still oozes.", "Cautery pen", "Dry, everywhere.", 2, 1),
                    new OpStep("Later some blood can still come.", "Drain tube", "A thin tube keeps watch.", 1)
                }
            },
            new Operation
            {
                id = "skull", name = "Open the skull and let blood out", plan = "small hole on the left side of the head", about = "A small hole in the bone, open the hard skin of the brain, let the blood out, and close it.", uses = new[] { "opset", "gauze", "stitches" },
                steps = new[]
                {
                    new OpStep("A shaved, brown spot above the ear.", "Scalpel", "A short cut, straight to the bone.", 2),
                    new OpStep("The skin of the head bleeds a lot.", "Cautery pen", "The edges are dry.", 1),
                    new OpStep("The edges of the skin fall shut.", "Retractor", "The white bone lies free.", 1, 1),
                    new OpStep("The blood is behind the bone.", "Bone drill", "Slowly... the sound changes... stop! You are through, and not a hair further.", 3),
                    new OpStep("A blue, tight skin bulges in the hole.", "Scissors", "A tiny cross. Dark blood runs out by itself, and the pressure falls.", 3),
                    new OpStep("Thick, old blood is left behind.", "Salt water rinse", "Until the water stays clear. The brain moves with the heart again.", 2),
                    new OpStep("Tomorrow some more can come.", "Drain tube", "A soft tube stays under the bone for a day.", 2)
                }
            },
            new Operation
            {
                id = "stent", name = "Open a vessel of the heart", plan = "open the vessel of the heart", sleep = false, about = "Through the wrist with a wire, all the way to the heart. A balloon opens the narrow spot and a stent keeps it open.", uses = new[] { "plates", "contrast", "gauze" },
                steps = new[]
                {
                    new OpStep("The vessel beats under the skin of the wrist.", "Scalpel", "A cut of two millimetres. The needle sits in the vessel.", 3),
                    new OpStep("The way to the heart is long and full of turns.", "Guide wire", "Up the arm, around the corner, and into the vessel of the heart.", 3),
                    new OpStep("On the screen the vessel stops halfway. That is the clot.", "Balloon", "Ten seconds of pressure... the blood flows!", 2),
                    new OpStep("The open spot wants to fall shut again.", "Stent", "The little tube of metal opens and stays.", 3),
                    new OpStep("The hole in the wrist is still there.", "Swabs", "You press for five minutes. It is dry.", 1)
                }
            },
            new Operation
            {
                id = "chesttube", name = "Put a tube in the chest", plan = "tube in the left side", sleep = false, about = "A small cut between the ribs, a tube in, and the air can get out. The lung unfolds by itself.", uses = new[] { "opset", "gauze", "stitches" },
                steps = new[]
                {
                    new OpStep("You feel the gap between the fourth and the fifth rib.", "Scalpel", "A cut just above the lower rib, where no vessel runs.", 3),
                    new OpStep("Under the skin is still a layer of muscle.", "Forceps", "You push the muscle apart. A hiss: air comes out.", 2),
                    new OpStep("The hole wants to fall shut.", "Drain tube", "The tube slides in, up and to the back.", 3),
                    new OpStep("The tube can slip out with every breath.", "Needle and thread", "Two stitches hold it.", 2),
                    new OpStep("The skin around the tube is open.", "Wound dressing", "Airtight. Bubbles in the bottle: the lung comes back.", 0)
                }
            }
        };

        public static readonly OpStep Swabs = new OpStep("Before you close: did everything come out?", null, null, 0);

        private static readonly Dictionary<string, Operation> ById = Make();

        private static Dictionary<string, Operation> Make()
        {
            Dictionary<string, Operation> all = new Dictionary<string, Operation>();
            for (int i = 0; i < All.Length; i++)
            {
                all.Add(All[i].id, All[i]);
            }
            return all;
        }

        public static Operation Find(string id)
        {
            return id != null && ById.TryGetValue(id, out Operation o) ? o : null;
        }

        /// <summary>Every step with a tool, in order. <see cref="Swabs"/> stands where the swabs are counted.</summary>
        public static List<OpStep> StepsOf(Operation o)
        {
            List<OpStep> all = new List<OpStep>(o.sleep ? Before : BeforeAwake);
            all.AddRange(o.steps);
            if (o.sleep)
            {
                all.Add(Swabs);
                all.AddRange(After);
            }
            return all;
        }
    }
}

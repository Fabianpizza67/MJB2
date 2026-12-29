using System.Collections.Generic;

namespace CityGame.Medical
{
    /// <summary>Bones, wounds and the head: mostly what falls and crashes do.</summary>
    public static partial class ConditionBook
    {
        private static void AddBody(List<Condition> all)
        {
            all.Add(new Condition
            {
                id = "bruise", name = "Bruise or sprain", group = CareGroup.Bones, danger = 0, often = 2, street = true, part = BodyPart.LeftLeg, kind = InjuryKind.Bruise,
                about = "Something was stretched or squeezed, but nothing is broken.", tell = "It hurts and swells like a broken bone. Only an X-ray shows the difference.",
                main = "\"I twisted it and now I can hardly use it.\"", start = "\"An hour ago, when I fell.\"", pain = "\"Here, where it is thick.\"",
                skin = "A blue and yellow swelling. The skin is closed.", limbs = "It is swollen and sore, but it still moves.", plan = new[] { "med:ibuprofen", "do:bandage" }, pulse = 6
            });
            all.Add(new Condition
            {
                id = "break", name = "Broken bone, still in place", group = CareGroup.Bones, danger = 0, often = 3, part = BodyPart.LeftArm, kind = InjuryKind.Break,
                about = "The bone has a crack but it stayed where it belongs. It has to stand still to grow together.", tell = "The X-ray shows a thin line. The bone is straight.",
                main = "\"I fell on it and I heard a crack.\"", start = "\"Just now, I fell.\"", pain = "\"Right on the bone, when you press on it.\"",
                skin = "A swelling. The skin is closed.", limbs = "It hurts very much at one point. It has its normal shape.", xray = "A thin line through the bone. Both sides are in place.",
                plan = new[] { "med:paracetamol", "do:cast" }, pulse = 12
            });
            all.Add(new Condition
            {
                id = "moved_break", name = "Broken bone, out of its place", group = CareGroup.Bones, danger = 1, often = 3, part = BodyPart.RightArm, kind = InjuryKind.Break,
                about = "The two halves of the bone moved. They have to be pulled straight before the plaster, and that hurts: give morphine first.", tell = "It has a wrong shape, and the X-ray shows a step in the bone.",
                main = "\"It is bent! Look at it!\"", start = "\"Just now, in the fall.\"", pain = "\"All of it. Do not touch it!\"",
                skin = "A big swelling. The skin is closed.", limbs = "It has a bend where there is no joint. The fingers and toes are warm.", xray = "The bone is broken and the two halves do not line up.",
                plan = new[] { "med:morphine", "do:setbone", "do:cast" }, pulse = 24, pressure = 8
            });
            all.Add(new Condition
            {
                id = "open_break", name = "Badly broken bone (open)", group = CareGroup.Bones, danger = 2, often = 2, part = BodyPart.LeftLeg, kind = InjuryKind.Break,
                about = "The bone broke in pieces and came through the skin. Plaster is not enough: it needs a plate with screws. Dirt came in, so antibiotics too.", tell = "There is a wound on top of the break.",
                main = "\"My leg... I can see the bone...\"", start = "\"Just now. It was a hard knock.\"", pain = "\"Everywhere!\"",
                skin = "An open wound with bone in it. It bleeds.", limbs = "Bent and loose. It cannot carry anything.", xray = "The bone is in three pieces, one of them outside the skin.",
                blood = "Some blood was lost.", plan = new[] { "med:morphine", "med:amoxicillin", "op:plate" }, pulse = 34, pressure = -18
            });
            all.Add(new Condition
            {
                id = "shoulder", name = "Shoulder out of its joint", group = CareGroup.Bones, danger = 0, often = 2, part = BodyPart.RightArm, kind = InjuryKind.Bruise,
                about = "The ball of the arm slipped out of the shoulder. It goes back with one calm pull.", tell = "The shoulder looks square and the arm cannot move. The X-ray shows an empty joint and no break.",
                main = "\"My shoulder popped out. I cannot lift my arm.\"", start = "\"When I caught myself on that arm.\"", pain = "\"In my shoulder.\"",
                skin = "The shoulder looks square instead of round.", limbs = "The arm hangs and does not turn.", xray = "The ball is not in its joint. Nothing is broken.",
                plan = new[] { "med:morphine", "do:setjoint", "do:bandage" }, pulse = 18
            });
            all.Add(new Condition
            {
                id = "ribs", name = "Broken ribs", group = CareGroup.Bones, danger = 1, often = 2, part = BodyPart.Chest, kind = InjuryKind.Break,
                about = "Ribs heal without plaster, but breathing hurts. With good painkillers people breathe deeply enough to stay healthy.", tell = "Pain with every breath, like a collapsed lung, but both lungs sound normal.",
                main = "\"It stabs when I breathe in.\"", start = "\"Since something hit my chest.\"", pain = "\"On the side, when I breathe or laugh.\"",
                skin = "A big bruise on the side of the chest.", chest = "Both lungs sound normal, but the breath is short because it hurts.", xray = "Two ribs are broken. The lungs are full.",
                plan = new[] { "med:paracetamol", "med:ibuprofen", "do:rest" }, pulse = 14, oxygen = -2
            });
            all.Add(new Condition
            {
                id = "cut", name = "Cut", group = CareGroup.Wounds, danger = 1, often = 3, street = true, part = BodyPart.LeftArm, kind = InjuryKind.Cut,
                about = "Clean it, close it with stitches, and protect against tetanus.", tell = "You can see the bottom of the wound and there is nothing in it.",
                main = "\"I cut myself and it does not stop.\"", start = "\"A moment ago, on some glass.\"", pain = "\"In the cut.\"",
                skin = "A straight cut that bleeds. The bottom is clean and nothing is in it.", limbs = "Everything below the cut moves and feels.",
                plan = new[] { "do:clean", "do:stitch", "med:tetanus" }, pulse = 10
            });
            all.Add(new Condition
            {
                id = "deep_wound", name = "Deep wound with something in it", group = CareGroup.Wounds, danger = 2, often = 2, part = BodyPart.LeftLeg, kind = InjuryKind.Cut,
                about = "A bullet, metal or glass went deep. It has to come out in the operating room. Stitches on top would lock the dirt in.", tell = "You cannot see the bottom, and the X-ray or scan shows something in it.",
                main = "\"Something went into me.\"", start = "\"Just now. It went very fast.\"", pain = "\"Deep inside.\"",
                skin = "A small, deep hole that keeps bleeding. You cannot see the bottom.", limbs = "Below the wound it feels cold.", xray = "Something hard and white sits deep in the flesh.", scan = "A piece of metal lies beside a big blood vessel.",
                blood = "A lot of blood was lost.", plan = new[] { "do:drip", "med:tetanus", "op:wound" }, pulse = 32, pressure = -22, oxygen = -2
            });
            all.Add(new Condition
            {
                id = "burn", name = "Burn", group = CareGroup.Wounds, danger = 1, often = 2, street = true, part = BodyPart.RightArm, kind = InjuryKind.Cut,
                about = "Cool it first, then cover it. Burned skin loses water, so give a drip as well.", tell = "Blisters, and no wound that you can close.",
                main = "\"I spilled boiling water over myself.\"", start = "\"Ten minutes ago.\"", pain = "\"It burns like fire.\"", more = "\"I am very thirsty.\"",
                skin = "Red, wet skin with blisters, as big as three hands.", blood = "The blood is a little thick: water was lost.", plan = new[] { "do:cool", "med:paracetamol", "do:drip", "do:bandage" }, pulse = 20, pressure = -8
            });
            all.Add(new Condition
            {
                id = "infected_wound", name = "Infected wound", group = CareGroup.Wounds, danger = 1, often = 2, part = BodyPart.RightLeg, kind = InjuryKind.Cut,
                about = "An old wound with bacteria in it. Clean it and give antibiotics. Do not stitch it: the dirt has to come out.", tell = "The wound is days old, and there is fever.",
                main = "\"That old wound hurts more every day.\"", start = "\"The wound is from last week.\"", pain = "\"Around the wound. It beats like my heart.\"", more = "\"I shiver sometimes.\"",
                skin = "An old wound, red, hot and yellow at the edges. A red line runs up from it.", blood = "Many white blood cells: the body fights bacteria.",
                plan = new[] { "do:clean", "med:amoxicillin", "do:bandage" }, pulse = 18, fever = 1.7f
            });
            all.Add(new Condition
            {
                id = "concussion", name = "Concussion", group = CareGroup.Head, danger = 0, often = 3, street = true, part = BodyPart.Head, kind = InjuryKind.Concussion,
                about = "The brain was shaken. Dark, quiet and rest is all it needs.", tell = "Both eyes react the same, and the scan is normal. When one pupil is wide it is a bleeding.",
                main = "\"I hit my head and everything spins.\"", start = "\"Just now. I do not remember all of it.\"", pain = "\"My head.\"", more = "\"I feel sick, and the light is too bright.\"",
                skin = "A bump on the head.", head = "Slow answers. Both pupils are the same and react to light.", plan = new[] { "med:paracetamol", "do:rest" }, pulse = 4
            });
            all.Add(new Condition
            {
                id = "skull_bleed", name = "Bleeding under the skull", group = CareGroup.Head, danger = 3, often = 1, part = BodyPart.Head, kind = InjuryKind.Concussion,
                about = "Blood presses on the brain. It has to get out through a small hole in the skull, and fast. Nothing that thins the blood!", tell = "First awake, then sleepy, with one wide pupil. The scan shows it.",
                main = "\"My head... I am so tired...\"", start = "\"I hit my head. First I was fine.\"", pain = "\"The worst headache ever.\"", more = "\"I threw up twice.\"",
                skin = "A bump on the side of the head.", head = "Sleepy. One pupil is wide and does not react. One arm is weak.", scan = "A white crescent of blood between the skull and the brain, on the left side.",
                plan = new[] { "do:oxygen", "op:skull" }, pulse = -18, pressure = 42, oxygen = -3
            });
        }
    }
}

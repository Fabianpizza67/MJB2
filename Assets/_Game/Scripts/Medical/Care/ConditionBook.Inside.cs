using System.Collections.Generic;

namespace CityGame.Medical
{
    /// <summary>Lungs, heart and belly.</summary>
    public static partial class ConditionBook
    {
        private static void AddInside(List<Condition> all)
        {
            all.Add(new Condition
            {
                id = "collapsed_lung", name = "Collapsed lung", group = CareGroup.Lungs, danger = 3, often = 1, part = BodyPart.Chest, kind = InjuryKind.Break,
                about = "Air got between the lung and the ribs and pushes the lung flat. A tube through the side lets the air out.", tell = "One side makes no sound at all. With broken ribs or pneumonia you still hear it.",
                main = "\"I... cannot... breathe...\"", start = "\"Suddenly, after a knock on my chest.\"", pain = "\"One side of my chest.\"",
                skin = "The lips are a little blue.", chest = "No breath sounds on the left side. It sounds hollow when you tap on it.", xray = "The left lung is as small as a fist. There is only air around it.",
                plan = new[] { "do:oxygen", "op:chesttube" }, pulse = 40, pressure = -20, oxygen = -13
            });
            all.Add(new Condition
            {
                id = "pneumonia", name = "Pneumonia", group = CareGroup.Lungs, danger = 1, often = 3,
                about = "Bacteria in a lung. Antibiotics cure it, and oxygen helps until they work.", tell = "Fever with crackling on one side, and a white spot on the X-ray. The flu has no spot.",
                main = "\"I cough all day and I am so tired.\"", start = "\"Four days ago, after a cold.\"", pain = "\"In my side when I cough.\"", more = "\"Yellow slime comes up. I sweat at night.\"",
                skin = "Hot and sweaty.", chest = "Crackling low on the right side.", xray = "A white spot in the right lung.", blood = "Many white blood cells: the body fights bacteria.",
                plan = new[] { "med:amoxicillin", "do:oxygen", "med:paracetamol" }, pulse = 22, oxygen = -7, fever = 2.1f
            });
            all.Add(new Condition
            {
                id = "asthma", name = "Asthma attack", group = CareGroup.Lungs, danger = 2, often = 2, street = true,
                about = "The small pipes in the lungs squeeze shut. The inhaler opens them within minutes.", tell = "Whistling on both sides, no fever, and they had it before.",
                main = "\"My chest is so tight. I left my inhaler at home.\"", start = "\"Half an hour ago. I was running for the bus.\"", pain = "\"It does not hurt, it is just shut.\"", more = "\"I have had this since I was a child.\"",
                chest = "Whistling on both sides with every breath out.", xray = "Clear lungs with a lot of air in them.", plan = new[] { "med:inhaler", "do:oxygen" }, pulse = 32, oxygen = -8
            });
            all.Add(new Condition
            {
                id = "lung_clot", name = "Blood clot in the lung", group = CareGroup.Lungs, danger = 3, often = 1,
                about = "A clot from the leg got stuck in the lung. Heparin stops it from growing.", tell = "Short of breath with clean lungs, and one thick leg. Only the scan proves it. It looks like a heart attack.",
                main = "\"Suddenly I had no breath, and my chest hurts.\"", start = "\"An hour ago, out of nothing.\"", pain = "\"In my chest when I breathe in.\"", more = "\"I sat in a plane for eleven hours yesterday.\"",
                limbs = "The left calf is thick, red and sore.", chest = "Both lungs sound clean, but the breath is very fast.", scan = "A dark plug in a big blood vessel of the lung.", blood = "The number for clots is very high.",
                ecg = "Fast, but regular.", plan = new[] { "do:oxygen", "med:heparin" }, pulse = 44, pressure = -16, oxygen = -10
            });
            all.Add(new Condition
            {
                id = "heart_attack", name = "Heart attack", group = CareGroup.Heart, danger = 3, often = 2,
                about = "A blood vessel of the heart is shut. Aspirin and nitro first, then the vessel is opened with a tiny balloon and a stent.", tell = "Pressure on the chest that goes to the arm, and a raised line on the heart film.",
                main = "\"It is like an elephant sits on my chest.\"", start = "\"Forty minutes ago. I was only watching TV.\"", pain = "\"In the middle of my chest, and down my left arm.\"", more = "\"I feel sick and I am scared.\"",
                skin = "Grey and covered in cold sweat.", chest = "The lungs are clean.", blood = "The number for a damaged heart is high.", ecg = "The line after every beat stands far too high.", echo = "One wall of the heart hardly moves.",
                plan = new[] { "med:aspirin", "med:nitro", "op:stent" }, pulse = 22, pressure = -14, oxygen = -4
            });
            all.Add(new Condition
            {
                id = "rhythm", name = "Heart out of rhythm", group = CareGroup.Heart, danger = 1, often = 2,
                about = "The upper half of the heart flutters. A beta blocker slows it down, heparin keeps clots away.", tell = "The pulse is fast and has no pattern at all.",
                main = "\"My heart jumps around like a fish.\"", start = "\"This morning, when I got up.\"", pain = "\"It does not hurt. It is a strange feeling.\"", more = "\"I get dizzy on the stairs.\"",
                chest = "The heart beats fast and without any pattern.", ecg = "Every gap between two beats has another length.", plan = new[] { "med:betablocker", "med:heparin" }, pulse = 58, pressure = -6, oxygen = -2, irregular = true
            });
            all.Add(new Condition
            {
                id = "panic", name = "Panic attack", group = CareGroup.Heart, danger = 0, often = 2, street = true,
                about = "The body sounds an alarm without a reason. All tests are normal. Talking calmly helps, medicine does not.", tell = "It feels like a heart attack, but the heart film and the blood are normal.",
                main = "\"I am dying! My heart!\"", start = "\"Ten minutes ago, in a full shop.\"", pain = "\"My chest, everywhere.\"", more = "\"My fingers tingle. I cannot get enough air.\"",
                chest = "Fast breaths. The lungs and the heart are fine.", ecg = "Fast, and completely normal.", plan = new[] { "do:calm", "do:rest" }, pulse = 40, pressure = 18
            });
            all.Add(new Condition
            {
                id = "appendix", name = "Inflamed appendix", group = CareGroup.Belly, danger = 2, often = 3,
                about = "A small dead end of the gut is inflamed and can burst. It has to come out.", tell = "The pain moved from the navel to the lower right, and it hurts most when you let go.",
                main = "\"My belly hurts and I cannot stand up straight.\"", start = "\"Last night, around my navel.\"", pain = "\"Now it is low on the right.\"", more = "\"I do not want to eat. The bumps on the way here were awful.\"",
                belly = "Hard on the lower right. It hurts most when you let go.", blood = "Many white blood cells: the body fights bacteria.", scan = "The appendix is thick and swollen.", echo = "A thick tube at the lower right that cannot be pressed flat.",
                plan = new[] { "med:amoxicillin", "op:appendix" }, pulse = 20, fever = 1.1f
            });
            all.Add(new Condition
            {
                id = "food_poisoning", name = "Food poisoning", group = CareGroup.Belly, danger = 1, often = 3, street = true,
                about = "The gut wants to get rid of something. Give water back with a drip, and something against being sick. Antibiotics do not help.", tell = "Cramps everywhere instead of one point, and others who ate the same are sick too.",
                main = "\"I keep throwing up.\"", start = "\"Six hours after dinner.\"", pain = "\"Cramps, all over my belly.\"", more = "\"My friend ate the same and is sick too.\"",
                skin = "Dry lips.", belly = "Soft, with a lot of rumbling. It hurts a bit everywhere.", blood = "The blood is a little thick: water was lost.", plan = new[] { "do:drip", "med:antisick" }, pulse = 18, pressure = -10, fever = 0.6f
            });
            all.Add(new Condition
            {
                id = "gallstones", name = "Gallstones", group = CareGroup.Belly, danger = 1, often = 2,
                about = "Stones block the gall bladder. It comes out through four small holes, with a camera.", tell = "Pain on the upper right after fat food. The echo shows the stones, an X-ray does not.",
                main = "\"I had fries, and an hour later this pain came.\"", start = "\"After dinner. I have had it before.\"", pain = "\"On the right, under my ribs. It goes to my shoulder.\"",
                skin = "The white of the eyes is a little yellow.", belly = "Sore under the ribs on the right.", blood = "The numbers of the liver are high.", echo = "Three bright stones with a shadow behind them, in a thick gall bladder.",
                plan = new[] { "med:morphine", "op:gall" }, pulse = 16, fever = 0.7f
            });
            all.Add(new Condition
            {
                id = "kidney_stone", name = "Kidney stone", group = CareGroup.Belly, danger = 0, often = 2,
                about = "A small stone on its way out. It passes by itself with a painkiller against the swelling and a lot of water.", tell = "They cannot lie still. With an appendix nobody wants to move.",
                main = "\"It comes in waves. I cannot sit, I cannot lie.\"", start = "\"Two hours ago, suddenly.\"", pain = "\"In my back, on the side, down to my groin.\"", more = "\"There was some blood when I went to the toilet.\"",
                belly = "The belly is soft. It hurts when you tap on the back.", xray = "A small white dot beside the spine.", scan = "A stone of four millimetres below the kidney.", echo = "The kidney is a little swollen.",
                plan = new[] { "med:ibuprofen", "do:drip" }, pulse = 24, pressure = 14
            });
            all.Add(new Condition
            {
                id = "ulcer", name = "Bleeding stomach ulcer", group = CareGroup.Belly, danger = 2, often = 2,
                about = "A sore in the stomach that bleeds. An acid blocker lets it heal, and new blood fills them up. Never ibuprofen or aspirin!", tell = "Black stool, a low number for the blood, and often weeks of painkillers.",
                main = "\"I threw up something like coffee grounds.\"", start = "\"I had a sore stomach for weeks, but this is from today.\"", pain = "\"Above my navel. It burns.\"", more = "\"I take ibuprofen every day for my back. My stool was black.\"",
                skin = "Pale.", belly = "Sore above the navel.", blood = "Far too few red blood cells: blood was lost.", plan = new[] { "med:acidblocker", "do:blood" }, pulse = 36, pressure = -26
            });
            all.Add(new Condition
            {
                id = "blocked_gut", name = "Blocked gut", group = CareGroup.Belly, danger = 2, often = 1,
                about = "An old scar squeezes the gut shut. Nothing can pass until it is cut loose.", tell = "A big round belly, no stool for days, and an old scar.",
                main = "\"My belly is like a balloon and I throw up green stuff.\"", start = "\"Two days ago. I have not been to the toilet since.\"", pain = "\"All over, in waves.\"", more = "\"I had an operation on my belly years ago.\"",
                skin = "An old scar on the belly.", belly = "Round and tight. You hear high, tinkling sounds.", xray = "Wide loops of gut full of air, stacked like a ladder.", scan = "The gut is wide up to one point and flat behind it.",
                plan = new[] { "do:drip", "med:antisick", "op:gut" }, pulse = 26, pressure = -12, fever = 0.3f
            });
            all.Add(new Condition
            {
                id = "inner_bleed", name = "Bleeding inside the belly", group = CareGroup.Belly, danger = 3, often = 1, part = BodyPart.Chest, kind = InjuryKind.Bruise,
                about = "The spleen tore and bleeds into the belly. Outside you only see a bruise. Give blood and stop the bleeding in the operating room.", tell = "A hard knock, a low pressure that keeps falling, and dark fluid on the echo.",
                main = "\"I feel weak... it was only a knock...\"", start = "\"After the crash. It gets worse.\"", pain = "\"On the left, under my ribs, and in my left shoulder.\"", more = "\"I am cold and thirsty.\"",
                skin = "Pale and cold, with a bruise on the left side.", belly = "Hard as a board on the left.", blood = "Far too few red blood cells: blood was lost.", scan = "A tear in the spleen, with blood around it.", echo = "Dark fluid around the spleen that should not be there.",
                plan = new[] { "do:drip", "do:blood", "op:spleen" }, pulse = 52, pressure = -44, oxygen = -4
            });
        }
    }
}

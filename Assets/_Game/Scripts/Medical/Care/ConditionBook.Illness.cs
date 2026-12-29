using System.Collections.Generic;

namespace CityGame.Medical
{
    /// <summary>The brain, infections, sugar, poison and the weather.</summary>
    public static partial class ConditionBook
    {
        private static void AddIllness(List<Condition> all)
        {
            all.Add(new Condition
            {
                id = "stroke", name = "Stroke (a clot in the brain)", group = CareGroup.Head, danger = 3, often = 2,
                about = "A clot shuts a blood vessel of the brain. The clot dissolver opens it, but it kills when there is a bleeding: always make a scan first.", tell = "Half of the face hangs and speech is strange. The scan shows no blood.",
                main = "\"I wan... the wor... wrong...\"", start = "Their partner says: \"An hour ago, at breakfast.\"", pain = "They shake their head: no pain.", more = "Their partner says: \"The cup fell out of their hand.\"",
                limbs = "The right arm and leg are weak.", head = "One corner of the mouth hangs. The words come out wrong.", scan = "A dark spot in the left half of the brain. There is no blood.", ecg = "Irregular now and then.",
                plan = new[] { "do:oxygen", "med:clotdissolver" }, pulse = 8, pressure = 44, oxygen = -2
            });
            all.Add(new Condition
            {
                id = "migraine", name = "Migraine", group = CareGroup.Head, danger = 0, often = 2,
                about = "A heavy headache that comes back. A painkiller, something against being sick, and a dark room.", tell = "They know it from before, and there is no fever and no knock on the head.",
                main = "\"Half my head explodes.\"", start = "\"This morning. I saw flashes first.\"", pain = "\"Behind my left eye.\"", more = "\"I have this every month. Please turn off the light.\"",
                head = "Light hurts. The eyes, the speech and the neck are normal.", plan = new[] { "med:ibuprofen", "med:antisick", "do:rest" }, pulse = 6, pressure = 8
            });
            all.Add(new Condition
            {
                id = "meningitis", name = "Meningitis", group = CareGroup.Head, danger = 3, often = 1,
                about = "Bacteria around the brain. Every minute counts: ceftriaxone at once. Amoxicillin is too weak.", tell = "Headache with fever and a stiff neck. Migraine and flu have no stiff neck.",
                main = "\"My head hurts so much and I am burning.\"", start = "\"Since last night. It goes fast.\"", pain = "\"My head and my neck.\"", more = "\"I cannot bend my neck.\"",
                skin = "Small purple spots that stay when you press on them.", head = "The neck is stiff as a board. Light hurts.", blood = "Extremely many white blood cells: bacteria.",
                plan = new[] { "med:ceftriaxone", "do:drip", "med:paracetamol" }, pulse = 38, pressure = -18, oxygen = -3, fever = 3f
            });
            all.Add(new Condition
            {
                id = "seizure", name = "Epilepsy", group = CareGroup.Head, danger = 2, often = 1, street = true,
                about = "A storm in the brain. Diazepam ends it. Then they need air and sleep.", tell = "They shook, bit their tongue, and have had it before. The sugar is normal.",
                main = "They mumble: \"What happened? Where am I?\"", start = "Somebody says: \"They fell down and shook for three minutes.\"", pain = "\"My tongue.\"", more = "A card in their pocket says: epilepsy.",
                skin = "The tongue is bitten.", limbs = "The muscles still twitch.", head = "Sleepy and confused. Both pupils are the same.", plan = new[] { "med:diazepam", "do:oxygen", "do:rest" }, pulse = 30, pressure = 14, oxygen = -6
            });
            all.Add(new Condition
            {
                id = "cold", name = "A cold", group = CareGroup.General, danger = 0, often = 1,
                about = "A virus in the nose. It goes away by itself: paracetamol and rest. Antibiotics do nothing.", tell = "Hardly any fever, and clean lungs.",
                main = "\"I sneeze all day.\"", start = "\"Two days ago, after that rain.\"", pain = "\"My throat, a little.\"", more = "\"My nose runs.\"",
                head = "A red nose and a red throat.", plan = new[] { "med:paracetamol", "do:rest" }, pulse = 4, fever = 0.4f
            });
            all.Add(new Condition
            {
                id = "flu", name = "Flu", group = CareGroup.General, danger = 0, often = 3,
                about = "A virus with high fever and sore muscles. Paracetamol, water and rest. Antibiotics do nothing.", tell = "High fever and pain in all muscles, but the lungs are clean and the X-ray is empty.",
                main = "\"Everything hurts and I am freezing.\"", start = "\"Yesterday, from one hour to the next.\"", pain = "\"All my muscles.\"", more = "\"Everybody at work has it.\"",
                skin = "Hot and red.", chest = "Clean lungs, a dry cough.", blood = "A few more white blood cells than normal: a virus.", plan = new[] { "med:paracetamol", "do:drip", "do:rest" }, pulse = 20, fever = 2.3f
            });
            all.Add(new Condition
            {
                id = "tonsils", name = "Tonsillitis", group = CareGroup.General, danger = 0, often = 2,
                about = "Bacteria in the throat. Amoxicillin and a painkiller.", tell = "White spots in the throat. With the flu the throat is only red.",
                main = "\"I cannot swallow.\"", start = "\"Three days ago.\"", pain = "\"My throat, on both sides.\"", more = "\"I have a fever as well.\"",
                head = "Two thick tonsils with white spots. The neck moves normally.", blood = "Many white blood cells: the body fights bacteria.", plan = new[] { "med:amoxicillin", "med:paracetamol" }, pulse = 14, fever = 1.5f
            });
            all.Add(new Condition
            {
                id = "low_sugar", name = "Low blood sugar", group = CareGroup.General, danger = 2, often = 2, street = true,
                about = "Too much insulin or too little food. Glucose wakes them up within a minute.", tell = "Sweaty, shaking and confused. It looks like being drunk or like a stroke: test the blood.",
                main = "\"I am... shaky... what did you say?\"", start = "\"I skipped lunch.\"", pain = "\"No pain.\"", more = "They carry an insulin pen.",
                skin = "Wet with cold sweat.", limbs = "The hands shake.", head = "Confused. The pupils are the same.", blood = "The sugar is far too low.", plan = new[] { "med:glucose" }, pulse = 28, pressure = -4
            });
            all.Add(new Condition
            {
                id = "high_sugar", name = "High blood sugar", group = CareGroup.General, danger = 2, often = 2,
                about = "Too little insulin: the blood turns sour. It needs both a lot of water and insulin.", tell = "Thirst for days and breath that smells of fruit. Glucose would make it worse.",
                main = "\"I am so thirsty, and I have to go to the toilet all the time.\"", start = "\"It got worse in the last three days.\"", pain = "\"My belly, a bit.\"", more = "\"I lost weight.\"",
                skin = "Very dry.", chest = "Deep, fast breaths that smell of fruit.", blood = "The sugar is five times too high and the blood is sour.", plan = new[] { "do:drip", "med:insulin" }, pulse = 30, pressure = -14
            });
            all.Add(new Condition
            {
                id = "allergy", name = "Severe allergic reaction", group = CareGroup.General, danger = 3, often = 2, street = true,
                about = "The body attacks a harmless thing and the throat swells shut. Adrenaline first, everything else after that.", tell = "Red bumps everywhere, minutes after food, medicine or a sting. Asthma has no bumps.",
                main = "\"My throat... it gets thick...\"", start = "\"Five minutes ago. I ate a cookie.\"", pain = "\"It itches everywhere!\"", more = "\"There were nuts in it...\"",
                skin = "Red bumps from head to toe. The lips are swollen.", chest = "Whistling, and a squeak when they breathe in.", plan = new[] { "med:adrenaline", "med:antihistamine", "do:oxygen" }, pulse = 50, pressure = -38, oxygen = -9
            });
            all.Add(new Condition
            {
                id = "overdose", name = "Overdose of painkillers", group = CareGroup.General, danger = 3, often = 1, street = true,
                about = "Too much morphine or something like it: they forget to breathe. The antidote brings them back in a minute.", tell = "Pupils as small as pins and a very slow breath.",
                main = "They hardly react.", start = "A friend says: \"They took something, twenty minutes ago.\"", pain = "No answer.", more = "There is an empty strip of strong painkillers in their pocket.",
                skin = "Blue lips.", chest = "Four breaths in a minute.", head = "The pupils are as small as pins.", blood = "Strong painkillers in the blood.", plan = new[] { "do:oxygen", "med:antidote" }, pulse = -22, pressure = -20, oxygen = -16
            });
            all.Add(new Condition
            {
                id = "heatstroke", name = "Heat stroke", group = CareGroup.General, danger = 2, often = 1, street = true,
                about = "The body cannot lose its heat any more. Cool them and give water. Paracetamol does not help against this fever.", tell = "Hours in the sun or hard work, hot and dry skin, and no infection in the blood.",
                main = "\"I am dizzy... so hot...\"", start = "\"I ran a marathon this morning.\"", pain = "\"My head, and cramps in my legs.\"", more = "\"I forgot to drink.\"",
                skin = "Hot, red and dry. No sweat.", head = "Confused. The neck moves normally.", blood = "The blood is thick: a lot of water was lost.", plan = new[] { "do:cool", "do:drip" }, pulse = 44, pressure = -20, fever = 3.4f
            });
        }
    }
}

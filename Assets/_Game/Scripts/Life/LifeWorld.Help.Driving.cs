using CityGame.Vehicles;

namespace CityGame.Life
{
    /// <summary>The Help pages about driving: gears, grip and driving aids, tyres, and using keyboard, controller and wheel.</summary>
    public sealed partial class LifeWorld
    {
        private void HelpGears(MenuPage page)
        {
            page.text = "In the settings you choose automatic, shifting by hand, or full manual with a clutch.";
            page.Line("Automatic: the car shifts. Press the pedal gently and it shifts early, press it down and it lets the engine turn faster.");
            page.Line("Shifting by hand: {all:Vehicle/ShiftUp} up and {all:Vehicle/ShiftDown} down. The car works the clutch for you.");
            page.Line("Full manual: hold the clutch {all:Vehicle/Clutch}, pick a gear ({Vehicle/Gear1}, {Vehicle/Gear2}, and on, or a gear stick), give a little gas and let the clutch go. On the keyboard the clutch comes up slowly by itself where it grips.");
            page.Line("Pull away in first. In second it works with care: more gas, and let the clutch up slowly. In third it is hard, and in the highest gears the engine always dies.");
            page.Line("An engine is strongest at a certain speed. Diesels (vans and trucks) pull low down, a sports engine wants to turn fast, and an electric car pulls at once.");
            page.Line("Does the car shake and hardly go faster? Then the gear is too high for your speed. Shift down. This can happen in every gear, also in sixth.");
            page.Line("Shifting by hand, a low gear goes in at every speed. Too low, and the engine screams at its limit and holds the car back hard. It does not break and costs nothing.");
            page.Line("Let the clutch up quickly then and the driven wheels can lock and slide, above all in a bend, on a wet road and in a car without ABS or traction control. Let it up slowly and it is much softer.");
            page.Line("Reverse: stand still first, then {all:Vehicle/GearReverse}. With a gear stick, push it in reverse with the clutch down.");
            page.Line("Engine dead? Clutch down or the lever in neutral, and start it with {all:Vehicle/EngineStart}.");
        }

        private void HelpGrip(MenuPage page)
        {
            page.text = "The driving level in the settings goes from 1 (easy) to 5 (realistic). The higher it is, the more of this you feel.";
            page.Line("Tyres have a limited grip, for braking, pulling away and steering together. Brake hard in a bend and the car goes straight on. So brake before the bend, steer, and then give gas.");
            page.Line("Braking puts weight on the front wheels: they grip more and the back gets light. Gas puts the weight on the back.");
            page.Line("The front slides (the car turns too little): let go of the gas and steer a bit less. The back slides: steer to where the car is going, and do not brake hard.");
            page.Line("Cars with front wheel drive run wide with too much gas. With rear wheel drive the back comes round. Heavy vehicles need much more room for all of it.");
            page.Line("A wet road takes about a quarter of the grip, and worn tyres make that worse. Keep more distance. Grass and sand are slippery too.");
            page.Line("ABS keeps the wheels turning when you brake hard, so you can still steer. Traction control holds the engine back when the wheels spin. A small lamp blinks when they work.");
            page.Line("Not every car has them. Old and cheap cars have none, and then a wheel can lock: let the brake go a little. At level 1 to 3 every car helps you.");
            page.Line("A supercar can switch both off: {all:Vehicle/Aids}, or Car on the screen. The lamps stay on while they are off, and next time you get in they work again.");
        }

        private void HelpTyres(MenuPage page)
        {
            TyreConfig t = VehicleConfigStore.Current.tyres;
            page.Line("Tyres wear a little with every kilometre: a set lasts about " + Whole(t.life_km) + " km of quiet driving. Spinning wheels, locked wheels and sliding wear them much faster.");
            page.Line("Worn tyres have less grip. You hardly notice it until half, and then it goes fast: worn out tyres keep about " + Whole(t.worn_grip_dry * 100f) + "% on a dry road and "
                + Whole(t.worn_grip_wet * 100f) + "% on a wet one.");
            page.Line("What is left is on the screen of the car, under Car. Below " + Whole(t.warn_below) + "% you get a message and a lamp comes on.");
            page.Line("A garage puts on new ones, for the front and the back apart. They are not part of 'Repair everything'.");
            page.Line("For a full set, before what the garage asks for the work: small car " + Euro(t.cheap_cents) + ", normal car " + Euro(t.mid_cents) + ", fast car " + Euro(t.top_cents) + ", supercar "
                + Euro(t.super_cents) + ", van " + Euro(t.van_cents) + ", truck " + Euro(t.truck_cents) + ".");
            page.Line("Each car keeps its own tyres, also when you sell it. A used car from the dealer does not have new ones.");
        }

        private static void HelpDevices(MenuPage page)
        {
            page.Line("Keyboard, controller and steering wheel work at the same time. You can steer with the one and press buttons on the other.");
            page.Line("Every key and button can be changed in the menu, under the controls.");
            page.Line("Analog keyboard: let its own program act as a controller, with the right trigger for gas, the left trigger for the brake and the left stick for steering. The game then follows how far you press. All other keys keep working.");
            page.Line("Do the pockets or your keys open when you walk with such a keyboard? Switch on 'The controller only drives' at the top of the controls page.");
            page.Line("Steering wheel: choose it on the tab Steering wheel and follow the steps. While it is in use, controllers do not steer. With a wheel and an analog keyboard together, switch off 'Ignore controllers' there.");
            page.Line("Pedals, a clutch pedal and a gear stick may be separate devices. Put the gears and reverse under Keys and buttons, in the column for the wheel.");
            page.Line("Controller on foot: {pad:Player/Punch} hits, {pad:Player/Block} blocks, {pad:Phone/OpenPhone} is the phone. {pad:Player/HomeKeys} locks a door or the car next to you, or shows your keys.");
        }
    }
}

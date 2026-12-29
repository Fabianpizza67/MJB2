using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.Vehicles.Screens;

namespace CityGame.Vehicles
{
    /// <summary>
    /// What happens when the local player presses something in the car: the same for a click on the dashboard, a key, a controller button and
    /// a button on a steering wheel. Everything others can notice goes to the server; only the own radio and calls are handled here.
    /// </summary>
    public static class CabinButtons
    {
        private const float VolumeStep = 0.1f;

        /// <summary>The last thing pressed (tests, and later the hand that reaches for it).</summary>
        public static CabinControl LastPressed { get; private set; } = CabinControl.None;

        public static void Press(VehicleNet car, CabinControl control)
        {
            int seat = car != null && car.IsSpawned ? car.Seats.SeatOf(car.NetworkManager.LocalClientId) : -1;
            if (!CabinControls.CanUse(control, seat))
            {
                return;
            }
            LastPressed = control;
            car.ClickSound();
            int window = CabinControls.WindowOf(control);
            if (window >= 0)
            {
                car.RequestCabin(CabinAction.Window, window);
                return;
            }
            switch (control)
            {
                case CabinControl.Hazards: car.RequestCabin(CabinAction.Hazards); break;
                case CabinControl.LightDial: car.RequestNextLights(); break;
                case CabinControl.WiperStalk: car.RequestCabin(CabinAction.Wipers, CabinRules.MaxWipers + 1); break;
                case CabinControl.Engine: car.RequestCabin(CabinAction.Engine, 2); break;
                case CabinControl.DoorLock: car.RequestToggleLock(); break;
                case CabinControl.Belt:
                case CabinControl.PassengerBelt:
                case CabinControl.RearBelt2:
                case CabinControl.RearBelt3:
                case CabinControl.RearBelt4: car.RequestCabin(CabinAction.Belt); break;
                case CabinControl.Bunk: car.RequestCabin(CabinAction.Bunk); break;
                case CabinControl.CruiseSet: car.RequestCabin(CabinAction.CruiseSet); break;
                case CabinControl.CruiseResume: car.RequestCabin(CabinAction.CruiseResume); break;
                case CabinControl.CruiseCancel: car.RequestCabin(CabinAction.CruiseCancel); break;
                case CabinControl.CruiseUp: car.RequestCabin(CabinAction.CruiseUp); break;
                case CabinControl.CruiseDown: car.RequestCabin(CabinAction.CruiseDown); break;
                default: Media(control); break;
            }
        }

        /// <summary>Radio and calls: they belong to the player's own phone.</summary>
        public static void Media(CabinControl control)
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            if (car != null && !car.Cabin.Powered && (control == CabinControl.NextTrack || control == CabinControl.PreviousTrack))
            {
                // The radio has no power: the button wakes the car first.
                car.RequestCabin(CabinAction.Wake);
                return;
            }
            switch (control)
            {
                case CabinControl.VolumeUp: PhoneRadio.Volume += VolumeStep; break;
                case CabinControl.VolumeDown: PhoneRadio.Volume -= VolumeStep; break;
                case CabinControl.NextTrack: CarRadioPage.Step(1); break;
                case CabinControl.PreviousTrack: CarRadioPage.Step(-1); break;
                case CabinControl.Answer:
                    if (PhoneClient.Phase == CallPhase.Incoming)
                    {
                        PhoneClient.Ask(PhoneOp.Answer);
                    }
                    break;
                case CabinControl.HangUp:
                    if (PhoneClient.Phase == CallPhase.Ended)
                    {
                        PhoneClient.DismissCall();
                    }
                    else if (PhoneClient.Phase != CallPhase.None)
                    {
                        PhoneClient.Ask(PhoneOp.HangUp);
                    }
                    break;
            }
        }
    }
}

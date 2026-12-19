using System.Collections.Generic;
using System.Runtime.InteropServices;
using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// The sums of force feedback, the limits that keep it safe, which device is chosen, and the memory layout for DirectInput. What a real
    /// wheel does with it is UNVERIFIED: no test here moves a wheel.
    /// </summary>
    public static class SelfTestsForce
    {
        private static readonly WheelForceStrengths Full = new WheelForceStrengths { overall = 1f, spring = 1f, tyres = 1f, road = 1f, jolts = 1f };

        public static void Run()
        {
            Centring();
            Road();
            Limits();
            Tests();
#if UNITY_EDITOR_WIN
            Choice();
            DirectInputLayout();
#endif
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "force: " + what);
        }

        private static void Centring()
        {
            WheelForceSituation s = new WheelForceSituation { speed = 25f, align = -0.4f, frontSlip = 0.5f, roughness = 0.02f, wheelAngle = 60f, lockAngle = 450f };
            WheelForces corner = WheelForceModel.Compute(s, Full);
            s.align = -0.15f;
            s.frontSlip = 2f;
            WheelForces sliding = WheelForceModel.Compute(s, Full);
            s.align = -0.4f;
            s.frontSlip = 0.5f;
            WheelForces caught = WheelForceModel.Compute(s, Full);
            Check(corner.push < -0.3f && sliding.spring < corner.spring * 0.4f && sliding.push > corner.push && sliding.centre > corner.centre * 0.4f,
                "pulls back in a right-hand corner and goes light when the front slides");
            Check(Mathf.Approximately(caught.push, corner.push) && Mathf.Approximately(caught.centre, corner.centre), "gets its weight back when the tyres catch");
            float slow = Mathf.Abs(Pull(5f, 60f));
            float fast = Mathf.Abs(Pull(25f, 60f));
            Check(slow > 0f && fast > slow * 1.5f && Mathf.Abs(Pull(25f, 200f)) > fast && Mathf.Abs(Pull(25f, 10f)) < fast, "the pull to the middle grows with speed and steering angle");
            Check(Pull(25f, 60f) < 0f && Pull(25f, -60f) > 0f && Pull(25f, 0f) == 0f, "it pulls to the middle from both sides");
            s = new WheelForceSituation { speed = 0f, wheelAngle = 20f, lockAngle = 450f };
            Check(WheelForceModel.Compute(s, Full).spring < corner.spring * 0.3f, "the spring is weak in a standing car");
            s = new WheelForceSituation { wheelAngle = 280f, lockAngle = 270f };
            float right = WheelForceModel.Compute(s, Full).push;
            s.wheelAngle = -300f;
            Check(right < -0.5f && WheelForceModel.Compute(s, Full).push > 0.95f, "past the car's own range the wheel is pushed back (soft lock)");
        }

        private static float Pull(float speed, float angle)
        {
            return WheelForceModel.Compute(new WheelForceSituation { speed = speed, wheelAngle = angle, lockAngle = 450f }, Full).centre;
        }

        private static void Road()
        {
            Check(WheelForceModel.Kerb(0.12f, 0.2f) > 0.5f && WheelForceModel.Kerb(0.02f, 0.3f) == 0f && WheelForceModel.Roughness("cobbles") > WheelForceModel.Roughness("asphalt") * 5f,
                "a kerb knocks, a slope does not, cobbles are rougher than asphalt");
            WheelForceSituation s = new WheelForceSituation { speed = 20f, roughness = WheelForceModel.Roughness("asphalt"), lockAngle = 450f };
            WheelForceStrengths usual = new WheelForceStrengths { overall = 0.6f, spring = 0.5f, tyres = 0.8f, road = 0.4f, jolts = 0.6f };
            float asphalt = WheelForceModel.Compute(s, usual).vibration;
            s.roughness = WheelForceModel.Roughness("cobbles");
            float cobbles = WheelForceModel.Compute(s, usual).vibration;
            s.knock = 1f;
            float crash = WheelForceModel.Compute(s, usual).vibration;
            s.speed = 0f;
            s.knock = 0f;
            Check(asphalt > 0.01f && asphalt < 0.04f && cobbles > asphalt * 3f && cobbles < 0.15f && crash > cobbles * 2f && WheelForceModel.Compute(s, usual).vibration == 0f,
                "road texture is small (" + asphalt.ToString("0.000") + " asphalt, " + cobbles.ToString("0.000") + " cobbles), a crash is clear (" + crash.ToString("0.00") + "), standing still is quiet");
            s.speed = 20f;
            s.knock = 1f;
            WheelForceStrengths noRoad = Full;
            noRoad.road = 0f;
            WheelForceStrengths noJolts = Full;
            noJolts.jolts = 0f;
            Check(WheelForceModel.Compute(s, noRoad).vibration > 0.9f && WheelForceModel.Compute(s, noJolts).vibration < 0.5f, "road and jolts have their own slider");
        }

        private static void Limits()
        {
            WheelForceSituation s = new WheelForceSituation { speed = 20f, align = -1.5f, roughness = 1f, knock = 1f, wheelAngle = 90f, lockAngle = 450f };
            WheelForces off = WheelForceModel.Compute(s, new WheelForceStrengths { spring = 1f, tyres = 1f, road = 1f, jolts = 1f });
            WheelForces most = WheelForceModel.Compute(s, Full);
            Check(off.push == 0f && off.spring == 0f && off.centre == 0f && off.vibration == 0f && off.damper == 0f && Mathf.Abs(most.push) <= 1f && most.vibration <= 1f && most.spring <= 1f,
                "strength 0 gives nothing, and nothing is ever above 100 %");
            WheelForceLimiter limiter = default;
            WheelForces wanted = new WheelForces { push = -1f, centre = -1f, spring = 1f, damper = 1f, vibration = 1f, vibrationHz = 30f };
            WheelForces first = limiter.Next(wanted, 0.006f, true, 0.8f);
            float biggestStep = Mathf.Abs(first.push);
            float now = first.push;
            WheelForces f = first;
            for (int i = 0; i < 200; i++)
            {
                f = limiter.Next(wanted, 0.006f, true, 0.8f);
                biggestStep = Mathf.Max(biggestStep, Mathf.Abs(f.push - now));
                now = f.push;
            }
            Check(biggestStep < 0.05f && Mathf.Approximately(f.push, -0.8f) && f.spring == 0f && f.vibration <= WheelForceLimiter.MostVibration,
                "a sudden full force is let in gently (" + (biggestStep * 100f).ToString("0.0") + " % per step) and stays below the maker's limit");
            wanted.push = 1f;
            wanted.centre = 0f;
            float lowest = 0f;
            for (int i = 0; i < 10; i++)
            {
                f = limiter.Next(wanted, 0.006f, true, 0.8f);
                lowest = Mathf.Max(lowest, f.push);
            }
            Check(lowest < 0.4f, "a jump from one side to the other goes through nothing first");
            for (int i = 0; i < 10; i++)
            {
                f = limiter.Next(default, 0.006f, true, 0.8f);
            }
            Check(f.push == 0f && f.damper == 0f && f.vibration == 0f, "getting out takes all force away within 60 ms");
            wanted.push = float.NaN;
            Check(limiter.Next(wanted, 0.006f, true, 0.8f).push == 0f, "a broken number gives no force");
            Check(limiter.Next(new WheelForces { spring = 0.5f, centre = -0.5f }, 0.006f, false, 1f).push == 0f, "a wheel with its own spring does not get the pull twice");
            Check(WheelForceProfile.For(WheelProfiles.Moza).springInForce && WheelForceProfile.For(WheelProfiles.Moza).most < 1f && !WheelForceProfile.For(WheelProfiles.Thrustmaster).springInForce
                && !WheelForceProfile.For(WheelProfiles.Logitech).springInForce && WheelForceProfile.For(0x1234).most < 1f, "Moza, Thrustmaster, Logitech and unknown wheels have their own profile");
        }

        private static void Tests()
        {
            WheelForces start = WheelForceModel.Test(WheelForceTest.Rumble, 0f, 5f, 0f);
            WheelForces middle = WheelForceModel.Test(WheelForceTest.Rumble, 2.5f, 2.5f, 0f);
            WheelForces spring = WheelForceModel.Test(WheelForceTest.Spring, 2.5f, 2.5f, 90f);
            Check(start.vibration == 0f && middle.vibration > 0.1f && middle.vibration < 0.5f && middle.push == 0f, "the rumble test starts at nothing and stays gentle");
            Check(spring.spring > 0.3f && spring.centre < -0.2f && spring.centre > -0.5f && WheelForceModel.Test(WheelForceTest.Spring, 5f, 0f, 90f).centre == 0f, "the spring test pulls to the middle and ends at nothing");
        }

#if UNITY_EDITOR_WIN
        private static DirectInputDevices.Found Device(int vendor, int product, bool driving, bool force)
        {
            return new DirectInputDevices.Found { name = "x", vendor = vendor, product = product, driving = driving, force = force };
        }

        private static void Choice()
        {
            List<DirectInputDevices.Found> found = new List<DirectInputDevices.Found>
            {
                Device(0x045E, 0x0001, false, true), Device(WheelProfiles.Moza, 0x0010, false, false), Device(WheelProfiles.Moza, 0x0004, true, true), Device(WheelProfiles.Moza, 0x0004, true, false),
                Device(WheelProfiles.Logitech, 0xC24F, true, true)
            };
            Check(DirectInputDevices.Choose(found, WheelProfiles.Logitech, 0xC24F, out _) == 4 && DirectInputDevices.Choose(found, WheelProfiles.Moza, 0x0004, out _) == 2, "the wheel in use gets the forces, also when several are connected");
            Check(DirectInputDevices.Choose(found, WheelProfiles.Moza, 0x0010, out _) == 2, "a Moza part without motor passes the forces to the Moza base");
            Check(DirectInputDevices.Choose(found, 0x1234, 1, out string why) < 0 && why.Contains("does not list"), "an unknown wheel between two others gets nothing, with a reason");
            found.RemoveAt(4);
            Check(DirectInputDevices.Choose(found, 0, 0, out _) == 2 && DirectInputDevices.Choose(found, 0x1234, 1, out _) < 0, "without ids the only steering wheel is taken, never a gamepad");
        }

        /// <summary>The memory layout DirectInput expects on 64 bit Windows, and that it starts and lists devices. Sends no force to anything.</summary>
        private static void DirectInputLayout()
        {
            Check(Marshal.SizeOf<DirectInputApi.Effect>() == 80 && Marshal.SizeOf<DirectInputApi.DataFormat>() == 32 && Marshal.SizeOf<DirectInputApi.ObjectFormat>() == 24
                && Marshal.SizeOf<DirectInputApi.DeviceInstance>() == 1100 && Marshal.SizeOf<DirectInputApi.PropertyNumber>() == 20 && Marshal.SizeOf<DirectInputApi.Capabilities>() == 44,
                "DirectInput's structures have the size Windows expects");
            int result = DirectInputDevices.Open(out System.IntPtr input);
            List<DirectInputDevices.Found> found = null;
            if (result >= 0)
            {
                result = DirectInputDevices.Find(input, out found);
            }
            DirectInputApi.Free(ref input);
            Check(result >= 0, "DirectInput starts and lists the game controllers (" + (found != null ? found.Count : 0) + " now, result " + result.ToString("X8") + ")");
            // A wheel that does not exist: ends in a reason, and lets go at once.
            DirectInputForce none = new DirectInputForce(0x1234, 0x4321, System.IntPtr.Zero);
            for (int i = 0; i < 100 && none.State == "starting"; i++)
            {
                System.Threading.Thread.Sleep(50);
            }
            string state = none.State;
            bool available = none.Available;
            none.Quit();
            Check(!available && state.Contains("does not list this wheel"), "an unknown wheel ends in a clear reason (" + state + ")");
        }
#endif
    }
}

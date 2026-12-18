using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The guided wheel setup without its window: one step at a time, recording the real lowest and highest value of every axis while the
    /// player turns or presses, so nothing has to be held still at the moment of the click. Works with axes that run the other way round,
    /// with both pedals on one axis, and with pedals that are their own USB device.
    /// </summary>
    public sealed class WheelCalibrator
    {
        public enum Step
        {
            Centre,
            Left,
            Right,
            QuarterTurn,
            Throttle,
            Brake,
            Done
        }

        private const float LeastMove = 0.2f;
        private const float LeastRotation = 0.02f;

        private static readonly string[] Texts =
        {
            "Hold the wheel straight and keep your feet off the pedals. Then press Next.",
            "Turn the wheel all the way to the LEFT, until it stops. Then press Next.",
            "Turn the wheel all the way to the RIGHT, until it stops. Then press Next.",
            "Bring the wheel back to straight, then turn it exactly a QUARTER to the right (the top of the wheel points right) and hold it there. "
                + "Then press Next. This measures the rotation range. Skip it if you type the range in yourself.",
            "Press the THROTTLE all the way down and let go again. Then press Next.",
            "Press the BRAKE all the way down and let go again. Then press Next.",
            "Done."
        };

        private readonly InputDevice wheel;
        private readonly List<AxisControl> axes = new List<AxisControl>();
        private readonly List<float> low = new List<float>();
        private readonly List<float> high = new List<float>();
        private readonly List<float> centre = new List<float>();
        private readonly List<float> start = new List<float>();
        private int steerAxis = -1;

        public WheelCalibrator(InputDevice wheel, WheelSettings keep)
        {
            this.wheel = wheel;
            Result = new WheelCalibration { measured = true };
            if (keep != null)
            {
                Result.settings = JsonUtility.FromJson<WheelSettings>(JsonUtility.ToJson(keep));
            }
            List<AxisControl> found = new List<AxisControl>();
            List<InputDevice> devices = new List<InputDevice>();
            WheelDevices.Axes(wheel, found);
            axes.AddRange(found);
            OwnAxes = axes.Count;
            // Pedals with their own USB plug: their axes only count in the pedal steps.
            WheelDevices.Candidates(devices);
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i] != wheel)
                {
                    WheelDevices.Axes(devices[i], found);
                    axes.AddRange(found);
                }
            }
            for (int i = 0; i < axes.Count; i++)
            {
                low.Add(0f);
                high.Add(0f);
                centre.Add(0f);
                start.Add(0f);
            }
            StartRecording();
        }

        private int OwnAxes { get; }
        public InputDevice Wheel => wheel;
        public Step Current { get; private set; }
        public string Text => Texts[(int)Current];
        public string Problem { get; private set; } = string.Empty;
        public WheelCalibration Result { get; }
        public bool CanSkip => Current == Step.QuarterTurn || Current == Step.Throttle || Current == Step.Brake;

        /// <summary>The range measured with the quarter turn, 0 when skipped.</summary>
        public float MeasuredRange { get; private set; }

        /// <summary>Call every frame: remembers how far every axis went during this step.</summary>
        public void Sample()
        {
            for (int i = 0; i < axes.Count; i++)
            {
                if (!axes[i].device.added || !WheelDevices.HasReported(axes[i].device))
                {
                    continue;
                }
                float v = axes[i].ReadUnprocessedValue();
                low[i] = Mathf.Min(low[i], v);
                high[i] = Mathf.Max(high[i], v);
            }
        }

        /// <summary>0..1: how far the axis that moves most went in this step, for the live bar.</summary>
        public float Progress
        {
            get
            {
                if (Current == Step.Right || Current == Step.QuarterTurn)
                {
                    return steerAxis >= 0 ? Mathf.Clamp01((high[steerAxis] - low[steerAxis]) * 0.5f) : 0f;
                }
                int i = MostMoved(Current == Step.Left ? OwnAxes : axes.Count, Current != Step.Left);
                return i >= 0 ? Mathf.Clamp01((high[i] - low[i]) * 0.5f) : 0f;
            }
        }

        private void StartRecording()
        {
            for (int i = 0; i < axes.Count; i++)
            {
                float v = axes[i].ReadUnprocessedValue();
                low[i] = v;
                high[i] = v;
                start[i] = v;
            }
        }

        public void Skip()
        {
            if (CanSkip)
            {
                Problem = string.Empty;
                Advance();
            }
        }

        /// <summary>Ends the step. Stays (with <see cref="Problem"/>) when it did not see what it needs.</summary>
        public bool Next()
        {
            Sample();
            Problem = Read();
            if (Problem.Length > 0)
            {
                StartRecording();
                return false;
            }
            Advance();
            return true;
        }

        private void Advance()
        {
            Current++;
            StartRecording();
        }

        private string Read()
        {
            switch (Current)
            {
                case Step.Centre:
                    if (!WheelDevices.HasReported(wheel))
                    {
                        return "The wheel has not sent anything yet. Move it a little, hold it straight again and press Next.";
                    }
                    for (int i = 0; i < axes.Count; i++)
                    {
                        centre[i] = axes[i].ReadUnprocessedValue();
                    }
                    return string.Empty;
                case Step.Left:
                    return ReadLeft();
                case Step.Right:
                    return ReadRight();
                case Step.QuarterTurn:
                    return ReadQuarter();
                case Step.Throttle:
                    return ReadPedal(Result.throttle, null);
                case Step.Brake:
                    return ReadPedal(Result.brake, Result.throttle);
                default:
                    return string.Empty;
            }
        }

        private string ReadLeft()
        {
            int i = MostMoved(OwnAxes, false);
            if (i < 0)
            {
                return "Nothing moved. Turn the wheel all the way to the left.";
            }
            steerAxis = i;
            Result.steerPath = WheelDevices.PathOf(axes[i]);
            Result.steerCentre = centre[i];
            Result.steerLeft = Farthest(i, centre[i]);
            return string.Empty;
        }

        private string ReadRight()
        {
            float side = Mathf.Sign(Result.steerLeft - Result.steerCentre);
            float right = side > 0f ? low[steerAxis] : high[steerAxis];
            if ((right - Result.steerCentre) * -side < LeastMove)
            {
                return "That was not the other way. Turn the wheel all the way to the right.";
            }
            Result.steerRight = right;
            return string.Empty;
        }

        private string ReadQuarter()
        {
            float now = WheelMath.Steer(axes[steerAxis].ReadUnprocessedValue(), Result.steerLeft, Result.steerCentre, Result.steerRight);
            if (now < LeastRotation)
            {
                return "The wheel is not turned to the right. Turn it a quarter to the right and hold it there.";
            }
            MeasuredRange = WheelMath.RangeFromQuarterTurn(now);
            Result.settings.range = MeasuredRange;
            return string.Empty;
        }

        /// <summary>The axis that moved most. Released is where it is now, fully pressed the farthest it went from there.</summary>
        private string ReadPedal(WheelPedal pedal, WheelPedal other)
        {
            int i = MostMoved(axes.Count, true);
            if (i < 0)
            {
                return "No pedal moved. Press it all the way down and let go (or press Skip).";
            }
            float rest = axes[i].ReadUnprocessedValue();
            float full = Farthest(i, rest);
            // Far from where it began this step: still pressed. (Some pedals begin in the middle until their first touch, hence 0.7.)
            if (Mathf.Abs(full - rest) < 0.6f * (high[i] - low[i]) || Mathf.Abs(rest - start[i]) > 0.7f * (high[i] - low[i]))
            {
                return "Let the pedal come all the way up before you press Next.";
            }
            string path = WheelDevices.PathOf(axes[i]);
            string device = axes[i].device == wheel ? string.Empty : WheelDevices.KeyOf(axes[i].device);
            if (other != null && other.Used && other.path == path && other.device == device && (full - rest) * (other.full - other.rest) > 0f)
            {
                return "That was the throttle again. Press the brake.";
            }
            pedal.device = device;
            pedal.path = path;
            pedal.rest = rest;
            pedal.full = full;
            return string.Empty;
        }

        private float Farthest(int i, float from)
        {
            return high[i] - from > from - low[i] ? high[i] : low[i];
        }

        private int MostMoved(int count, bool notSteering)
        {
            int best = -1;
            float most = LeastMove;
            for (int i = 0; i < count; i++)
            {
                if (notSteering && i == steerAxis)
                {
                    continue;
                }
                float moved = high[i] - low[i];
                if (moved > most)
                {
                    most = moved;
                    best = i;
                }
            }
            return best;
        }
    }
}

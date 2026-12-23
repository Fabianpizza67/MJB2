using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The small window at the test car kiosk (pick a model and a colour, take it, return your cars) and at the garage counter (repair,
    /// buy or use a repair kit). Escape or Close shuts it. Every choice is only a request; the server answers with a message.
    /// </summary>
    public sealed class VehicleDeskWindow : MonoBehaviour
    {
        private const float Width = 560f;
        private const float Height = 540f;
        private const float LeastHeight = 540f;
        private const float MaxDistance = 7f;

        private static VehicleDeskWindow instance;

        private VehicleDesk.Kind kind;
        private int model;
        private int paint;
        /// <summary>The model the colour was set for: another model starts in its own colour.</summary>
        private int paintFor = -1;
        private const int PaintsInRow = 8;
        private Vector3 openedAt;
        private Vector2 scroll;

        public static bool IsOpen => instance != null && instance.enabled;

        public static void Open(VehicleDesk.Kind kind)
        {
            if (instance == null)
            {
                GameObject go = new GameObject("VehicleDeskWindow");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<VehicleDeskWindow>();
                instance.enabled = false;
            }
            if (instance.enabled)
            {
                return;
            }
            instance.kind = kind;
            Camera cam = Camera.main;
            instance.openedAt = cam != null ? cam.transform.position : Vector3.zero;
            instance.enabled = true;
            UiFocus.Open();
        }

        private void Close()
        {
            if (enabled)
            {
                enabled = false;
                UiFocus.Close();
            }
        }

        private void Update()
        {
            Camera cam = Camera.main;
            bool walkedAway = cam != null && (cam.transform.position - openedAt).sqrMagnitude > MaxDistance * MaxDistance;
            if (walkedAway || UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame
                || VehicleWorldNet.Instance == null)
            {
                Close();
            }
        }

        private void OnGUI()
        {
            UiTheme.Begin();
            float scale = UiTheme.Scale(Width, LeastHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float height = Mathf.Min(Height, Screen.height / scale - 16f);
            string title = kind == VehicleDesk.Kind.CarLot ? "Test cars (free)" : "Garage";
            GUILayout.BeginArea(new Rect((Screen.width / scale - Width) * 0.5f, (Screen.height / scale - height) * 0.5f, Width, height), title, GUI.skin.window);
            if (kind == VehicleDesk.Kind.CarLot)
            {
                DrawLot();
            }
            else
            {
                DrawGarage();
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close"))
            {
                Close();
            }
            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private void DrawLot()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            GUILayout.Label("Pick a car and a colour. You can have " + config.economy.max_cars_per_account + " cars; no licence needed here.");
            scroll = GUILayout.BeginScrollView(scroll, GUI.skin.box, GUILayout.Height(230f));
            for (int i = 0; i < config.models.Length; i++)
            {
                VehicleModelConfig m = config.models[i];
                string text = m.brand + " " + m.name + "   " + m.Tier + ", " + m.Energy + ", " + Mathf.RoundToInt(m.top_speed_kmh) + " km/h, " + m.seats + " seats";
                if (GUILayout.Toggle(model == i, text, UiTheme.Choice))
                {
                    model = i;
                }
            }
            GUILayout.EndScrollView();
            if (paintFor != model)
            {
                paintFor = model;
                paint = VehiclePaints.Default(config.Model(model));
            }
            bool police = config.Model(model).Tier == VehicleTier.Police;
            GUILayout.Label(police ? "Colour: police livery" : "Colour: " + VehiclePaints.Name(paint));
            if (!police)
            {
                GUILayout.BeginHorizontal();
                for (int i = 0; i < VehiclePaints.Count; i++)
                {
                    if (i > 0 && i % PaintsInRow == 0)
                    {
                        GUILayout.EndHorizontal();
                        GUILayout.BeginHorizontal();
                    }
                    Color32 c = VehiclePaints.Color(i);
                    if (GUILayout.Button(" ", UiTheme.Choice, GUILayout.Width(44f), GUILayout.Height(30f)))
                    {
                        paint = i;
                    }
                    Rect at = GUILayoutUtility.GetLastRect();
                    UiTheme.Fill(new Rect(at.x + 5f, at.y + 5f, at.width - 10f, at.height - 10f), c, 5f);
                    if (paint == i)
                    {
                        UiTheme.Line(at, UiTheme.Colours.accent, 3f, 9f);
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Take this car", GUILayout.Height(34f)))
            {
                VehicleWorldNet.Instance?.RequestTestCar(model, police ? 0 : paint);
                Close();
            }
            if (GUILayout.Button("Return my cars", GUILayout.Height(34f)))
            {
                VehicleWorldNet.Instance?.RequestReturnCars();
                Close();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawGarage()
        {
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            GUILayout.Label("Drive your car into the garage. Repairs cost " + Economy.Money.Format(prices.repair_cents_per_point) + " per damage point, at least "
                + Economy.Money.Format(prices.repair_min_cents) + ". Nothing is ever beyond repair. A broken engine costs " + Economy.Money.Format(prices.engine_repair_cents)
                + "; when your car cannot come, a mechanic drives to it for " + Economy.Money.Format(prices.mechanic_cents) + " more.");
            GUILayout.Space(6f);
            if (GUILayout.Button("Repair the car in the garage", GUILayout.Height(34f)))
            {
                VehicleWorldNet.Instance?.RequestGarage(0);
                Close();
            }
            if (GUILayout.Button("Buy a repair kit (" + Economy.Money.Format(prices.repair_kit_cents) + ")", GUILayout.Height(34f)))
            {
                VehicleWorldNet.Instance?.RequestGarage(1);
            }
            GUILayout.Label("A repair kit gives every damaged part " + prices.repair_kit_restore + " points back, enough to reach a garage. Use it next to the car with J.");
        }
    }
}

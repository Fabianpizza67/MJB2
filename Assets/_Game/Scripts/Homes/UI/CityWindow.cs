using System;
using System.Collections.Generic;
using CityGame.Core;
using CityGame.Economy;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Homes.UI
{
    public enum CityPage
    {
        CashMachine,
        BankCounter,
        Locksmith,
        FlatDoor,
        Keys
    }

    /// <summary>
    /// One small window for the cash machine, the locksmith, an apartment door and the keys in the pocket. Mouse, keyboard (arrows, Enter, Esc) and
    /// controller (d-pad, A, B). Every choice is only a request; the server's answer is shown in the window. What is on each page is in
    /// CityWindow.Pages.cs.
    /// </summary>
    public sealed partial class CityWindow : MonoBehaviour
    {
        private const float Width = 560f;
        private const float ReferenceHeight = 1080f;
        private const float MinScale = 0.8f;
        private const float MaxDistance = 4.5f;
        private const float AnswerSeconds = 4f;

        private struct Row
        {
            public string text;

            /// <summary>Null = only text.</summary>
            public Action act;
        }

        private static CityWindow instance;

        private readonly List<Row> rows = new List<Row>();
        private InputAction navigate;
        private InputAction submit;
        private InputAction back;
        private InputAction close;
        private CityPage page;
        private int number;
        private int focus;
        private int madeFor = -1;
        private long madeCash;
        private long madeBank;
        private float navReadyAt;
        private float waitingUntil;
        private string answer;
        private string title;
        private Vector3 openedAt;
        private GUIStyle textStyle;
        private GUIStyle focusStyle;

        public static bool IsOpen => instance != null && instance.enabled;

        /// <summary>For the tests: the last answer shown.</summary>
        public static string Answer => instance != null ? instance.answer : null;

        public static void Open(CityPage page, int number)
        {
            if (CityServicesNet.Instance == null || IsOpen || UiFocus.IsOpen)
            {
                return;
            }
            if (instance == null)
            {
                GameObject go = new GameObject("CityWindow");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<CityWindow>();
                InputActionAsset controls = VehicleControlsWindow.Controls;
                instance.navigate = controls.FindAction("Character/Navigate", true);
                instance.submit = controls.FindAction("Character/Submit", true);
                instance.back = controls.FindAction("Character/Back", true);
                instance.close = controls.FindAction("System/ReleaseCursor", true);
            }
            instance.enabled = true;
            instance.Begin(page, number);
        }

        private void Begin(CityPage next, int door)
        {
            page = next;
            number = door;
            focus = 0;
            madeFor = -1;
            answer = null;
            waitingUntil = 0f;
            amount = string.Empty;
            Camera cam = Camera.main;
            openedAt = cam != null ? cam.transform.position : Vector3.zero;
            navigate.Enable();
            submit.Enable();
            back.Enable();
            close.Enable();
            CityServicesNet.Answered += OnAnswered;
            UiFocus.Open();
        }

        public static void Close()
        {
            if (IsOpen)
            {
                instance.enabled = false;
                CityServicesNet.Answered -= instance.OnAnswered;
                UiFocus.Close();
            }
        }

        private void OnDestroy()
        {
            CityServicesNet.Answered -= OnAnswered;
        }

        private void OnAnswered(bool ok, string text)
        {
            waitingUntil = 0f;
            answer = text;
            madeFor = -1;
        }

        /// <summary>Sends a request once: the buttons wait for the answer, so a double click asks only one thing.</summary>
        private void Ask(HomeRequest what, int door)
        {
            if (Time.unscaledTime >= waitingUntil)
            {
                waitingUntil = Time.unscaledTime + AnswerSeconds;
                CityServicesNet.Instance.Ask(what, door);
            }
        }

        private void Move(bool deposit, long cents)
        {
            if (Time.unscaledTime >= waitingUntil)
            {
                waitingUntil = Time.unscaledTime + AnswerSeconds;
                CityServicesNet.Instance.MoveMoney(deposit, cents);
            }
        }

        private void Update()
        {
            Camera cam = Camera.main;
            bool away = page != CityPage.Keys && cam != null && (cam.transform.position - openedAt).sqrMagnitude > MaxDistance * MaxDistance;
            if (away || CityServicesNet.Instance == null || close.WasPressedThisFrame() || back.WasPressedThisFrame())
            {
                Close();
                return;
            }
            PlayerWallet wallet = LocalWallet();
            long cash = wallet != null ? wallet.Cash : 0;
            long bank = wallet != null ? wallet.Bank : 0;
            if (madeFor != HomeClient.Version || cash != madeCash || bank != madeBank)
            {
                madeFor = HomeClient.Version;
                madeCash = cash;
                madeBank = bank;
                rows.Clear();
                MakePage(cash, bank);
                Text(string.Empty);
                Button("Close", Close);
                focus = Mathf.Clamp(focus, 0, rows.Count - 1);
                if (rows[focus].act == null)
                {
                    StepFocus(1);
                }
            }
            if (typing)
            {
                return;
            }
            float y = navigate.ReadValue<Vector2>().y;
            if (Mathf.Abs(y) < 0.5f)
            {
                navReadyAt = 0f;
            }
            else if (Time.unscaledTime >= navReadyAt)
            {
                navReadyAt = Time.unscaledTime + 0.22f;
                StepFocus(y > 0f ? -1 : 1);
            }
            if (submit.WasPressedThisFrame())
            {
                rows[focus].act?.Invoke();
            }
        }

        private void StepFocus(int step)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                focus = (focus + step + rows.Count) % rows.Count;
                if (rows[focus].act != null)
                {
                    return;
                }
            }
        }

        private void Text(string text)
        {
            rows.Add(new Row { text = text });
        }

        private void Button(string text, Action act)
        {
            rows.Add(new Row { text = text, act = act });
        }

        private static PlayerWallet LocalWallet()
        {
            Unity.Netcode.NetworkObject player = Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClient?.PlayerObject : null;
            return player != null ? player.GetComponent<PlayerWallet>() : null;
        }

        private void OnGUI()
        {
            if (textStyle == null)
            {
                textStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
                focusStyle = new GUIStyle(GUI.skin.button) { fontSize = 16 };
                focusStyle.normal.textColor = new Color(1f, 0.85f, 0.45f);
            }
            float scale = Mathf.Max(MinScale, Screen.height / ReferenceHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float height = Mathf.Min(170f + rows.Count * 36f + (page == CityPage.CashMachine || page == CityPage.BankCounter ? 40f : 0f), Screen.height / scale - 16f);
            Rect place = new Rect((Screen.width / scale - Width) * 0.5f, (Screen.height / scale - height) * 0.5f, Width, height);
            Color colour = GUI.color;
            GUI.color = new Color(0.07f, 0.08f, 0.1f, 0.88f);
            GUI.DrawTexture(place, Texture2D.whiteTexture);
            GUI.color = colour;
            GUILayout.BeginArea(place, title, GUI.skin.window);
            GUILayout.Label(Time.unscaledTime < waitingUntil ? "One moment..." : answer ?? " ", textStyle, GUILayout.Height(48f));
            Action chosen = null;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].act == null)
                {
                    if (rows[i].text.Length > 0)
                    {
                        GUILayout.Label(rows[i].text, textStyle);
                    }
                }
                else if (GUILayout.Button(rows[i].text, i == focus ? focusStyle : GUI.skin.button, GUILayout.Height(30f)))
                {
                    focus = i;
                    chosen = rows[i].act;
                }
            }
            DrawAmount();
            GUILayout.EndArea();
            GUI.matrix = previous;
            chosen?.Invoke();
        }
    }
}

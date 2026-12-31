using System;
using System.Collections.Generic;
using CityGame.Core;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What this player's computer knows about their own daily life. Only to show; the server decides.</summary>
    public static class LifeClient
    {
        public static ItemsView Pack { get; private set; } = new ItemsView();
        public static NeedsView Needs { get; private set; } = new NeedsView();
        public static TaskView Task { get; private set; } = new TaskView();
        public static BodyView Body { get; private set; } = new BodyView();

        /// <summary>Goes up when any of this changes.</summary>
        public static int Version { get; private set; }

        /// <summary>Something in here changed.</summary>
        public static event Action Updated;

        /// <summary>A page for the window (false) or the phone (true).</summary>
        public static event Action<bool, MenuPage> PageCame;

        /// <summary>One of the phone's pages is not up to date any more.</summary>
        public static event Action PhoneChanged;

        public static event Action<string> Answered;

        /// <summary>A request is under way: nothing new is asked before the answer.</summary>
        public static bool Waiting => Time.unscaledTime < waitUntil;

        private static float waitUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Updated = null;
            PageCame = null;
            PhoneChanged = null;
            Answered = null;
            Clear();
        }

        public static void Clear()
        {
            Pack = new ItemsView();
            Needs = new NeedsView();
            Task = new TaskView();
            Body = new BodyView();
            Voice.VoiceClient.RadioAllowed = false;
            waitUntil = 0f;
            Version++;
            Updated?.Invoke();
        }

        public static void Wait()
        {
            waitUntil = Time.unscaledTime + 3f;
        }

        public static void Set(LifeView view, string json)
        {
            switch (view)
            {
                case LifeView.Items: Pack = JsonUtility.FromJson<ItemsView>(json); break;
                case LifeView.Needs: Needs = JsonUtility.FromJson<NeedsView>(json); break;
                case LifeView.Task:
                    TaskView before = Task;
                    Task = JsonUtility.FromJson<TaskView>(json);
                    if (!Same(before.todo, Task.todo))
                    {
                        // The list in the Help app may be open.
                        PhoneChanged?.Invoke();
                    }
                    Voice.VoiceClient.RadioAllowed = Task.radio;
                    break;
                case LifeView.Phone: PhoneChanged?.Invoke(); break;
                case LifeView.Body:
                    Body = JsonUtility.FromJson<BodyView>(json);
                    Body.came = Time.unscaledTime;
                    break;
            }
            Version++;
            Updated?.Invoke();
        }

        private static bool Same(List<string> a, List<string> b)
        {
            bool same = a.Count == b.Count;
            for (int i = 0; same && i < a.Count; i++)
            {
                same = a[i] == b[i];
            }
            return same;
        }

        public static void Answer(string text)
        {
            waitUntil = 0f;
            Answered?.Invoke(text);
            if (!string.IsNullOrEmpty(text))
            {
                GameMessages.Show(text);
            }
        }

        /// <summary>Pages of the server name an action, like {Player/Interact}; here it becomes the key that this player uses for it.</summary>
        private static void FillKeys(MenuPage page)
        {
            page.text = InputLabels.Fill(page.text);
            page.answer = InputLabels.Fill(page.answer);
            for (int i = 0; i < page.rows.Count; i++)
            {
                page.rows[i].text = InputLabels.Fill(page.rows[i].text);
            }
        }

        public static void ShowPage(bool phone, MenuPage page)
        {
            waitUntil = 0f;
            FillKeys(page);
            PageCame?.Invoke(phone, page);
        }

        public static int Size => Pack.backpack ? Life.Pack.Most : Life.Pack.Pockets;

        public static ItemDef ItemAt(int slot)
        {
            return slot >= 0 && slot < Pack.item.Length ? Items.At(Pack.item[slot] - 1) : null;
        }

        public static int MarkAt(int slot)
        {
            return slot >= 0 && slot < Pack.mark.Length ? Pack.mark[slot] : 0;
        }

        public static int CountAt(int slot)
        {
            return slot >= 0 && slot < Pack.count.Length ? Pack.count[slot] : 0;
        }
    }
}

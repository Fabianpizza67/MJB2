using System.Globalization;
using CityGame.Net;
using UnityEngine;

namespace CityGame.Updates
{
    /// <summary>The small window next to the login window: what is new, "Update now" and "Later", then the progress. Drawn by the login screen.</summary>
    public sealed class UpdatePanel
    {
        public const float Width = 400f;
        private const float Gap = 16f;
        private const float Edge = 8f;
        private const float Mega = 1024f * 1024f;

        private GUIStyle window;
        private GUIStyle title;
        private GUIStyle body;
        private GUIStyle small;
        private Vector2 scroll;
        private string progress = string.Empty;
        private float nextProgress;

        /// <summary>Right of the login window. On a narrow screen it goes over it, at the right edge.</summary>
        public static Rect Place(float screenWidth, float screenHeight, float loginWidth, float height)
        {
            float x = Mathf.Min((screenWidth + loginWidth) * 0.5f + Gap, screenWidth - Width - Edge);
            return new Rect(Mathf.Max(Edge, x), Mathf.Max(Edge, (screenHeight - height) * 0.5f), Width, Mathf.Min(height, screenHeight - 2f * Edge));
        }

        public void Draw(float screenWidth, float screenHeight, float loginWidth)
        {
            CreateStyles();
            // Small, in the corner: the first thing to ask when something does not work.
            GUI.Label(new Rect(screenWidth - 168f, screenHeight - 28f, 160f, 22f), BuildText, small);
            UpdateService updates = UpdateService.Instance;
            if (updates == null || !updates.PanelOpen)
            {
                return;
            }
            GUILayout.BeginArea(Place(screenWidth, screenHeight, loginWidth, 360f), window);
            switch (updates.State)
            {
                case UpdateState.Working:
                    DrawWorking(updates);
                    break;
                case UpdateState.Restarting:
                    GUILayout.Label("Restarting...", title);
                    GUILayout.Label("The game closes, puts the new files in place and starts again. This takes a moment.", body);
                    break;
                case UpdateState.Failed:
                    GUILayout.Label("Update", title);
                    GUILayout.Label(updates.Message, body);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(updates.Manifest != null ? "Try again" : "Look again", GUILayout.Height(32f)))
                    {
                        updates.UpdateNow();
                    }
                    if (GUILayout.Button("Close"))
                    {
                        updates.Later();
                    }
                    break;
                default:
                    DrawAvailable(updates);
                    break;
            }
            GUILayout.EndArea();
        }

        private static readonly string BuildText = "Build " + GameVersion.Build;

        private void DrawAvailable(UpdateService updates)
        {
            GUILayout.Label(updates.Required ? "Update needed" : "Update available", title);
            GUILayout.Label("Build " + updates.Manifest.build + "   (you have build " + GameVersion.Build + ")   Download: " + Size(updates.Package.size), body);
            if (updates.Required)
            {
                GUILayout.Label("You need this version to play on the server.", body);
            }
            scroll = GUILayout.BeginScrollView(scroll, GUI.skin.box, GUILayout.ExpandHeight(true));
            GUILayout.Label(updates.Manifest.notes, body);
            GUILayout.EndScrollView();
            if (GUILayout.Button("Update now", GUILayout.Height(32f)))
            {
                updates.UpdateNow();
            }
            if (!updates.Required && GUILayout.Button("Later"))
            {
                updates.Later();
            }
        }

        private void DrawWorking(UpdateService updates)
        {
            bool unpacking = updates.Step != UpdateStep.Download;
            GUILayout.Label(unpacking ? "Unpacking..." : "Downloading...", title);
            float part = Mathf.Clamp01(updates.Received / (float)updates.Package.size);
            Rect bar = GUILayoutUtility.GetRect(100f, 22f, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.6f), 0f, 4f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * part, bar.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.25f, 0.6f, 0.35f), 0f, 4f);
            if (Time.unscaledTime >= nextProgress)
            {
                nextProgress = Time.unscaledTime + 0.25f;
                progress = Mathf.FloorToInt(part * 100f) + " %     " + Size(updates.Received) + " of " + Size(updates.Package.size)
                    + (unpacking ? string.Empty : "     " + Size((long)updates.BytesPerSecond) + "/s");
            }
            GUILayout.Label(progress, body);
            GUILayout.Label("When it is ready the game restarts by itself. Your settings and login name stay.", body);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Cancel"))
            {
                updates.Cancel();
            }
        }

        public static string Size(long bytes)
        {
            return bytes < 100L * 1024L ? bytes / 1024L + " KB" : (bytes / Mega).ToString(bytes < 10L * 1024L * 1024L ? "0.0" : "0", CultureInfo.InvariantCulture) + " MB";
        }

        private void CreateStyles()
        {
            if (title != null)
            {
                return;
            }
            window = new GUIStyle(GUI.skin.window) { padding = new RectOffset(18, 18, 14, 12) };
            title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontSize = 12 };
            small.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
        }
    }
}

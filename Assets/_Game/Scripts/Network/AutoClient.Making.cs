#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using CityGame.Clothing.UI;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Housing.Scene;
using CityGame.Core;
using CityGame.Housing.UI;
using CityGame.Life;
using CityGame.Pictures;
using CityGame.Tv.Scene;
using CityGame.Pictures.Scene;
using CityGame.Pictures.UI;
using CityGame.Characters;
using CityGame.Player;
using CityGame.Settings;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for pictures, clothes and furniture: upload folder file (the picture window, with that file), design item [picture] (opens the designer and draws),
    /// finish (sends the design), usepiece number id (as the use key), facepiece number id (looks at it), key name (presses a key of the keyboard), feeds seconds (how often cameras are drawn for televisions),
    /// level name (graphics), holditem id (in the hand), tv seconds (what televisions get). No spaces in names.
    /// </summary>
    public partial class AutoClient
    {
        private static long lastPicture;

        private static IEnumerator MakingStep(string[] words)
        {
            switch (words[0])
            {
                case "upload":
                {
                    lastPicture = 0;
                    PicturePicker.Show(null, (id, name) => lastPicture = id);
                    string file = PicturePicker.TestChoose(words[1], words[2]);
                    yield return new WaitForSecondsRealtime(0.5f);
                    if (words.Length > 3)
                    {
                        ScreenCapture.CaptureScreenshot(words[3]);
                        yield return new WaitForSecondsRealtime(0.5f);
                    }
                    float from = Time.unscaledTime;
                    PicturePicker.TestSend();
                    yield return WaitFor(() => lastPicture != 0);
                    Say("upload " + words[2] + ": " + file + ", number " + lastPicture + " after " + (Time.unscaledTime - from).ToString("F1") + " s");
                    break;
                }
                case "design":
                    ClothEditor.New(words[1]);
                    yield return new WaitForSecondsRealtime(1f);
                    Say("design " + words[1] + ": " + ClothEditor.TestDraw(words.Length > 2 ? lastPicture : 0));
                    yield return new WaitForSecondsRealtime(1f);
                    break;
                case "finish":
                    ClothEditor.TestFinish();
                    yield return WaitFor(() => !ClothEditor.IsOpen);
                    Say("finish: " + ClothEditor.TestState());
                    break;
                case "usepiece":
                {
                    HomePieceUse piece = Piece(words);
                    string prompt = piece != null ? piece.Prompt : "not there";
                    if (piece != null)
                    {
                        piece.Interact(false);
                    }
                    yield return new WaitForSecondsRealtime(1.5f);
                    HomePiece now = HomeScene.Find((int)Number(words, 1), (long)Number(words, 2));
                    PlayerPose pose = PlayerPose.Local;
                    Say("usepiece " + words[2] + ": '" + prompt + "', on " + (now != null && now.on) + ", live " + (now != null && now.live) + ", seated " + (pose != null && pose.IsSeated));
                    break;
                }
                case "key":
                {
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    yield return PressEnter((Key)System.Enum.Parse(typeof(Key), words[1]));
                    Say("key " + words[1] + ": build " + BuildMode.TestState() + ", '" + GameMessages.Last + "'");
                    break;
                }
                case "pad":
                {
                    // pad buttonEast presses a button of a controller.
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    Gamepad pad = InputSystem.AddDevice<Gamepad>();
                    yield return null;
                    InputSystem.QueueStateEvent(pad, new GamepadState((GamepadButton)System.Enum.Parse(typeof(GamepadButton), words[1])));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return new WaitForSecondsRealtime(0.8f);
                    InputSystem.RemoveDevice(pad);
                    Say("pad " + words[1] + ": build " + BuildMode.TestState() + ", '" + GameMessages.Last + "'");
                    break;
                }
                case "facepiece":
                {
                    HomePiece p = HomeScene.Find((int)Number(words, 1), (long)Number(words, 2));
                    if (p != null)
                    {
                        Vector3 middle = HomeBook.Of(p.number).building.World(new Vector3(p.x, p.y + FurnitureBook.Of(p.item).height * 0.5f, p.z));
                        NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PlayerView>().TestLookAt(middle);
                    }
                    yield return new WaitForSecondsRealtime(0.4f);
                    Say("facepiece " + words[2] + (p != null ? " " + p.item : " is not there"));
                    break;
                }
                case "feeds":
                {
                    int drawn = CameraFeeds.Drawn;
                    yield return new WaitForSecondsRealtime(Number(words, 1));
                    Say("feeds: " + CameraFeeds.Active + " cameras, " + ((CameraFeeds.Drawn - drawn) / Number(words, 1)).ToString("F1") + " pictures a second, " + QualityTier.Current);
                    break;
                }
                case "level":
                    Settings.GraphicsSettings.Instance.SetPreset((GraphicsPreset)System.Enum.Parse(typeof(GraphicsPreset), words[1]));
                    yield return new WaitForSecondsRealtime(3f);
                    Say("level " + QualityTier.Current);
                    break;
                case "holditem":
                {
                    int slot = -1;
                    for (int i = 0; i < LifeClient.Size; i++)
                    {
                        slot = LifeClient.ItemAt(i)?.id == words[1] ? i : slot;
                    }
                    LifeNet.Instance.Ask(LifeAsk.Hold, slot);
                    yield return new WaitForSecondsRealtime(1f);
                    Say("holditem " + words[1] + ": place " + slot);
                    break;
                }
                case "tv":
                {
                    // tv seconds: what televisions of players get and draw in that time.
                    int drawn = CameraFeeds.Drawn;
                    long bytes = LifeNet.TvCame;
                    int voices = TvVoices.Came;
                    float wait = Mathf.Max(0.1f, Number(words, 1));
                    yield return new WaitForSecondsRealtime(wait);
                    Say("tv: " + TvClient.ScreenCount + " channels, " + ((LifeNet.TvCame - bytes) / wait / 1024f).ToString("F2") + " KB/s, " + ((CameraFeeds.Drawn - drawn) / wait).ToString("F1") + " pictures a second, "
                        + (TvVoices.Came - voices) + " voice parts, sign " + TvClient.Sign + " '" + TvClient.SignChannel + "'");
                    break;
                }
                default:
                    Say("unknown step " + words[0]);
                    break;
            }
        }

        private static HomePieceUse Piece(string[] words)
        {
            foreach (HomePieceUse piece in Object.FindObjectsByType<HomePieceUse>(FindObjectsSortMode.None))
            {
                if (piece.Id == (long)Number(words, 2))
                {
                    return piece;
                }
            }
            return null;
        }
    }
}
#endif

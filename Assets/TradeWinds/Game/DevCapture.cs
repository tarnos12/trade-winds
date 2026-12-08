using System.Collections;
using System.IO;
using TradeWinds.Core;
using UnityEngine;

namespace TradeWinds.Game
{
    /// <summary>
    /// Developer screenshot run, started with <c>-autoshot &lt;folder&gt;</c> on the player's command line: mutes the
    /// game, never touches the save file, plays the scripted benchmark Kingdom for a while, captures the main
    /// screens (board, Goods detail, Kingdom Overview, build bar, a close-up) and quits. Lets a build be checked
    /// by eye without the Editor.
    /// </summary>
    public sealed class DevCapture : MonoBehaviour
    {
        GameController _game;
        string _dir;

        public static string FolderFromCommandLine()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-autoshot") return args[i + 1];
            return null;
        }

        public void Init(GameController game, string dir)
        {
            _game = game;
            _dir = dir;
            Directory.CreateDirectory(dir);
            Application.runInBackground = true; // keep going when the window is behind another one
            StartCoroutine(Run());
        }

        void LateUpdate() => AudioListener.volume = 0; // always muted, whatever the game's own settings say

        IEnumerator Run()
        {
            yield return null; // let GameController.Start build the preview realm and the HUD
            var bot = BenchmarkKingdom.Create(3);
            bot.Run(110 * 60 * 2); // 110 game-minutes: most Towns up, research going
            _game.ShowWorld(bot.World);
            yield return Wait(2f);
            yield return Shot("1-board");

            int potato = bot.World.Content.GoodIndex("potato");
            _game.Hud.OpenGood(potato);
            yield return Wait(1.5f);
            yield return Shot("2-goods-potato");
            _game.Hud.CloseTopmost();

            _game.Hud.ToggleOverview();
            yield return Wait(1f);
            yield return Shot("3-overview");
            _game.Hud.ToggleOverview();

            _game.Hud.ShowTab(1);
            yield return Wait(1f);
            yield return Shot("4-build-bar-peasant");
            _game.Hud.CloseTopmost();

            var town = bot.World.Towns[0];
            _game.FocusTown(town);
            _game.CameraRig.ZoomTo(5f);
            yield return Wait(2f);
            yield return Shot("5-closeup");

            Application.Quit();
        }

        static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        IEnumerator Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            yield return null;
            yield return null;
        }
    }
}

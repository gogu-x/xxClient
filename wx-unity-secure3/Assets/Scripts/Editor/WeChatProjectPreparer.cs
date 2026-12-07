using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace XiuXian.EditorTools
{
    internal static class WeChatProjectPreparer
    {
        private const string Menu = "Tools/XiuXian/生成微信小游戏工程";
        private static string Client => Directory.GetParent(Application.dataPath).FullName;
        private static string Script => Path.Combine(Client, "tools", "wechat", "prepare.py");
        private static bool running;

        [MenuItem(Menu, true)]
        private static bool CanPrepare()
        {
            return !running && !EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Script);
        }

        [MenuItem(Menu)]
        private static async void Prepare()
        {
            if (!CanPrepare() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.SaveAssets();

            string parent = Directory.GetParent(Client).FullName;
            string destination = Path.Combine(Client, "wx-unity-secure3");
            if (File.Exists(Path.Combine(destination, "Temp", "UnityLockfile")))
            {
                EditorUtility.DisplayDialog("微信工程正在使用", "请先关闭微信工程，再从主工程更新。", "确定");
                return;
            }

            running = true;
            int progress = Progress.Start("生成微信小游戏工程", destination);
            try
            {
                var start = new ProcessStartInfo
                {
                    FileName = Application.platform == RuntimePlatform.WindowsEditor ? "python" : "python3",
                    Arguments = $"\"{Script}\" \"{destination}\" --update",
                    WorkingDirectory = Client,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true
                };
                string sdk = Path.Combine(parent, "wx-unity-sdk");
                if (Directory.Exists(Path.Combine(sdk, ".git")) || File.Exists(Path.Combine(sdk, ".git")))
                    start.Arguments += $" --sdk \"{sdk}\"";

                using (var process = Process.Start(start))
                {
                    string errors = await process.StandardError.ReadToEndAsync();
                    process.WaitForExit();
                    if (process.ExitCode != 0)
                        throw new InvalidOperationException($"prepare.py 退出码 {process.ExitCode}\n{errors}");
                }

                if (EditorUtility.DisplayDialog("微信小游戏工程已生成",
                    $"{destination}\n\n打开后可在 Tools → XiuXian → 微信小游戏打包设置 中导出。",
                    "打开微信工程", "留在主工程"))
                    EditorApplication.OpenProject(destination);
            }
            catch (Exception ex)
            {
                Debug.LogError($"生成微信小游戏工程失败：{ex.Message}");
                EditorUtility.DisplayDialog("生成微信小游戏工程失败",
                    "请查看 Console 中的错误信息，并确认 Unity 可以调用 Python 和 Git。", "确定");
            }
            finally
            {
                Progress.Remove(progress);
                running = false;
            }
        }
    }
}

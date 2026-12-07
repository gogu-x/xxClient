using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace XiuXian.EditorTools
{
    /// <summary>在编辑器中运行 tools/ 下的 Python 生成脚本，同一时间只允许运行一个。</summary>
    internal static class PythonToolRunner
    {
        private static string Client => Directory.GetParent(Application.dataPath).FullName;
        private static bool running;

        /// <summary>返回 tools/ 下脚本的完整路径。</summary>
        public static string ToolPath(string name) => Path.Combine(Client, "tools", name);

        /// <summary>没有脚本在运行、不在 Play 模式且脚本存在时才可执行。</summary>
        public static bool CanRun(string script) =>
            !running && !EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(script);

        /// <summary>运行脚本；成功时刷新资源（可选）并弹窗显示输出，失败时在 Console 输出错误并弹窗提示。</summary>
        public static async void Run(string title, string script, string arguments, bool refreshAssets)
        {
            if (!CanRun(script)) return;
            running = true;
            int progress = Progress.Start(title, script);
            try
            {
                string output = await Execute(script, arguments);
                if (refreshAssets) AssetDatabase.Refresh();
                Debug.Log($"{title}完成：\n{output}");
                EditorUtility.DisplayDialog($"{title}完成", Tail(output), "确定");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{title}失败：{ex.Message}");
                EditorUtility.DisplayDialog($"{title}失败", "请查看 Console 中的错误信息，并确认 Unity 可以调用 Python 3 和所需工具。", "确定");
            }
            finally
            {
                Progress.Remove(progress);
                running = false;
            }
        }

        // 启动 Python 进程并同时读取标准输出和错误输出，退出码非 0 时抛出异常。
        private static async Task<string> Execute(string script, string arguments)
        {
            var start = new ProcessStartInfo
            {
                FileName = Application.platform == RuntimePlatform.WindowsEditor ? "python" : "python3",
                Arguments = $"\"{script}\"{arguments}",
                WorkingDirectory = Client,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var process = Process.Start(start))
            {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                await Task.WhenAll(stdout, stderr);
                process.WaitForExit();
                string output = (stdout.Result + stderr.Result).Trim();
                if (process.ExitCode != 0)
                    throw new InvalidOperationException($"{Path.GetFileName(script)} 退出码 {process.ExitCode}\n{output}");
                return output;
            }
        }

        // 弹窗只显示输出末尾，完整内容在 Console。
        private static string Tail(string output) =>
            output.Length <= 1500 ? output : "…\n" + output.Substring(output.Length - 1500);
    }

    /// <summary>从 glconf TSV 重新生成或检查客户端配置包。</summary>
    internal static class ClientConfigExporter
    {
        private const string ExportMenu = "Tools/XiuXian/重新生成客户端配置";
        private const string CheckMenu = "Tools/XiuXian/检查客户端配置是否最新";
        private static string Script => PythonToolRunner.ToolPath("export_client_config.py");

        [MenuItem(ExportMenu, true)]
        [MenuItem(CheckMenu, true)]
        private static bool CanRun() => PythonToolRunner.CanRun(Script);

        [MenuItem(ExportMenu)]
        private static void Export() => PythonToolRunner.Run("重新生成客户端配置", Script, "", true);

        [MenuItem(CheckMenu)]
        private static void Check() => PythonToolRunner.Run("检查客户端配置", Script, " --check", false);
    }

    /// <summary>从 protocol/cspb 重新生成客户端 protobuf C# 代码。</summary>
    internal static class ClientProtoGenerator
    {
        private const string Menu = "Tools/XiuXian/重新生成客户端协议";
        private static string Script => PythonToolRunner.ToolPath("gen-proto-csharp.py");

        [MenuItem(Menu, true)]
        private static bool CanRun() => PythonToolRunner.CanRun(Script);

        [MenuItem(Menu)]
        private static void Generate() => PythonToolRunner.Run("重新生成客户端协议", Script, "", true);
    }
}

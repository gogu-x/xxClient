using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using WeChatWASM;
using XiuXian.Network;

public static class WeChatLocalBuild
{
    private const string DefaultOutput = "../wx-export-secure3";
    [MenuItem("Tools/XiuXian/导出微信小游戏")]
    public static void Build()
    {
        Export();
    }

    internal static string Export(bool forUpload = false)
    {
        var config = WXConvertCore.config;
        config.ProjectConf.projectName = "XiuXianGame";
        config.ProjectConf.Appid = "wxd4bd10da742189c8";
        config.ProjectConf.relativeDST = DefaultOutput;
        config.ProjectConf.DST = Path.GetFullPath(config.ProjectConf.relativeDST);
        config.ProjectConf.assetLoadType = 0;
        config.CompileOptions.Webgl2 = true;
        config.CompileOptions.enableEmscriptenGLX = false;
        config.CompileOptions.enablePerfAnalysis = false;
        var nodePath = Environment.GetEnvironmentVariable("XIUXIAN_WECHAT_NODE");
        if (!string.IsNullOrEmpty(nodePath))
            config.CompileOptions.CustomNodePath = nodePath;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Bootstrap.unity", true) };
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        string output = Environment.GetEnvironmentVariable("XIUXIAN_WECHAT_OUTPUT");
        string defaultPath = config.ProjectConf.DST;
        try
        {
            if (!string.IsNullOrEmpty(output))
                config.ProjectConf.relativeDST = config.ProjectConf.DST = Path.GetFullPath(output);
            string loader = Path.Combine(config.ProjectConf.DST, "minigame", "load-wechat-archive.js");
            var previousWrite = forUpload ? File.GetLastWriteTimeUtc(loader) : default;
            var result = WXConvertCore.DoExport();
            if (result != WXConvertCore.WXExportError.SUCCEED)
                throw new InvalidOperationException("WeChat export failed: " + result);
            // SDK 的 Brotli 回退路径也可能返回成功，但没有重新生成本次启动分片。
            if (forUpload && (!File.Exists(loader) || File.GetLastWriteTimeUtc(loader) == previousWrite))
                throw new InvalidOperationException("本次导出未生成新的启动分片配置，请检查 Unity 导出日志。");
            return config.ProjectConf.DST;
        }
        finally
        {
            config.ProjectConf.relativeDST = DefaultOutput;
            config.ProjectConf.DST = defaultPath;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }
    }
}

internal sealed class WeChatBuildSettingsWindow : EditorWindow
{
    private GateConfig gate;
    private string gateUrl;
    private string cdnUrl;
    [NonSerialized] private string secretId = "";
    [NonSerialized] private string secretKey = "";
    [NonSerialized] private string sessionToken = "";
    private const string CachePref = "XiuXian.WeChat.COS.CacheSeconds";
    private int cacheSeconds;

    [MenuItem("Tools/XiuXian/微信小游戏打包设置")]
    private static void Open()
    {
        GetWindow<WeChatBuildSettingsWindow>(true, "微信小游戏打包设置");
    }

    private void OnEnable()
    {
        minSize = new Vector2(440, 315);
        cacheSeconds = EditorPrefs.GetInt(CachePref, 31536000);
        gate = Resources.Load<GateConfig>(GateConfig.ResourcePath);
        gateUrl = gate != null ? gate.gateUrl : "";
        cdnUrl = WXConvertCore.config.ProjectConf.CDN;
#if UNITY_EDITOR_WIN
        try
        {
            WeChatCosCredentials.Load(out secretId, out secretKey, out sessionToken);
        }
        catch (Win32Exception error)
        {
            UnityEngine.Debug.LogWarning("无法读取本机 COS 凭证：" + error.Message);
        }
#endif
    }

    private void OnGUI()
    {
        if (gate == null)
        {
            EditorGUILayout.HelpBox("找不到 Resources/GateConfig.asset。", MessageType.Error);
            return;
        }

        gateUrl = EditorGUILayout.TextField("游戏网关", gateUrl).Trim();
        cdnUrl = EditorGUILayout.TextField("资源 CDN 根地址", cdnUrl).Trim();
        string error = null;
        if (gateUrl.Length > 0 && !HasScheme(gateUrl, "ws", "wss"))
            error = "网关请填写 ws:// 或 wss:// 地址，留空使用客户端默认规则。";
        else if (!HasScheme(cdnUrl, "http", "https"))
            error = "资源 CDN 请填写 http:// 或 https:// 地址。";

        if (error != null)
            EditorGUILayout.HelpBox(error, MessageType.Warning);

        using (new EditorGUI.DisabledScope(error != null))
        {
            if (GUILayout.Button("保存并导出微信小游戏"))
            {
                SaveSettings();
                Close();
                WeChatLocalBuild.Build();
                return;
            }
            if (GUILayout.Button("仅保存"))
            {
                SaveSettings();
                Close();
                return;
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("成都 COS · game-1300190605/game/webgl/", EditorStyles.boldLabel);
        secretId = EditorGUILayout.PasswordField("COS_SECRET_ID", secretId);
        secretKey = EditorGUILayout.PasswordField("COS_SECRET_KEY", secretKey);
        sessionToken = EditorGUILayout.PasswordField("临时 Token（可选）", sessionToken);
        cacheSeconds = EditorGUILayout.IntField("缓存时间（秒）", cacheSeconds);
        if (cacheSeconds < 0)
            EditorGUILayout.HelpBox("缓存时间必须大于或等于 0。", MessageType.Warning);
        using (new EditorGUI.DisabledScope(error != null || cacheSeconds < 0 ||
                   string.IsNullOrWhiteSpace(secretId) || string.IsNullOrWhiteSpace(secretKey)))
        {
            if (GUILayout.Button("导出并上传到 COS"))
                ExportAndUpload();
        }
    }

    private void SaveSettings()
    {
        var config = WXConvertCore.config;
        gate.gateUrl = gateUrl;
        config.ProjectConf.CDN = cdnUrl;
        EditorUtility.SetDirty(gate);
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
#if UNITY_EDITOR_WIN
        if (!string.IsNullOrWhiteSpace(secretId) && !string.IsNullOrWhiteSpace(secretKey))
        {
            try
            {
                WeChatCosCredentials.Save(secretId.Trim(), secretKey.Trim(), sessionToken.Trim());
            }
            catch (Win32Exception error)
            {
                EditorUtility.DisplayDialog("COS 凭证未保存", "本次仍可继续。Windows 凭据管理器：" + error.Message, "确定");
            }
        }
#endif
    }

    private void ExportAndUpload()
    {
        string python = Application.platform == RuntimePlatform.WindowsEditor ? "python" : "python3";
        string script = Path.GetFullPath("tools/upload_cos.py");
        var start = new ProcessStartInfo(python,
            $"\"{script}\" --cache-seconds {cacheSeconds.ToString(CultureInfo.InvariantCulture)} .")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        start.EnvironmentVariables["COS_SECRET_ID"] = secretId.Trim();
        start.EnvironmentVariables["COS_SECRET_KEY"] = secretKey.Trim();
        start.EnvironmentVariables["COS_SESSION_TOKEN"] = sessionToken.Trim();
        start.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
        start.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";

        string title = "导出并上传到 COS";
        try
        {
            if (!File.Exists(script))
                throw new FileNotFoundException("缺少上传脚本，请从主工程重新生成微信小游戏工程。", script);
            SaveSettings();
            EditorPrefs.SetInt(CachePref, cacheSeconds);
            start.WorkingDirectory = WeChatLocalBuild.Export(forUpload: true);
            EditorUtility.DisplayProgressBar(title, "正在校验导出资源…", 0f);
            using (var process = Process.Start(start))
            {
                var errors = process.StandardError.ReadToEndAsync();
                string line;
                while ((line = process.StandardOutput.ReadLine()) != null)
                {
                    var progress = Regex.Match(line, @"^\[(\d+)/(\d+)\]");
                    if (progress.Success)
                        EditorUtility.DisplayProgressBar(title, line,
                            (int.Parse(progress.Groups[1].Value) - 1f) / int.Parse(progress.Groups[2].Value));
                }
                process.WaitForExit();
                string detail = errors.GetAwaiter().GetResult().Trim();
                if (process.ExitCode != 0)
                {
                    foreach (string key in new[] { "COS_SECRET_ID", "COS_SECRET_KEY", "COS_SESSION_TOKEN" })
                    {
                        string value = start.EnvironmentVariables[key];
                        if (!string.IsNullOrEmpty(value)) detail = detail.Replace(value, "***");
                    }
                    throw new InvalidOperationException($"上传失败（退出码 {process.ExitCode}）\n{detail}");
                }
            }
        }
        catch (Exception error)
        {
            UnityEngine.Debug.LogError(error.Message);
            EditorUtility.ClearProgressBar();
            EditorUtility.DisplayDialog(title, error.Message, "确定");
            return;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        EditorUtility.DisplayDialog(title, "COS 资源上传完成。微信开发者工具可导入以下目录：\n" +
            Path.Combine(start.WorkingDirectory, "minigame"), "确定");
    }

    private static bool HasScheme(string value, string first, string second)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
               !string.IsNullOrEmpty(uri.Host) && (uri.Scheme == first || uri.Scheme == second);
    }
}

#if UNITY_EDITOR_WIN
internal static class WeChatCosCredentials
{
    private const string Target = "XiuXian.WeChat.COS.game-1300190605";
    private const uint GenericCredential = 1;
    private const uint PersistOnThisComputer = 2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags, Type;
        public string TargetName, Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint BlobSize;
        public IntPtr Blob;
        public uint Persist, AttributeCount;
        public IntPtr Attributes, TargetAlias;
        public string UserName;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool CredReadW(string target, uint type, uint flags, out IntPtr credential);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool CredWriteW(ref Credential credential, uint flags);
    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);

    internal static void Load(out string id, out string key, out string token)
    {
        id = key = token = "";
        if (!CredReadW(Target, GenericCredential, 0, out var handle))
        {
            int error = Marshal.GetLastWin32Error();
            if (error == 1168) return; // No saved credential yet.
            throw new Win32Exception(error);
        }
        try
        {
            var entry = Marshal.PtrToStructure<Credential>(handle);
            var bytes = new byte[entry.BlobSize];
            Marshal.Copy(entry.Blob, bytes, 0, bytes.Length);
            var parts = Encoding.UTF8.GetString(bytes).Split(new[] { '\n' }, 2);
            id = entry.UserName ?? "";
            key = parts[0];
            token = parts.Length > 1 ? parts[1] : "";
        }
        finally { CredFree(handle); }
    }

    internal static void Save(string id, string key, string token)
    {
        var bytes = Encoding.UTF8.GetBytes(key + "\n" + token);
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var entry = new Credential
            {
                TargetName = Target, Type = GenericCredential, Persist = PersistOnThisComputer,
                UserName = id, Blob = pinned.AddrOfPinnedObject(), BlobSize = (uint)bytes.Length
            };
            if (!CredWriteW(ref entry, 0)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            Array.Clear(bytes, 0, bytes.Length);
            pinned.Free();
        }
    }
}
#endif

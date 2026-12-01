using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using WeChatWASM;
using XiuXian.Network;

public static class WeChatLocalBuild
{
    [MenuItem("Tools/XiuXian/导出微信小游戏")]
    public static void Build()
    {
        var config = WXConvertCore.config;
        config.ProjectConf.projectName = "XiuXianGame";
        config.ProjectConf.Appid = "wxd4bd10da742189c8";
        config.ProjectConf.relativeDST = "../wx-export";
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
            var result = WXConvertCore.DoExport();
            if (result != WXConvertCore.WXExportError.SUCCEED)
                throw new InvalidOperationException("WeChat export failed: " + result);
        }
        finally
        {
            config.ProjectConf.relativeDST = "../wx-export";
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

    [MenuItem("Tools/XiuXian/微信小游戏打包设置")]
    private static void Open()
    {
        GetWindow<WeChatBuildSettingsWindow>(true, "微信小游戏打包设置");
    }

    private void OnEnable()
    {
        gate = Resources.Load<GateConfig>(GateConfig.ResourcePath);
        gateUrl = gate != null ? gate.gateUrl : "";
        cdnUrl = WXConvertCore.config.ProjectConf.CDN;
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
            bool export = GUILayout.Button("保存并导出微信小游戏");
            if (!export && !GUILayout.Button("仅保存"))
                return;

            var config = WXConvertCore.config;
            gate.gateUrl = gateUrl;
            config.ProjectConf.CDN = cdnUrl;
            EditorUtility.SetDirty(gate);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Close();
            if (export)
                WeChatLocalBuild.Build();
        }
    }

    private static bool HasScheme(string value, string first, string second)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
               !string.IsNullOrEmpty(uri.Host) && (uri.Scheme == first || uri.Scheme == second);
    }
}

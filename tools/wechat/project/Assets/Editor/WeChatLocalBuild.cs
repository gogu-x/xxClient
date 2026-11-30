using System;
using System.IO;
using UnityEditor;
using WeChatWASM;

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
        config.ProjectConf.CDN = "http://127.0.0.1:18763";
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

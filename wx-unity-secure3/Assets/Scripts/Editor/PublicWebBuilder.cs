using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XiuXian.EditorTools
{
    public static class PublicWebBuilder
    {
        public static void Build()
        {
#if !XIUXIAN_SPLIT_WEB
            throw new InvalidOperationException("Run tools/build_public_web.py to prepare an isolated release project.");
#else
            PlayerSettings.WebGL.template = "PROJECT:MobilePortrait";
            // This release is served over HTTP alongside the specified ws:// gate.
            // UnityWebRequest must also permit the page's same-origin bundle URLs.
            if (XiuXian.Network.GateConfig.LoadConfiguredUrl().StartsWith("ws://", StringComparison.OrdinalIgnoreCase))
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/Bootstrap.unity" }, locationPathName = "PublicWeb",
                target = BuildTarget.WebGL, options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Web player build failed.");
#endif
        }
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XiuXian.EditorTools
{
    public static class PublicWebBuilder
    {
        [Serializable] private class Pack { public string model, file, hash; public uint crc; }
        [Serializable] private class Catalog { public Pack[] packs; }

        public static void Build()
        {
            const string source = "Assets/PublicWebMonsters";
            if (!Directory.Exists(source) || Directory.Exists("Assets/Resources/Characters/MixamoMonsters"))
                throw new InvalidOperationException("Run tools/build_public_web.py to prepare an isolated release project.");
            string[] models = Directory.GetDirectories(source).Select(Path.GetFileName).OrderBy(n => n).ToArray();
            var bundles = models.Select(model =>
            {
                var paths = Directory.GetFiles(source + "/" + model).Where(p => !p.EndsWith(".meta"))
                    .Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();
                return new AssetBundleBuild {
                    assetBundleName = model.ToLowerInvariant() + ".bundle", assetNames = paths,
                    addressableNames = paths.Select(p => "Characters/MixamoMonsters/" + model + "/" +
                        Path.GetFileNameWithoutExtension(p)).ToArray()
                };
            }).ToArray();
            const string staging = "Library/MonsterBundles";
            Directory.CreateDirectory(staging);
            var manifest = BuildPipeline.BuildAssetBundles(staging, bundles,
                BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.WebGL);
            if (manifest == null || models.Length == 0 || manifest.GetAllAssetBundles().Length != bundles.Length)
                throw new InvalidOperationException("Incomplete monster bundles.");
            var catalog = new Catalog { packs = new Pack[bundles.Length] };
            for (int i = 0; i < bundles.Length; i++)
            {
                string name = bundles[i].assetBundleName;
                if (!BuildPipeline.GetCRCForAssetBundle(staging + "/" + name, out uint crc))
                    throw new InvalidOperationException("Missing CRC for " + name);
                string hash = manifest.GetAssetBundleHash(name).ToString();
                catalog.packs[i] = new Pack { model = models[i], file = hash + "-" + name, hash = hash, crc = crc };
            }
            File.WriteAllText("Assets/Resources/WebMonsterCatalog.json", JsonUtility.ToJson(catalog));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            PlayerSettings.WebGL.template = "PROJECT:MobilePortrait";
            // This release is served over HTTP alongside the specified ws:// gate.
            // UnityWebRequest must also permit the page's same-origin bundle URLs.
            if (XiuXian.Network.GateConfig.LoadConfiguredUrl().StartsWith("ws://", StringComparison.OrdinalIgnoreCase))
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/Bootstrap.unity" }, locationPathName = "PublicWeb",
                target = BuildTarget.WebGL, options = BuildOptions.None,
                assetBundleManifestPath = staging + "/MonsterBundles.manifest"
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Web player build failed.");
            const string output = "PublicWeb/StreamingAssets/monsters";
            Directory.CreateDirectory(output);
            foreach (var pack in catalog.packs)
                File.Copy(staging + "/" + pack.model.ToLowerInvariant() + ".bundle", output + "/" + pack.file, true);
        }
    }
}

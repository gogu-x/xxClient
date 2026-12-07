using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WeChatWASM
{
    internal static class WeChatGameplayBuild
    {
        const string Stage = "Assets/WeChatGameplayBuildInputs";
        const string CatalogPath = "Assets/Resources/WeChatGameplayCatalog.json";
        const string Journal = "Library/WeChatGameplayMoves.json";
        const string Bundles = "Library/WeChatGameplayBundles";
        [Serializable] private class Input
        {
            public string source, group, pack;
            public string Target => Stage + "/" + source.Substring(source.IndexOf("/Resources/", StringComparison.Ordinal) + "/Resources/".Length);
        }
        [Serializable] private class Plan { public Input[] inputs; }
        [Serializable] private class Pack { public string group, file, hash; public uint crc; }
        [Serializable] private class Catalog { public string baseUrl; public Pack[] packs; }

        static Input[] Inputs()
        {
            var inputs = new List<Input>();
            void Add(string source, string group, string pack) => inputs.Add(new Input {
                source = source.Replace('\\', '/'), group = group, pack = pack.ToLowerInvariant() + ".bundle"
            });
            const string map = "Assets/RealmMapV1/Resources/UI/RealmMapV1/";
            foreach (var file in Directory.GetFiles(map, "gate-entrance-*.png").Where(p => Path.GetExtension(p).Equals(".png", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p, StringComparer.Ordinal))
                Add(file, "realm", "realm-entrances");
            foreach (var name in new[] { "world-map-base", "realm-entrances", "map-overlays" })
                Add(map + name + ".png", "realm", "realm-terrain");
            foreach (var file in Directory.GetFiles("Assets/Resources/BattleScenes").Where(p => !p.EndsWith(".meta")).OrderBy(p => p, StringComparer.Ordinal))
                Add(file, "battle", "battle-" + Path.GetFileNameWithoutExtension(file));
            Add("Assets/Art/Resources/UI/Battle/Celadon", "battle", "battle-hud");
            // The current battle renders portraits. Keep the wardrobe's Dreyar model in Resources.
            // These retired rigs and clips remain available to the editor after the player build.
            foreach (var relative in new[] { "BattleAnimations", "Characters/MixamoMonsters", "Characters/MawTextures",
                "Characters/VampireTextures", "Characters/Maw J Laygo@Standing Melee Attack Downward.fbx",
                "Characters/Vampire A Lusth@Double Dagger Stab.fbx" })
                if (Directory.Exists("Assets/Resources/" + relative) || File.Exists("Assets/Resources/" + relative))
                    Add("Assets/Resources/" + relative, null, "editor-only");
            return inputs.ToArray();
        }

        static void Move(string source, string target)
        {
            if (Directory.Exists(source)) Directory.Move(source, target);
            else if (File.Exists(source)) File.Move(source, target);
            else throw new FileNotFoundException("Missing gameplay asset: " + source + " -> " + target, source);
            File.Move(source + ".meta", target + ".meta");
        }

        // Recover any partially moved inputs if an earlier Unity process was interrupted.
        static void Restore()
        {
            if (!File.Exists(Journal)) return;
            var plan = JsonUtility.FromJson<Plan>(File.ReadAllText(Journal));
            foreach (var input in plan.inputs.Reverse())
                if (File.Exists(input.Target) || Directory.Exists(input.Target))
                {
                    if (Directory.Exists(input.Target)) Directory.Move(input.Target, input.source);
                    else File.Move(input.Target, input.source);
                    if (File.Exists(input.Target + ".meta")) File.Move(input.Target + ".meta", input.source + ".meta");
                }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (File.Exists(CatalogPath) && !AssetDatabase.DeleteAsset(CatalogPath)) throw new IOException(CatalogPath);
            if (Directory.Exists(Stage))
            {
                if (Directory.GetFiles(Stage, "*", SearchOption.AllDirectories).Any(p => !p.EndsWith(".meta")))
                    throw new IOException("Unexpected remaining assets in " + Stage);
                if (!AssetDatabase.DeleteAsset(Stage)) throw new IOException(Stage);
            }
            File.Delete(Journal);
        }

        static AssetBundleBuild MakeBundle(IGrouping<string, Input> group)
        {
            var paths = group.SelectMany(i => Directory.Exists(i.Target)
                ? Directory.GetFiles(i.Target, "*", SearchOption.AllDirectories) : new[] { i.Target })
                .Where(p => !p.EndsWith(".meta")).Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p, StringComparer.Ordinal).ToArray();
            return new AssetBundleBuild {
                assetBundleName = group.Key, assetNames = paths,
                addressableNames = paths.Select(p => Path.ChangeExtension(p.Substring(Stage.Length + 1), null)).ToArray()
            };
        }

        public static BuildReport Build(string[] scenes, string output, BuildOptions options, string cdn)
        {
            Restore();
            if (File.Exists(CatalogPath) || Directory.Exists(Stage)) throw new IOException("Gameplay build staging path is occupied");
            var inputs = Inputs();
            File.WriteAllText(Journal, JsonUtility.ToJson(new Plan { inputs = inputs }));
            try
            {
                foreach (var input in inputs) Directory.CreateDirectory(Path.GetDirectoryName(input.Target));
                foreach (var input in inputs) Move(input.source, input.Target);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var builds = inputs.Where(i => i.group != null).GroupBy(i => i.pack).Select(MakeBundle).ToArray();
                Directory.CreateDirectory(Bundles);
                var manifest = BuildPipeline.BuildAssetBundles(Bundles, builds, BuildAssetBundleOptions.ChunkBasedCompression |
                    BuildAssetBundleOptions.StrictMode, BuildTarget.WebGL);
                if (!manifest || manifest.GetAllAssetBundles().Length != builds.Length) throw new IOException("Incomplete WeChat gameplay bundles");
                var packs = new List<Pack>();
                foreach (var build in builds)
                {
                    string name = build.assetBundleName;
                    if (manifest.GetAllDependencies(name).Length > 0)
                        throw new IOException("Cross-bundle dependency requires an explicit load order: " + name);
                    if (!BuildPipeline.GetCRCForAssetBundle(Bundles + "/" + name, out uint crc)) throw new IOException(name);
                    string hash = manifest.GetAssetBundleHash(name).ToString();
                    packs.Add(new Pack { group = inputs.First(i => i.pack == name).group, file = hash + "-" + name, hash = hash, crc = crc });
                }
                File.WriteAllText(CatalogPath, JsonUtility.ToJson(new Catalog {
                    baseUrl = cdn.TrimEnd('/') + "/StreamingAssets/gameplay", packs = packs.ToArray()
                }));
                AssetDatabase.ImportAsset(CatalogPath, ImportAssetOptions.ForceSynchronousImport);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = scenes, locationPathName = output, options = options, target = BuildTarget.WebGL,
                    assetBundleManifestPath = Bundles + "/WeChatGameplayBundles.manifest"
                });
                if (report.summary.result == BuildResult.Succeeded)
                {
                    string destination = Path.Combine(output, "StreamingAssets", "gameplay");
                    Directory.CreateDirectory(destination);
                    for (int i = 0; i < builds.Length; i++)
                        File.Copy(Bundles + "/" + builds[i].assetBundleName, Path.Combine(destination, packs[i].file), true);
                }
                return report;
            }
            finally { Restore(); }
        }
    }
}

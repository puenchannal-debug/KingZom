using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CastleDefense.EditorTools
{
    /// Tools > Castle Defense > Build Windows (.exe)
    /// Build เกมเป็นไฟล์ .exe สำหรับ Windows แล้วบีบเป็น .zip ส่งให้คนอื่นเล่นได้
    public static class WindowsBuilder
    {
        const string BuildFolder = "Builds/Windows";
        const string ExeName = "KingZom.exe";
        const string ZipPath = "Builds/KingZom_Windows.zip";

        [MenuItem("Tools/Castle Defense/Build Windows (.exe)")]
        public static void BuildWindows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                EditorUtility.DisplayDialog("Castle Defense", "ยังไม่ได้ติดตั้ง Windows Build Support", "OK");
                return;
            }

            var scenes = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            if (scenes.Count == 0) { EditorUtility.DisplayDialog("Castle Defense", "ไม่มีซีนใน Build Settings", "OK"); return; }

            if (Directory.Exists(BuildFolder)) Directory.Delete(BuildFolder, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = BuildFolder + "/" + ExeName,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[WindowsBuilder] Build failed: {report.summary.result}");
                EditorUtility.DisplayDialog("Castle Defense", $"Build ไม่สำเร็จ: {report.summary.result}\nดู error ใน Console", "OK");
                return;
            }

            if (File.Exists(ZipPath)) File.Delete(ZipPath);
            ZipFile.CreateFromDirectory(BuildFolder, ZipPath, System.IO.Compression.CompressionLevel.Optimal, false);
            Debug.Log($"[WindowsBuilder] Build succeeded: {report.summary.totalSize / (1024 * 1024)} MB -> {ZipPath}");
            EditorUtility.RevealInFinder(ZipPath);
        }
    }
}

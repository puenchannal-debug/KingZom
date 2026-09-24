using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CastleDefense.EditorTools
{
    /// Tools > Castle Defense > Build WebGL (itch.io)
    /// Build เกมเป็น WebGL แล้วบีบเป็น .zip พร้อมอัปขึ้น itch.io
    public static class WebBuilder
    {
        const string BuildFolder = "Builds/WebGL";
        const string ZipPath = "Builds/CastleDefense_WebGL.zip";

        [MenuItem("Tools/Castle Defense/Build WebGL (itch.io)")]
        public static void BuildWebGL()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("Castle Defense",
                    "ยังไม่ได้ติดตั้ง WebGL Build Support\nเปิด Unity Hub > Installs > เลือก Unity 6000.6.2f1 > Add modules > ติ๊ก WebGL Build Support", "OK");
                return;
            }

            // ตั้งค่าให้เปิดบน itch.io ได้ (ใช้ Gzip + Decompression Fallback เลี่ยงปัญหา header ของ server)
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;

            var scenes = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            if (scenes.Count == 0) { EditorUtility.DisplayDialog("Castle Defense", "ไม่มีซีนใน Build Settings", "OK"); return; }

            if (Directory.Exists(BuildFolder)) Directory.Delete(BuildFolder, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = BuildFolder,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                EditorUtility.DisplayDialog("Castle Defense", $"Build ไม่สำเร็จ: {report.summary.result}\nดู error ใน Console", "OK");
                return;
            }

            // zip ให้ index.html อยู่ชั้นบนสุด (itch.io ต้องการแบบนี้)
            if (File.Exists(ZipPath)) File.Delete(ZipPath);
            ZipFile.CreateFromDirectory(BuildFolder, ZipPath, System.IO.Compression.CompressionLevel.Optimal, false);

            EditorUtility.RevealInFinder(ZipPath);
            EditorUtility.DisplayDialog("Castle Defense",
                $"Build สำเร็จ ({report.summary.totalSize / (1024 * 1024)} MB)\n\nไฟล์: {ZipPath}\nนำไปอัปขึ้น itch.io ได้เลย", "OK");
        }
    }
}

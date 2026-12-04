using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildScript
{
    [MenuItem("MotorBrawl/Build macOS")]
    public static void BuildMacOS()
    {
        string dateStamp = DateTime.Now.ToString("yyyy-MM-dd");
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string defaultDir = Path.Combine(home, "Code", "MotorBrawl-builds", dateStamp);
        string outputPath = GetArg("-buildOutput") ?? Path.Combine(defaultDir, "MotorBrawl.app");

        string outputDir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            Debug.LogError("[BuildScript] No enabled scenes found in EditorBuildSettings.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        Debug.Log($"[BuildScript] Building macOS player to: {outputPath}");
        Debug.Log($"[BuildScript] Scenes ({scenes.Length}): {string.Join(", ", scenes)}");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.StandaloneOSX,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        Debug.Log($"[BuildScript] Build result: {summary.result} | Errors: {summary.totalErrors} | Warnings: {summary.totalWarnings} | Size: {summary.totalSize} bytes | Time: {summary.totalTime}");

        if (summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("[BuildScript] macOS build FAILED.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    [MenuItem("MotorBrawl/Audit Project (Shaders, Materials, Scenes)")]
    public static void AuditProject()
    {
        Debug.Log("[AuditProject] === STARTING AUDIT ===");
        Debug.Log($"[AuditProject] RenderPipelineAsset: {(GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "NULL (Built-in)")}");

        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
        int totalMats = matGuids.Length;
        int brokenMats = 0;
        int builtinMats = 0;
        List<string> problemMats = new List<string>();

        foreach (string guid in matGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;

            if (mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
            {
                brokenMats++;
                problemMats.Add($"BROKEN: {path} -> {(mat.shader == null ? "NULL" : mat.shader.name)}");
            }
            else if (mat.shader.name == "Standard" || mat.shader.name.StartsWith("Legacy Shaders/") || mat.shader.name == "Standard (Specular setup)")
            {
                builtinMats++;
                problemMats.Add($"BUILTIN: {path} -> {mat.shader.name}");
            }
        }

        Debug.Log($"[AuditProject] Materials scanned: {totalMats} | Broken: {brokenMats} | Built-in/Legacy: {builtinMats}");
        foreach (string msg in problemMats.Take(40))
        {
            Debug.LogWarning("[AuditProject] " + msg);
        }

        foreach (EditorBuildSettingsScene sceneCfg in EditorBuildSettings.scenes)
        {
            if (!sceneCfg.enabled) continue;
            var scene = EditorSceneManager.OpenScene(sceneCfg.path, OpenSceneMode.Single);
            int missingScripts = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    if (count > 0)
                    {
                        missingScripts += count;
                        Debug.LogWarning($"[AuditProject] Missing script ({count}) in {scene.name}: {GetPath(t)}");
                    }
                }
            }
            Debug.Log($"[AuditProject] Scene '{scene.name}' checked. Missing scripts: {missingScripts}");
        }

        Debug.Log("[AuditProject] === AUDIT COMPLETE ===");
    }

    public static void DumpInputDevices()
    {
        UnityEngine.InputSystem.InputSystem.Update();
        var devices = UnityEngine.InputSystem.InputSystem.devices;
        Debug.Log($"[DumpInputDevices] Total devices: {devices.Count}");
        foreach (var d in devices)
        {
            Debug.Log($"[DumpInputDevices] id={d.deviceId} type={d.GetType().Name} layout={d.layout} isGamepad={d is UnityEngine.InputSystem.Gamepad} name='{d.name}' display='{d.displayName}' desc={d.description.ToJson()}");
        }
    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    private static string GetArg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
                return args[i + 1];
        }
        return null;
    }
}

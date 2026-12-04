using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotorBrawl.Tests.EditMode
{
    public class ProjectUpgradeEditModeTests
    {
        [Test]
        public void BuildSettings_HasExpectedEnabledScenes()
        {
            var enabledPaths = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToList();

            Assert.IsTrue(enabledPaths.Any(p => p.EndsWith("Menu.unity")), "Menu.unity should be enabled in Build Settings.");
            Assert.IsTrue(enabledPaths.Any(p => p.EndsWith("Current Building Scene.unity")), "Current Building Scene.unity should be enabled.");
            Assert.IsTrue(enabledPaths.Any(p => p.EndsWith("ProceduralMapSceneTest.unity")), "ProceduralMapSceneTest.unity should be enabled.");
        }

        [Test]
        public void RenderPipeline_IsUniversalRenderPipeline_AndAllMaterialsValid()
        {
            Assert.IsNotNull(GraphicsSettings.currentRenderPipeline, "URP asset should be active in GraphicsSettings.");
            Assert.IsTrue(GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("UniversalRenderPipelineAsset"),
                "Active render pipeline should be URP.");

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
            Assert.Greater(matGuids.Length, 0, "Project should contain materials.");

            foreach (string guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.IsNotNull(mat, $"Failed to load material at {path}");
                Assert.IsNotNull(mat.shader, $"Material {path} has null shader.");
                Assert.AreNotEqual("Hidden/InternalErrorShader", mat.shader.name, $"Material {path} has error shader.");
            }
        }
    }
}

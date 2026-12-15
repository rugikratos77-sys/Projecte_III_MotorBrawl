using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class VisualPolishEditModeTests
    {
        [TestCase("MotorBrawl/URP/ShockwaveDistortion")]
        [TestCase("MotorBrawl/URP/BlackHoleDistortion")]
        [TestCase("MotorBrawl/URP/CarToonOutline")]
        [TestCase("MotorBrawl/URP/WorldToonCel")]
        [TestCase("MotorBrawl/URP/StylizedTrack")]
        [TestCase("MotorBrawl/URP/StylizedGrass")]
        [TestCase("MotorBrawl/URP/ItemBoxGlow")]
        [TestCase("MotorBrawl/UI/RetroCrtOverlay")]
        [TestCase("MotorBrawl/Post/RetroPixelatePass")]
        [TestCase("MotorBrawl/URP/RetroCursedSky")]
        public void CustomUrpShaders_CompileCleanlyWithoutErrors(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            Assert.IsNotNull(shader, $"Shader '{shaderName}' should exist and load cleanly.");
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), $"Shader '{shaderName}' should compile with zero errors.");
        }
    }
}

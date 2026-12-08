using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class RoadWarningEditModeTests
    {
        private static readonly Vector2 Canvas1080p = new Vector2(1920f, 1080f);

        [Test]
        public void RoadWarningCalculator_ShowsOnlyWhenCloseAndOffScreen_AlignsHorizontalX_AndHidesInView()
        {
            Vector3 focus = Vector3.zero;
            Vector3 fwd = Vector3.forward;

            // 1. Far away (> 48m) off-screen obstacle -> do NOT warn yet!
            var far = RoadWarningCalculator.Evaluate(
                new Vector3(4f, 0f, 82f),
                new Vector3(0.60f, 1.35f, 90f),
                focus, fwd, Canvas1080p);
            Assert.IsFalse(far.ShouldDisplay, "Obstacle 82m away should not spawn a premature warning.");
            Assert.IsFalse(far.IsInCameraView);

            // 2. Close ahead (26m) on right lane just past top edge -> SHOW at exact projected horizontal X!
            var closeRight = RoadWarningCalculator.Evaluate(
                new Vector3(4.5f, 0f, 26f),
                new Vector3(0.72f, 1.18f, 34f),
                focus, fwd, Canvas1080p);
            Assert.IsTrue(closeRight.ShouldDisplay, "Close off-screen obstacle ahead must display a warning.");
            Assert.IsFalse(closeRight.IsInCameraView);
            float expectedRightX = (0.72f - 0.5f) * 1920f;
            Assert.AreEqual(expectedRightX, closeRight.CanvasLocalPos.x, 0.5f,
                "Warning horizontal position must accurately match projected viewport X.");
            Assert.AreEqual(540f - RoadWarningCalculator.CanvasTopPaddingY, closeRight.CanvasLocalPos.y, 0.5f,
                "Top-approaching warning should sit cleanly at the top safe margin.");

            // 3. Close ahead on left lane -> exact symmetric negative X!
            var closeLeft = RoadWarningCalculator.Evaluate(
                new Vector3(-4.5f, 0f, 26f),
                new Vector3(0.28f, 1.18f, 34f),
                focus, fwd, Canvas1080p);
            Assert.IsTrue(closeLeft.ShouldDisplay);
            Assert.AreEqual(-expectedRightX, closeLeft.CanvasLocalPos.x, 0.5f);

            // 4. Obstacle enters camera viewport -> IsInCameraView = true, ShouldDisplay = false!
            var inView = RoadWarningCalculator.Evaluate(
                new Vector3(4.5f, 0f, 8f),
                new Vector3(0.68f, 0.76f, 22f),
                focus, fwd, Canvas1080p);
            Assert.IsTrue(inView.IsInCameraView, "Visible obstacle inside viewport must be flagged as in-view.");
            Assert.IsFalse(inView.ShouldDisplay, "Warning must hide once obstacle is visible in camera view.");

            // 5. Behind camera or passed behind road focus -> never warn!
            var behind = RoadWarningCalculator.Evaluate(
                new Vector3(0f, 0f, -12f),
                new Vector3(0.50f, -0.30f, -4f),
                focus, fwd, Canvas1080p);
            Assert.IsTrue(behind.IsBehindCamera);
            Assert.IsFalse(behind.ShouldDisplay);

            // 6. Sharp right curve approaching off right edge -> clamps cleanly to right margin at projected Y!
            var rightCurve = RoadWarningCalculator.Evaluate(
                new Vector3(22f, 0f, 18f),
                new Vector3(1.25f, 0.65f, 28f),
                focus, fwd, Canvas1080p);
            Assert.IsTrue(rightCurve.ShouldDisplay);
            Assert.AreEqual(960f - RoadWarningCalculator.CanvasEdgePaddingX, rightCurve.CanvasLocalPos.x, 0.5f);
            Assert.AreEqual((0.65f - 0.5f) * 1080f, rightCurve.CanvasLocalPos.y, 0.5f);
        }
    }
}

using UnityEngine;

namespace MotorBrawl.Core
{
    public struct RoadWarningPlacement
    {
        public bool ShouldDisplay;
        public bool IsInCameraView;
        public bool IsBehindCamera;
        public Vector2 CanvasLocalPos;
    }

    /// <summary>
    /// F-049: Deterministic screen-space projection & proximity visibility rules for Road Mode obstacle warnings.
    /// - Displays a warning ONLY when an approaching obstacle is close ahead AND still outside the camera viewport.
    /// - Projects the obstacle's exact live Camera viewport coordinate into centered Canvas local space so the
    ///   horizontal warning position matches the obstacle's real lane on straight roads, curves, and moving barrels.
    /// - Hides immediately once the obstacle enters the visible camera viewport or passes behind.
    /// </summary>
    public static class RoadWarningCalculator
    {
        public const float MaxWarningApproachDistance = 48.0f;
        public const float ViewEdgeMarginX = 0.04f;
        public const float ViewEdgeMarginY = 0.04f;
        public const float CanvasEdgePaddingX = 96.0f;
        public const float CanvasTopPaddingY = 105.0f;
        public const float CanvasBottomPaddingY = 120.0f;
        public const float MinForwardAheadDot = -1.5f;

        public static RoadWarningPlacement Evaluate(
            Vector3 obstacleWorldPos,
            Vector3 viewportPoint,
            Vector3 cameraFocusPos,
            Vector3 roadForward,
            Vector2 canvasSize,
            float maxApproachDistance = MaxWarningApproachDistance)
        {
            Vector3 toObs = obstacleWorldPos - cameraFocusPos;
            toObs.y = 0f;
            float planarDist = toObs.magnitude;

            Vector3 flatFwd = new Vector3(roadForward.x, 0f, roadForward.z);
            bool hasForward = flatFwd.sqrMagnitude > 0.0001f;
            if (hasForward) flatFwd.Normalize();

            // 1. Reject obstacles behind the camera or already passed behind the Road focus point
            if (viewportPoint.z <= 0.1f || (hasForward && Vector3.Dot(toObs, flatFwd) < MinForwardAheadDot))
            {
                return new RoadWarningPlacement
                {
                    ShouldDisplay = false,
                    IsInCameraView = false,
                    IsBehindCamera = true,
                    CanvasLocalPos = Vector2.zero
                };
            }

            // 2. If the obstacle is ALREADY inside the visible camera viewport, no off-screen warning is needed!
            bool inViewX = viewportPoint.x >= ViewEdgeMarginX && viewportPoint.x <= (1f - ViewEdgeMarginX);
            bool inViewY = viewportPoint.y >= ViewEdgeMarginY && viewportPoint.y <= (1f - ViewEdgeMarginY);
            if (inViewX && inViewY)
            {
                return new RoadWarningPlacement
                {
                    ShouldDisplay = false,
                    IsInCameraView = true,
                    IsBehindCamera = false,
                    CanvasLocalPos = Vector2.zero
                };
            }

            // 3. Obstacles off the bottom edge have already scrolled past the screen
            if (viewportPoint.y < ViewEdgeMarginY)
            {
                return new RoadWarningPlacement
                {
                    ShouldDisplay = false,
                    IsInCameraView = false,
                    IsBehindCamera = true,
                    CanvasLocalPos = Vector2.zero
                };
            }

            // 4. Only warn when the off-screen obstacle is close enough to matter (not 90m+ away!)
            if (planarDist > maxApproachDistance)
            {
                return new RoadWarningPlacement
                {
                    ShouldDisplay = false,
                    IsInCameraView = false,
                    IsBehindCamera = false,
                    CanvasLocalPos = Vector2.zero
                };
            }

            // 5. Compute accurate Canvas-space position aligned with the obstacle's real viewport projection
            float w = Mathf.Max(320f, canvasSize.x);
            float h = Mathf.Max(240f, canvasSize.y);
            float halfW = w * 0.5f;
            float halfH = h * 0.5f;
            float maxX = Mathf.Max(80f, halfW - CanvasEdgePaddingX);
            float maxY = Mathf.Max(80f, halfH - CanvasTopPaddingY);
            float minY = -Mathf.Max(80f, halfH - CanvasBottomPaddingY);

            float rawX = (viewportPoint.x - 0.5f) * w;
            float rawY = (viewportPoint.y - 0.5f) * h;

            float placedX;
            float placedY;
            if (viewportPoint.y > (1f - ViewEdgeMarginY))
            {
                // Approaching above the top edge of the screen: pin to top margin at exact projected horizontal X!
                placedX = Mathf.Clamp(rawX, -maxX, maxX);
                placedY = maxY;
            }
            else
            {
                // Approaching off the left or right edge around a sharp road turn: pin to side margin at projected Y!
                placedX = viewportPoint.x < 0.5f ? -maxX : maxX;
                placedY = Mathf.Clamp(rawY, minY, maxY);
            }

            return new RoadWarningPlacement
            {
                ShouldDisplay = true,
                IsInCameraView = false,
                IsBehindCamera = false,
                CanvasLocalPos = new Vector2(placedX, placedY)
            };
        }
    }
}

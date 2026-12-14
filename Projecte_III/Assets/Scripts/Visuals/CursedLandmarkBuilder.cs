using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// F-095 (feature/newStyle): Builds childish-yet-unsettling late-90s PS1 bootleg carnival & toybox landmarks:
    /// - Giant Grinning Pink Bunny Tunnel Archway (mismatched heterochromia bloodshot eyes, crooked teeth,
    ///   glowing orange carnival mouth bulbs, giant floppy ears — matching reference concept art!)
    /// - Pixelated Black-and-Yellow Chevron Curve Signs
    /// - Floating Broken Checkered Track Chunks hovering eerily above purple void water
    /// - Distant Silhouetted Haunted Carnival Horizon (spinning Ferris Wheel, Roller Coaster, Circus Tents, Palm Trees)
    /// - Oversized Cursed Smiling Toy Blocks
    /// 100% visual-only (ZERO colliders) & 100% statically cached materials/meshes -> ZERO leaked GPU assets!
    /// </summary>
    public static class CursedLandmarkBuilder
    {
        public static GameObject SpawnGiantPinkBunnyTunnel(
            Transform parent,
            Vector3 worldPos,
            Quaternion worldRot,
            float scale = 1.0f)
        {
            GameObject root = new GameObject("CursedPinkBunnyTunnel");
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = worldRot;
            root.transform.localScale = Vector3.one * scale;

            Texture2D furTex = CursedAssetFactory.GetPixelDitherTexture(
                "PinkBunnyFur",
                new Color(0.96f, 0.44f, 0.68f, 1f),
                new Color(0.82f, 0.28f, 0.56f, 1f),
                0.18f, 77);
            Material pinkFur = CursedAssetFactory.GetToonMaterial("BunnyPinkFur", Color.white, furTex, 3.8f, 1.32f);
            Material innerEar = CursedAssetFactory.GetToonMaterial("BunnyInnerEar", new Color(1.00f, 0.64f, 0.78f, 1f), null, 2.8f);
            Material nosePink = CursedAssetFactory.GetToonMaterial("BunnyNoseHotPink", new Color(0.96f, 0.16f, 0.44f, 1f), null, 3.0f);
            Material toothMat = CursedAssetFactory.GetToonMaterial("BunnyCrookedTeeth", new Color(0.94f, 0.90f, 0.74f, 1f), null, 3.2f);
            Material throatMat = CursedAssetFactory.GetToonMaterial("BunnyThroatDark", new Color(0.24f, 0.04f, 0.14f, 1f), null, 0f);
            Material bulbGlow = CursedAssetFactory.GetUnlitGlowMaterial("CarnivalBulbGold", new Color(1.00f, 0.80f, 0.18f, 1f));

            // Thick left & right pink jaw pillars framing a wide drivable road clearance (~15m clear width, 7.5m clear height!)
            CursedAssetFactory.CreateVisualPart("CheekPillarL", root.transform, PrimitiveType.Cube, pinkFur,
                new Vector3(-9.4f, 5.2f, 0f), new Vector3(0f, 0f, -8f), new Vector3(4.6f, 11.4f, 8.8f));
            CursedAssetFactory.CreateVisualPart("CheekPillarR", root.transform, PrimitiveType.Cube, pinkFur,
                new Vector3(9.4f, 5.2f, 0f), new Vector3(0f, 0f, 8f), new Vector3(4.6f, 11.4f, 8.8f));

            // Massive arched bunny forehead / snout spanning overhead
            CursedAssetFactory.CreateVisualPart("ForeheadDome", root.transform, PrimitiveType.Sphere, pinkFur,
                new Vector3(0f, 11.6f, -0.4f), Vector3.zero, new Vector3(23.5f, 9.8f, 11.4f));
            CursedAssetFactory.CreateVisualPart("UpperLipArch", root.transform, PrimitiveType.Cube, pinkFur,
                new Vector3(0f, 9.4f, 2.4f), Vector3.zero, new Vector3(17.8f, 2.6f, 5.6f));
            CursedAssetFactory.CreateVisualPart("TunnelRoofBack", root.transform, PrimitiveType.Cube, throatMat,
                new Vector3(0f, 8.8f, -2.6f), Vector3.zero, new Vector3(16.6f, 1.4f, 7.6f));

            // Pink button nose centered above the grin
            CursedAssetFactory.CreateVisualPart("BunnyNose", root.transform, PrimitiveType.Sphere, nosePink,
                new Vector3(0f, 12.1f, 5.1f), Vector3.zero, new Vector3(2.8f, 1.9f, 2.2f));

            // Giant floppy pink bunny ears towering into the sunset sky!
            CursedAssetFactory.CreateVisualPart("EarOuterL", root.transform, PrimitiveType.Cube, pinkFur,
                new Vector3(-8.8f, 19.6f, -0.5f), new Vector3(10f, 0f, 24f), new Vector3(3.8f, 13.5f, 2.2f));
            CursedAssetFactory.CreateVisualPart("EarInnerL", root.transform, PrimitiveType.Cube, innerEar,
                new Vector3(-8.6f, 19.4f, 0.55f), new Vector3(10f, 0f, 24f), new Vector3(2.2f, 10.6f, 0.5f));
            CursedAssetFactory.CreateVisualPart("EarOuterR", root.transform, PrimitiveType.Cube, pinkFur,
                new Vector3(8.8f, 19.6f, -0.5f), new Vector3(10f, 0f, -24f), new Vector3(3.8f, 13.5f, 2.2f));
            CursedAssetFactory.CreateVisualPart("EarInnerR", root.transform, PrimitiveType.Cube, innerEar,
                new Vector3(8.6f, 19.4f, 0.55f), new Vector3(10f, 0f, -24f), new Vector3(2.2f, 10.6f, 0.5f));

            // Row of chunky slightly-crooked off-white bunny teeth hanging across the tunnel mouth!
            for (int t = -3; t <= 3; t++)
            {
                float tx = t * 2.05f;
                float ty = 7.65f - Mathf.Abs(t) * 0.16f + (t % 2 == 0 ? 0.08f : -0.10f);
                float tilt = t * -3.5f + ((t & 1) == 0 ? 2f : -2f);
                CursedAssetFactory.CreateVisualPart($"BunnyTooth_{t}", root.transform, PrimitiveType.Cube, toothMat,
                    new Vector3(tx, ty, 4.6f), new Vector3(6f, 0f, tilt), new Vector3(1.78f, 2.25f, 1.05f));
            }

            // Warm glowing orange carnival bulbs ringing the inside of the grinning mouth tunnel!
            for (int r = 0; r < 2; r++)
            {
                float zOff = 3.2f - r * 4.4f;
                for (int b = 0; b <= 10; b++)
                {
                    float a = Mathf.Lerp(0.12f * Mathf.PI, 0.88f * Mathf.PI, b / 10f);
                    float bx = Mathf.Cos(a) * 7.6f;
                    float by = 1.6f + Mathf.Sin(a) * 6.5f;
                    CursedAssetFactory.CreateVisualPart($"MouthBulb_{r}_{b}", root.transform, PrimitiveType.Sphere, bulbGlow,
                        new Vector3(bx, by, zOff), Vector3.zero, Vector3.one * 0.62f);
                }
            }

            // MASSIVE MISMATCHED HETEROCHROMIA BLOODSHOT EYES (left icy blue, right toxic green — staring down at cars!)
            Texture2D leftEyeTex = CursedAssetFactory.GetBloodshotEyeTexture("BunnyBlue", new Color(0.16f, 0.44f, 0.92f));
            Texture2D rightEyeTex = CursedAssetFactory.GetBloodshotEyeTexture("BunnyGreen", new Color(0.32f, 0.78f, 0.16f));
            Material leftEyeMat = CursedAssetFactory.GetToonMaterial("BunnyEyeLeftMat", Color.white, leftEyeTex, 3.4f, 1.30f);
            Material rightEyeMat = CursedAssetFactory.GetToonMaterial("BunnyEyeRightMat", Color.white, rightEyeTex, 3.4f, 1.30f);

            // Brow rims framing the bulging eyeballs
            CursedAssetFactory.CreateVisualPart("BrowL", root.transform, PrimitiveType.Cube, pinkFur,
                new Vector3(-4.2f, 15.8f, 4.4f), new Vector3(12f, 0f, 14f), new Vector3(5.8f, 1.4f, 3.0f));
            CursedAssetFactory.CreateVisualPart("BrowR", root.transform, PrimitiveType.Cube, pinkFur,
                new Vector3(4.2f, 15.8f, 4.4f), new Vector3(12f, 0f, -14f), new Vector3(5.8f, 1.4f, 3.0f));

            GameObject eyeL = new GameObject("BunnyEyeSocketL");
            eyeL.transform.SetParent(root.transform, false);
            eyeL.transform.localPosition = new Vector3(-4.1f, 13.8f, 4.6f);
            CursedAssetFactory.CreateVisualPart("BallL", eyeL.transform, PrimitiveType.Sphere, leftEyeMat,
                Vector3.zero, new Vector3(0f, -90f, 0f), new Vector3(4.8f, 4.8f, 4.4f));

            GameObject eyeR = new GameObject("BunnyEyeSocketR");
            eyeR.transform.SetParent(root.transform, false);
            eyeR.transform.localPosition = new Vector3(4.1f, 13.8f, 4.6f);
            CursedAssetFactory.CreateVisualPart("BallR", eyeR.transform, PrimitiveType.Sphere, rightEyeMat,
                Vector3.zero, new Vector3(0f, -90f, 0f), new Vector3(4.9f, 4.9f, 4.4f));

            // Slow unsettling camera-tracking eye controller
            CursedLandmarkWatcher watcher = root.AddComponent<CursedLandmarkWatcher>();
            watcher.SetEyes(eyeL.transform, eyeR.transform);

            return root;
        }

        public static GameObject SpawnChevronSign(Transform parent, Vector3 worldPos, Quaternion worldRot, float scale = 1.0f)
        {
            GameObject root = new GameObject("CursedChevronSign");
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = worldRot;
            root.transform.localScale = Vector3.one * scale;

            Material signMat = CursedAssetFactory.GetToonMaterial("ChevronSignMat", Color.white, CursedAssetFactory.GetChevronSignTexture(), 3.0f, 1.35f);
            Material postMat = CursedAssetFactory.GetToonMaterial("SignWoodPost", new Color(0.28f, 0.16f, 0.12f, 1f), null, 2.6f);

            CursedAssetFactory.CreateVisualPart("PostL", root.transform, PrimitiveType.Cube, postMat,
                new Vector3(-1.1f, 1.2f, 0f), Vector3.zero, new Vector3(0.24f, 2.4f, 0.24f));
            CursedAssetFactory.CreateVisualPart("PostR", root.transform, PrimitiveType.Cube, postMat,
                new Vector3(1.1f, 1.2f, 0f), Vector3.zero, new Vector3(0.24f, 2.4f, 0.24f));
            CursedAssetFactory.CreateVisualPart("Board", root.transform, PrimitiveType.Cube, signMat,
                new Vector3(0f, 2.35f, 0f), Vector3.zero, new Vector3(3.4f, 1.65f, 0.20f));
            return root;
        }

        public static GameObject SpawnFloatingTrackChunk(Transform parent, Vector3 worldPos, float scale = 1.0f, float phaseOffset = 0f)
        {
            GameObject root = new GameObject("FloatingCursedChunk");
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.localScale = Vector3.one * scale;

            Material topMat = CursedAssetFactory.GetWorldMaterial("FloatingChunkTop", Color.white, CursedAssetFactory.GetCheckeredRetroTrackTexture(), 1f);
            Material rockMat = CursedAssetFactory.GetToonMaterial("FloatingChunkRock", new Color(0.32f, 0.18f, 0.40f, 1f), null, 3.0f);

            CursedAssetFactory.CreateVisualPart("TopSlab", root.transform, PrimitiveType.Cube, topMat,
                new Vector3(0f, 0.4f, 0f), new Vector3(6f, 18f, -8f), new Vector3(3.2f, 0.7f, 2.8f));
            CursedAssetFactory.CreateVisualPart("UndersideSpike", root.transform, PrimitiveType.Cube, rockMat,
                new Vector3(0f, -0.8f, 0f), new Vector3(14f, 38f, 12f), new Vector3(2.1f, 2.2f, 1.9f));

            CursedFloatingBobber bobber = root.AddComponent<CursedFloatingBobber>();
            bobber.Initialize(worldPos, phaseOffset);
            return root;
        }

        public static GameObject SpawnCursedToyBlock(Transform parent, Vector3 worldPos, Quaternion worldRot, float scale = 1.0f)
        {
            GameObject root = new GameObject("CursedToyBlock");
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = worldRot;
            root.transform.localScale = Vector3.one * scale;

            Material blockMat = CursedAssetFactory.GetToonMaterial("CursedToyBlockMat", Color.white, CursedAssetFactory.GetCursedToyBlockTexture(), 3.4f, 1.38f);
            CursedAssetFactory.CreateVisualPart("BlockCube", root.transform, PrimitiveType.Cube, blockMat,
                new Vector3(0f, 1.5f, 0f), Vector3.zero, new Vector3(3.0f, 3.0f, 3.0f));
            return root;
        }

        /// <summary>
        /// Spawns a distant silhouetted haunted 1998 amusement park skyline (spinning Ferris Wheel,
        /// Roller Coaster arches, Circus Tent spires, and Palm Trees) ringing the horizon!
        /// </summary>
        public static GameObject SpawnHauntedCarnivalHorizon(Transform parent, Vector3 center, float radius = 165f)
        {
            GameObject root = new GameObject("HauntedCarnivalHorizon");
            root.transform.SetParent(parent, false);
            root.transform.position = center;

            Material silMat = CursedAssetFactory.GetUnlitGlowMaterial("HorizonSilhouettePurple", new Color(0.24f, 0.08f, 0.36f, 1f));
            Material warmLight = CursedAssetFactory.GetUnlitGlowMaterial("HorizonBulbAmber", new Color(1.00f, 0.76f, 0.24f, 1f));

            // 1. Giant Slowly-Rotating Ferris Wheel Silhouette (left-back horizon)
            SpawnSilhouetteFerrisWheel(root.transform, new Vector3(-radius * 0.62f, 16f, radius * 0.78f), 28f, silMat, warmLight);
            SpawnSilhouetteFerrisWheel(root.transform, new Vector3(radius * 0.74f, 12f, -radius * 0.60f), 22f, silMat, warmLight);

            // 2. Undulating Roller Coaster Silhouette spanning the sunset horizon
            for (int s = 0; s < 14; s++)
            {
                float frac = s / 13f;
                float ang = Mathf.Lerp(-1.15f, 1.15f, frac);
                float waveY = 8f + Mathf.Abs(Mathf.Sin(frac * Mathf.PI * 3f)) * 22f;
                Vector3 p = new Vector3(Mathf.Sin(ang) * radius, waveY, Mathf.Cos(ang) * radius);
                CursedAssetFactory.CreateVisualPart($"CoasterStrut_{s}", root.transform, PrimitiveType.Cube, silMat,
                    new Vector3(p.x, waveY * 0.5f - 10f, p.z), Vector3.zero, new Vector3(1.6f, waveY + 20f, 1.6f));
                CursedAssetFactory.CreateVisualPart($"CoasterTrack_{s}", root.transform, PrimitiveType.Cube, silMat,
                    p, new Vector3(0f, ang * Mathf.Rad2Deg, Mathf.Cos(frac * Mathf.PI * 3f) * 26f), new Vector3(radius * 0.19f, 2.2f, 2.0f));
            }

            // 3. Haunted Circus Tent Spires & Palm Tree Silhouettes around the perimeter
            for (int k = 0; k < 12; k++)
            {
                float ang = (k / 12f) * Mathf.PI * 2f + 0.24f;
                float dist = radius * (k % 2 == 0 ? 0.94f : 1.04f);
                Vector3 pos = new Vector3(Mathf.Sin(ang) * dist, -4f, Mathf.Cos(ang) * dist);
                if (k % 3 == 0)
                {
                    // Silhouetted Circus Tent Spire
                    CursedAssetFactory.CreateVisualPart($"TentBase_{k}", root.transform, PrimitiveType.Cylinder, silMat,
                        pos + Vector3.up * 8f, Vector3.zero, new Vector3(18f, 8f, 18f));
                    CursedAssetFactory.CreateVisualPart($"TentRoof_{k}", root.transform, PrimitiveType.Cube, silMat,
                        pos + Vector3.up * 19f, new Vector3(0f, 45f, 0f), new Vector3(12f, 12f, 12f));
                    CursedAssetFactory.CreateVisualPart($"TentBeacon_{k}", root.transform, PrimitiveType.Sphere, warmLight,
                        pos + Vector3.up * 26f, Vector3.zero, Vector3.one * 2.2f);
                }
                else
                {
                    // Silhouetted Retro Sunset Palm Tree
                    CursedAssetFactory.CreateVisualPart($"PalmTrunk_{k}", root.transform, PrimitiveType.Cube, silMat,
                        pos + Vector3.up * 14f, new Vector3(0f, ang * Mathf.Rad2Deg, (k % 2 == 0 ? 9f : -9f)), new Vector3(2.2f, 30f, 2.2f));
                    for (int f = 0; f < 5; f++)
                    {
                        float fa = f * 72f;
                        CursedAssetFactory.CreateVisualPart($"PalmFrond_{k}_{f}", root.transform, PrimitiveType.Cube, silMat,
                            pos + Vector3.up * 28f + Quaternion.Euler(0f, fa, 0f) * new Vector3(5.5f, -0.8f, 0f),
                            new Vector3(0f, fa, -24f), new Vector3(12f, 1.4f, 2.8f));
                    }
                }
            }

            return root;
        }

        private static void SpawnSilhouetteFerrisWheel(Transform parent, Vector3 localPos, float wheelRadius, Material silMat, Material bulbMat)
        {
            GameObject fw = new GameObject("SilhouetteFerrisWheel");
            fw.transform.SetParent(parent, false);
            fw.transform.localPosition = localPos;
            fw.transform.LookAt(parent.position + Vector3.up * localPos.y);

            // A-frame support legs
            CursedAssetFactory.CreateVisualPart("LegL", fw.transform, PrimitiveType.Cube, silMat,
                new Vector3(-wheelRadius * 0.42f, -wheelRadius * 0.65f, 0f), new Vector3(0f, 0f, -22f), new Vector3(2.4f, wheelRadius * 1.45f, 2.4f));
            CursedAssetFactory.CreateVisualPart("LegR", fw.transform, PrimitiveType.Cube, silMat,
                new Vector3(wheelRadius * 0.42f, -wheelRadius * 0.65f, 0f), new Vector3(0f, 0f, 22f), new Vector3(2.4f, wheelRadius * 1.45f, 2.4f));

            GameObject rotor = new GameObject("WheelRotor");
            rotor.transform.SetParent(fw.transform, false);
            const int spokes = 12;
            for (int i = 0; i < spokes; i++)
            {
                float a = (i / (float)spokes) * Mathf.PI * 2f;
                CursedAssetFactory.CreateVisualPart($"Spoke_{i}", rotor.transform, PrimitiveType.Cube, silMat,
                    Vector3.zero, new Vector3(0f, 0f, a * Mathf.Rad2Deg), new Vector3(wheelRadius * 2f, 1.2f, 1.2f));
                Vector3 rimPos = new Vector3(Mathf.Cos(a) * wheelRadius, Mathf.Sin(a) * wheelRadius, 0f);
                CursedAssetFactory.CreateVisualPart($"RimSeg_{i}", rotor.transform, PrimitiveType.Cube, silMat,
                    rimPos, new Vector3(0f, 0f, a * Mathf.Rad2Deg + 90f), new Vector3(wheelRadius * 0.56f, 1.6f, 1.6f));
                CursedAssetFactory.CreateVisualPart($"Gondola_{i}", rotor.transform, PrimitiveType.Cube, silMat,
                    rimPos + Vector3.down * 2.2f, Vector3.zero, new Vector3(3.4f, 3.8f, 3.2f));
                CursedAssetFactory.CreateVisualPart($"RimBulb_{i}", rotor.transform, PrimitiveType.Sphere, bulbMat,
                    rimPos * 0.92f, Vector3.zero, Vector3.one * 1.5f);
            }
            rotor.AddComponent<CursedSlowSpinner>();
        }
    }

    public sealed class CursedLandmarkWatcher : MonoBehaviour
    {
        private Transform _eyeL;
        private Transform _eyeR;

        public void SetEyes(Transform left, Transform right)
        {
            _eyeL = left;
            _eyeR = right;
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            AimEye(_eyeL, cam.transform.position);
            AimEye(_eyeR, cam.transform.position);
        }

        private void AimEye(Transform eye, Vector3 targetWorld)
        {
            if (eye == null) return;
            Vector3 dir = targetWorld - eye.position;
            if (dir.sqrMagnitude < 0.5f) return;
            Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
            Quaternion local = Quaternion.Inverse(transform.rotation) * look;
            eye.localRotation = Quaternion.RotateTowards(Quaternion.identity, local, 32f);
        }
    }

    public sealed class CursedFloatingBobber : MonoBehaviour
    {
        private Vector3 _basePos;
        private float _phase;

        public void Initialize(Vector3 basePos, float phase)
        {
            _basePos = basePos;
            _phase = phase;
        }

        private void Update()
        {
            float t = Time.unscaledTime + _phase;
            transform.position = _basePos + new Vector3(0f, Mathf.Sin(t * 1.6f) * 1.15f, 0f);
            transform.Rotate(0f, Time.unscaledDeltaTime * 9f, 0f, Space.Self);
        }
    }

    public sealed class CursedSlowSpinner : MonoBehaviour
    {
        private void Update()
        {
            transform.Rotate(0f, 0f, Time.unscaledDeltaTime * 7.5f, Space.Self);
        }
    }
}

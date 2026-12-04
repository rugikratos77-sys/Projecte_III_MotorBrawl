using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class NewItemsEditModeTests
    {
        [Test]
        public void Shockwave_ForceFallsOffMonotonicallyWithDistance()
        {
            Vector3 origin = Vector3.zero;
            float radius = 16f;

            Vector3 nearVel = ShockwaveCalculator.ComputePushVelocity(origin, new Vector3(2f, 0f, 0f), radius);
            Vector3 midVel = ShockwaveCalculator.ComputePushVelocity(origin, new Vector3(8f, 0f, 0f), radius);
            Vector3 farVel = ShockwaveCalculator.ComputePushVelocity(origin, new Vector3(14f, 0f, 0f), radius);
            Vector3 outVel = ShockwaveCalculator.ComputePushVelocity(origin, new Vector3(16.5f, 0f, 0f), radius);

            Assert.Greater(nearVel.magnitude, midVel.magnitude, "Near rival must be pushed harder than mid rival.");
            Assert.Greater(midVel.magnitude, farVel.magnitude, "Mid rival must be pushed harder than far rival.");
            Assert.Greater(farVel.magnitude, 0f, "Rival inside radius must receive non-zero push.");
            Assert.AreEqual(Vector3.zero, outVel, "Rival outside radius must not be pushed.");

            // Direction points radially away from origin
            Assert.Greater(nearVel.x, 0f);
            Assert.Greater(nearVel.y, 0f);
        }

        [Test]
        public void GravityChaos_PullsTowardCenterForTwoSeconds_ThenExplodesWithRandomLaunches()
        {
            var engine = new GravityChaosEngine();
            Vector3 center = new Vector3(0f, 2f, 0f);
            engine.Begin(center, pullDuration: 2.0f, seed: 42);

            Assert.AreEqual(GravityChaosPhase.Pulling, engine.Phase);

            // Pull velocity draws cars from every side inward toward the singularity
            Vector3 carPos = new Vector3(12f, 0f, 0f);
            Vector3 pullVel = engine.ComputePullVelocity(carPos);
            Assert.Less(pullVel.x, 0f, "Pull velocity should draw car toward singularity along -X.");
            Assert.Greater(pullVel.magnitude, 5f);

            // Step 1.5s -> still pulling
            Assert.IsFalse(engine.Step(1.5f));
            Assert.AreEqual(GravityChaosPhase.Pulling, engine.Phase);

            // Step final 0.55s -> detonates exactly on crossing 2.0s
            Assert.IsTrue(engine.Step(0.55f));
            Assert.AreEqual(GravityChaosPhase.Exploded, engine.Phase);

            // Launch velocities scatter 4 cars with strong horizontal + upward components
            Vector3[] launches = engine.ComputeRandomLaunchVelocities(4);
            Assert.AreEqual(4, launches.Length);
            for (int i = 0; i < launches.Length; i++)
            {
                float horiz = new Vector2(launches[i].x, launches[i].z).magnitude;
                Assert.GreaterOrEqual(horiz, GravityChaosEngine.DefaultMinLaunchSpeed - 0.01f);
                Assert.GreaterOrEqual(launches[i].y, GravityChaosEngine.DefaultMinUpwardLaunch - 0.01f);
            }

            // Ensure not all cars fly in the exact same direction
            Assert.Greater(Vector3.Angle(launches[0], launches[1]), 10f);
        }
    }
}

using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class SmartAiEditModeTests
    {
        [Test]
        public void SmartAi_SwervesAroundVoidHoleInCenterLane()
        {
            // Goal is straight ahead (+Z), but center probe (0 deg) detects a lethal void hole (0.0 safety),
            // while right (+22 deg) is clear road (1.0 safety).
            Vector3 desiredStraight = new Vector3(0f, 0f, 12f);
            float[] safety = { 0.8f, 0.2f, 0.0f, 1.0f, 0.9f };

            float chosen = SmartAiPlanner.ChooseBestSteerAngleDeg(
                desiredStraight,
                SmartAiPlanner.DefaultProbeAnglesDeg,
                safety);

            Assert.Greater(chosen, 15f, $"AI should swerve right around the void hole, got {chosen} deg.");
        }

        [Test]
        public void SmartAi_NeverReversesWhenLaggingBehindCamera()
        {
            // Old IA.cs had a bug where falling >15m behind Target made the car reverse!
            AiControlOutput behind = SmartAiPlanner.ComputeControl(
                chosenSteerAngleDeg: 5f,
                signedAheadOfCamera: -16f,
                isStuck: false,
                sharpTurnAhead: false);

            Assert.Greater(behind.Throttle, 0.9f, "AI must accelerate full forward when lagging behind the camera.");

            // Only ease off / brake if pushing past the forward camera limit
            AiControlOutput tooFarAhead = SmartAiPlanner.ComputeControl(
                chosenSteerAngleDeg: 0f,
                signedAheadOfCamera: 11f,
                isStuck: false,
                sharpTurnAhead: false);

            Assert.Less(tooFarAhead.Throttle, 0f, "AI should brake if pushing beyond forward camera limit.");
        }

        [Test]
        public void SmartAi_UsesItemsContextuallyAndAimsCorrectly()
        {
            // Shockwave: do NOT waste when no rival is inside close range
            AiItemDecision swEmpty = SmartAiPlanner.EvaluateItemUse(
                SmartAiPlanner.ModShockwave, true, new Vector3(0f, 0f, 12f), 12f,
                rivalsWithinShockwave: 0, rivalsWithinGravity: 1,
                clearRoadAhead: true, urgentSpeedNeeded: false, false, false);
            Assert.IsFalse(swEmpty.ShouldTrigger, "AI should not waste Shockwave when no rival is within range.");

            // Shockwave: trigger when a rival is close
            AiItemDecision swHit = SmartAiPlanner.EvaluateItemUse(
                SmartAiPlanner.ModShockwave, true, new Vector3(2f, 0f, 3f), 3.6f,
                rivalsWithinShockwave: 1, rivalsWithinGravity: 1,
                clearRoadAhead: true, urgentSpeedNeeded: false, false, false);
            Assert.IsTrue(swHit.ShouldTrigger, "AI should trigger Shockwave when a rival is close.");

            // Plunger: aim FORWARD (Up) when rival is in front (fixing old inverted aim bug!)
            AiItemDecision plungerFront = SmartAiPlanner.EvaluateItemUse(
                SmartAiPlanner.ModPlunger, true, new Vector3(0.5f, 0f, 9f), 9f,
                rivalsWithinShockwave: 0, rivalsWithinGravity: 1,
                clearRoadAhead: true, urgentSpeedNeeded: false, false, false);
            Assert.IsTrue(plungerFront.ShouldTrigger);
            Assert.IsTrue(plungerFront.Up, "Plunger should aim forward (Up) at a rival ahead.");
            Assert.IsFalse(plungerFront.Down);

            // Oil: drop only when a rival is trailing behind
            AiItemDecision oilAhead = SmartAiPlanner.EvaluateItemUse(
                SmartAiPlanner.ModOil, true, new Vector3(0f, 0f, 6f), 6f,
                rivalsWithinShockwave: 1, rivalsWithinGravity: 1,
                clearRoadAhead: true, urgentSpeedNeeded: false, false, false);
            Assert.IsFalse(oilAhead.ShouldTrigger, "AI should not drop Oil when rival is ahead.");

            AiItemDecision oilBehind = SmartAiPlanner.EvaluateItemUse(
                SmartAiPlanner.ModOil, true, new Vector3(0.5f, 0f, -5f), 5f,
                rivalsWithinShockwave: 1, rivalsWithinGravity: 1,
                clearRoadAhead: true, urgentSpeedNeeded: false, false, false);
            Assert.IsTrue(oilBehind.ShouldTrigger, "AI should drop Oil when rival is trailing closely behind.");

            // Boost: do NOT boost into a void hole!
            AiItemDecision boostHole = SmartAiPlanner.EvaluateItemUse(
                SmartAiPlanner.ModBoost, false, Vector3.zero, 99f,
                rivalsWithinShockwave: 0, rivalsWithinGravity: 0,
                clearRoadAhead: false, urgentSpeedNeeded: true, false, false);
            Assert.IsFalse(boostHole.ShouldTrigger, "AI must not Boost when road ahead is unsafe.");

            AiItemDecision boostSafe = SmartAiPlanner.EvaluateItemUse(
                SmartAiPlanner.ModBoost, false, Vector3.zero, 99f,
                rivalsWithinShockwave: 0, rivalsWithinGravity: 0,
                clearRoadAhead: true, urgentSpeedNeeded: true, false, false);
            Assert.IsTrue(boostSafe.ShouldTrigger && boostSafe.Up, "AI should Boost forward on clear road when catching up.");
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MotorBrawl.Tests.PlayMode
{
    public class NavigationAndPostMatchLobbyPlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static Type GetGameType(string fullOrSimpleName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullOrSimpleName);
                if (t != null) return t;
            }
            return null;
        }

        private static Component FindComponentByTypeName(string typeName)
        {
            Type t = GetGameType(typeName);
            Assert.IsNotNull(t, $"Could not find type '{typeName}'.");
            return UnityEngine.Object.FindObjectOfType(t, true) as Component;
        }

        [UnityTest]
        public IEnumerator PostMatch_ReturnToLobby_AllowsChoosingHatsByControllerAndMouse()
        {
            var unexpectedErrors = new List<string>();
            Application.LogCallback logHandler = (condition, stackTrace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                    return;
                if (condition.Contains("ParsecStreamFull") || condition.Contains("DllNotFoundException: parsec"))
                    return;
                unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            };

            HatId savedHat0 = CosmeticProgressStore.Shared.GetEquippedHat(0);
            Gamepad virtualGamepad = null;
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += logHandler;
            try
            {
                GameModeConfig.ResetToDefaults();
                CosmeticProgressStore.Shared.SetEquippedHat(0, HatId.None);
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);

                // 1. Enter Lobby -> start match in Arena -> finish round -> click Next Game (ResetGame) to return to Lobby!
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                Component pmFirst = FindComponentByTypeName("PlayersManager");
                pmFirst.GetType().GetField("numOfPlayers", AllFlags).SetValue(pmFirst, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                // Simulate round finishing (RoundManager slows timeScale toward 0) then trigger FinishRoundMenu.ResetGame()!
                Component rm = FindComponentByTypeName("RoundManager");
                rm.GetType().GetMethod("FinishRoundWithWinner", AllFlags).Invoke(rm, new object[] { 0, "PLAYER 1 WINS!" });
                yield return null;

                Component finishMenu = FindComponentByTypeName("FinishRoundMenu");
                Assert.IsNotNull(finishMenu, "FinishRoundMenu should exist in arena.");
                finishMenu.GetType().GetMethod("ResetGame", AllFlags).Invoke(finishMenu, null);

                // Wait for fade-out + reload of Current Building Scene
                float waitTimeout = 4.0f;
                while (waitTimeout > 0f && !SceneManager.GetActiveScene().name.Contains("Building Scene"))
                {
                    waitTimeout -= Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(SceneManager.GetActiveScene().name.Contains("Building Scene"),
                    "FinishRoundMenu.ResetGame() must return to Current Building Scene.");

                yield return null;
                yield return null;

                // 2. Verify HatPickerLobbyUI is bound to the FRESH active PlayersManager and 3D cars!
                Component hatUi = FindComponentByTypeName("MotorBrawl.Cosmetics.HatPickerLobbyUI");
                Assert.IsNotNull(hatUi, "HatPickerLobbyUI must spawn when returning to Lobby after a match.");

                // Add a virtual Gamepad, bind Player 1 to it, enable ChangeColor (as when joined), and test controller Up/Down + Left/Right!
                virtualGamepad = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("PostMatchTestPad");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(virtualGamepad, new UnityEngine.InputSystem.LowLevel.GamepadState { buttons = 0 });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;

                Component pmNew = FindComponentByTypeName("PlayersManager");
                Assert.IsNotNull(pmNew);
                Assert.IsTrue(pmNew.gameObject.activeInHierarchy, "Returned lobby must have an active fresh PlayersManager.");

                Transform p0 = (Transform)pmNew.GetType().GetMethod("GetPlayer", AllFlags).Invoke(pmNew, new object[] { 0 });
                Assert.IsNotNull(p0);

                // Trigger join by pressing Start on the virtual gamepad
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(virtualGamepad,
                    new UnityEngine.InputSystem.LowLevel.GamepadState { buttons = 1u << (int)UnityEngine.InputSystem.LowLevel.GamepadButton.Start });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(virtualGamepad, new UnityEngine.InputSystem.LowLevel.GamepadState { buttons = 0 });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;

                // Press D-pad Down -> focus Hat row
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(virtualGamepad,
                    new UnityEngine.InputSystem.LowLevel.GamepadState { buttons = 1u << (int)UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(virtualGamepad, new UnityEngine.InputSystem.LowLevel.GamepadState { buttons = 0 });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;

                bool hatFocused = (bool)hatUi.GetType().GetMethod("IsHatRowFocused", AllFlags).Invoke(null, new object[] { 0 });
                Assert.IsTrue(hatFocused, "Pressing Down on controller after returning to lobby must focus the Hat row.");

                // Press D-pad Right -> cycle hat from None to TrafficCone on the FRESH car!
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(virtualGamepad,
                    new UnityEngine.InputSystem.LowLevel.GamepadState { buttons = 1u << (int)UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(virtualGamepad, new UnityEngine.InputSystem.LowLevel.GamepadState { buttons = 0 });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;

                HatId afterGamepad = CosmeticProgressStore.Shared.GetEquippedHat(0);
                Assert.AreNotEqual(HatId.None, afterGamepad, "Controller Right on Hat row must swap Player 1's hat after returning from a match.");

                Type hatAttachType = GetGameType("MotorBrawl.Cosmetics.CarHatAttachment");
                Component p0Hat = p0.GetComponent(hatAttachType);
                Assert.IsNotNull(p0Hat, "Fresh Lobby P1 car must have CarHatAttachment.");
                Assert.AreEqual(afterGamepad, (HatId)hatAttachType.GetProperty("CurrentHat", AllFlags).GetValue(p0Hat),
                    "Fresh Lobby P1 3D car must visually equip the selected hat.");

                // Also verify clicking the mouse NextHatBtn works cleanly after returning from a match!
                GameObject p1Bar = GameObject.Find("HatPicker_P1");
                Assert.IsNotNull(p1Bar);
                Button nextBtn = p1Bar.transform.Find("NextHatBtn").GetComponent<Button>();
                nextBtn.onClick.Invoke();
                yield return null;
                HatId afterClick = CosmeticProgressStore.Shared.GetEquippedHat(0);
                Assert.AreNotEqual(afterGamepad, afterClick, "Mouse NextHatBtn must cycle Player 1's hat after returning from a match.");
                Assert.AreEqual(afterClick, (HatId)hatAttachType.GetProperty("CurrentHat", AllFlags).GetValue(p0Hat));

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors during post-match Lobby hat flow:\n" + string.Join("\n", unexpectedErrors));
            }
            finally
            {
                if (virtualGamepad != null)
                    UnityEngine.InputSystem.InputSystem.RemoveDevice(virtualGamepad);
                Time.timeScale = 1f;
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
                CosmeticProgressStore.Shared.SetEquippedHat(0, savedHat0);
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                GameModeConfig.ResetToDefaults();
            }
        }

        [UnityTest]
        public IEnumerator LobbyBackButton_ReturnsToMenu_AndAllMainMenuSubmenusNavigateCleanly()
        {
            var unexpectedErrors = new List<string>();
            Application.LogCallback logHandler = (condition, stackTrace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                    return;
                if (condition.Contains("ParsecStreamFull") || condition.Contains("DllNotFoundException: parsec"))
                    return;
                unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            };

            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += logHandler;
            try
            {
                // 1. Load Lobby and click the Return-to-Menu Back Button once (single click, no 2-second hold!)
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                GameObject backBtnObj = GameObject.Find("Back Button");
                Assert.IsNotNull(backBtnObj, "Lobby must contain Back Button.");
                Button backBtn = backBtnObj.GetComponent<Button>();
                Assert.IsNotNull(backBtn);
                backBtn.onClick.Invoke();

                float waitTimeout = 4.0f;
                while (waitTimeout > 0f && SceneManager.GetActiveScene().name != "Menu")
                {
                    waitTimeout -= Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreEqual("Menu", SceneManager.GetActiveScene().name,
                    "Clicking the Lobby Back Button must transition back to Menu scene.");
                yield return null;
                yield return null;

                // 2. Verify Main Menu is immediately interactive (cutscene skipped on return) and Settings/Credits/GameMode all open & close cleanly!
                Component menuFn = FindComponentByTypeName("MenuFunctions");
                Component menuInputs = FindComponentByTypeName("MainMenuManageInputs");
                Assert.IsNotNull(menuFn);
                Assert.IsNotNull(menuInputs);
                Type fnType = menuFn.GetType();
                Type inType = menuInputs.GetType();

                Assert.IsTrue((bool)fnType.GetProperty("IsReadyForInput", AllFlags).GetValue(menuFn),
                    "Main Menu must be ready for input immediately after returning from Lobby.");

                // Settings open & close (must NOT throw first-open NRE in SettingsMenuScript.Init!)
                fnType.GetMethod("OpenSettings", AllFlags).Invoke(menuFn, null);
                yield return null;
                Assert.AreEqual("SETTINGS", inType.GetField("menuState", AllFlags).GetValue(menuInputs).ToString());
                fnType.GetMethod("CloseSettings", AllFlags).Invoke(menuFn, null);
                yield return null;
                Assert.AreEqual("MAIN", inType.GetField("menuState", AllFlags).GetValue(menuInputs).ToString());

                // Credits open & close (must sync menuState to CREDITS and back to MAIN!)
                fnType.GetMethod("ActiveCredits", AllFlags).Invoke(menuFn, new object[] { true });
                yield return null;
                Assert.AreEqual("CREDITS", inType.GetField("menuState", AllFlags).GetValue(menuInputs).ToString());
                fnType.GetMethod("ActiveCredits", AllFlags).Invoke(menuFn, new object[] { false });
                yield return null;
                Assert.AreEqual("MAIN", inType.GetField("menuState", AllFlags).GetValue(menuInputs).ToString());

                // Play -> Game Mode Menu -> Back
                fnType.GetMethod("Play", AllFlags).Invoke(menuFn, null);
                yield return null;
                Assert.AreEqual("GAMEMODE", inType.GetField("menuState", AllFlags).GetValue(menuInputs).ToString());
                Component modeUi = FindComponentByTypeName("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Assert.IsTrue((bool)modeUi.GetType().GetProperty("IsModeMenuOpen", AllFlags).GetValue(modeUi));
                modeUi.GetType().GetMethod("CloseModeMenu", AllFlags).Invoke(modeUi, null);
                yield return null;
                Assert.AreEqual("MAIN", inType.GetField("menuState", AllFlags).GetValue(menuInputs).ToString());

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors during Lobby->Menu & Menu submenu navigation:\n" + string.Join("\n", unexpectedErrors));
            }
            finally
            {
                Time.timeScale = 1f;
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}

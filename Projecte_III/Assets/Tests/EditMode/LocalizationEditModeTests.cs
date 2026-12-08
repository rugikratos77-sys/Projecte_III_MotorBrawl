using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class LocalizationEditModeTests
    {
        [TearDown]
        public void TearDown()
        {
            LocalizationManager.ResetToEnglishForTests();
        }

        [Test]
        public void F054_Localization_LoadsSeparateJsonFiles_DefaultsToCatalanOnCatalanOS_AndTranslatesPhrases()
        {
            // 1. Verify separate JSON files exist in Resources/Localization/ and load cleanly
            TextAsset enJson = Resources.Load<TextAsset>("Localization/en");
            TextAsset caJson = Resources.Load<TextAsset>("Localization/ca");
            Assert.IsNotNull(enJson, "Resources/Localization/en.json must exist as a separate JSON file.");
            Assert.IsNotNull(caJson, "Resources/Localization/ca.json must exist as a separate JSON file.");

            LocalizationManager.ResetToEnglishForTests();
            Assert.IsTrue(LocalizationManager.HasLoadedTable(GameLanguage.English));
            Assert.IsTrue(LocalizationManager.HasLoadedTable(GameLanguage.Catalan));
            Assert.Greater(LocalizationManager.GetEntryCount(GameLanguage.English), 50);
            Assert.Greater(LocalizationManager.GetEntryCount(GameLanguage.Catalan), 50);

            // 2. Auto OS detection: Catalan OS defaults to Catalan when no saved preference exists!
            Assert.AreEqual(GameLanguage.Catalan, LocalizationManager.ResolveInitialLanguage(SystemLanguage.Catalan, ""),
                "SystemLanguage.Catalan must default to Catalan on first launch.");
            Assert.AreEqual(GameLanguage.English, LocalizationManager.ResolveInitialLanguage(SystemLanguage.English, ""),
                "Non-Catalan OS must default to English on first launch.");
            Assert.AreEqual(GameLanguage.English, LocalizationManager.ResolveInitialLanguage(SystemLanguage.Catalan, "en"),
                "Explicit saved English preference must override OS language.");
            Assert.AreEqual(GameLanguage.Catalan, LocalizationManager.ResolveInitialLanguage(SystemLanguage.English, "ca"),
                "Explicit saved Catalan preference must override OS language.");

            // 3. Verify Catalan translations (static keys + dynamic templates)
            LocalizationManager.InitializeFromSystemLanguage(SystemLanguage.Catalan, "");
            Assert.AreEqual(GameLanguage.Catalan, LocalizationManager.CurrentLanguage);
            Assert.AreEqual("IDIOMA: CATALÀ", LocalizationManager.Get("ui.language_label"));
            Assert.AreEqual("JUGA", LocalizationManager.TranslateText("PLAY"));
            Assert.AreEqual("CONFIGURACIÓ", LocalizationManager.TranslateText("SETTINGS"));
            Assert.AreEqual("MODE CURSA", LocalizationManager.TranslateText("RACE MODE"));
            Assert.AreEqual("RELLISCA!", LocalizationManager.TranslateText("SLIP!"));
            Assert.AreEqual("VOLTA 2 / 3", LocalizationManager.TranslateText("LAP 2 / 3"));
            Assert.AreEqual("JUGADOR 1 GUANYA LA CURSA!", LocalizationManager.TranslateText("PLAYER 1 WINS THE RACE!"));
            Assert.AreEqual("JUGADOR 2 GUANYA PER KO!", LocalizationManager.TranslateText("PLAYER 2 WINS BY KO!"));
            Assert.AreEqual("BOTS IA: 3", LocalizationManager.TranslateText("AI BOTS: 3"));
            Assert.AreEqual("JUGA MODE CURSA (CIRCUIT) >", LocalizationManager.TranslateText("PLAY RACE MODE (CIRCUIT) >"));

            // 4. Toggle back to English -> lossless English restoration
            Assert.AreEqual(GameLanguage.English, LocalizationManager.ToggleLanguage(savePreference: false));
            Assert.AreEqual("LANGUAGE: ENGLISH", LocalizationManager.Get("ui.language_label"));
            Assert.AreEqual("RACE MODE", LocalizationManager.TranslateText("RACE MODE"));
            Assert.AreEqual("LAP 2 / 3", LocalizationManager.TranslateText("LAP 2 / 3"));
        }
    }
}

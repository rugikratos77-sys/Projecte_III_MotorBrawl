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
            Assert.Greater(LocalizationManager.GetEntryCount(GameLanguage.English), 100);
            Assert.Greater(LocalizationManager.GetEntryCount(GameLanguage.Catalan), 100);

            // 2. Auto OS detection: Catalan OS defaults to Catalan when no saved preference exists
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
            Assert.AreEqual("CATALÀ", LocalizationManager.Get("ui.language_value"));
            Assert.AreEqual("JUGA", LocalizationManager.TranslateText("PLAY"));
            Assert.AreEqual("CONFIGURACIÓ", LocalizationManager.TranslateText("SETTINGS"));
            Assert.AreEqual("PANTALLA", LocalizationManager.TranslateText("SCREEN MODE"));
            Assert.AreEqual("PANTALLA COMPLETA", LocalizationManager.TranslateText("FULLSCREEN"));
            Assert.AreEqual("FINESTRA", LocalizationManager.TranslateText("WINDOWED"));
            Assert.AreEqual("RESOLUCIÓ", LocalizationManager.TranslateText("RESOLUTION"));
            Assert.AreEqual("IDIOMA", LocalizationManager.TranslateText("LANGUAGE"));
            Assert.AreEqual("MODE CURSA", LocalizationManager.TranslateText("RACE MODE"));
            Assert.AreEqual("RELLISCA!", LocalizationManager.TranslateText("SLIP!"));
            Assert.AreEqual("VOLTA 2 / 3", LocalizationManager.TranslateText("LAP 2 / 3"));
            Assert.AreEqual("1R P1 V2", LocalizationManager.TranslateText("1ST P1 L2"));
            Assert.AreEqual("JUGADOR 1 GUANYA LA CURSA!", LocalizationManager.TranslateText("PLAYER 1 WINS THE RACE!"));
            Assert.AreEqual("JUGADOR 2 GUANYA PER KO!", LocalizationManager.TranslateText("PLAYER 2 WINS BY KO!"));
            Assert.AreEqual("BOTS IA: 3", LocalizationManager.TranslateText("AI BOTS: 3"));
            Assert.AreEqual("IA: NO", LocalizationManager.TranslateText("AI: OFF"));
            Assert.AreEqual("BARRET (A/B)", LocalizationManager.TranslateText("HAT (UP/DN)"));
            Assert.AreEqual("JUGA MODE CURSA (CIRCUIT) >", LocalizationManager.TranslateText("PLAY RACE MODE (CIRCUIT) >"));
            Assert.AreEqual("<   FEBRE DE LA CORONA   >", LocalizationManager.TranslateText("<   CROWN RUSH   >"));
            Assert.AreEqual("LLIGA BRONZE  |  1000 RP", LocalizationManager.TranslateText("BRONZE LEAGUE  |  1000 RP"));
            Assert.AreEqual("JUGADOR 1 (TU)", LocalizationManager.TranslateText("PLAYER 1 (YOU)"));
            Assert.AreEqual("COLOR: BLAU FOSC", LocalizationManager.TranslateText("COLOR: DARK BLUE"));
            Assert.AreEqual("BARRET: CON DE TRÀNSIT", LocalizationManager.TranslateText("HAT: TRAFFIC CONE"));
            Assert.AreEqual("ESCOMBRA PERILLOSA!", LocalizationManager.TranslateText("SWEEPER HAZARD!"));
            Assert.AreEqual("PLUJA DE BOMBES!", LocalizationManager.TranslateText("BOMB BARRAGE!"));
            Assert.AreEqual("AFLUIXA EL GAS!", LocalizationManager.TranslateText("EASE OFF GAS!"));
            Assert.AreEqual("Tria el mode i el mapa!", LocalizationManager.TranslateText("Pick your mode and arena!"));
            Assert.AreEqual("- Agafa i aguanta la Corona d'Or!", LocalizationManager.TranslateText("- Grab and hold the Golden Crown!"));
            Assert.AreEqual("BRAWL ARCADE PUR!", LocalizationManager.TranslateText("PURE ARCADE BRAWL!"));
            Assert.AreEqual("BARREJA LOCAL I ONLINE!", LocalizationManager.TranslateText("LOCAL & ONLINE SHUFFLE!"));

            // 4. Toggle back to English -> lossless English restoration
            Assert.AreEqual(GameLanguage.English, LocalizationManager.ToggleLanguage(savePreference: false));
            Assert.AreEqual("LANGUAGE: ENGLISH", LocalizationManager.Get("ui.language_label"));
            Assert.AreEqual("ENGLISH", LocalizationManager.Get("ui.language_value"));
            Assert.AreEqual("RACE MODE", LocalizationManager.TranslateText("RACE MODE"));
            Assert.AreEqual("LAP 2 / 3", LocalizationManager.TranslateText("LAP 2 / 3"));
        }

        [Test]
        public void F056_Localization_StrictKeyParity_AndIdempotencyPreventInfiniteLoops()
        {
            LocalizationManager.ResetToEnglishForTests();

            // 1. Strict key parity between en.json and ca.json
            var enKeys = LocalizationManager.GetAllKeys(GameLanguage.English);
            var caKeys = LocalizationManager.GetAllKeys(GameLanguage.Catalan);
            Assert.AreEqual(enKeys.Count, caKeys.Count, "en.json and ca.json must have identical key counts.");

            LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);

            // 2. Every single static entry must be strictly idempotent in Catalan: Translate(Translate(k)) == Translate(k)
            foreach (string key in enKeys)
            {
                string first = LocalizationManager.TranslateText(key);
                string second = LocalizationManager.TranslateText(first);
                Assert.AreEqual(first, second,
                    $"Idempotency failed for key '{key}': first='{first}', second='{second}'.");
            }

            // 3. Every dynamic template must also be strictly idempotent (zero oscillation!)
            string[] dynamicSamples =
            {
                "PLAYER 1 WINS THE RACE!",
                "PLAYER 3 WINS BY KO!",
                "Player 2 Wins!",
                "LAP 2 / 3",
                "P1: LAP 2 / 3!",
                "P4: FINAL LAP!!",
                "1ST P1 L1",
                "2ND P2 L2",
                "3RD P3 L3",
                "4TH P4 L1",
                "AI BOTS: 3",
                "AI: 2",
                "TARGET SCORE: 150 PTS",
                "GOAL: 200 PTS",
                "PLAY CROWN RUSH (DERBY) >",
                "<   DEATHMATCH   >",
                "MODE: RACE MODE",
                "PLAYER 1 (YOU)",
                "PLAYER 4",
                "HAT: TRAFFIC CONE",
                "COLOR: DARK BLUE",
                "CAR: RED",
                "HOSTING ROOM (2/4)",
                "ONLINE ROOM (3/4)",
                "ROOM: TEST (2/4) | RACE MODE | CIRCUIT | AI BOTS: 2",
                "LAN IP: 192.168.1.5",
                "Play 1 match (0/1)",
                "<color=#FFD02E>MATCHES:</color> 5    <color=#FFD02E>WINS:</color> 2    <color=#FFD02E>KOs:</color> 9    <color=#28C96A>HATS:</color> 4/7",
                "BRONZE LEAGUE  |  1000 RP",
                "GOLD  1600 RP  |  3x STREAK",
                "NEXT LEAGUE: 1200 RP",
                "CROWN RUSH  |  FIRST TO 150 PTS",
                "FINAL 30s SPRINT!  |  2X POINTS  |  TARGET 150",
                "HOLDS THE CROWN (+4/s)  -  RAM TO STEAL!",
                "P2  +8 PTS  -  CROWN STEAL! (2X!)",
                "1ST   P1   |   150 PTS   |   3 STEALS   |   2 KOs"
            };

            for (int i = 0; i < dynamicSamples.Length; i++)
            {
                string src = dynamicSamples[i];
                string first = LocalizationManager.TranslateText(src);
                string second = LocalizationManager.TranslateText(first);
                Assert.AreNotEqual(src, first, $"Dynamic sample '{src}' was not translated to Catalan.");
                Assert.AreEqual(first, second,
                    $"Dynamic template not idempotent for '{src}': first='{first}', second='{second}'.");
            }
        }
    }
}

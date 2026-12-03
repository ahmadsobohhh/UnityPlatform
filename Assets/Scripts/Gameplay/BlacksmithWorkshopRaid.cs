using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay
{
    public sealed partial class BlacksmithRoomBootstrap
    {
        private static readonly Color Soot = new Color(.105f, .075f, .055f, .98f);
        private static readonly Color Leather = new Color(.27f, .16f, .095f);
        private static readonly Color Brass = new Color(.76f, .53f, .26f);
        private static readonly Vector3 YardStart = new Vector3(0, .06f, -9);
        [SerializeField] private TMP_FontAsset raidHeadingFont;
        [SerializeField] private GameObject authoredRaidSword;
        private readonly WorkshopBladeTrial bladeTrial = new WorkshopBladeTrial();
        private bool raidPractice, bladeForged, inRaid;
        private bool arrivingAtForge;
        private static bool launchRaidPractice;
        private GameObject raidDoor, raidQuestion, raidResult, raidGate;
        private Vector3 shutterRest;
        private float shutterProgress;
        private Collider shutterCollider;
        private bool shutterLatched;
        private TMP_Text raidTitle, raidScore, raidQuestionText, raidHint, raidResultText, raidResultTitle;
        private Button raidRetry, raidReturn;
        private int raidStation;
        private WorkshopRaidCombat raidCombat;
        private WorkshopRaidEffects raidEffects;
        private Transform raidHammer;
        private float hammerTime;
        private int hammerBeat;
        private Image raidDamageVeil;
        private float raidDamageFlash;
        private GameObject raidDeparture;
        private CanvasGroup raidDepartureFade;
        private RectTransform raidDepartureTitle, raidDepartureRule;
        private TMP_Text raidPauseStatus, raidResultStatus;
        private string raidRewardRunId, raidRewardOwner;
        private bool raidRewardsSaved;
        private ImagineQuest.Student.StudentStatusService raidStudentStatus;

        public static void LaunchRaidPractice()
        {
            if (!Application.CanStreamedLevelBeLoaded("BlacksmithRoom")) return;
            launchRaidPractice = true;
            SceneTransition.LoadScene("BlacksmithRoom");
        }

#if UNITY_EDITOR
        public void PreviewCryptInEditor()
        {
            if (!raidPractice) return;
            StopAllCoroutines();
            var arrival = transform.Find("CINDER QUAY arrival");
            if (arrival != null) Destroy(arrival.gameObject);
            arrivingAtForge = false;
            view.localPosition = new Vector3(0f, 1.65f, 0f);
            bladeForged = true;
            raidDoor.SetActive(false);
            raidHammer.gameObject.SetActive(false);
            raidCombat.Equip(bladeTrial.Damage);
            ShowModal(null);
            PlaceRaidPlayer(YardStart, 180f);
            StartRaid();
        }
#endif

        private void BuildRaidInterface()
        {
            if (EventSystem.current == null)
                new GameObject("Workshop Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var canvas = new GameObject("Cinder Quay UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            hud = canvas.transform;
            raidStudentStatus = ImagineQuest.Student.StudentStatusService.GetOrCreate();

            raidDamageVeil = Panel("Damage flash", hud, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero, Color.clear).GetComponent<Image>();
            raidDamageVeil.rectTransform.anchorMin = Vector2.zero;
            raidDamageVeil.rectTransform.anchorMax = Vector2.one;
            // Objective pill, vitals, potions, minimap, toasts and the interaction prompt (see BuildHudOverlay).
            // The full controls list lives in Bram's tour card and the pause card, not on screen during play.
            BuildHudOverlay();

            forgeIntroduction = BuildBramGuide("The Forger’s Secret awaits!",
                "Before you can forge, you must learn the Forger’s Secret: the ORDER OF OPERATIONS. " +
                "A hidden teaching portal is somewhere in this forge. Look for a tiny sparkle of light, walk up to it " +
                "and step inside! Earn its key to wake my three stations.",
                "Find the portal!");
            sealIntroduction = BuildBramGuide("Let’s crack the code!",
                "These runes are fast asleep! A hidden portal is somewhere in this gallery: find its sparkle, step through, " +
                "and solve the challenge inside to wake them. Then read the clue and press the runes in the right order!",
                "Let’s explore!");
            combatIntroduction = BuildBramGuide("Time to test your blade!",
                "You forged it—now give it a swing! Defeat the skeleton crew, guard against their attacks, " +
                "and explore the hall for treasure.", "I’m ready!");
            vaultIntroduction = BuildBramGuide("You’ve rattled the skeleton crew!",
                "Great sword work! The vault is sealed tight. A TEACHING PORTAL has woken up beside the vault door: " +
                "step in to learn the next secret. After that, a practice portal appears, and its key wakes the vault runes!",
                "To the portal!");
            secondCombatIntroduction = BuildBramGuide("The next crew is waiting!",
                "You cracked the vault puzzle! More rattling rivals are ahead. Keep moving, " +
                "guard against their attacks, and put your sword to work. The treasure is getting closer!",
                "Onward, adventurer!");
            battleVictoryIntroduction = BuildBramGuide("You’ve beaten the skeleton crew!",
                "Brilliant work, adventurer! Your sharp thinking and sword skills have carried you through. " +
                "Follow the passage ahead to find the Tidekeeper’s treasure.",
                "To the treasure!");
            relicIntroduction = BuildBramGuide("The Tidekeeper awaits!",
                "You’ve reached the final treasure room! Walk up to the golden chest, " +
                "look at it, and press E to claim the Tidekeeper. You’ve earned this moment!",
                "Let’s claim it!");

            raidQuestion = RaidCard("Smith's notes", new Vector2(650, 408), out var card);
            raidQuestionText = Label(card, "", 32, 30, 586, 77, 27, Cream);
            FitQuestionText(raidQuestionText, 18f);
            for (int i = 0; i < 3; i++)
            {
                int choice = i;
                answerButtons.Add(RaidButton(card, "", 32, 115 + i * 56, 586, () => SubmitBladeAnswer(choice)));
                FitQuestionText(answerButtons[i].GetComponentInChildren<TMP_Text>(), 16f);
            }
            raidHint = Label(card, "", 32, 290, 586, 47, 19, Gold);
            FitQuestionText(raidHint, 14f);
            RaidButton(card, "Close", 32, 348, 175, () => ShowModal(null));

            hudControlsGuide = BuildHudControlsGuide();

            BuildHudPauseCard();

            raidResult = RaidCard("Raid outcome", new Vector2(530, 284), out var result);
            raidResultTitle = Label(result, "", 32, 29, 466, 55, 34, Cream);
            if (raidHeadingFont != null) raidResultTitle.font = raidHeadingFont;
            raidResultText = Label(result, "", 32, 88, 466, 52, 20, Gold);
            raidResultText.enableAutoSizing = true;
            raidResultText.fontSizeMax = 20;
            raidResultText.fontSizeMin = 13;
            raidRetry = RaidButton(result, "Fight again", 32, 146, 466, RetryRaid);
            raidReturn = RaidButton(result, "Back to the ship", 32, 208, 466, PortalQuestResultButton);
            raidResultStatus = Label(result, "", 32, 257, 466, 22, 16, Gold);
            BuildRaidDeparture();
            BuildPortalQuestInterface();

            raidEffects = new WorkshopRaidEffects(transform, effectsAudio, generatedAudio, materials);
            raidCombat = new WorkshopRaidCombat(player.transform, view, Surface, Glow, meshes, raidEffects, authoredRaidSword, CryptWaveReady);
            raidCombat.PlayerHit += HudOnPlayerHit;
            hudMinimap = WorkshopRaidHudMinimap.Create(transform, player.transform, view.GetComponentInChildren<Camera>(), 256);
            hudMinimapImage.texture = hudMinimap.Texture;
            ApplyHudMapSize();
            raidHammer = new GameObject("Forging hammer").transform;
            raidHammer.SetParent(transform, false);
            Decor("Hammer shaft", PrimitiveType.Cylinder, new Vector3(0, .18f, 0),
                new Vector3(.07f, .25f, .07f), timber).SetParent(raidHammer, false);
            Decor("Hammer face", PrimitiveType.Cube, new Vector3(0, .45f, 0),
                new Vector3(.22f, .16f, .26f), Surface(new Color(.29f, .31f, .31f), .44f)).SetParent(raidHammer, false);
            raidHammer.gameObject.SetActive(false);
            for (int i = 0; i < 3; i++) stationLabels[i].text = StationNames[i];
            UpdateRaidHud();
            ShowModal(null);
            StartCoroutine(ArriveAtForge());
        }

        private readonly System.Collections.Generic.Dictionary<GameObject, string> bramGuideCopy =
            new System.Collections.Generic.Dictionary<GameObject, string>();
        private GameObject repeatHintPanel;
        private TMP_Text repeatHintText;
        private string lastBramClue;
        private int lastBramClueContext = -1;

        // Include the vault key: obtaining it changes the task without changing the route step.
        private int BramHintContext => HudRouteStage() * 2 + (portalQuestMagicKey ? 1 : 0);

        private string CurrentBramHint()
        {
            if (lastBramClueContext == BramHintContext && !string.IsNullOrEmpty(lastBramClue))
                return lastBramClue;

            GameObject guide = null;
            switch (HudRouteStage())
            {
                case 0: guide = forgeIntroduction; break;
                case 1: guide = bladeTrial.Complete ? null : portalQuestForgeAwake; break;
                case 2: guide = bladeForged && !inRaid ? null : sealIntroduction; break;
                case 4: guide = combatIntroduction; break;
                case 5: guide = vaultIntroduction; break;
                case 6: guide = portalQuestMagicKey ? null : vaultIntroduction; break;
                case 7: guide = secondCombatIntroduction; break;
                case 8: guide = relicIntroduction; break;
            }
            // Completed prerequisites must not replay instructions to earn a key again.
            return guide != null && bramGuideCopy.TryGetValue(guide, out var copy)
                ? copy : HudObjectiveText();
        }

        private void RepeatBramHint()
        {
            if (modal != null || returning || arrivingAtForge || portalQuestBusy || portalQuestHomeward ||
                GameSettingsOverlay.BlocksInput || !Application.isFocused) return;
            if (repeatHintPanel == null)
            {
                repeatHintPanel = RaidCard("Repeat hint", new Vector2(760, 360), out var card);
                AddBramPortrait(card);
                Label(card, "BRAM • CURRENT HINT", 192, 32, 536, 34, 23, Gold);
                repeatHintText = Label(card, "", 192, 86, 536, 170, 23, Cream);
                repeatHintText.textWrappingMode = TextWrappingModes.Normal;
                repeatHintText.enableAutoSizing = true;
                repeatHintText.fontSizeMax = 23;
                repeatHintText.fontSizeMin = 15;
                RaidButton(card, "Continue", 192, 286, 536, () => ShowModal(null));
            }
            repeatHintText.text = CurrentBramHint();
            ShowModal(repeatHintPanel);
        }

        private GameObject BuildBramGuide(string heading, string copy, string buttonText)
        {
            var overlay = RaidCard("Bram guide", new Vector2(760, 330), out var introduction);
            bramGuideCopy[overlay] = copy;
            AddBramPortrait(introduction);
            Label(introduction, "BRAM • YOUR BLACKSMITH GUIDE", 192, 32, 536, 28, 17, Gold);
            Label(introduction, heading, 192, 72, 536, 44, 30, Cream);
            var explanation = Label(introduction, copy, 192, 128, 536, 114, 23, Cream);
            explanation.textWrappingMode = TextWrappingModes.Normal;
            explanation.enableAutoSizing = true;
            explanation.fontSizeMax = 23;
            explanation.fontSizeMin = 15;
            RaidButton(introduction, buttonText, 192, 260, 536, () => ShowModal(null));

            return overlay;
        }

        private void AddBramPortrait(Transform card)
        {
            var portrait = new GameObject("Bram guide portrait", typeof(RectTransform), typeof(RawImage), typeof(Outline));
            portrait.transform.SetParent(card, false);
            var portraitRect = portrait.GetComponent<RectTransform>();
            portraitRect.anchorMin = portraitRect.anchorMax = Vector2.up;
            portraitRect.pivot = Vector2.up;
            portraitRect.anchoredPosition = new Vector2(32, -40);
            portraitRect.sizeDelta = new Vector2(128, 128);
            var portraitImage = portrait.GetComponent<RawImage>();
            portraitImage.texture = Resources.Load<Texture2D>("TideCrypt/BramGuidePortrait");
            portraitImage.raycastTarget = false;
            portrait.GetComponent<Outline>().effectColor = Brass;
            portrait.GetComponent<Outline>().effectDistance = new Vector2(2, -2);
        }

        private GameObject forgeIntroduction, sealIntroduction, combatIntroduction, vaultIntroduction;
        private GameObject secondCombatIntroduction, swordReveal;
        private GameObject battleVictoryIntroduction, relicIntroduction;
        private bool combatGuideShown, vaultGuideShown, secondCombatGuideShown, relicGuideShown;

        private IEnumerator ArriveAtForge()
        {
            arrivingAtForge = true;
            Vector3 eye = view.localPosition;
            // Sailed through the Aurora's departure portal: step out of a portal behind the spawn.
            bool throughPortal = QuestPortalHandoff.ConsumeArrival();
            bool handoff = SceneTransition.IsTransitioning;
            if (throughPortal) PortalQuestBeginArrival();
            while (SceneTransition.IsTransitioning) yield return null;
            yield return QuestArrival.Play(transform, "CINDER QUAY", "THE BLACKSMITH", t =>
            {
                float reveal = 1 - t;
                if (throughPortal)
                {
                    // The camera starts just behind the portal's face (the swirl fills the view) and glides out.
                    view.localPosition = eye + new Vector3(0f, -.05f, -.95f) * reveal;
                    view.localRotation = Quaternion.Euler(4 * reveal, 0f, -6 * reveal);
                    return;
                }
                view.localPosition = eye + new Vector3(-.13f, -.15f, -.35f) * reveal;
                view.localRotation = Quaternion.Euler(8 * reveal, -29 * reveal, -4 * reveal);
            }, handoff || throughPortal);
            pitch = 0;
            arrivingAtForge = false;
            // The controls tour leads into Bram's forge introduction, once per session.
            if (!hudControlsShownThisSession && hudControlsGuide != null)
            {
                hudControlsShownThisSession = true;
                ShowModal(hudControlsGuide);
            }
            else ShowModal(forgeIntroduction);
        }

        private void BuildRaidDeparture()
        {
            raidDeparture = CelestialClockQuestBootstrap.CreateFullOverlay("Back to the Aurora", hud, Color.black);
            raidDepartureFade = raidDeparture.AddComponent<CanvasGroup>();
            raidDepartureFade.alpha = 0;
            raidDepartureFade.interactable = false;
            var title = Text(raidDeparture.transform, "Departure title", Vector2.one * .5f, new Vector2(0, 18),
                new Vector2(480, 54), 34, Cream, TextAlignmentOptions.Center);
            if (raidHeadingFont != null) title.font = raidHeadingFont;
            title.text = "Back to the Aurora";
            raidDepartureTitle = title.rectTransform;
            raidDepartureRule = (RectTransform)Panel("Departure brass rule", raidDeparture.transform, Vector2.one * .5f,
                new Vector2(0, -19), new Vector2(180, 2), Brass);
            raidDeparture.SetActive(false);
        }

        private void ReturnFromRaid()
        {
            if (returning) return;
            if (!Application.CanStreamedLevelBeLoaded("QuestArena"))
            {
                (modal == raidResult ? raidResultStatus : raidPauseStatus).text = "The ship is unavailable in this build.";
                return;
            }

            if (cryptRelicClaimed && !SaveRaidRewards())
            {
                (modal == raidResult ? raidResultStatus : raidPauseStatus).text =
                    raidStudentStatus.Connection;
                return;
            }

            // Keep the class context while returning to the ship.
            returning = true;
            ShowModal(null);
            raidDeparture.transform.SetAsLastSibling();
            raidDeparture.SetActive(true);
            effectsAudio.PlayOneShot(keySound, .25f);
            StartCoroutine(AnimateRaidDeparture());
        }

        private IEnumerator AnimateRaidDeparture()
        {
            const float duration = .5f;
            float elapsed = 0;
            while (elapsed < duration)
            {
                float progress = Mathf.SmoothStep(0, 1, elapsed / duration);
                raidDepartureFade.alpha = progress;
                raidDepartureTitle.anchoredPosition = new Vector2(0, Mathf.Lerp(5, 18, progress));
                raidDepartureRule.localScale = new Vector3(progress, 1, 1);
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            raidDepartureFade.alpha = 1;
            // The persistent transition keeps the frame covered while the scene
            // changes, and fades the ship back in on arrival.
            SceneTransition.LoadScene("QuestArena", .32f);
        }

        private GameObject RaidCard(string name, Vector2 size, out Transform card)
        {
            var overlay = CelestialClockQuestBootstrap.CreateFullOverlay(name, hud, new Color(.025f, .015f, .012f, .65f));
            card = Panel(name, overlay.transform, new Vector2(.5f, .5f), Vector2.zero, size, Soot);
            Panel("Brass trim", card, Vector2.up, Vector2.zero, new Vector2(size.x, 4), Brass);
            Panel("Bottom seam", card, Vector2.zero, Vector2.zero, new Vector2(size.x, 2), Brass);
            overlay.SetActive(false);
            return overlay;
        }

        private static Button RaidButton(Transform card, string label, float x, float y, float width, UnityEngine.Events.UnityAction action)
        {
            var button = Button(card, label, x, y, width, 46, action);
            button.image.color = Leather;
            return button;
        }

        private void UpdateRaid()
        {
            // The settings screen sits over the pause card and owns all input while open.
            if (GameSettingsOverlay.BlocksInput) return;
            if (returning || arrivingAtForge || !Application.isFocused) return;
            // Travelling through a portal swirl: no input until the far side is reached.
            if (portalQuestBusy || portalQuestHomeward) return;
            if (!inRaid && raidStudentStatus != null && raidStudentStatus.Snapshot != null) UpdateRaidHud();
            UpdateHudFrame(Time.unscaledDeltaTime);
            var key = Keyboard.current;
            if (key != null && key.escapeKey.wasPressedThisFrame && modal != null && modal == practiceModal &&
                practiceModalLink != null && practiceModalLink.Game != null)
            {
                // Esc inside a portal lesson/game leaves it the normal way: back out through the portal.
                practiceModalLink.Game.Abort();
                return;
            }
            if (key != null && key.escapeKey.wasPressedThisFrame && modal != null && modal == portalQuestReturnCard)
            {
                PortalQuestTravelBack(portalQuestActive);
                return;
            }
            if (key != null && key.escapeKey.wasPressedThisFrame && modal != raidResult)
            {
                ShowModal(modal == null ? pausePanel : modal == hudControlsGuide ? forgeIntroduction : null);
                return;
            }
            if (modal == raidQuestion && key != null)
            {
                if (key.digit1Key.wasPressedThisFrame) SubmitBladeAnswer(0);
                else if (key.digit2Key.wasPressedThisFrame) SubmitBladeAnswer(1);
                else if (key.digit3Key.wasPressedThisFrame) SubmitBladeAnswer(2);
            }
            if (key != null && key.hKey.wasPressedThisFrame && (modal == null || modal == repeatHintPanel))
            {
                // Both panels are null before the first hint; that means open, not close.
                if (modal != null && modal == repeatHintPanel) ShowModal(null);
                else RepeatBramHint();
                return;
            }
            if (modal != null) return;
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Mouse.current?.leftButton.wasPressedThisFrame == true &&
                    (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())) ShowModal(null);
                return;
            }

            if (key != null && key.mKey.wasPressedThisFrame) ToggleHudMap();
            moveSpeedMultiplier = inRaid && !cryptCleared ? raidCombat.SpeedMultiplier : 1f;
            MoveWorkshopPlayer(key);
            AnimateRaidHammer(Time.deltaTime);
            if (modal != null) return;
            if (player.transform.position.y < -3) PlaceRaidPlayer(inRaid ? YardStart : raidIndoorSpawn, inRaid ? 180 : 0);
            if (PortalQuestTick() || modal != null) return;
            if (!inRaid && bladeForged && player.transform.position.z < -7) StartRaid();
            if (modal != null) return;
            if (inRaid)
            {
                if (!combatGuideShown && cryptFirstOpen && player.transform.position.z < -17f)
                {
                    combatGuideShown = true;
                    ShowModal(combatIntroduction);
                    return;
                }
                if (!vaultGuideShown && raidCombat.Wave == 1 && raidCombat.Remaining == 0 &&
                    !cryptSecondOpen && player.transform.position.z < -25f)
                {
                    vaultGuideShown = true;
                    ShowModal(vaultIntroduction);
                    return;
                }
                if (!secondCombatGuideShown && cryptSecondOpen && player.transform.position.z < -37f)
                {
                    secondCombatGuideShown = true;
                    ShowModal(secondCombatIntroduction);
                    return;
                }
                StepClosingShutter(Time.deltaTime);
                HandleHudCombatKeys(key);
                int previousHealth = raidCombat.Health;
                raidCombat.PlayerAirborne = PlayerAirborne;
                bool combatEnded = !cryptCleared && raidCombat.Tick(Time.deltaTime, Mouse.current);
                if (!cryptCleared && raidCombat.RevivedThisTick)
                    ShowHudBanner("A healing potion saved you!", HudHealColor);
                if (combatEnded)
                {
                    if (raidCombat.Health <= 0) { ShowRaidResult(false); return; }
                    cryptCleared = true;
                    moveSpeedMultiplier = 1f;
                    UpdateRaidHud();
                    ShowModal(battleVictoryIntroduction);
                    return;
                }
                if (cryptCleared && !relicGuideShown && player.transform.position.z < -53f)
                {
                    relicGuideShown = true;
                    ShowModal(relicIntroduction);
                    return;
                }
                if (cryptCleared) raidCombat.UpdateHeldBlade(Time.deltaTime);
                UpdateCryptInteraction(key);
                PortalQuestCryptPrompt();
                if (raidCombat.Health < previousHealth) raidDamageFlash = .25f;
                raidDamageFlash = Mathf.Max(0, raidDamageFlash - Time.deltaTime);
                raidDamageVeil.color = new Color(.6f, .07f, .03f, raidDamageFlash);
                UpdateRaidHud();
                return;
            }
            if (bladeForged) raidCombat.UpdateHeldBlade(Time.deltaTime);
            int station = NearbyStation();
            if (!portalQuestForgeKey)
            {
                // The teaching portal comes first: its key wakes the three stations.
                prompt.text = PortalQuestForgePrompt(station);
                return;
            }
            prompt.text = bladeForged ? "Enter the crypt" :
                bladeTrial.Complete ? (station == 0 ? "[E]  Forge blade" : "Return to the anvil") :
                station >= 0 && !bladeTrial.Answered(station) ? "[E]  " + StationNames[station] : "";
            // Space doubles as "use" whenever a station can be used (otherwise it jumps).
            bool usable = !bladeForged && (bladeTrial.Complete ? station == 0 : station >= 0 && !bladeTrial.Answered(station));
            bool interact = key != null && (key.eKey.wasPressedThisFrame || (usable && key.spaceKey.wasPressedThisFrame));
            if (!interact || bladeForged) return;
            if (bladeTrial.Complete && station == 0)
            {
                ForgeRaidBlade();
            }
            else if (station >= 0 && !bladeTrial.Answered(station))
            {
                raidStation = station;
                raidQuestionText.text = bladeTrial.Question(station).Prompt;
                raidHint.text = "";
                for (int i = 0; i < 3; i++)
                {
                    answerButtons[i].interactable = true;
                    answerButtons[i].GetComponentInChildren<TMP_Text>().text = (i + 1) + "   " + bladeTrial.Question(station).Options[i];
                }
                ShowModal(raidQuestion);
            }
        }

        private void ForgeRaidBlade()
        {
            if (!bladeTrial.Complete || bladeForged) return;
            bladeForged = true;
            swordReveal = BuildBramGuide("Your " + bladeTrial.BladeName + " is ready!",
                "You got " + bladeTrial.Correct + " out of 3 questions correct and forged the " +
                bladeTrial.BladeName + " (tier " + bladeTrial.Correct + " of 3)! It deals " + bladeTrial.Damage +
                " damage with each hit. " + (bladeTrial.Correct < 3
                    ? "Answer more correctly next time to forge a bigger blade!"
                    : "A perfect forge—the mightiest blade on the quay!") +
                " Take it into the crypt—adventure awaits!",
                "Let’s explore!");
            raidDoor.SetActive(false);
            ProceduralSfx.Play(effectsAudio, Sfx.DoorCreak);
            raidCombat.Equip(bladeTrial.Damage);
            hammerTime = 0;
            hammerBeat = 0;
            raidHammer.gameObject.SetActive(true);
            AnimateRaidHammer(0);
            CelebrateStation(0);
            HudFlashSword();
            UpdateRaidHud();
        }

        private void AnimateRaidHammer(float dt)
        {
            if (raidHammer == null || !raidHammer.gameObject.activeSelf) return;
            hammerTime += dt;
            if (hammerTime >= .88f)
            {
                raidHammer.gameObject.SetActive(false);
                if (swordReveal != null && !inRaid) ShowModal(swordReveal);
                return;
            }
            const float beatLength = .44f;
            float phase = Mathf.Repeat(hammerTime, beatLength) / beatLength;
            int strikes = Mathf.FloorToInt((hammerTime + beatLength * .18f) / beatLength);
            if (strikes > hammerBeat)
            {
                hammerBeat = strikes;
                raidEffects.Burst(RaidCue.Forge, raidAnvilTop, Vector3.up);
            }
            float lift = Mathf.Sin(phase * Mathf.PI);
            raidHammer.position = raidAnvilTop + new Vector3(.39f, .10f + .62f * lift, .01f);
            raidHammer.rotation = Quaternion.Euler(0, 0, 105 - 66 * lift);
        }

        private void SubmitBladeAnswer(int choice)
        {
            if (modal != raidQuestion || !bladeTrial.TryAnswer(raidStation, choice, out bool correct)) return;
            foreach (var button in answerButtons) button.interactable = false;
            raidHint.text = (correct ? "Correct. " : "Not quite. ") + bladeTrial.Question(raidStation).Explanation;
            stationLabels[raidStation].text = StationNames[raidStation] + "  ✓";
            stationLabels[raidStation].color = Cream;
            stationRunes[raidStation].sharedMaterial = correct ? runeComplete : runeIdle;
            effectsAudio.PlayOneShot(correct ? correctSound : errorSound, .35f);
            CelebrateStation(raidStation);
            UpdateRaidHud();
        }

        private void StartRaid()
        {
            raidStudentStatus.Reconnect();
            raidRewardOwner = raidStudentStatus.UserId;
            raidRewardRunId = System.Guid.NewGuid().ToString("N");
            raidRewardsSaved = false;
            inRaid = true;
            ResetCrypt();
            raidDamageFlash = 0;
            raidDamageVeil.color = Color.clear;
            shutterProgress = 0;
            shutterLatched = false;
            shutterCollider.enabled = false;
            raidGate.transform.position = shutterRest + Vector3.up * 2.7f;
            raidGate.SetActive(true);
            raidCombat.Begin(bladeTrial.Damage);
            combatGuideShown = vaultGuideShown = secondCombatGuideShown = relicGuideShown = false;
            prompt.text = "";
            ShowModal(sealIntroduction);
            HudFlashSword();
            UpdateRaidHud();
            ShowModal(sealIntroduction);
        }

        private void StepClosingShutter(float dt)
        {
            if (shutterLatched) return;
            // Never move a solid collider onto the player as they cross the threshold.
            // Slide back open until the full capsule is clear on the crypt side.
            bool clear = player.transform.position.z < shutterRest.z - player.radius - .36f;
            if (clear && shutterProgress <= 0f) ProceduralSfx.Play(effectsAudio, Sfx.StoneDoor);
            shutterProgress = Mathf.MoveTowards(shutterProgress, clear ? 1 : 0, dt * 1.65f);
            raidGate.transform.position = shutterRest + Vector3.up * (2.7f * (1 - Mathf.SmoothStep(0, 1, shutterProgress)));
            shutterLatched = clear && shutterProgress >= 1f;
            shutterCollider.enabled = shutterLatched;
        }

        private void ShowRaidResult(bool won)
        {
            if (won)
                raidResultStatus.text = SaveRaidRewards() ? "Rewards saved" :
                    raidStudentStatus.Connection;
            raidResultTitle.text = won ? "Quest complete! Tidekeeper recovered." : "The crypt claims another.";
            raidResultText.text = $"{bladeTrial.BladeName}   /   {cryptGoldEarned} gold   •   {cryptXpEarned} XP";
            bool checkpoint = !won && HudCheckpointAvailable;
            if (checkpoint) raidResultText.text += "\nCheckpoint reached: respawn at the seal vault with full health.";
            raidRetry.GetComponentInChildren<TMP_Text>().text = checkpoint ? "Respawn at checkpoint" : "Fight again";
            raidRetry.gameObject.SetActive(!won);
            raidReturn.GetComponentInChildren<TMP_Text>().text = won && cryptRelicClaimed ? "To the portal home!" : "Back to the ship";
            moveSpeedMultiplier = 1f;
            raidReturn.GetComponent<RectTransform>().anchoredPosition = new Vector2(32, won ? -146 : -208);
            ShowModal(raidResult);
        }

        private bool SaveRaidRewards()
        {
            if (raidRewardsSaved) return true;
            raidRewardsSaved = raidStudentStatus.RecordCinderQuayCompletion(raidRewardOwner, raidRewardRunId, cryptXpEarned, cryptGoldEarned);
            return raidRewardsSaved;
        }

        private void RetryRaid()
        {
            if (HudCheckpointAvailable && TryRespawnAtVaultCheckpoint()) return;
            PlaceRaidPlayer(YardStart, 180);
            StartRaid();
        }

        private void PlaceRaidPlayer(Vector3 position, float yaw)
        {
            player.enabled = false;
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            player.enabled = true;
            fallSpeed = 0;
            pitch = 0;
            view.localRotation = Quaternion.identity;
        }

        private void UpdateRaidHud()
        {
            if (raidTitle == null) return;
            string goal = HudObjectiveText();
            if (raidTitle.text != goal)
            {
                raidTitle.text = goal;
                ResizeHudObjective();
            }
            int stage = HudRouteStage();
            if (stage > hudObjectiveStage && hudObjectiveStage >= 0) hudObjectivePulse = 1f;
            hudObjectiveStage = stage;
            string step = stage >= HudRouteNames.Length ? "DONE" : "STEP " + (stage + 1) + "/" + HudRouteNames.Length;
            if (hudObjectiveStep.text != step) hudObjectiveStep.text = step;
            // Gold and XP earned this run sit quietly under the minimap; health lives in the vitals cluster.
            string purse = cryptGoldEarned + " gold   •   " + cryptXpEarned + " XP";
            if (raidScore.text != purse) raidScore.text = purse;
            RefreshHudPanels();
        }

        /// <summary>The one current goal shown in the objective pill.</summary>
        private string HudObjectiveText()
        {
            if (inRaid)
            {
                if (portalQuestHomeward || cryptRelicClaimed) return "Step through the portal home";
                if (cryptCleared) return "Claim the Tidekeeper relic";
                if (raidCombat != null && raidCombat.Remaining > 0)
                    return "Defeat the skeleton crew  •  " + raidCombat.Remaining + " left";
                if (!cryptFirstOpen) return portalQuestMysteryKey ? "Press the seal runes in order" : "Find the hidden portal";
                if (!cryptSecondOpen && raidCombat != null && raidCombat.Wave == 1)
                    return !portalQuestCryptLessonKey ? "Find the teaching portal" :
                        !portalQuestMagicKey ? "Enter the magic portal" : "Open the vault";
                return "Explore the crypt";
            }
            if (!portalQuestForgeKey) return "Find the teaching portal";
            if (bladeForged) return "Head into the crypt";
            return bladeTrial.Complete ? "Forge your blade at the anvil" : "Work the three stations  (" + bladeTrial.Total + "/3)";
        }

        private void ResizeHudObjective()
        {
            if (hudObjective == null) return;
            float text = raidTitle.GetPreferredValues(raidTitle.text).x;
            float width = Mathf.Clamp(text + 40f, HudObjectiveMinWidth, HudObjectiveMaxWidth);
            hudObjective.sizeDelta = new Vector2(width, HudObjectiveHeight);
            raidTitle.rectTransform.sizeDelta = new Vector2(width - 36f, raidTitle.rectTransform.sizeDelta.y);
            hudObjectiveStep.rectTransform.anchoredPosition = new Vector2(width - 16f - hudObjectiveStep.rectTransform.sizeDelta.x, -9f);
        }

        // ---------------------------------------------------------------------------------
        // Raid HUD. Layout on the 1600×900 reference canvas (CanvasScaler match 0.5, so the
        // canvas is ~1386×1039 at 4:3, ~1518×949 at 16:10 and 1600×900 at 16:9), 28-unit margins:
        //   top-left      objective pill (goal + step counter)
        //   top-centre    boss bar (boss fight only); toast queue just below it
        //   top-right     160 minimap + gold/XP readout; M swaps to a 360 map with the route list under it
        //   centre        crosshair
        //   bottom-left   vitals (hearts, slim HP bar, Arcane bar) + potion belt; fade when calm
        //   bottom-centre interaction prompt on a plate, Bram's clue toast above it
        //   bottom-right  sword card, shown briefly when forged/equipped, while Might is active or the big map is open
        // The pause card carries the quest route, controls summary and sword stats.
        // ---------------------------------------------------------------------------------

        private static bool hudControlsShownThisSession;
        private static readonly Color HudHealColor = new Color(.45f, .95f, .55f);
        private static readonly Color HudArcaneColor = new Color(.64f, .5f, 1f);
        private static readonly Color HudCritColor = new Color(1f, .45f, .16f);
        private static readonly Color HudHeartColor = new Color(.93f, .19f, .17f);
        private static readonly Color HudSwiftColor = new Color(.33f, .9f, .83f);
        private static readonly Color HudMightColor = new Color(1f, .58f, .2f);
        private static readonly Color HudGlass = new Color(.085f, .06f, .045f, .84f);
        private static readonly Color HudHealthRed = new Color(.79f, .2f, .14f);
        private static readonly Vector3 HudVaultCheckpoint = new Vector3(0f, .06f, -31.5f);
        // Follows "The Forger's Secret": teaching portal, practice, practice, teaching portal 2, practice, then home.
        private static readonly string[] HudRouteNames = {
            "Teaching portal", "Forge your blade", "Mystery portal", "Open the seal", "Wave 1",
            "Teaching portal 2", "Magic portal & vault", "Wave 2", "Relic", "Portal home"
        };
        private const int HudRouteVaultStep = 6;
        private static readonly Vector3[] HudRoutePoints = {
            PortalQuestForgeSpot, new Vector3(2.95f, 0f, .72f), PortalQuestMysterySpot, new Vector3(0f, 0f, -13f),
            new Vector3(0f, 0f, -22f), PortalQuestLessonSpot, PortalQuestMagicSpot, new Vector3(0f, 0f, -47f),
            new Vector3(0f, 0f, -58.1f), PortalQuestHomeSpot
        };
        private static readonly string[] HudPotionNames = { "Healing", "Swiftness", "Might" };
        private static readonly Color[] HudPotionColors = { HudHeartColor, HudSwiftColor, HudMightColor };
        private static readonly string[] HudControlKeys = {
            "WASD / Arrows", "Shift", "Space", "E or Space", "Left click", "Right click",
            "Jump + Strike", "F", "1 / 2 / 3", "M", "Esc"
        };
        private static readonly string[] HudControlActions = {
            "Move", "Run", "Jump", "Interact", "Attack", "Block",
            "Critical hit!", "Arcane Burst", "Drink potions", "Bigger map", "Pause & settings"
        };

        private const float HudMargin = 28f;
        private const float HudObjectiveHeight = 62f, HudObjectiveMinWidth = 250f, HudObjectiveMaxWidth = 400f;
        private const float HudVitalsWidth = 296f, HudVitalsTall = 98f, HudVitalsShort = 64f;
        private const float HudHeartSize = 30f, HudBarWidth = 268f, HudHealthBarHeight = 8f, HudEnergyBarHeight = 6f;
        private const float HudSlotSize = 56f, HudSlotGap = 6f;
        private const float HudBossWidth = 460f, HudBossBarWidth = 428f;
        private const float HudMapSmall = 160f, HudMapLarge = 360f, HudRouteRow = 24f;
        private const float HudPromptY = 136f, HudPromptHeight = 42f, HudPromptMaxWidth = 820f;
        private const float HudClueY = 190f, HudClueWidth = 600f, HudClueHold = 1.4f;
        private const float HudToastY = -190f, HudToastMaxWidth = 540f, HudToastFadeOut = .3f;
        private const float HudCalmDelay = 3.5f, HudCalmAlpha = .35f, HudSwordShowTime = 4f;

        private GameObject hudControlsGuide;
        private RectTransform hudCrosshair;
        // Objective pill (raidTitle is its goal line; raidScore is the gold/XP readout under the minimap).
        private RectTransform hudObjective;
        private Image hudObjectiveAccent;
        private TMP_Text hudObjectiveStep;
        private int hudObjectiveStage = -1;
        private float hudObjectivePulse;
        // Vitals cluster.
        private Image hudHealthPanel, hudHealthFill, hudEnergyFill, hudBossFill;
        private readonly Image[] hudHearts = new Image[5];
        private TMP_Text hudHealthText, hudEnergyReady, hudSwordName, hudSwordDamage, hudBossName;
        private GameObject hudEnergyPanel, hudPotionBelt, hudBossPanel;
        private CanvasGroup hudVitalsGroup, hudPotionGroup;
        private float hudCalmTime, hudVitalsAlpha = 1f;
        private int hudLastEnergy;
        private readonly TMP_Text[] hudPotionCounts = new TMP_Text[3];
        private readonly TMP_Text[] hudPotionTimers = new TMP_Text[3];
        private readonly RectTransform[] hudPotionFills = new RectTransform[3];
        private readonly CanvasGroup[] hudPotionSlots = new CanvasGroup[3];
        private readonly float[] hudPotionTotals = new float[3];
        private float hudHealthPulse;
        private int hudLastHealth = WorkshopRaidCombat.MaxHealth, hudShownHealth = -1;
        // Sword card.
        private RectTransform hudSwordPanel;
        private CanvasGroup hudSwordGroup;
        private readonly Image[] hudSwordGems = new Image[3];
        private float hudSwordTimer, hudSwordAlpha;
        // Toast queue (banners and critical hits), upper centre.
        private struct HudToast { public string Text; public Color Color; public float Seconds; public bool Critical; }
        private readonly System.Collections.Generic.List<HudToast> hudToastQueue = new System.Collections.Generic.List<HudToast>();
        private RectTransform hudToast;
        private CanvasGroup hudToastGroup;
        private Image hudToastAccent;
        private TMP_Text hudBanner;
        private string hudToastText;
        private bool hudToastCritical;
        private float hudBannerTimer, hudBannerLength = 1f;
        // Bram's clue toast and the prompt plate.
        private RectTransform hudClue;
        private CanvasGroup hudClueGroup;
        private TMP_Text hudClueText;
        private float hudClueTimer, hudClueAge;
        // Minimap and quest route.
        private WorkshopRaidHudMinimap hudMinimap;
        private RectTransform hudMapFrame, hudMapArrow, hudRoutePanel;
        private RawImage hudMinimapImage;
        private readonly Image[] hudMapMarkers = new Image[HudRouteNames.Length];
        private readonly Image[] hudRouteRows = new Image[HudRouteNames.Length];
        private readonly TMP_Text[] hudRouteLabels = new TMP_Text[HudRouteNames.Length];
        private bool hudMapLarge;
        private int hudShownStage = -1;
        // Pause card extras.
        private readonly Image[] hudPauseRouteRows = new Image[HudRouteNames.Length];
        private readonly TMP_Text[] hudPauseRouteLabels = new TMP_Text[HudRouteNames.Length];
        private TMP_Text hudPauseProgress, hudPauseSword;
        private bool hudPauseFresh;

        private bool HudCheckpointAvailable =>
            inRaid && raidCombat != null && raidCombat.Health <= 0 && cryptFirstOpen && cryptSecondOpen && !cryptCleared;

        /// <summary>True while a toast is showing or waiting, so ambient notices can stay quiet.</summary>
        private bool HudToastBusy => hudBannerTimer > 0f || hudToastQueue.Count > 0;

        private void BuildHudOverlay()
        {
            BuildHudCrosshair();
            BuildHudObjective();
            RaidButton(hud, "Repeat hint [H]", HudMargin, HudMargin + HudObjectiveHeight + 12, 220, RepeatBramHint);
            BuildHudVitals();
            BuildHudPotionBelt();
            BuildHudSwordCard();

            // Boss bar (top centre), only during the boss fight. 460 wide so it clears the objective
            // pill (≤ 400) and the large map even on a 4:3 canvas (~1386 wide).
            var boss = Panel("Boss bar", hud, new Vector2(.5f, 1), new Vector2(0, -HudMargin), new Vector2(HudBossWidth, 56), HudGlass);
            hudBossPanel = boss.gameObject;
            Panel("Brass edge", boss, Vector2.up, Vector2.zero, new Vector2(HudBossWidth, 2), Brass);
            hudBossName = Label(boss, "", 16, 6, HudBossBarWidth, 24, 19, Cream);
            hudBossName.alignment = TextAlignmentOptions.Top;
            if (raidHeadingFont != null) hudBossName.font = raidHeadingFont;
            var bossBack = Panel("Boss bar back", boss, Vector2.up, new Vector2(16, -36), new Vector2(HudBossBarWidth, 10), new Color(.12f, .05f, .04f));
            hudBossFill = Panel("Boss bar fill", bossBack, new Vector2(0, .5f), Vector2.zero, new Vector2(HudBossBarWidth, 10), new Color(.86f, .16f, .12f)).GetComponent<Image>();
            hudBossPanel.SetActive(false);

            BuildHudMap();
            BuildHudPrompt();
            BuildHudClue();
            BuildHudToast();
        }

        private void BuildHudObjective()
        {
            hudObjective = (RectTransform)Panel("Objective", hud, Vector2.up, new Vector2(HudMargin, -HudMargin),
                new Vector2(HudObjectiveMinWidth, HudObjectiveHeight), HudGlass);
            hudObjectiveAccent = Panel("Objective accent", hudObjective, Vector2.up, Vector2.zero, new Vector2(4, HudObjectiveHeight), Brass).GetComponent<Image>();
            var caption = Label(hudObjective, "OBJECTIVE", 18, 9, 120, 16, 12, Gold);
            caption.fontStyle = FontStyles.Bold;
            caption.characterSpacing = 6;
            hudObjectiveStep = Label(hudObjective, "", 0, 9, 96, 16, 12, Gold);
            hudObjectiveStep.alignment = TextAlignmentOptions.TopRight;
            hudObjectiveStep.color = new Color(Gold.r, Gold.g, Gold.b, .8f);
            raidTitle = Label(hudObjective, "", 18, 27, HudObjectiveMinWidth - 36, 28, 21, Cream);
            if (raidHeadingFont != null) raidTitle.font = raidHeadingFont;
            raidTitle.textWrappingMode = TextWrappingModes.NoWrap;
            raidTitle.overflowMode = TextOverflowModes.Ellipsis;
            ResizeHudObjective();
        }

        private void BuildHudVitals()
        {
            // Hearts + slim health bar, with the Arcane bar directly beneath (bottom left).
            hudHealthPanel = Panel("Vitals", hud, Vector2.zero, new Vector2(HudMargin, HudMargin),
                new Vector2(HudVitalsWidth, HudVitalsTall), HudGlass).GetComponent<Image>();
            var health = hudHealthPanel.transform;
            hudVitalsGroup = health.gameObject.AddComponent<CanvasGroup>();
            hudVitalsGroup.blocksRaycasts = false;
            Panel("Brass edge", health, Vector2.up, Vector2.zero, new Vector2(HudVitalsWidth, 2), Brass);
            for (int i = 0; i < hudHearts.Length; i++)
            {
                var slot = HudImage("Heart", health, Vector2.up, new Vector2(14 + i * 34, -12),
                    new Vector2(HudHeartSize, HudHeartSize), new Color(.25f, .07f, .06f), WorkshopRaidHudSprites.Heart);
                var fill = HudImage("Heart fill", slot.transform, new Vector2(.5f, .5f), Vector2.zero,
                    new Vector2(HudHeartSize, HudHeartSize), HudHeartColor, WorkshopRaidHudSprites.Heart);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                hudHearts[i] = fill;
            }
            hudHealthText = Label(health, "", 186, 15, 96, 24, 18, Cream);
            hudHealthText.alignment = TextAlignmentOptions.TopRight;
            hudHealthText.fontStyle = FontStyles.Bold;
            var healthBack = Panel("Health bar back", health, Vector2.up, new Vector2(14, -50), new Vector2(HudBarWidth, HudHealthBarHeight), new Color(.12f, .05f, .04f));
            hudHealthFill = Panel("Health bar fill", healthBack, new Vector2(0, .5f), Vector2.zero, new Vector2(HudBarWidth, HudHealthBarHeight), HudHealthRed).GetComponent<Image>();

            // Arcane energy (super move), hidden once the crypt is cleared.
            var energy = Panel("Arcane energy", health, Vector2.up, new Vector2(0, -62), new Vector2(HudVitalsWidth, 34), Color.clear);
            hudEnergyPanel = energy.gameObject;
            Label(energy, "ARCANE  [F]", 14, 3, 160, 16, 13, HudArcaneColor).fontStyle = FontStyles.Bold;
            hudEnergyReady = Label(energy, "READY!", 182, 3, 100, 16, 13, Gold);
            hudEnergyReady.alignment = TextAlignmentOptions.TopRight;
            hudEnergyReady.fontStyle = FontStyles.Bold;
            var energyBack = Panel("Energy bar back", energy, Vector2.up, new Vector2(14, -22), new Vector2(HudBarWidth, HudEnergyBarHeight), new Color(.09f, .07f, .14f));
            hudEnergyFill = Panel("Energy bar fill", energyBack, new Vector2(0, .5f), Vector2.zero, new Vector2(0, HudEnergyBarHeight), HudArcaneColor).GetComponent<Image>();
        }

        private void BuildHudPotionBelt()
        {
            // Three small potion slots right of the vitals: key hint, icon, count, and a fill + timer while active.
            var belt = new GameObject("Potion belt", typeof(RectTransform));
            belt.transform.SetParent(hud, false);
            var beltRect = belt.GetComponent<RectTransform>();
            beltRect.anchorMin = beltRect.anchorMax = beltRect.pivot = Vector2.zero;
            beltRect.anchoredPosition = new Vector2(HudMargin + HudVitalsWidth + 10, HudMargin);
            beltRect.sizeDelta = new Vector2(3 * HudSlotSize + 2 * HudSlotGap, HudSlotSize);
            hudPotionBelt = belt;
            hudPotionGroup = belt.AddComponent<CanvasGroup>();
            hudPotionGroup.blocksRaycasts = false;
            for (int i = 0; i < 3; i++)
            {
                var slot = Panel(HudPotionNames[i] + " potion slot", belt.transform, Vector2.zero,
                    new Vector2(i * (HudSlotSize + HudSlotGap), 0), new Vector2(HudSlotSize, HudSlotSize), HudGlass);
                hudPotionSlots[i] = slot.gameObject.AddComponent<CanvasGroup>();
                var fill = Panel("Effect fill", slot, new Vector2(.5f, 0), Vector2.zero, new Vector2(HudSlotSize, 0),
                    new Color(HudPotionColors[i].r, HudPotionColors[i].g, HudPotionColors[i].b, .22f));
                hudPotionFills[i] = (RectTransform)fill;
                Panel("Potion colour", slot, Vector2.zero, Vector2.zero, new Vector2(HudSlotSize, 3), HudPotionColors[i]);
                Label(slot, (i + 1).ToString(), 6, 4, 16, 16, 13, Gold).fontStyle = FontStyles.Bold;
                HudImage("Potion", slot, new Vector2(.5f, .5f), new Vector2(-7, 0), new Vector2(20, 20), HudPotionColors[i], WorkshopRaidHudSprites.Dot);
                hudPotionCounts[i] = Label(slot, "×0", 20, 36, 32, 17, 14, Cream);
                hudPotionCounts[i].alignment = TextAlignmentOptions.TopRight;
                hudPotionCounts[i].fontStyle = FontStyles.Bold;
                hudPotionTimers[i] = Label(slot, "", 20, 4, 32, 16, 12, HudPotionColors[i]);
                hudPotionTimers[i].alignment = TextAlignmentOptions.TopRight;
                hudPotionTimers[i].fontStyle = FontStyles.Bold;
            }
        }

        private void BuildHudSwordCard()
        {
            // Sword stats (bottom right): not permanent; flashes up when the blade is forged or equipped.
            hudSwordPanel = (RectTransform)Panel("Sword stats", hud, new Vector2(1, 0), new Vector2(-HudMargin, HudMargin), new Vector2(280, 78), HudGlass);
            hudSwordGroup = hudSwordPanel.gameObject.AddComponent<CanvasGroup>();
            hudSwordGroup.blocksRaycasts = false;
            hudSwordGroup.alpha = 0f;
            Panel("Brass edge", hudSwordPanel, Vector2.up, Vector2.zero, new Vector2(280, 2), Brass);
            var caption = Label(hudSwordPanel, "YOUR SWORD", 16, 9, 140, 16, 12, Gold);
            caption.fontStyle = FontStyles.Bold;
            caption.characterSpacing = 6;
            for (int i = 0; i < hudSwordGems.Length; i++)
            {
                hudSwordGems[i] = HudImage("Tier gem", hudSwordPanel, Vector2.up, new Vector2(216 + i * 22, -17), new Vector2(12, 12), Teal, null);
                var gem = hudSwordGems[i].rectTransform;
                gem.pivot = new Vector2(.5f, .5f);
                gem.localRotation = Quaternion.Euler(0, 0, 45);
                gem.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .7f);
            }
            hudSwordName = Label(hudSwordPanel, "", 16, 27, 248, 26, 20, Cream);
            if (raidHeadingFont != null) hudSwordName.font = raidHeadingFont;
            hudSwordName.enableAutoSizing = true;
            hudSwordName.fontSizeMax = 20;
            hudSwordName.fontSizeMin = 13;
            hudSwordDamage = Label(hudSwordPanel, "", 16, 54, 248, 18, 14, Gold);
            hudSwordPanel.gameObject.SetActive(false);
        }

        private void BuildHudPrompt()
        {
            // Bottom centre, one line on a subtle plate, above the vitals cluster (top at 28 + 98 = 126)
            // so the two never meet even on a 4:3 canvas. The plate sizes itself to the text.
            var plate = (RectTransform)Panel("Prompt plate", hud, new Vector2(.5f, 0), new Vector2(0, HudPromptY),
                new Vector2(200, HudPromptHeight), HudGlass);
            prompt = Text(hud, "Action", new Vector2(.5f, 0), new Vector2(0, HudPromptY), new Vector2(HudPromptMaxWidth, HudPromptHeight), 22, Gold, TextAlignmentOptions.Center);
            prompt.textWrappingMode = TextWrappingModes.NoWrap;
            prompt.overflowMode = TextOverflowModes.Ellipsis;
            var sizer = hud.gameObject.AddComponent<WorkshopRaidHudPromptPlate>();
            sizer.Prompt = prompt;
            sizer.Plate = plate;
            sizer.MaxWidth = HudPromptMaxWidth;
            plate.gameObject.SetActive(false);
        }

        private void BuildHudClue()
        {
            // Bram's speech toast, just above the prompt.
            hudClue = (RectTransform)Panel("Bram clue", hud, new Vector2(.5f, 0), new Vector2(0, HudClueY), new Vector2(HudClueWidth, 66), HudGlass);
            hudClueGroup = hudClue.gameObject.AddComponent<CanvasGroup>();
            hudClueGroup.blocksRaycasts = false;
            Panel("Clue accent", hudClue, Vector2.up, Vector2.zero, new Vector2(3, 66), Teal);
            var portrait = new GameObject("Bram clue portrait", typeof(RectTransform), typeof(RawImage), typeof(Outline));
            portrait.transform.SetParent(hudClue, false);
            var portraitRect = portrait.GetComponent<RectTransform>();
            portraitRect.anchorMin = portraitRect.anchorMax = portraitRect.pivot = Vector2.up;
            portraitRect.anchoredPosition = new Vector2(12, -11);
            portraitRect.sizeDelta = new Vector2(44, 44);
            var portraitImage = portrait.GetComponent<RawImage>();
            portraitImage.texture = Resources.Load<Texture2D>("TideCrypt/BramGuidePortrait");
            portraitImage.raycastTarget = false;
            portrait.GetComponent<Outline>().effectColor = Brass;
            var speaker = Label(hudClue, "BRAM", 68, 7, 120, 16, 12, Teal);
            speaker.fontStyle = FontStyles.Bold;
            speaker.characterSpacing = 6;
            hudClueText = Label(hudClue, "", 68, 23, HudClueWidth - 84, 38, 17, Cream);
            hudClueText.textWrappingMode = TextWrappingModes.Normal;
            hudClueText.enableAutoSizing = true;
            hudClueText.fontSizeMax = 17;
            hudClueText.fontSizeMin = 12;
            hudClue.gameObject.SetActive(false);
        }

        private void BuildHudToast()
        {
            // One toast at a time, upper centre (below the boss bar, clear of the pill and the map).
            hudToast = (RectTransform)Panel("Toast", hud, new Vector2(.5f, 1), new Vector2(0, HudToastY), new Vector2(240, 56), HudGlass);
            hudToast.pivot = new Vector2(.5f, .5f);
            hudToastGroup = hudToast.gameObject.AddComponent<CanvasGroup>();
            hudToastGroup.blocksRaycasts = false;
            hudToastAccent = Panel("Toast accent", hudToast, Vector2.up, Vector2.zero, new Vector2(240, 3), Brass).GetComponent<Image>();
            var accent = hudToastAccent.rectTransform;
            accent.anchorMin = new Vector2(0, 1);
            accent.anchorMax = new Vector2(1, 1);
            accent.sizeDelta = new Vector2(0, 3);
            hudBanner = Text(hudToast, "Raid banner", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero, 27, Cream, TextAlignmentOptions.Center);
            var bannerRect = hudBanner.rectTransform;
            bannerRect.anchorMin = Vector2.zero;
            bannerRect.anchorMax = Vector2.one;
            bannerRect.offsetMin = new Vector2(22, 8);
            bannerRect.offsetMax = new Vector2(-22, -10);
            if (raidHeadingFont != null) hudBanner.font = raidHeadingFont;
            hudBanner.textWrappingMode = TextWrappingModes.Normal;
            hudToast.gameObject.SetActive(false);
        }

        private void BuildHudPauseCard()
        {
            // Two columns: actions + run status on the left; quest route, controls and sword on the right.
            pausePanel = RaidCard("Paused", new Vector2(880, 540), out var pause);
            var caption = Label(pause, "PAUSED", 36, 30, 360, 20, 15, Gold);
            caption.fontStyle = FontStyles.Bold;
            caption.characterSpacing = 6;
            var heading = Label(pause, "Take a breather", 36, 52, 360, 48, 31, Cream);
            if (raidHeadingFont != null) heading.font = raidHeadingFont;
            RaidButton(pause, "Resume", 36, 112, 360, () => ShowModal(null));
            RaidButton(pause, "Settings", 36, 168, 360, OpenHudSettings);
            RaidButton(pause, "Back to the ship", 36, 224, 360, ReturnFromRaid);
            raidPauseStatus = Label(pause, "", 36, 282, 360, 40, 16, Gold);
            raidPauseStatus.textWrappingMode = TextWrappingModes.Normal;
            hudPauseProgress = Label(pause, "", 36, 326, 360, 78, 17, Cream);
            hudPauseProgress.textWrappingMode = TextWrappingModes.Normal;
            hudPauseProgress.lineSpacing = 8;
            var swordCaption = Label(pause, "YOUR SWORD", 36, 414, 360, 18, 13, Gold);
            swordCaption.fontStyle = FontStyles.Bold;
            swordCaption.characterSpacing = 6;
            hudPauseSword = Label(pause, "", 36, 436, 360, 70, 18, Cream);
            hudPauseSword.textWrappingMode = TextWrappingModes.Normal;
            hudPauseSword.enableAutoSizing = true;
            hudPauseSword.fontSizeMax = 18;
            hudPauseSword.fontSizeMin = 13;

            Panel("Column rule", pause, Vector2.up, new Vector2(430, -36), new Vector2(2, 468), new Color(Brass.r, Brass.g, Brass.b, .35f));

            var routeCaption = Label(pause, "QUEST ROUTE", 462, 30, 380, 20, 15, Gold);
            routeCaption.fontStyle = FontStyles.Bold;
            routeCaption.characterSpacing = 6;
            BuildHudRouteList(pause, 462, 56, 382, HudRouteRow, 17, hudPauseRouteLabels, hudPauseRouteRows);

            var controlsCaption = Label(pause, "CONTROLS", 462, 312, 380, 20, 15, Gold);
            controlsCaption.fontStyle = FontStyles.Bold;
            controlsCaption.characterSpacing = 6;
            string gold = "#" + ColorUtility.ToHtmlStringRGB(Gold);
            var left = new System.Text.StringBuilder();
            var right = new System.Text.StringBuilder();
            for (int i = 0; i < HudControlKeys.Length; i++)
                (i < 6 ? left : right).Append("<color=").Append(gold).Append("><b>").Append(HudControlKeys[i])
                    .Append("</b></color>  ").Append(HudControlActions[i]).Append('\n');
            foreach (var column in new[] {
                Label(pause, left.ToString().TrimEnd('\n'), 462, 338, 180, 180, 15, Cream),
                Label(pause, right.ToString().TrimEnd('\n'), 650, 338, 214, 180, 15, Cream) })
            {
                column.lineSpacing = 12;
                column.textWrappingMode = TextWrappingModes.NoWrap;
                column.enableAutoSizing = true;
                column.fontSizeMax = 15;
                column.fontSizeMin = 11;
            }
        }

        private void BuildHudRouteList(Transform parent, float x, float y, float width, float row, int fontSize,
            TMP_Text[] labels, Image[] rows)
        {
            for (int i = 0; i < labels.Length; i++)
            {
                rows[i] = Panel("Route step", parent, Vector2.up, new Vector2(x - 8, -y - i * row), new Vector2(width + 16, row - 2), Color.clear).GetComponent<Image>();
                var label = Label(parent, HudRouteNames[i], x, y + 1 + i * row, width, row - 2, fontSize, Cream);
                label.enableAutoSizing = true;
                label.fontSizeMax = fontSize;
                label.fontSizeMin = 11;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                labels[i] = label;
            }
        }

        private void PaintHudRoute(TMP_Text[] labels, Image[] rows, int stage)
        {
            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i] == null) continue;
                string name = HudRouteNames[i] + (i == HudRouteVaultStep && cryptSecondOpen && !cryptCleared ? "  (checkpoint)" : "");
                labels[i].text = (i < stage ? "✓  " : i == stage ? ">  " : "    ") + name;
                labels[i].color = i < stage ? Teal : i == stage ? Gold : new Color(Cream.r, Cream.g, Cream.b, .55f);
                labels[i].fontStyle = i == stage ? FontStyles.Bold : FontStyles.Normal;
                rows[i].color = i == stage ? Leather : Color.clear;
            }
        }

        private Image HudImage(string name, Transform parent, Vector2 anchor, Vector2 offset, Vector2 size, Color color, Sprite sprite)
        {
            var image = Panel(name, parent, anchor, offset, size, color).GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = sprite != null;
            return image;
        }

        private void BuildHudCrosshair()
        {
            var root = new GameObject("Crosshair", typeof(RectTransform));
            root.transform.SetParent(hud, false);
            hudCrosshair = root.GetComponent<RectTransform>();
            hudCrosshair.anchorMin = hudCrosshair.anchorMax = hudCrosshair.pivot = new Vector2(.5f, .5f);
            hudCrosshair.sizeDelta = Vector2.zero;
            const float gap = 5f, length = 9f, thickness = 2.5f;
            float reach = gap + length * .5f;
            Bar(new Vector2(0, reach), new Vector2(thickness, length));
            Bar(new Vector2(0, -reach), new Vector2(thickness, length));
            Bar(new Vector2(-reach, 0), new Vector2(length, thickness));
            Bar(new Vector2(reach, 0), new Vector2(length, thickness));
            var dot = HudImage("Crosshair dot", hudCrosshair, new Vector2(.5f, .5f), Vector2.zero, new Vector2(4, 4), Cream, WorkshopRaidHudSprites.Dot);
            dot.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .65f);
            root.AddComponent<WorkshopRaidHudSettingsHook>().Changed = ApplyHudCrosshairScale;
            ApplyHudCrosshairScale();

            void Bar(Vector2 offset, Vector2 size)
            {
                var bar = Panel("Crosshair bar", hudCrosshair, new Vector2(.5f, .5f), offset, size, Cream);
                var outline = bar.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0, 0, 0, .65f);
                outline.effectDistance = new Vector2(1, -1);
            }
        }

        private void ApplyHudCrosshairScale()
        {
            if (hudCrosshair != null) hudCrosshair.localScale = Vector3.one * GameplaySettings.CrosshairScale;
        }

        private void BuildHudMap()
        {
            // A thin brass frame around the map view; no captions on the small map.
            hudMapFrame = (RectTransform)Panel("Minimap", hud, Vector2.one, new Vector2(-HudMargin, -HudMargin), new Vector2(HudMapSmall, HudMapSmall),
                new Color(Brass.r, Brass.g, Brass.b, .9f));
            var shade = hudMapFrame.gameObject.AddComponent<Outline>();
            shade.effectColor = new Color(0, 0, 0, .55f);
            shade.effectDistance = new Vector2(1, -1);
            var mapView = new GameObject("Minimap view", typeof(RectTransform), typeof(RawImage));
            mapView.transform.SetParent(hudMapFrame, false);
            var viewRect = mapView.GetComponent<RectTransform>();
            viewRect.anchorMin = Vector2.zero;
            viewRect.anchorMax = Vector2.one;
            viewRect.offsetMin = new Vector2(2, 2);
            viewRect.offsetMax = new Vector2(-2, -2);
            hudMinimapImage = mapView.GetComponent<RawImage>();
            hudMinimapImage.raycastTarget = false;
            hudMinimapImage.color = new Color(.92f, .9f, .86f);
            for (int i = 0; i < hudMapMarkers.Length; i++)
            {
                var marker = HudImage("Checkpoint marker", viewRect, new Vector2(.5f, .5f), Vector2.zero, new Vector2(12, 12), Cream, null);
                marker.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                marker.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .8f);
                hudMapMarkers[i] = marker;
            }
            var arrow = HudImage("Player arrow", viewRect, new Vector2(.5f, .5f), Vector2.zero, new Vector2(24, 24), Gold, WorkshopRaidHudSprites.Arrow);
            arrow.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .85f);
            hudMapArrow = arrow.rectTransform;

            // Gold / XP readout tucked under the map (it follows the frame when the map grows).
            raidScore = Text(hudMapFrame, "Purse", new Vector2(1, 0), new Vector2(0, -8), new Vector2(260, 22), 16, Gold, TextAlignmentOptions.TopRight);
            raidScore.rectTransform.pivot = Vector2.one;
            raidScore.fontStyle = FontStyles.Bold;

            // The full route list: only beside the large map (under it, right-aligned) and in the pause card.
            hudRoutePanel = (RectTransform)Panel("Quest route", hud, Vector2.one, Vector2.zero,
                new Vector2(HudMapLarge, 40 + HudRouteNames.Length * HudRouteRow), HudGlass);
            Panel("Brass edge", hudRoutePanel, Vector2.up, Vector2.zero, new Vector2(HudMapLarge, 2), Brass);
            var title = Label(hudRoutePanel, "QUEST ROUTE", 16, 10, 200, 18, 13, Gold);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 6;
            BuildHudRouteList(hudRoutePanel, 16, 34, HudMapLarge - 32, HudRouteRow, 16, hudRouteLabels, hudRouteRows);
            hudRoutePanel.gameObject.SetActive(false);
        }

        private void ToggleHudMap()
        {
            hudMapLarge = !hudMapLarge;
            ApplyHudMapSize();
        }

        private void ApplyHudMapSize()
        {
            if (hudMapFrame == null) return;
            float size = hudMapLarge ? HudMapLarge : HudMapSmall;
            hudMapFrame.sizeDelta = new Vector2(size, size);
            if (hudMinimap != null) hudMinimap.ViewSize = hudMapLarge ? 24f : 12f;
            hudMapArrow.sizeDelta = Vector2.one * (hudMapLarge ? 24f : 18f);
            // Large map: the route list sits under it, below the gold/XP line.
            hudRoutePanel.anchoredPosition = new Vector2(-HudMargin, -HudMargin - size - 36f);
            hudRoutePanel.gameObject.SetActive(hudMapLarge);
            hudShownStage = -1;
        }

        /// <summary>Index into <see cref="HudRouteNames"/>; the length means everything is done.</summary>
        private int HudRouteStage()
        {
            if (portalQuestHomeward) return HudRouteNames.Length;
            if (cryptRelicClaimed) return 9;
            if (inRaid && cryptCleared) return 8;
            if (inRaid && cryptSecondOpen) return 7;
            if (inRaid && PortalQuestWaveOneCleared) return portalQuestCryptLessonKey ? 6 : 5;
            if (inRaid && cryptFirstOpen) return 4;
            if (inRaid) return portalQuestMysteryKey ? 3 : 2;
            if (!portalQuestForgeKey) return 0;
            return bladeForged ? 2 : 1;
        }

        private GameObject BuildHudControlsGuide()
        {
            var overlay = RaidCard("Bram controls guide", new Vector2(840, 500), out var card);
            AddBramPortrait(card);
            Label(card, "BRAM • YOUR BLACKSMITH GUIDE", 192, 32, 616, 28, 17, Gold);
            var heading = Label(card, "Welcome, adventurer! Here’s how to play.", 192, 66, 616, 42, 28, Cream);
            heading.enableAutoSizing = true;
            heading.fontSizeMax = 28;
            heading.fontSizeMin = 18;
            for (int i = 0; i < HudControlKeys.Length; i++)
            {
                float x = 192 + i / 6 * 312, y = 120 + i % 6 * 36;
                var key = Label(card, HudControlKeys[i], x, y, 130, 30, 18, Gold);
                key.fontStyle = FontStyles.Bold;
                key.enableAutoSizing = true;
                key.fontSizeMax = 18;
                key.fontSizeMin = 12;
                var action = Label(card, HudControlActions[i], x + 134, y, 174, 30, 18, i == 6 ? HudCritColor : Cream);
                action.enableAutoSizing = true;
                action.fontSizeMax = 18;
                action.fontSizeMin = 12;
            }
            var tip = Label(card, "Tip: jump, then strike while you are in the air for a CRITICAL hit! " +
                "Fighting fills your Arcane bar—press F when it glows.", 192, 342, 616, 52, 18, Gold);
            tip.textWrappingMode = TextWrappingModes.Normal;
            tip.enableAutoSizing = true;
            tip.fontSizeMax = 18;
            tip.fontSizeMin = 13;
            RaidButton(card, "Let’s forge!", 192, 420, 616, () => ShowModal(forgeIntroduction));
            return overlay;
        }

        private void OpenHudSettings()
        {
            GameSettingsOverlay.Open(() =>
            {
                ApplyHudCrosshairScale();
                // Re-select the pause card's first button for keyboard navigation.
                if (modal == pausePanel) ShowModal(pausePanel);
            });
        }

        private void HudOnPlayerHit(Vector3 at, int amount, bool critical)
        {
            HudWake();
            if (critical) QueueHudToast("CRITICAL!", HudCritColor, .8f, true);
        }

        // ---------- Toast queue ----------

        /// <summary>Queues a short animated toast in the upper centre; toasts never overlap.</summary>
        private void ShowHudBanner(string message, Color color, float seconds = 1.6f) => QueueHudToast(message, color, seconds, false);

        private void QueueHudToast(string message, Color color, float seconds, bool critical)
        {
            if (hudBanner == null || string.IsNullOrEmpty(message)) return;
            seconds = Mathf.Clamp(seconds, .6f, 3.6f);
            if (hudBannerTimer > 0f && hudToastText == message)
            {
                // The same toast again: keep it up (a repeated critical pops again) instead of queueing a copy.
                if (critical) hudBannerLength = hudBannerTimer = seconds;
                else hudBannerTimer = Mathf.Max(hudBannerTimer, Mathf.Min(seconds, 1f));
                return;
            }
            if (hudToastQueue.Exists(t => t.Text == message)) return;
            var toast = new HudToast { Text = message, Color = color, Seconds = seconds, Critical = critical };
            if (critical) hudToastQueue.Insert(0, toast);
            else hudToastQueue.Add(toast);
            while (hudToastQueue.Count > 4) hudToastQueue.RemoveAt(critical ? hudToastQueue.Count - 1 : 0);
            if (hudBannerTimer > 0f) HurryHudToast(critical);
            else NextHudToast();
        }

        /// <summary>Lets the toast on screen finish quickly so the next one is not kept waiting.</summary>
        private void HurryHudToast(bool urgent)
        {
            float shown = hudBannerLength - hudBannerTimer;
            float minimum = urgent ? .12f : .75f;
            float left = Mathf.Max(HudToastFadeOut, minimum - shown + HudToastFadeOut);
            if (hudBannerTimer > left) hudBannerTimer = left;
        }

        private void NextHudToast()
        {
            if (hudToastQueue.Count == 0)
            {
                hudBannerTimer = 0f;
                hudToastText = null;
                hudToast.gameObject.SetActive(false);
                return;
            }
            var toast = hudToastQueue[0];
            hudToastQueue.RemoveAt(0);
            hudToastText = toast.Text;
            hudToastCritical = toast.Critical;
            hudBanner.text = toast.Text;
            hudBanner.color = toast.Color;
            hudBanner.fontSize = toast.Critical ? 34 : 27;
            hudBanner.fontStyle = toast.Critical ? FontStyles.Bold : FontStyles.Normal;
            hudToastAccent.color = toast.Color;
            Vector2 size = hudBanner.GetPreferredValues(toast.Text, HudToastMaxWidth - 44f, 0f);
            hudToast.sizeDelta = new Vector2(Mathf.Clamp(size.x + 48f, 160f, HudToastMaxWidth), Mathf.Max(50f, size.y + 22f));
            hudBannerLength = hudBannerTimer = toast.Seconds;
            // Built before every card, so it stays under open modals rather than drawing over them.
            hudToast.gameObject.SetActive(true);
            AnimateHudToast();
            // Keep the toast list moving faster while others wait.
            if (hudToastQueue.Count > 0) HurryHudToast(toast.Critical);
        }

        private void AnimateHudToast()
        {
            float shown = hudBannerLength - hudBannerTimer;
            hudToastGroup.alpha = Mathf.Min(Mathf.Clamp01(shown / .12f), Mathf.Clamp01(hudBannerTimer / HudToastFadeOut));
            // Pop: start small, overshoot, settle; drift up a little while fading out.
            float scale = shown < .16f ? Mathf.Lerp(.78f, hudToastCritical ? 1.16f : 1.07f, shown / .16f)
                : Mathf.Lerp(hudToastCritical ? 1.16f : 1.07f, 1f, Mathf.Clamp01((shown - .16f) / .14f));
            hudToast.localScale = Vector3.one * scale;
            hudToast.anchoredPosition = new Vector2(0, HudToastY + 10f * (1f - Mathf.Clamp01(hudBannerTimer / HudToastFadeOut)));
        }

        private void UpdateHudToast(float dt)
        {
            if (hudToast == null) return;
            if (modal != null)
            {
                // Hold toasts while a card is open; they play once it closes.
                if (hudToast.gameObject.activeSelf) hudToastGroup.alpha = 0f;
                return;
            }
            if (hudBannerTimer <= 0f)
            {
                if (hudToastQueue.Count > 0) NextHudToast();
                return;
            }
            hudBannerTimer -= dt;
            if (hudBannerTimer <= 0f)
            {
                NextHudToast();
                return;
            }
            AnimateHudToast();
        }

        // ---------- Bram's clue toast ----------

        /// <summary>Shows (or keeps showing) one of Bram's clues above the prompt; it fades once no longer refreshed.</summary>
        private void ShowHudClue(string clue)
        {
            if (hudClueText == null || string.IsNullOrEmpty(clue)) return;
            string line = clue.StartsWith("Bram:") ? clue.Substring(5).Trim().Trim('"') : clue;
            lastBramClue = line;
            lastBramClueContext = BramHintContext;
            if (hudClueTimer <= 0f) hudClueAge = 0f;
            if (hudClueText.text != line) hudClueText.text = line;
            hudClueTimer = HudClueHold;
            if (!hudClue.gameObject.activeSelf) hudClue.gameObject.SetActive(true);
        }

        private void UpdateHudClue(float dt)
        {
            if (hudClue == null || !hudClue.gameObject.activeSelf) return;
            if (modal != null) hudClueTimer = 0f;
            hudClueTimer -= dt;
            hudClueAge += dt;
            if (hudClueTimer <= 0f)
            {
                hudClueTimer = 0f;
                hudClue.gameObject.SetActive(false);
                return;
            }
            hudClueGroup.alpha = Mathf.Min(Mathf.Clamp01(hudClueAge / .25f), Mathf.Clamp01(hudClueTimer / .6f));
            hudClue.anchoredPosition = new Vector2(0, HudClueY - 8f * (1f - Mathf.Clamp01(hudClueAge / .25f)));
        }

        /// <summary>Clears passing HUD notes (Bram's clue, pending toasts) before the screen is handed to a portal swirl.</summary>
        private void HideHudTransients()
        {
            hudClueTimer = 0f;
            if (hudClue != null) hudClue.gameObject.SetActive(false);
            hudToastQueue.Clear();
            if (hudToast != null && hudBannerTimer > 0f) NextHudToast();
        }

        // ---------- Sword card and context fading ----------

        /// <summary>Shows the sword card for a few seconds (forged, equipped, checkpoint).</summary>
        private void HudFlashSword()
        {
            if (bladeForged) hudSwordTimer = HudSwordShowTime;
        }

        /// <summary>Brings the vitals and potions back to full opacity (damage, combat, potion use).</summary>
        private void HudWake()
        {
            hudCalmTime = 0f;
        }

        private void HandleHudCombatKeys(Keyboard key)
        {
            if (key == null || raidCombat == null) return;
            if (!cryptCleared && key.fKey.wasPressedThisFrame)
            {
                HudWake();
                if (raidCombat.TrySuperMove()) ShowHudBanner("ARCANE BURST!", HudArcaneColor, 1.2f);
                else ShowHudBanner(raidCombat.Energy < WorkshopRaidCombat.MaxEnergy
                    ? "Arcane is still charging…" : "No foes to burst yet", Cream, 1f);
            }
            if (key.digit1Key.wasPressedThisFrame) HudDrink(WorkshopRaidCombat.PotionKind.Healing);
            else if (key.digit2Key.wasPressedThisFrame) HudDrink(WorkshopRaidCombat.PotionKind.Swiftness);
            else if (key.digit3Key.wasPressedThisFrame) HudDrink(WorkshopRaidCombat.PotionKind.Might);
        }

        private void HudDrink(WorkshopRaidCombat.PotionKind kind)
        {
            HudWake();
            int index = (int)kind;
            int count = HudPotionCount(index);
            if (raidCombat.DrinkPotion(kind))
            {
                ShowHudBanner(HudPotionNames[index] + " potion!", HudPotionColors[index], 1f);
                if (kind == WorkshopRaidCombat.PotionKind.Might) HudFlashSword();
                return;
            }
            ShowHudBanner(count <= 0 ? "No " + HudPotionNames[index].ToLowerInvariant() + " potions left"
                : kind == WorkshopRaidCombat.PotionKind.Healing && raidCombat.Health >= WorkshopRaidCombat.MaxHealth
                    ? "Your health is already full" : "You can’t drink that right now", Cream, 1f);
        }

        private int HudPotionCount(int index) => raidCombat == null ? 0 :
            index == 0 ? raidCombat.HealingPotions : index == 1 ? raidCombat.SwiftnessPotions : raidCombat.MightPotions;

        private float HudPotionRemaining(int index) => raidCombat == null ? 0f :
            index == 1 ? raidCombat.SwiftnessRemaining : index == 2 ? raidCombat.MightRemaining : 0f;

        /// <summary>Respawn just before the second fight: wave 1 stays cleared and the vault stays open.</summary>
        private bool TryRespawnAtVaultCheckpoint()
        {
            PlaceRaidPlayer(HudVaultCheckpoint, 180f);
            raidCombat.Begin(bladeTrial.Damage);
            // Begin always rewinds to wave 0. The player now stands past the wave-1 trigger, so let
            // that wave spawn and dismiss it in the same frame; wave 2 then waits for z < -37 as usual.
            for (int i = 0; i < 4 && raidCombat.Wave < 1; i++) raidCombat.Tick(.5f, null);
            if (raidCombat.Wave != 1) return false;
            raidCombat.Clear();
            raidCombat.Equip(bladeTrial.Damage);
            if (raidCombat.Remaining != 0 || raidCombat.Health <= 0) return false;
            raidDamageFlash = 0;
            raidDamageVeil.color = Color.clear;
            hudLastHealth = raidCombat.Health;
            hudHealthPulse = 0;
            prompt.text = "";
            ShowModal(null);
            HudWake();
            HudFlashSword();
            ShowHudBanner("Back at the seal vault checkpoint!", Gold, 2f);
            UpdateRaidHud();
            return true;
        }

        private void RefreshHudPanels()
        {
            if (hudHealthPanel == null) return;
            bool combat = inRaid && raidCombat != null;
            hudHealthPanel.gameObject.SetActive(combat);
            bool arcane = combat && !cryptCleared;
            hudEnergyPanel.SetActive(arcane);
            hudHealthPanel.rectTransform.sizeDelta = new Vector2(HudVitalsWidth, arcane ? HudVitalsTall : HudVitalsShort);
            hudPotionBelt.SetActive(combat);
            hudBossPanel.SetActive(combat && !cryptCleared && raidCombat.BossActive);

            if (bladeForged)
            {
                hudSwordName.text = bladeTrial.BladeName;
                bool might = combat && raidCombat.MightRemaining > 0;
                hudSwordDamage.text = bladeTrial.Damage + " damage per hit" + (might ? "  •  MIGHT!" : "");
                hudSwordDamage.color = might ? HudMightColor : Gold;
                for (int i = 0; i < hudSwordGems.Length; i++)
                    hudSwordGems[i].color = i < bladeTrial.Tier ? Teal : new Color(.2f, .17f, .14f);
            }
            if (!combat) return;

            int health = Mathf.Clamp(raidCombat.Health, 0, WorkshopRaidCombat.MaxHealth);
            if (health != hudShownHealth)
            {
                hudShownHealth = health;
                hudHealthText.text = health + "<size=70%><color=#" + ColorUtility.ToHtmlStringRGB(Gold) + "> HP</color></size>";
                hudHealthFill.rectTransform.sizeDelta = new Vector2(HudBarWidth * health / WorkshopRaidCombat.MaxHealth, HudHealthBarHeight);
                float perHeart = WorkshopRaidCombat.MaxHealth / (float)hudHearts.Length;
                for (int i = 0; i < hudHearts.Length; i++)
                    hudHearts[i].fillAmount = Mathf.Clamp01((health - i * perHeart) / perHeart);
            }

            float energy = Mathf.Clamp01(raidCombat.Energy / (float)WorkshopRaidCombat.MaxEnergy);
            hudEnergyFill.rectTransform.sizeDelta = new Vector2(HudBarWidth * energy, HudEnergyBarHeight);
            hudEnergyReady.gameObject.SetActive(energy >= 1f && !cryptCleared);

            for (int i = 0; i < 3; i++)
            {
                int count = HudPotionCount(i);
                hudPotionCounts[i].text = "×" + count;
                float remaining = HudPotionRemaining(i);
                // The longest time seen since the potion was drunk is its full duration.
                if (remaining <= 0f) hudPotionTotals[i] = 0f;
                else if (remaining > hudPotionTotals[i]) hudPotionTotals[i] = remaining;
                float fraction = hudPotionTotals[i] > 0f ? Mathf.Clamp01(remaining / hudPotionTotals[i]) : 0f;
                hudPotionFills[i].sizeDelta = new Vector2(HudSlotSize, HudSlotSize * fraction);
                hudPotionTimers[i].text = remaining > 0f ? Mathf.CeilToInt(remaining) + "s" : "";
                hudPotionSlots[i].alpha = count > 0 || remaining > 0f ? 1f : .45f;
            }

            if (hudBossPanel.activeSelf)
            {
                hudBossName.text = string.IsNullOrEmpty(raidCombat.BossName) ? "Crypt Champion" : raidCombat.BossName;
                hudBossFill.rectTransform.sizeDelta = new Vector2(HudBossBarWidth * Mathf.Clamp01(raidCombat.BossHealthFraction), 10);
            }
        }

        private void RefreshHudPauseCard()
        {
            if (hudPauseProgress == null) return;
            string totalXp = raidStudentStatus != null && raidStudentStatus.Snapshot != null
                ? raidStudentStatus.Snapshot.Xp.ToString("N0") : "—";
            string progress = "This run:  " + cryptGoldEarned + " gold   •   " + cryptXpEarned + " XP\nSaved XP:  " + totalXp;
            if (inRaid && cryptSecondOpen && !cryptCleared) progress += "\nCheckpoint: the seal vault";
            else if (!inRaid && !bladeForged && portalQuestForgeKey) progress += "\nStations answered:  " + bladeTrial.Total + "/3";
            hudPauseProgress.text = progress;
            hudPauseSword.text = bladeForged
                ? bladeTrial.BladeName + "   (tier " + bladeTrial.Tier + " of 3)\n" + bladeTrial.Damage + " damage per hit" +
                  (inRaid && raidCombat != null && raidCombat.MightRemaining > 0 ? "  •  MIGHT!" : "")
                : "Not forged yet. Answer Bram's station questions, then forge it at the anvil!";
            PaintHudRoute(hudPauseRouteLabels, hudPauseRouteRows, HudRouteStage());
        }

        private void UpdateHudFrame(float dt)
        {
            if (hudHealthPanel == null || raidCombat == null) return;
            int health = raidCombat.Health;
            if (inRaid && health < hudLastHealth)
            {
                hudHealthPulse = .55f;
                HudWake();
            }
            hudLastHealth = health;
            RefreshHudPanels();

            // Health display pulses red when hurt.
            hudHealthPulse = Mathf.Max(0, hudHealthPulse - dt);
            float pulse = hudHealthPulse / .55f;
            hudHealthPanel.color = Color.Lerp(HudGlass, new Color(.62f, .08f, .05f, .95f), pulse * .85f);
            float beat = 1f + .18f * pulse * Mathf.Abs(Mathf.Sin(hudHealthPulse * 22f));
            foreach (var heart in hudHearts) heart.transform.parent.localScale = Vector3.one * beat;
            if (health > 0 && health <= 25 && inRaid)
                hudHealthFill.color = Color.Lerp(HudHealthRed, new Color(1f, .45f, .3f), Mathf.PingPong(Time.unscaledTime * 2.5f, 1f));
            else hudHealthFill.color = HudHealthRed;

            // Arcane bar glows when full.
            bool full = raidCombat.Energy >= WorkshopRaidCombat.MaxEnergy;
            float glow = full && !cryptCleared ? Mathf.PingPong(Time.unscaledTime * 2.2f, 1f) : 0f;
            hudEnergyFill.color = Color.Lerp(HudArcaneColor, Color.white, glow * .7f);
            hudEnergyPanel.GetComponent<Image>().color = Color.Lerp(Color.clear, new Color(.24f, .16f, .38f, .6f), glow);

            // Context fading: calm (no foes, full health, no effects, no fighting) dims vitals + potions.
            var mouse = Mouse.current;
            bool busy = !inRaid || raidCombat.Remaining > 0 || raidCombat.BossActive || health < WorkshopRaidCombat.MaxHealth ||
                        raidCombat.SwiftnessRemaining > 0 || raidCombat.MightRemaining > 0 || hudMapLarge ||
                        raidCombat.Energy != hudLastEnergy ||
                        (modal == null && mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed));
            hudLastEnergy = raidCombat.Energy;
            hudCalmTime = busy ? 0f : hudCalmTime + dt;
            float wanted = hudCalmTime > HudCalmDelay ? HudCalmAlpha : 1f;
            hudVitalsAlpha = Mathf.MoveTowards(hudVitalsAlpha, wanted, dt * (wanted > hudVitalsAlpha ? 6f : .9f));
            hudVitalsGroup.alpha = hudVitalsAlpha;
            hudPotionGroup.alpha = hudVitalsAlpha;

            // Sword card: a few seconds after forging/equipping, while Might lasts, and with the big map open.
            if (modal == null && hudSwordTimer > 0f) hudSwordTimer -= dt;
            bool showSword = bladeForged && (hudSwordTimer > 0f || hudMapLarge || (inRaid && raidCombat.MightRemaining > 0));
            hudSwordAlpha = Mathf.MoveTowards(hudSwordAlpha, showSword ? 1f : 0f, dt * (showSword ? 5f : 1.6f));
            hudSwordGroup.alpha = hudSwordAlpha;
            hudSwordPanel.gameObject.SetActive(hudSwordAlpha > .001f);

            // Objective pill glints when the route advances.
            hudObjectivePulse = Mathf.Max(0f, hudObjectivePulse - dt);
            hudObjective.GetComponent<Image>().color = Color.Lerp(HudGlass, new Color(.36f, .25f, .1f, .92f), hudObjectivePulse);
            hudObjectiveAccent.color = Color.Lerp(Brass, Gold, hudObjectivePulse);

            // Pause card content is refreshed whenever it opens.
            if (modal == pausePanel && pausePanel != null)
            {
                if (!hudPauseFresh) RefreshHudPauseCard();
                hudPauseFresh = true;
            }
            else hudPauseFresh = false;

            UpdateHudToast(dt);
            UpdateHudClue(dt);
            UpdateHudMap();
        }

        private void UpdateHudMap()
        {
            if (hudMinimap == null || hudMinimapImage == null) return;
            hudMapArrow.localRotation = Quaternion.Euler(0, 0, 180f - player.transform.eulerAngles.y);
            float half = hudMinimapImage.rectTransform.rect.width * .5f;
            int stage = HudRouteStage();
            float shine = .6f + .4f * Mathf.PingPong(Time.unscaledTime * 2f, 1f);
            float k = hudMapLarge ? 1f : .75f;
            for (int i = 0; i < hudMapMarkers.Length; i++)
            {
                var marker = hudMapMarkers[i];
                Vector2 p = half > 1f ? hudMinimap.ToMap(HudRoutePoints[i], half) : Vector2.zero;
                float limit = Mathf.Max(0, half - 8f * k);
                bool offMap = Mathf.Abs(p.x) > limit || Mathf.Abs(p.y) > limit;
                marker.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(p.x, -limit, limit), Mathf.Clamp(p.y, -limit, limit));
                Color color = i < stage ? Teal : i == stage ? Color.Lerp(Gold, Color.white, 1 - shine) : new Color(Cream.r, Cream.g, Cream.b, .55f);
                if (offMap) color.a *= .6f;
                marker.color = color;
                marker.rectTransform.sizeDelta = Vector2.one * ((i == stage ? 16f : offMap ? 8f : 11f) * k);
            }

            if (stage == hudShownStage || !hudMapLarge) return;
            hudShownStage = stage;
            PaintHudRoute(hudRouteLabels, hudRouteRows, stage);
        }
    }

    public sealed class WorkshopBladeTrial
    {
        public static readonly string[] Questions = {
            "A 36 cm blade needs a fuller half its length. How long is the fuller?",
            "Three billets weigh 250 g each. What do they weigh together?",
            "What does quenching hot steel in oil do?"
        };
        public static readonly string[][] Options = {
            new[] { "12 cm", "18 cm", "72 cm" },
            new[] { "500 g", "1,000 g", "750 g" },
            new[] { "Cools it rapidly", "Heats it further", "Makes it heavier" }
        };
        public static readonly string[] Explanations = {
            "Half of 36 is 18 cm.", "3 × 250 g = 750 g.", "Oil draws heat out of the steel."
        };
        internal static readonly int[] Keys = { 1, 2, 0 };
        private CinderQuayQuestions questions;
        public CinderQuayQuestion Question(int station) => (questions ?? (questions = CinderQuayQuestions.Defaults())).Items[station];
        public void Configure(CinderQuayQuestions content)
        {
            content.Validate();
            questions = content;
        }
        private int answered;
        public int Total { get; private set; }
        public int Correct { get; private set; }
        public bool Complete => Total == 3;
        public int Damage => 16 + Correct * 8;
        public static readonly string[] TierNames = { "Rusty Dagger", "Short Sword", "Tempered Longsword", "Gem-forged Quaykeeper" };
        /// <summary>Sword tier 0..3, one per correct answer.</summary>
        public int Tier => Mathf.Clamp(Correct, 0, 3);
        public string BladeName => TierNames[Tier];
        public bool Answered(int station) => station >= 0 && station < 3 && (answered & (1 << station)) != 0;
        public bool TryAnswer(int station, int choice, out bool correct)
        {
            correct = false;
            if (station < 0 || station >= 3 || choice < 0 || choice >= 3 || Answered(station)) return false;
            answered |= 1 << station;
            Total++;
            correct = Question(station).CorrectOption == choice;
            if (correct) Correct++;
            return true;
        }
        public void Reset() { answered = Total = Correct = 0; }
    }
}

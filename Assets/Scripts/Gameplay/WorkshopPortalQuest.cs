using System.Collections;
using System.Collections.Generic;
using ImagineQuest.Gameplay.PracticeGames;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay
{
    /// <summary>
    /// "Quest 1 – The Forger's Secret": the escape-room portals of Cinder Quay.
    /// Teaching portal (forge) → forge stations → mystery-phrase practice portal (seal gallery) → wave 1 →
    /// teaching portal 2 (beside the vault) → magic-word practice portal (vault key) → wave 2 → relic →
    /// celebration → return portal to the Aurora. Each portal starts as a dormant shimmer (a hidden doorway),
    /// grows open when the student comes close, and leads through a swirl to its lesson or game.
    /// </summary>
    public sealed partial class BlacksmithRoomBootstrap
    {
        private const string PortalQuestTitle = "Cinder Quay";
        private const float PortalQuestWakeDistance = 5f;

        // Placements (feet on the floor; portal centres sit just above it). See BuildPortalQuest for the reasoning.
        // Properties, not static fields: the HUD route (another partial part) reads them in its own static initializer.
        private static Vector3 PortalQuestForgeSpot => new Vector3(-3.9f, 0f, -.35f);
        private static Vector3 PortalQuestMysterySpot => new Vector3(4f, 0f, -9.55f);
        private static Vector3 PortalQuestLessonSpot => new Vector3(5.6f, 0f, -28.45f);
        private static Vector3 PortalQuestMagicSpot => new Vector3(-6.3f, 0f, -28.45f);
        private static Vector3 PortalQuestHomeSpot => new Vector3(0f, 0f, -60.15f);

        private sealed class PortalQuestDoor
        {
            public string Id, Title, Label, KeyLine;
            public PemdasLesson Lesson;
            public bool Magic;
            public QuestPortal Portal;
            public GameObject Sign;
            public TMP_Text SignText;
            public Color Primary, Secondary;
            public Vector3 Exit;
            public float ExitYaw;
            public int Gold, Xp;
            public bool Completed, Announced;
            public System.Func<bool> Available;
        }

        private readonly List<PortalQuestDoor> portalQuestDoors = new List<PortalQuestDoor>();
        private PortalQuestDoor portalQuestForgeLesson, portalQuestMystery, portalQuestCryptLesson, portalQuestMagic, portalQuestActive;
        private QuestPortal portalQuestHome, portalQuestArrival;
        private GameObject portalQuestHomeSign;
        private bool portalQuestForgeKey, portalQuestMysteryKey, portalQuestCryptLessonKey, portalQuestMagicKey;
        private bool portalQuestBusy, portalQuestHomeward, portalQuestPendingFirst;
        private float portalQuestCooldownUntil;
        private int portalQuestBankedGold, portalQuestBankedXp;
        private GameObject portalQuestForgeAwake, portalQuestReturnCard;
        private TMP_Text portalQuestReturnTitle, portalQuestReturnText;
        private RectTransform portalQuestReturnArt;
        private RawImage[] portalQuestReturnLayers;
        private ParticleSystem portalQuestConfetti;

        private bool PortalQuestWaveOneCleared =>
            raidCombat != null && (raidCombat.Wave >= 2 || (raidCombat.Wave == 1 && raidCombat.Remaining == 0));

        // ---------------------------------------------------------------------------------
        // Building
        // ---------------------------------------------------------------------------------

        private void BuildPortalQuest()
        {
            // Forge: beside the left wall, facing into the room. Keep the ring south of the
            // workbench (z > 1.8) so its approach and question prompt stay clear.
            // The shared spot also moves the map marker; the facing returns students into the room.
            portalQuestForgeLesson = AddPortalQuestDoor("teach-forge", "Teaching portal", "TEACHING PORTAL",
                PortalQuestForgeSpot, 90f, 1.1f, QuestPortal.Teal, QuestPortal.Azure, 25, 40, () => !inRaid);
            // Stand the billboard clear of the wall torch/banner and the portal's upper stones.
            // +X points into the forge; keep its existing height and camera-facing behaviour.
            portalQuestForgeLesson.Sign.transform.position += Vector3.right * .9f;
            portalQuestForgeLesson.Lesson = PemdasLesson.OrderOfOperations();
            portalQuestForgeLesson.KeyLine = "The Forge Key wakes Bram's three stations.";

            // Seal gallery: on the entrance wall right of the tunnel, behind the student as they walk in, so it
            // has to be found. Clear of the rune switches (z -11.6) and the side-wall torches (x ±5.66).
            portalQuestMystery = AddPortalQuestDoor("mystery", "Mystery phrase", "PRACTICE PORTAL\nMYSTERY PHRASE",
                PortalQuestMysterySpot, 180f, 1f, QuestPortal.Violet, QuestPortal.Teal, 30, 40, () => inRaid);
            portalQuestMystery.KeyLine = "Its key wakes the seal runes. Read the clue and press them in order!";

            // Grand Ossuary back wall, east (+x) of the vault door (on the student's left as they face it). It glints during wave 1 but only opens once the hall is clear.
            portalQuestCryptLesson = AddPortalQuestDoor("teach-crypt", "Teaching portal 2", "TEACHING PORTAL\nPOWERS & LEFT-TO-RIGHT",
                PortalQuestLessonSpot, 0f, 1.1f, QuestPortal.Teal, QuestPortal.Azure, 25, 40, () => inRaid && PortalQuestWaveOneCleared);
            portalQuestCryptLesson.Lesson = PemdasLesson.ExponentsAndLeftToRight();
            portalQuestCryptLesson.KeyLine = "The Crypt Key reveals the magic-word portal.";

            // Same wall, west (-x) of the vault door, beyond the vault inscription at x -3.4. Hidden until lesson 2 is done.
            portalQuestMagic = AddPortalQuestDoor("magic", "Magic word", "PRACTICE PORTAL\nMAGIC WORD",
                PortalQuestMagicSpot, 0f, 1f, QuestPortal.Emerald, QuestPortal.Violet, 30, 40, () => inRaid && portalQuestCryptLessonKey);
            portalQuestMagic.Magic = true;
            portalQuestMagic.KeyLine = "The Vault Key wakes the vault runes. Answer the question on the wall!";
            portalQuestMagic.Portal.Hide();

            // Relic chamber: behind the Tidekeeper's chest against the far wall, revealed after the celebration.
            portalQuestHome = QuestPortal.Create("Return portal to the Aurora", transform, PortalQuestHomeSpot + Vector3.up * 1.72f,
                Quaternion.identity, 1.6f, QuestPortal.Gold, QuestPortal.Emerald);
            portalQuestHome.SetHumVolume(.45f, 10f);
            portalQuestHome.Hide();
            portalQuestHomeSign = PortalQuestSign("Return portal sign", "TO THE AURORA", PortalQuestHomeSpot + Vector3.up * 3.75f,
                QuestPortal.Gold, out _);
            portalQuestHomeSign.SetActive(false);
        }

        private PortalQuestDoor AddPortalQuestDoor(string id, string title, string label, Vector3 floor, float yaw, float radius,
            Color primary, Color secondary, int gold, int xp, System.Func<bool> available)
        {
            var facing = Quaternion.Euler(0f, yaw, 0f);
            var forward = facing * Vector3.forward;
            var door = new PortalQuestDoor
            {
                Id = id, Title = title, Label = label, Primary = primary, Secondary = secondary, Gold = gold, Xp = xp,
                Available = available,
                Portal = QuestPortal.Create("Portal - " + title, transform, floor + Vector3.up * (radius + .12f), facing, radius, primary, secondary),
                // Step back out facing the doorway, far enough from its face that it cannot re-trigger.
                Exit = new Vector3(floor.x, .06f, floor.z) + forward * 1.6f,
                ExitYaw = yaw + 180f
            };
            door.Sign = PortalQuestSign(title + " sign", label, floor + Vector3.up * (radius * 2f + .55f), primary, out door.SignText);
            door.Sign.SetActive(false);
            portalQuestDoors.Add(door);
            return door;
        }

        private GameObject PortalQuestSign(string name, string copy, Vector3 position, Color color, out TMP_Text text)
        {
            text = WorldLabel(name, copy, position, new Vector2(360f, 84f), 22, color, true);
            return text.canvas != null ? text.canvas.gameObject : text.transform.parent.parent.gameObject;
        }

        private GameObject PortalQuestPlaceholder()
        {
            if (practiceModal == null)
            {
                // Hidden placeholder: the workshop treats it as the open modal (player control paused,
                // cursor free). If the workshop closes it, the link closes the lesson or game too.
                practiceModal = new GameObject("Practice game modal");
                practiceModal.transform.SetParent(transform, false);
                practiceModal.SetActive(false);
                practiceModalLink = practiceModal.AddComponent<PracticeGameModalLink>();
            }
            return practiceModal;
        }

        private void BuildPortalQuestInterface()
        {
            portalQuestForgeAwake = BuildBramGuide("You learned the Forger's Secret!",
                "Brilliant! Your Forge Key woke up my three stations. Visit the anvil, the workbench and the forge, " +
                "and answer each question with the order of operations. Every correct answer makes your sword stronger!",
                "To the stations!");

            portalQuestReturnCard = RaidCard("Portal return", new Vector2(780, 400), out var card);
            var art = new GameObject("Return portal art", typeof(RectTransform)).GetComponent<RectTransform>();
            art.SetParent(card, false);
            art.anchorMin = art.anchorMax = Vector2.up;
            art.pivot = new Vector2(.5f, .5f);
            art.anchoredPosition = new Vector2(170, -190);
            art.sizeDelta = Vector2.zero;
            portalQuestReturnArt = art;
            portalQuestReturnLayers = new[]
            {
                PortalQuestLayer("Halo", art, PortalTextures.Glow, 300f),
                PortalQuestLayer("Void", art, PortalTextures.Disc, 220f),
                PortalQuestLayer("Swirl A", art, PortalTextures.Swirl, 216f),
                PortalQuestLayer("Swirl B", art, PortalTextures.Swirl, 168f),
                PortalQuestLayer("Core", art, PortalTextures.Glow, 130f),
                PortalQuestLayer("Rim", art, PortalTextures.Ring, 234f),
            };
            Label(card, "A PORTAL APPEARS", 330, 34, 420, 26, 17, Gold);
            portalQuestReturnTitle = Label(card, "", 330, 66, 420, 50, 30, Cream);
            portalQuestReturnTitle.enableAutoSizing = true;
            portalQuestReturnTitle.fontSizeMax = 30;
            portalQuestReturnTitle.fontSizeMin = 18;
            portalQuestReturnText = Label(card, "", 330, 124, 420, 170, 21, Gold);
            portalQuestReturnText.textWrappingMode = TextWrappingModes.Normal;
            portalQuestReturnText.enableAutoSizing = true;
            portalQuestReturnText.fontSizeMax = 21;
            portalQuestReturnText.fontSizeMin = 14;
            RaidButton(card, "Step through the portal", 330, 318, 420, () => PortalQuestTravelBack(portalQuestActive));
        }

        private static RawImage PortalQuestLayer(string name, Transform parent, Texture texture, float size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(size, size);
            return image;
        }

        // ---------------------------------------------------------------------------------
        // Per-frame: wake portals, walk through them
        // ---------------------------------------------------------------------------------

        /// <summary>Runs while the player is free to move. Returns true when a portal took over this frame.</summary>
        private bool PortalQuestTick()
        {
            if (portalQuestBusy || portalQuestHomeward || PortalTransition.Active) return true;
            var feet = player.transform.position;
            foreach (var door in portalQuestDoors)
            {
                if (door.Portal == null || door.Completed || !door.Available()) continue;
                if (door.Portal.State == QuestPortal.PortalState.Closed)
                {
                    // A newly revealed doorway.
                    door.Portal.SetDormant();
                    ProceduralSfx.Play(effectsAudio, Sfx.PortalOpen, .5f);
                    if (!HudToastBusy) ShowHudBanner("A new portal shimmers nearby!", door.Primary, 2f);
                }
                if (door.Portal.State == QuestPortal.PortalState.Dormant)
                {
                    var flat = door.Portal.transform.position - feet;
                    flat.y = 0f;
                    if (flat.magnitude < PortalQuestWakeDistance)
                    {
                        door.Portal.Open(1.6f);
                        door.Sign.SetActive(true);
                        if (!door.Announced)
                        {
                            door.Announced = true;
                            ShowHudBanner("A hidden portal opens!", door.Primary, 1.6f);
                        }
                    }
                }
                if (Time.time >= portalQuestCooldownUntil && door.Portal.ContainsWalker(feet, 1.6f, .7f))
                {
                    PortalQuestEnter(door);
                    return true;
                }
            }
            if (portalQuestHome != null && portalQuestHome.IsOpen && Time.time >= portalQuestCooldownUntil &&
                portalQuestHome.ContainsWalker(feet, 1.6f, .85f))
            {
                PortalQuestGoHome();
                return true;
            }
            return false;
        }

        /// <summary>Forge prompt while the stations are still locked behind the teaching portal.</summary>
        private string PortalQuestForgePrompt(int station)
        {
            if (station >= 0) return "LOCKED  •  Find the teaching portal first";
            var portal = portalQuestForgeLesson?.Portal;
            if (portal != null && (portal.IsOpen || portal.State == QuestPortal.PortalState.Opening))
                return "Walk into the glowing portal to begin your lesson";
            return "Find the hidden teaching portal in the forge";
        }

        /// <summary>Crypt prompt hints, used only when nothing else is in reach.</summary>
        private void PortalQuestCryptPrompt()
        {
            if (prompt == null || !string.IsNullOrEmpty(prompt.text)) return;
            if (cryptRelicClaimed && portalQuestHome != null &&
                (portalQuestHome.IsOpen || portalQuestHome.State == QuestPortal.PortalState.Opening))
            {
                prompt.text = "Step through the portal to return to the Aurora";
                return;
            }
            foreach (var door in portalQuestDoors)
            {
                if (door.Completed || !door.Available() || door.Portal == null || !door.Portal.IsOpen) continue;
                var flat = door.Portal.transform.position - player.transform.position;
                flat.y = 0f;
                if (flat.magnitude < 3.2f) { prompt.text = "Walk into the portal:  " + door.Title; return; }
            }
        }

        // ---------------------------------------------------------------------------------
        // Travelling through a portal and back
        // ---------------------------------------------------------------------------------

        private void PortalQuestEnter(PortalQuestDoor door)
        {
            portalQuestBusy = true;
            portalQuestActive = door;
            door.Portal.PlayEnterSound();
            if (prompt != null) prompt.text = "";
            HideHudTransients();
            ShowModal(PortalQuestPlaceholder()); // pause the player under the swirl
            PortalQuestHideCursor();
            PortalTransition.Play(door.Primary, () =>
            {
                if (this == null) return;
                portalQuestBusy = false;
                PlaceRaidPlayer(door.Exit, door.ExitYaw);
                PortalQuestOpenContent(door);
            });
        }

        /// <summary>No mouse pointer over the travel swirl; the lesson or game frees it again when it opens.</summary>
        private static void PortalQuestHideCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void PortalQuestOpenContent(PortalQuestDoor door)
        {
            var placeholder = PortalQuestPlaceholder();
            if (modal != placeholder) ShowModal(placeholder);
            System.Action<PracticeGameResult> finished = result => PortalQuestContentFinished(door, result);
            PracticeGameBase game;
            if (door.Lesson != null)
            {
                door.Lesson.RewardText = door.Completed ? "You already hold this key. Great review!"
                    : "+" + door.Xp + " XP   •   +" + door.Gold + " gold";
                game = PemdasLessonPortal.Open(door.Lesson, finished);
            }
            else if (door.Magic) game = PemdasMagicWordGame.Open(finished);
            else game = PemdasMysteryPhraseGame.Open(finished);
            if (game != null && game.IsOpen) practiceModalLink.Game = game;
            else if (modal == placeholder) ShowModal(null);
        }

        private void PortalQuestContentFinished(PortalQuestDoor door, PracticeGameResult result)
        {
            bool fromHost = practiceModalLink != null && practiceModalLink.ClosingFromHost;
            if (practiceModalLink != null) practiceModalLink.Game = null;
            if (this == null) return;
            bool completed = result != null && result.Completed;
            bool firstTime = completed && !door.Completed;
            if (firstTime) PortalQuestAward(door);
            portalQuestActive = door;
            portalQuestPendingFirst = firstTime;
            if (fromHost)
            {
                // The workshop already closed the placeholder (it is switching modals); the player waits outside.
                portalQuestCooldownUntil = Time.time + 1f;
                PortalQuestAfterReturn(door, firstTime);
                return;
            }
            // Practice games: "a portal appears to send you back". Lessons show their own return portal.
            if (door.Lesson == null && completed)
            {
                PortalQuestShowReturnCard(door, firstTime);
                return;
            }
            PortalQuestTravelBack(door);
        }

        private void PortalQuestShowReturnCard(PortalQuestDoor door, bool firstTime)
        {
            portalQuestReturnTitle.text = firstTime ? door.Title + " solved!" : "Great practice!";
            portalQuestReturnText.text = firstTime
                ? "+" + door.Xp + " XP   •   +" + door.Gold + " gold\n\n" + door.KeyLine
                : "You already earned this portal's reward. Keep practising!";
            var tint = door.Primary;
            portalQuestReturnLayers[0].color = new Color(tint.r, tint.g, tint.b, .35f);
            portalQuestReturnLayers[1].color = new Color(tint.r * .08f, tint.g * .06f, tint.b * .12f + .03f, .95f);
            portalQuestReturnLayers[2].color = new Color(tint.r, tint.g, tint.b, .9f);
            portalQuestReturnLayers[3].color = new Color(door.Secondary.r, door.Secondary.g, door.Secondary.b, .75f);
            portalQuestReturnLayers[4].color = Color.Lerp(tint, Color.white, .55f) * new Color(1, 1, 1, .8f);
            portalQuestReturnLayers[5].color = Color.Lerp(door.Secondary, Color.white, .35f);
            ShowModal(portalQuestReturnCard);
            ProceduralSfx.Play(effectsAudio, Sfx.PortalOpen, .8f);
            StartCoroutine(PortalQuestAnimateReturnCard());
        }

        private IEnumerator PortalQuestAnimateReturnCard()
        {
            float time = 0f;
            while (modal == portalQuestReturnCard && portalQuestReturnArt != null)
            {
                time += Time.unscaledDeltaTime;
                float grow = Mathf.Clamp01(time / 1.1f);
                const float c1 = 1.70158f, c3 = c1 + 1f;
                float eased = 1f + c3 * Mathf.Pow(grow - 1f, 3f) + c1 * Mathf.Pow(grow - 1f, 2f);
                portalQuestReturnArt.localScale = Vector3.one * Mathf.Max(0f, eased);
                portalQuestReturnLayers[2].rectTransform.localRotation = Quaternion.Euler(0, 0, time * 60f);
                portalQuestReturnLayers[3].rectTransform.localRotation = Quaternion.Euler(0, 0, -time * 95f);
                portalQuestReturnLayers[5].rectTransform.localScale = Vector3.one * (1f + .04f * Mathf.Sin(time * 3.1f));
                yield return null;
            }
        }

        private void PortalQuestTravelBack(PortalQuestDoor door)
        {
            if (door == null || portalQuestBusy) return;
            portalQuestBusy = true;
            bool firstTime = portalQuestPendingFirst;
            portalQuestPendingFirst = false;
            var placeholder = PortalQuestPlaceholder();
            if (modal != placeholder) ShowModal(placeholder); // keep the player paused under the swirl
            PortalQuestHideCursor();
            PortalTransition.Play(door.Completed ? QuestPortal.Gold : door.Primary, () =>
            {
                if (this == null) return;
                portalQuestBusy = false;
                portalQuestCooldownUntil = Time.time + 1.2f;
                if (modal == placeholder) ShowModal(null);
                PortalQuestAfterReturn(door, firstTime);
            });
        }

        private void PortalQuestAfterReturn(PortalQuestDoor door, bool firstTime)
        {
            if (door.Completed && door.Portal != null && door.Portal.State != QuestPortal.PortalState.Closed)
                StartCoroutine(PortalQuestSealDoor(door));
            UpdateRaidHud();
            if (!firstTime) return;
            practiceSealLinger = practiceVaultLinger = 0f; // progress resets Bram's clue timers
            if (door == portalQuestForgeLesson)
            {
                ShowHudBanner("FORGE KEY EARNED!", Teal, 2.4f);
                if (modal == null) ShowModal(portalQuestForgeAwake);
            }
            else if (door == portalQuestMystery) ShowHudBanner("The seal runes are awake!", Teal, 2.4f);
            else if (door == portalQuestCryptLesson) ShowHudBanner("CRYPT KEY EARNED!  A new portal appears…", Teal, 2.6f);
            else if (door == portalQuestMagic) ShowHudBanner("VAULT KEY EARNED!  The vault runes are awake!", Gold, 2.6f);
            if (inRaid) CryptFeedback("+" + door.Gold + " gold   •   +" + door.Xp + " XP", 2.5f);
        }

        /// <summary>A completed doorway glows gold for a moment, then closes.</summary>
        private IEnumerator PortalQuestSealDoor(PortalQuestDoor door)
        {
            yield return new WaitForSeconds(1.5f);
            if (door.Portal != null) door.Portal.Close(1f);
        }

        // ---------------------------------------------------------------------------------
        // Keys and rewards
        // ---------------------------------------------------------------------------------

        private void PortalQuestAward(PortalQuestDoor door)
        {
            PortalQuestSetComplete(door);
            portalQuestBankedGold += door.Gold;
            portalQuestBankedXp += door.Xp;
            cryptGoldEarned += door.Gold;
            cryptXpEarned += door.Xp;
            if (effectsAudio != null) effectsAudio.PlayOneShot(keySound, .4f);
            if (raidEffects != null && door.Portal != null)
                raidEffects.Burst(RaidCue.Forge, door.Portal.transform.position, Vector3.up, false, QuestPortal.Gold);
            UpdateRaidHud();
        }

        private void PortalQuestSetComplete(PortalQuestDoor door)
        {
            door.Completed = true;
            if (door == portalQuestForgeLesson) portalQuestForgeKey = true;
            else if (door == portalQuestMystery) portalQuestMysteryKey = true;
            else if (door == portalQuestCryptLesson) portalQuestCryptLessonKey = true;
            else if (door == portalQuestMagic) portalQuestMagicKey = true;
            if (door.Portal != null) door.Portal.SetColors(QuestPortal.Gold, new Color(1f, .55f, .2f));
            if (door.SignText != null)
            {
                door.SignText.text = (door.Lesson != null ? "LESSON COMPLETE\n" : "PORTAL SOLVED\n") + door.Title.ToUpperInvariant();
                door.SignText.color = Gold;
                door.Sign.SetActive(true);
            }
        }

        /// <summary>Marks a portal's key as earned (used by tests and debugging). Ids: teach-forge, mystery, teach-crypt, magic.</summary>
        private void PortalQuestMarkComplete(string id, bool reward)
        {
            var door = portalQuestDoors.Find(candidate => candidate.Id == id);
            if (door == null || door.Completed) return;
            if (reward) PortalQuestAward(door);
            else PortalQuestSetComplete(door);
            if (door.Portal != null) door.Portal.Hide();
            UpdateRaidHud();
        }

        // ---------------------------------------------------------------------------------
        // Arrival through the ship's portal
        // ---------------------------------------------------------------------------------

        /// <summary>An open portal right behind the spawn: the camera starts inside it and glides out.</summary>
        private void PortalQuestBeginArrival()
        {
            var spawn = player.transform.position;
            var back = -player.transform.forward;
            portalQuestArrival = QuestPortal.Create("Arrival portal", transform, spawn + back * .62f + Vector3.up * 1.15f,
                player.transform.rotation, 1.05f, QuestPortal.Teal, QuestPortal.Azure, true);
            ProceduralSfx.Play(effectsAudio, Sfx.PortalEnter, .8f);
            StartCoroutine(PortalQuestCloseArrival(2f));
        }

        private IEnumerator PortalQuestCloseArrival(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (portalQuestArrival == null) yield break;
            portalQuestArrival.Close(1f);
            yield return new WaitForSeconds(1.2f);
            if (portalQuestArrival != null) Destroy(portalQuestArrival.gameObject);
        }

        // ---------------------------------------------------------------------------------
        // End of the quest: celebration, then the portal home
        // ---------------------------------------------------------------------------------

        private IEnumerator PortalQuestCelebrate()
        {
            ProceduralSfx.Play(effectsAudio, Sfx.Fanfare);
            ShowHudBanner("QUEST COMPLETE!\n<size=55%>" + cryptXpEarned + " XP   •   " + cryptGoldEarned + " gold</size>", Gold, 3.6f);
            var centre = cryptRelic.position;
            for (int i = 0; i < 8; i++)
            {
                PortalQuestConfettiBurst(centre + new Vector3(Random.Range(-2.6f, 2.6f), .5f, Random.Range(-1.2f, 2.2f)));
                if (i % 2 == 1)
                    PortalQuestFirework(centre + new Vector3(Random.Range(-3.5f, 3.5f), Random.Range(4f, 5.6f), Random.Range(-.5f, 3f)));
                yield return new WaitForSeconds(.32f);
            }
            yield return new WaitForSeconds(.7f);
            while (modal != null || PortalTransition.Active) yield return null;
            ShowRaidResult(true);
        }

        /// <summary>The result card's main button: after a win it opens the portal home; otherwise it leaves.</summary>
        private void PortalQuestResultButton()
        {
            if (!cryptRelicClaimed)
            {
                ReturnFromRaid();
                return;
            }
            ShowModal(null);
            PortalQuestOpenHome();
        }

        private void PortalQuestOpenHome()
        {
            if (portalQuestHome == null || portalQuestHome.IsOpen || portalQuestHome.State == QuestPortal.PortalState.Opening) return;
            portalQuestHome.SetDormant();
            portalQuestHome.Open(2.4f);
            portalQuestHomeSign.SetActive(true);
            portalQuestCooldownUntil = Time.time + .5f;
            ShowHudBanner("A portal home to the Aurora opens!", QuestPortal.Emerald, 2.4f);
            PortalQuestConfettiBurst(portalQuestHome.transform.position);
        }

        private void PortalQuestGoHome()
        {
            if (returning || portalQuestHomeward) return;
            if (!Application.CanStreamedLevelBeLoaded("QuestArena"))
            {
                CryptFeedback("The ship is unavailable in this build.", 2.5f);
                portalQuestCooldownUntil = Time.time + 3f;
                return;
            }
            // Rewards are saved before leaving, exactly as the result card's old return did.
            if (cryptRelicClaimed && !SaveRaidRewards())
            {
                CryptFeedback(raidStudentStatus.Connection, 3f);
                portalQuestCooldownUntil = Time.time + 3f;
                return;
            }
            returning = true;
            portalQuestHomeward = true;
            portalQuestHome.PlayEnterSound();
            if (prompt != null) prompt.text = "";
            QuestPortalHandoff.MarkReturning(PortalQuestTitle, cryptRelicClaimed, cryptXpEarned, cryptGoldEarned);
            PortalTransition.Play(QuestPortal.Gold, () =>
            {
                SceneTransition.LoadScene("QuestArena", .32f);
                if (SceneTransition.IsTransitioning) return;
                // The load was refused (e.g. another transition was running): stay here and let the student retry.
                PortalTransition.Release();
                QuestPortalHandoff.ConsumeReturn();
                returning = false;
                portalQuestHomeward = false;
                portalQuestCooldownUntil = Time.time + 2f;
            }, null, true);
        }

        private ParticleSystem PortalQuestConfettiSystem()
        {
            if (portalQuestConfetti != null) return portalQuestConfetti;
            var host = new GameObject("Celebration confetti");
            host.transform.SetParent(transform, false);
            var system = host.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 3000;
            main.startSpeed = 0f;
            main.gravityModifier = .32f;
            var emission = system.emission;
            emission.enabled = false; // emitted manually in bursts
            var shape = system.shape;
            shape.enabled = false;
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .75f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = raidEffects != null ? raidEffects.ParticleMaterial : null;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            system.Play();
            portalQuestConfetti = system;
            return system;
        }

        private static readonly Color[] PortalQuestConfettiColors =
        {
            new Color(1f, .78f, .32f), new Color(.25f, .95f, .85f), new Color(.62f, .38f, 1f),
            new Color(1f, .4f, .45f), new Color(.3f, .62f, 1f), new Color(.45f, 1f, .5f)
        };

        private void PortalQuestConfettiBurst(Vector3 at)
        {
            var system = PortalQuestConfettiSystem();
            for (int i = 0; i < 90; i++)
            {
                system.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * .25f,
                    velocity = Vector3.up * Random.Range(3.2f, 6.2f) + Random.insideUnitSphere * 2.4f,
                    startLifetime = Random.Range(2.2f, 3.4f),
                    startSize = Random.Range(.05f, .11f),
                    rotation = Random.Range(0f, 360f),
                    startColor = PortalQuestConfettiColors[Random.Range(0, PortalQuestConfettiColors.Length)]
                }, 1);
            }
        }

        private void PortalQuestFirework(Vector3 at)
        {
            var system = PortalQuestConfettiSystem();
            var colour = PortalQuestConfettiColors[Random.Range(0, PortalQuestConfettiColors.Length)];
            for (int i = 0; i < 80; i++)
            {
                system.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = Random.onUnitSphere * Random.Range(2.6f, 4.2f),
                    startLifetime = Random.Range(1.1f, 1.8f),
                    startSize = Random.Range(.04f, .08f),
                    startColor = Color.Lerp(colour, Color.white, Random.value * .4f)
                }, 1);
            }
            if (raidEffects != null) raidEffects.Burst(RaidCue.Critical, at, Vector3.up, false, colour);
        }
    }
}

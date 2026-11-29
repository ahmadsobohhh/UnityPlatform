using System;
using System.Globalization;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ImagineQuest.Student
{
    /// <summary>Scene-owned presenter. Disabling it invalidates any pending asynchronous response.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas))]
    public sealed class StudentDashboard : MonoBehaviour
    {
        [SerializeField] private Sprite[] avatarSprites;
        [SerializeField] private string[] avatarIds;
        [SerializeField] private TMP_FontAsset font;

        private FirebaseAuth auth;
        private RectTransform panel;
        private RectTransform powersOverlay;
        private Button powersButton;
        private TMP_Text powersBalance, powerConfirmationTitle, powerConfirmationText;
        private RectTransform powerConfirmation;
        private Button confirmPowerButton, cancelPowerButton;
        private readonly Button[] powerUseButtons = new Button[3], powerReceiptButtons = new Button[3];
        private readonly TMP_Text[] powerStates = new TMP_Text[3];
        private string powersOwner, pendingPowerId, pendingPowerRequest;
        private bool redeemingPower;
        private TMP_Text nameText, avatarFallback, levelText, crystalsText, goldText, heartsText, statusText;
        private Image avatarImage;
        private ImagineQuest.Characters.CharacterPreviewViewport avatarPortrait;
        private Button refreshButton;
        private int requestVersion;
        private bool loading;
        private bool authListenerAttached;
        private bool hasObservedAuthUser;
        private string observedAuthUserId;
        private StudentStatusService liveStatus;
        private bool profileLoaded;

        private void Awake()
        {
            BuildUi();
        }

        private void OnEnable()
        {
            liveStatus = StudentStatusService.GetOrCreate();
            liveStatus.Changed += RenderLiveStatus;
            ImagineQuest.Gameplay.StudentAvatarIdentity.Changed += OnAvatarIdentityChanged;
            Refresh();
        }

        private void OnDisable()
        {
            requestVersion++;
            loading = false;
            if (powersOverlay != null) powersOverlay.gameObject.SetActive(false);
            if (auth != null && authListenerAttached) auth.StateChanged -= OnAuthChanged;
            authListenerAttached = false;
            hasObservedAuthUser = false;
            if (liveStatus != null) liveStatus.Changed -= RenderLiveStatus;
            ImagineQuest.Gameplay.StudentAvatarIdentity.Changed -= OnAvatarIdentityChanged;
        }

        private void OnAvatarIdentityChanged()
        {
            if (isActiveAndEnabled && !loading) Refresh();
        }

        private void OnDestroy()
        {
            if (panel != null) Destroy(panel.gameObject);
            if (powersOverlay != null) Destroy(powersOverlay.gameObject);
        }

        private void OnApplicationFocus(bool focused)
        {
            // Live balances are already observed by StudentStatusService. Only retry
            // automatically on focus if the initial dashboard profile never loaded.
            if (focused && isActiveAndEnabled && !loading && !profileLoaded) Refresh();
        }

        private void OnAuthChanged(object sender, EventArgs args)
        {
            string currentUserId = auth?.CurrentUser?.UserId;
            if (hasObservedAuthUser && currentUserId == observedAuthUserId) return;
            observedAuthUserId = currentUserId;
            hasObservedAuthUser = true;
            if (isActiveAndEnabled) Refresh();
        }

        private void SubscribeToAuthChanges()
        {
            if (auth == null) auth = FirebaseAuth.DefaultInstance;
            if (authListenerAttached) return;
            // Record the current identity before subscribing because Firebase may
            // immediately raise StateChanged when a listener is attached.
            observedAuthUserId = auth.CurrentUser?.UserId;
            hasObservedAuthUser = true;
            auth.StateChanged += OnAuthChanged;
            authListenerAttached = true;
        }

        public async void Refresh()
        {
            if (!isActiveAndEnabled || panel == null) return;
            int version = ++requestVersion;
            loading = true;
            if (profileLoaded)
                statusText.text = "Refreshing your dashboard...";
            else
                ShowUnavailable("Loading your dashboard...");
            refreshButton.interactable = false;
            try
            {
                // Local-save mode owns balances locally, but a signed-in student's
                // appearance still lives in their Firebase profile. Load that profile
                // independently so the dashboard portrait matches the character creator.
                if (liveStatus != null && liveStatus.IsLocal)
                {
                    var localProfile = new System.Collections.Generic.Dictionary<string, object>
                    {
                        { "username", "Student" }
                    };
                    string cachedAvatarId = ImagineQuest.Gameplay.StudentAvatarIdentity.AvatarId;
                    if (!string.IsNullOrWhiteSpace(cachedAvatarId))
                        localProfile["avatarId"] = cachedAvatarId;

                    try
                    {
                        var localDependencies = await FirebaseApp.CheckAndFixDependenciesAsync();
                        if (!IsCurrent(version)) return;
                        if (localDependencies == DependencyStatus.Available)
                        {
                            SubscribeToAuthChanges();
                            var localUser = auth.CurrentUser;
                            if (localUser != null)
                            {
                                string localUid = localUser.UserId;
                                var localProfileSnapshot = await FirebaseFirestore.DefaultInstance.Collection("users")
                                    .Document(localUid).GetSnapshotAsync(Source.Default);
                                if (!IsCurrent(version) || auth.CurrentUser?.UserId != localUid) return;
                                if (localProfileSnapshot.Exists)
                                {
                                    Render(StudentDashboardSnapshot.FromDocuments(localProfileSnapshot.ToDictionary(), null, null));
                                    return;
                                }
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        // Keep local balances available if the profile service is offline;
                        // use the account-scoped cached appearance as a fallback.
                        Debug.LogWarning("[StudentDashboard] Could not refresh local-mode profile: " + exception.Message);
                    }

                    Render(StudentDashboardSnapshot.FromDocuments(localProfile, null, null));
                    return;
                }

                var dependencies = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (!IsCurrent(version)) return;
                if (dependencies != DependencyStatus.Available)
                    throw new InvalidOperationException("Firebase dependencies unavailable.");

                SubscribeToAuthChanges();
                var user = auth.CurrentUser;
                if (user == null)
                {
                    ShowUnavailable("Sign in to see your dashboard.");
                    return;
                }

                string uid = user.UserId;
                // StudentStatusService owns the wallet and teacher-controlled standing. It
                // initializes missing student records and keeps them live; do not race it
                // with a second set of server-only wallet/standing reads from the dashboard.
                var profile = await FirebaseFirestore.DefaultInstance.Collection("users")
                    .Document(uid).GetSnapshotAsync(Source.Default);
                if (!IsCurrent(version) || auth.CurrentUser?.UserId != uid) return;
                Render(StudentDashboardSnapshot.FromDocuments(
                    profile.Exists ? profile.ToDictionary() : null, null, null));
            }
            catch (Exception exception)
            {
                if (!IsCurrent(version)) return;
                ShowUnavailable("Could not load your status. Select Refresh to try again.");
                Debug.LogWarning("[StudentDashboard] Status load failed: " + exception.Message);
            }
            finally
            {
                if (IsCurrent(version))
                {
                    loading = false;
                    refreshButton.interactable = true;
                }
            }
        }

        private bool IsCurrent(int version)
        {
            return this != null && isActiveAndEnabled && version == requestVersion;
        }

        private void ShowUnavailable(string message)
        {
            profileLoaded = false;
            nameText.text = "Student dashboard";
            levelText.text = crystalsText.text = goldText.text = heartsText.text = "—";
            avatarImage.sprite = null;
            avatarImage.enabled = false;
            if(avatarPortrait!=null) avatarPortrait.gameObject.SetActive(false);
            avatarFallback.text = "?";
            avatarFallback.gameObject.SetActive(true);
            statusText.text = message;
        }

        private void Render(StudentDashboardSnapshot snapshot)
        {
            profileLoaded = true;
            nameText.text = snapshot.DisplayName;
            levelText.text = "Level " + Format(snapshot.Economy.Level) + "  ·  " + Format(snapshot.Economy.Xp) + " XP";
            crystalsText.text = Format(snapshot.Economy.Crystals);
            goldText.text = Format(snapshot.Economy.Gold);
            heartsText.text = Format(snapshot.Standing.Hearts);
            statusText.text = "Your progress, rewards and classroom standing";

            avatarPortrait=ImagineQuest.Characters.CharacterPreviewViewport.Portrait(avatarImage,snapshot.AvatarId);
            avatarFallback.gameObject.SetActive(false);
            avatarFallback.text = StringInfo.GetNextTextElement(snapshot.DisplayName).ToUpperInvariant();
            RenderLiveStatus();
        }

        private void RenderLiveStatus()
        {
            RenderPowers();
            if (!profileLoaded || liveStatus == null) return;
            if (!liveStatus.IsLocal && auth?.CurrentUser?.UserId != liveStatus.UserId) return;
            if (!liveStatus.Ready)
            {
                levelText.text = crystalsText.text = goldText.text = heartsText.text = "—";
                statusText.text = liveStatus.Connection;
                return;
            }
            var saved = liveStatus.Snapshot;
            levelText.text = "Level " + Format(saved.Level) + "  ·  " + Format(saved.Xp) + " XP";
            heartsText.text = Format(saved.Hearts);
            crystalsText.text = Format(saved.Crystals);
            goldText.text = Format(saved.Gold);
            statusText.text = liveStatus.Connection;
        }

        private static string Format(long value) { return value.ToString("N0", CultureInfo.CurrentCulture); }

        private void BuildUi()
        {
            if (font == null)
            {
                var loader = GetComponent<StudentClassLoader>();
                if (loader != null) font = loader.cardFont;
            }
            panel = Rect("StudentDashboardStatus", transform, new Vector2(0.1f, 0.79f), new Vector2(0.9f, 0.98f));
            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.06f, 0.055f, 0.09f, 0.94f);
            background.raycastTarget = false;

            var avatar = Rect("Avatar", panel, new Vector2(0.015f, 0.53f), new Vector2(0.075f, 0.96f));
            avatarImage = avatar.gameObject.AddComponent<Image>();
            avatarImage.preserveAspect = true;
            avatarImage.raycastTarget = false;
            avatarFallback = Text("AvatarFallback", avatar, Vector2.zero, Vector2.one, 36);
            avatarFallback.alignment = TextAlignmentOptions.Center;
            nameText = Text("StudentName", panel, new Vector2(0.09f, 0.70f), new Vector2(0.76f, 0.96f), 32);
            nameText.fontStyle = FontStyles.Bold;
            nameText.richText = false;
            statusText = Text("Status", panel, new Vector2(0.09f, 0.52f), new Vector2(0.65f, 0.70f), 18);
            statusText.color = new Color(0.88f, 0.84f, 0.74f);

            levelText = Stat("Level / XP", "Economy · Progress", 0.015f, 0.375f, new Color(0.84f, 0.73f, 1f));
            crystalsText = Stat("Crystals", "Economy · Power points", 0.385f, 0.58f, new Color(0.55f, 0.88f, 1f));
            goldText = Stat("Gold", "Economy · Coins", 0.59f, 0.775f, new Color(1f, 0.83f, 0.42f));
            heartsText = Stat("Hearts", "Teacher-controlled standing", 0.79f, 0.985f, new Color(1f, 0.65f, 0.68f));

            var refresh = Rect("RefreshStatus", panel, new Vector2(0.85f, 0.62f), new Vector2(0.985f, 0.90f));
            var refreshImage = refresh.gameObject.AddComponent<Image>();
            refreshImage.color = new Color(0.27f, 0.23f, 0.17f);
            refreshButton = refresh.gameObject.AddComponent<Button>();
            refreshButton.targetGraphic = refreshImage;
            refreshButton.onClick.AddListener(Refresh);
            var refreshLabel = Text("Label", refresh, new Vector2(0.06f, 0.05f), new Vector2(0.94f, 0.95f), 22);
            refreshLabel.text = "Refresh";
            refreshLabel.alignment = TextAlignmentOptions.Center;
            BuildPowers();
            var recap = StudentStatusView.Attach(transform, false);
            nameText.rectTransform.anchorMax = new Vector2(.56f, nameText.rectTransform.anchorMax.y);
            var recapButton = StatusUi.Button("Personal recap button", panel, "Recap", .56f, .62f, .685f, .90f, recap.OpenRecap);
            if (font != null) recapButton.GetComponentInChildren<TMP_Text>().font = font;
            var powersRect = powersButton.GetComponent<RectTransform>();
            powersRect.anchorMin = new Vector2(.70f, .62f); powersRect.anchorMax = new Vector2(.825f, .90f);

            // Keep the existing class list and its generated heading below the status area.
            var content = transform.Find("ContentPanel") as RectTransform;
            if (content != null)
            {
                content.anchorMax = new Vector2(content.anchorMax.x, 0.68f);
                content.offsetMin = content.offsetMax = Vector2.zero;
            }
            // The status panel must not draw over modal dialogs or the scene fade.
            var bottomBar = transform.Find("BottomBar");
            if (bottomBar != null) panel.SetSiblingIndex(bottomBar.GetSiblingIndex());
            if (bottomBar != null) powersOverlay.SetSiblingIndex(bottomBar.GetSiblingIndex());
        }

        private void BuildPowers()
        {
            powersButton = PowerButton("OpenPowers", panel,
                new Vector2(.67f, .62f), new Vector2(.82f, .90f), "Powers");
            powersOverlay = Rect("PowersOverlay", transform, Vector2.zero, Vector2.one);
            powersOverlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .78f);
            var window = Rect("PowersWindow", powersOverlay, new Vector2(.12f, .16f), new Vector2(.88f, .88f));
            window.gameObject.AddComponent<Image>().color = new Color(.06f, .055f, .09f, 1);
            var title = Text("Title", window, new Vector2(.04f, .88f), new Vector2(.74f, .97f), 32);
            title.text = "Powers";
            title.fontStyle = FontStyles.Bold;
            var close = PowerButton("ClosePowers", window, new Vector2(.79f, .88f), new Vector2(.96f, .97f), "Close");
            close.onClick.AddListener(() => {
                powersOverlay.gameObject.SetActive(false);
                powerConfirmation.gameObject.SetActive(false);
                pendingPowerId = pendingPowerRequest = null;
                powersButton.Select();
            });
            powersBalance = Text("CrystalBalance", window, new Vector2(.04f, .80f), new Vector2(.96f, .87f), 24);
            var intro = Text("Explanation", window, new Vector2(.04f, .75f), new Vector2(.96f, .80f), 18);
            intro.text = "Spend crystals on a classroom privilege, then show the receipt to your teacher.";
            for (int i = 0; i < StudentPowerCatalog.All.Count; i++)
                BuildPowerCard(window, StudentPowerCatalog.All[i], i, .53f - i * .22f);
            var footer = Text("PowerNotice", window, new Vector2(.04f, .015f), new Vector2(.96f, .075f), 16);
            footer.text = "Report Card Power can be used once per school year (September–August).";
            footer.textWrappingMode = TextWrappingModes.Normal;
            BuildPowerConfirmation();
            powersButton.onClick.AddListener(() => {
                liveStatus.Reconnect();
                powersOwner = liveStatus.UserId;
                pendingPowerId = pendingPowerRequest = null;
                powerConfirmation.gameObject.SetActive(false);
                powersOverlay.SetAsLastSibling();
                powersOverlay.gameObject.SetActive(true);
                RenderPowers();
                close.Select();
            });
            powersOverlay.gameObject.SetActive(false);
        }

        private void BuildPowerCard(Transform parent, StudentPower power, int index, float bottom)
        {
            var card = Rect(power.Name, parent, new Vector2(.04f, bottom), new Vector2(.96f, bottom + .20f));
            card.gameObject.AddComponent<Image>().color = new Color(.13f, .11f, .19f, 1);
            var heading = Text("Name", card, new Vector2(.025f, .65f), new Vector2(.66f, .97f), 24);
            heading.text = power.Name;
            heading.fontStyle = FontStyles.Bold;
            var detail = Text("Description", card, new Vector2(.025f, .28f), new Vector2(.66f, .65f), 18);
            detail.text = power.Description;
            detail.textWrappingMode = TextWrappingModes.Normal;
            powerStates[index] = Text("State", card, new Vector2(.025f, .03f), new Vector2(.45f, .28f), 16);
            powerStates[index].color = new Color(.84f, .73f, 1);
            var price = Text("Cost", card, new Vector2(.70f, .62f), new Vector2(.975f, .94f), 18);
            price.text = power.CrystalCost + " crystals";
            price.alignment = TextAlignmentOptions.Center;
            powerUseButtons[index] = PowerButton("UsePower", card, new Vector2(.70f, .12f), new Vector2(.975f, .53f), "Use Power");
            powerUseButtons[index].onClick.AddListener(() => BeginPowerUse(power.Id));
            powerReceiptButtons[index] = PowerButton("LastReceipt", card, new Vector2(.46f, .035f), new Vector2(.66f, .27f), "Last receipt");
            powerReceiptButtons[index].GetComponentInChildren<TMP_Text>().fontSize = 15;
            powerReceiptButtons[index].onClick.AddListener(() => {
                liveStatus.Reconnect();
                if (liveStatus.UserId != powersOwner) return;
                var use = liveStatus.LastPowerUse(power.Id);
                if (use != null) ShowPowerReceipt(use);
            });
        }

        private void BuildPowerConfirmation()
        {
            powerConfirmation = Rect("PowerConfirmation", powersOverlay, Vector2.zero, Vector2.one);
            powerConfirmation.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .8f);
            var card = Rect("ConfirmationCard", powerConfirmation, new Vector2(.25f, .25f), new Vector2(.75f, .75f));
            card.gameObject.AddComponent<Image>().color = new Color(.10f, .085f, .14f, 1);
            powerConfirmationTitle = Text("Title", card, new Vector2(.06f, .79f), new Vector2(.94f, .95f), 28);
            powerConfirmationText = Text("Details", card, new Vector2(.06f, .23f), new Vector2(.94f, .78f), 21);
            powerConfirmationText.richText = false;
            powerConfirmationText.textWrappingMode = TextWrappingModes.Normal;
            powerConfirmationText.enableAutoSizing = true;
            powerConfirmationText.fontSizeMin = 16;
            powerConfirmationText.fontSizeMax = 21;
            cancelPowerButton = PowerButton("CancelPower", card, new Vector2(.06f, .06f), new Vector2(.40f, .18f), "Cancel");
            cancelPowerButton.onClick.AddListener(() => {
                if (redeemingPower) return;
                pendingPowerId = pendingPowerRequest = null;
                powerConfirmation.gameObject.SetActive(false);
            });
            confirmPowerButton = PowerButton("ConfirmPower", card, new Vector2(.45f, .06f), new Vector2(.94f, .18f), "Use Power");
            confirmPowerButton.onClick.AddListener(ConfirmPowerUse);
            powerConfirmation.gameObject.SetActive(false);
        }

        private void RenderPowers()
        {
            if (powersBalance == null || liveStatus == null) return;
            if (powersOwner != null && liveStatus.UserId != powersOwner)
            {
                powersOwner = pendingPowerId = pendingPowerRequest = null;
                powerConfirmation.gameObject.SetActive(false);
                powersOverlay.gameObject.SetActive(false);
            }
            bool available = liveStatus.Ready && liveStatus.IsLocal;
            powersBalance.text = liveStatus.Ready ? "Balance · " + Format(liveStatus.Snapshot.Crystals) + " crystals" : "Loading your crystals...";
            for (int i = 0; i < StudentPowerCatalog.All.Count; i++)
            {
                var power = StudentPowerCatalog.All[i];
                string reason = available ? StudentPowerCatalog.UnavailableReason(power, liveStatus.Snapshot.Crystals, liveStatus.PowerUses, DateTime.Now)
                    : "Saved balance unavailable";
                powerStates[i].text = reason ?? "Available";
                powerUseButtons[i].interactable = reason == null && !redeemingPower;
                powerReceiptButtons[i].gameObject.SetActive(available && liveStatus.LastPowerUse(power.Id) != null);
            }
        }

        private void BeginPowerUse(string powerId)
        {
            if (redeemingPower) return;
            liveStatus.Reconnect();
            if (!liveStatus.Ready || !liveStatus.IsLocal || liveStatus.UserId != powersOwner) return;
            var power = StudentPowerCatalog.Find(powerId);
            if (StudentPowerCatalog.UnavailableReason(power, liveStatus.Snapshot.Crystals, liveStatus.PowerUses, DateTime.Now) != null)
            { RenderPowers(); return; }
            pendingPowerId = powerId;
            pendingPowerRequest = Guid.NewGuid().ToString("N");
            powerConfirmationTitle.text = "Use " + power.Name + "?";
            powerConfirmationText.text = power.Description + "\n\nSpend " + power.CrystalCost + " crystals. Your balance will be " +
                Format(liveStatus.Snapshot.Crystals - power.CrystalCost) + " crystals.";
            confirmPowerButton.gameObject.SetActive(true);
            confirmPowerButton.GetComponentInChildren<TMP_Text>().text = "Use for " + power.CrystalCost + " crystals";
            cancelPowerButton.GetComponentInChildren<TMP_Text>().text = "Cancel";
            powerConfirmation.gameObject.SetActive(true);
            cancelPowerButton.Select();
        }

        private void ConfirmPowerUse()
        {
            if (redeemingPower || pendingPowerId == null || pendingPowerRequest == null) return;
            redeemingPower = true;
            confirmPowerButton.interactable = false;
            try
            {
                if (liveStatus.TryUsePower(powersOwner, pendingPowerRequest, pendingPowerId, out var use, out string error))
                {
                    pendingPowerId = pendingPowerRequest = null;
                    ShowPowerReceipt(use);
                }
                else
                {
                    powerConfirmationText.text = error;
                    liveStatus.Reconnect();
                }
            }
            finally
            {
                redeemingPower = false;
                confirmPowerButton.interactable = true;
                RenderPowers();
            }
        }

        private void ShowPowerReceipt(LocalPowerUse use)
        {
            var power = StudentPowerCatalog.Find(use.powerId);
            powerConfirmationTitle.text = power.Name + " used";
            powerConfirmationText.text = nameText.text + "\n" + power.Description + "\n\n" +
                use.crystalCost + " crystals spent · " + DateTimeOffset.FromUnixTimeSeconds(use.unixSeconds).ToLocalTime().ToString("MMM d, yyyy h:mm tt") +
                "\nReceipt " + use.requestId.Substring(0, Math.Min(8, use.requestId.Length)) +
                "\n\nShow this receipt to your teacher.";
            confirmPowerButton.gameObject.SetActive(false);
            cancelPowerButton.GetComponentInChildren<TMP_Text>().text = "Done";
            powerConfirmation.gameObject.SetActive(true);
            cancelPowerButton.Select();
        }

        private Button PowerButton(string name, Transform parent, Vector2 min, Vector2 max, string caption)
        {
            var rect = Rect(name, parent, min, max);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(.27f, .23f, .17f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var label = Text("Label", rect, new Vector2(.04f, .05f), new Vector2(.96f, .95f), 20);
            label.text = caption;
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }

        private TMP_Text Stat(string label, string caption, float left, float right, Color accent)
        {
            var card = Rect(label, panel, new Vector2(left, 0.05f), new Vector2(right, 0.47f));
            var image = card.gameObject.AddComponent<Image>();
            image.color = new Color(accent.r * 0.15f, accent.g * 0.15f, accent.b * 0.15f, 1f);
            image.raycastTarget = false;
            var heading = Text("Label", card, new Vector2(0.04f, 0.69f), new Vector2(0.96f, 0.97f), 18);
            heading.text = label;
            heading.color = accent;
            var value = Text("Value", card, new Vector2(0.04f, 0.27f), new Vector2(0.96f, 0.72f), 28);
            value.fontStyle = FontStyles.Bold;
            var hint = Text("Caption", card, new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.28f), 14);
            hint.text = caption;
            hint.color = accent;
            return value;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private TMP_Text Text(string name, Transform parent, Vector2 min, Vector2 max, float size)
        {
            var text = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Min(12f, size);
            text.enableAutoSizing = true;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.color = new Color(1f, 0.97f, 0.88f);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            return text;
        }
    }
}

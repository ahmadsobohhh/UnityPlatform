// Script: StudentProfilePage
// Path: Assets/Scripts/Student/Profile/StudentProfilePage.cs
// Purpose: Loads and displays student profile data and profile actions.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ImagineQuest.Student;
using UnityEngine;
using UnityEngine.UI;
using Firebase.Auth;
using Firebase.Firestore;
using TMPro;

public class StudentProfilePage : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image avatarImage;
    [SerializeField] private TMP_Text usernameText;
    [SerializeField] private TMP_Text profileTitleText;
    [SerializeField] private TMP_Text classNameText;
    [SerializeField] private TMP_Text memberSinceText;
    [SerializeField] private TMP_Text classesJoinedText;
    [SerializeField] private TMP_Text totalXpText;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private Image xpBarFill;
    [SerializeField] private Color xpBarColor = new Color(0.1f, 1f, 0.2f, 1f);
    [SerializeField] private float profileTitleAboveCardOffset = 24f;
    [SerializeField] private Button backButton;
    [SerializeField] private Button signOutButton;
    [SerializeField] private CanvasGroup uiGroup;

    [Header("Avatar Sprites")]
    [SerializeField] private Sprite[] avatarSprites;
    [SerializeField] private string[] avatarIds;

    // Runtime-built "Adventurer stats" card (the scene is not edited; everything below is created in code).
    private StudentStatusService statsStatus;
    private RectTransform statsCard;
    private RectTransform statsXpFill;
    private TMP_Text statsLevel, statsXpTotal, statsXpCaption, statsHearts, statsCrystals, statsGold;
    private TMP_Text statsRecords, statsActivity, statsConnection;
    private int statsClassLevel = 1;
    private readonly List<string> statsCloudRecords = new List<string>();
    private bool statsCloudRecordsLoaded;

    private void Start()
    {
        var editorCanvas=GetComponentInParent<Canvas>();
        if(editorCanvas!=null)
        {
            var appearanceButton = ImagineQuest.Student.StatusUi.Button("Edit 3D appearance",editorCanvas.transform,"EDIT APPEARANCE",.36f,.025f,.64f,.085f,
                ()=>ImagineQuest.Characters.AppearanceEditorRoute.Open("StudentProfile"));
            if (usernameText != null) appearanceButton.GetComponentInChildren<TMP_Text>().font = usernameText.font;
            BuildStatsCard(editorCanvas.transform);
        }
        statsStatus = StudentStatusService.GetOrCreate();
        statsStatus.Changed += RenderStats;
        RenderStats();
        if (AudioManager.Instance != null)
            AudioManager.Instance.EnsureMusicPlaying();

        EnsureProfileTitleLayout();

        if (backButton != null)
            backButton.onClick.AddListener(() => SceneTransition.LoadScene("StudentHub"));
        if (signOutButton != null)
            signOutButton.onClick.AddListener(SignOut);

        StartCoroutine(LoadProfile());
    }

    private void EnsureProfileTitleLayout()
    {
        if (profileTitleText == null)
        {
            foreach (var tmp in GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp != null && (tmp.name == "TitleTxt" || tmp.text == "Your Profile"))
                {
                    profileTitleText = tmp;
                    break;
                }
            }
        }

        if (profileTitleText == null)
            return;

        var rt = profileTitleText.rectTransform;
        var parentRt = rt.parent as RectTransform;
        RectTransform cardRt = FindRectTransformByName("ProfileCard");

        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(480f, 70f);

        if (parentRt != null && cardRt != null)
        {
            Canvas canvas = parentRt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

            Vector3 cardTopWorld = cardRt.TransformPoint(new Vector3(0f, cardRt.rect.yMax, 0f));
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, cardTopWorld);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, screen, cam, out Vector2 localPoint))
            {
                rt.anchoredPosition = new Vector2(localPoint.x, localPoint.y + profileTitleAboveCardOffset);
            }
        }

        profileTitleText.alignment = TextAlignmentOptions.Center;
        profileTitleText.enableWordWrapping = false;
        profileTitleText.transform.SetAsLastSibling();
    }

    private RectTransform FindRectTransformByName(string targetName)
    {
        foreach (RectTransform r in GetComponentsInChildren<RectTransform>(true))
        {
            if (r != null && r.name == targetName)
                return r;
        }

        return null;
    }

    private IEnumerator LoadProfile()
    {
        if (uiGroup != null) uiGroup.alpha = 0f;

        var auth = FirebaseAuth.DefaultInstance;
        var db = FirebaseFirestore.DefaultInstance;
        var user = auth.CurrentUser;

        if (user == null) { Debug.LogError("No user signed in."); yield break; }

        var userDocTask = db.Collection("users").Document(user.UserId).GetSnapshotAsync();
        yield return new WaitUntil(() => userDocTask.IsCompleted);

        if (userDocTask.IsFaulted || !userDocTask.Result.Exists)
        {
            Debug.LogError("Failed to load profile.");
            yield break;
        }

        var snap = userDocTask.Result;

        string username = snap.ContainsField("username") ? snap.GetValue<string>("username") : "Player";
        string charClass = snap.ContainsField("characterClass") ? snap.GetValue<string>("characterClass") : "";
        string charColor = snap.ContainsField("characterColor") ? snap.GetValue<string>("characterColor") : "FFFFFF";
        string avatarId = snap.ContainsField("avatarId") ? snap.GetValue<string>("avatarId") : "";

        if (usernameText != null) usernameText.text = username;
        if (classNameText != null) classNameText.text = string.IsNullOrEmpty(charClass) ? "No Class" : charClass;

        if (snap.ContainsField("createdAt"))
        {
            var ts = snap.GetValue<Timestamp>("createdAt");
            if (memberSinceText != null)
                memberSinceText.text = "Member since " + ts.ToDateTime().ToString("MMM yyyy");
        }
        else if (memberSinceText != null)
        {
            memberSinceText.text = "";
        }

        SetAvatar(avatarId, charColor);

        // Fetch classes joined + aggregate stats
        var classesTask = db.Collection("users").Document(user.UserId)
            .Collection("classes").GetSnapshotAsync();
        yield return new WaitUntil(() => classesTask.IsCompleted);

        int classCount = 0;
        var classIds = new List<string>();
        if (!classesTask.IsFaulted && classesTask.Result != null)
        {
            classCount = classesTask.Result.Count;
            foreach (var doc in classesTask.Result.Documents)
                classIds.Add(doc.Id);
        }

        if (classesJoinedText != null)
            classesJoinedText.text = classCount.ToString();

        int totalXp = 0;
        int maxLevel = 1;
        foreach (string classId in classIds)
        {
            var memberTask = db.Collection("classes").Document(classId)
                .Collection("members").Document(user.UserId).GetSnapshotAsync();
            yield return new WaitUntil(() => memberTask.IsCompleted);

            if (!memberTask.IsFaulted && memberTask.Result != null && memberTask.Result.Exists)
            {
                var m = memberTask.Result;
                if (m.ContainsField("xp")) totalXp += m.GetValue<int>("xp");
                if (m.ContainsField("level"))
                {
                    int lvl = m.GetValue<int>("level");
                    if (lvl > maxLevel) maxLevel = lvl;
                }
            }
        }

        if (totalXpText != null) totalXpText.text = totalXp.ToString();
        if (levelText != null) levelText.text = maxLevel.ToString();
        statsClassLevel = maxLevel;

        // Display-only quest records (owner-readable per firestore.rules: users/{uid}/questProgress).
        var questTask = db.Collection("users").Document(user.UserId).Collection("questProgress").GetSnapshotAsync();
        yield return new WaitUntil(() => questTask.IsCompleted);
        statsCloudRecords.Clear();
        if (!questTask.IsFaulted && !questTask.IsCanceled && questTask.Result != null)
        {
            foreach (var doc in questTask.Result.Documents)
            {
                var data = doc.ToDictionary();
                bool done = data.TryGetValue("completed", out var completed) && completed is bool flag && flag;
                long steps = data.TryGetValue("completedChallenges", out var count) && count is long n ? n : 0;
                statsCloudRecords.Add(PrettyQuestName(doc.Id) + ": " + (done ? "completed" :
                    steps > 0 ? steps + " challenge" + (steps == 1 ? "" : "s") + " done" : "started"));
            }
        }
        statsCloudRecordsLoaded = true;
        RenderStats();

        if (xpBarFill != null)
        {
            xpBarFill.color = xpBarColor;
            int xpForNext = maxLevel * 100;
            int currentLevelXp = totalXp % xpForNext;
            xpBarFill.fillAmount = Mathf.Clamp01((float)currentLevelXp / xpForNext);
        }

        // Fade in
        if (uiGroup != null)
        {
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                uiGroup.alpha = Mathf.Clamp01(t / 0.5f);
                yield return null;
            }
            uiGroup.alpha = 1f;
        }
    }

    private void OnDestroy()
    {
        if (statsStatus != null) statsStatus.Changed -= RenderStats;
    }

    // ---------- Adventurer stats card ----------

    /// <summary>
    /// Self-contained card on the right side of the profile canvas showing the same balances as the hub
    /// dashboard (StudentStatusService: wallet + teacher standing, or the device save in local mode)
    /// plus quest records and recent activity.
    /// </summary>
    private void BuildStatsCard(Transform canvas)
    {
        TMP_FontAsset headingFont = usernameText != null ? usernameText.font : null;
        statsCard = StatusUi.Panel("Adventurer stats card", canvas, .735f, .12f, .985f, .88f,
            new Color(StatusUi.Ink.r, StatusUi.Ink.g, StatusUi.Ink.b, .86f), true);
        var outline = statsCard.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(StatusUi.Gold.r, StatusUi.Gold.g, StatusUi.Gold.b, .45f);
        outline.effectDistance = new Vector2(2f, -2f);

        var title = StatusUi.Label("Title", statsCard, "ADVENTURER STATS", .06f, .92f, .94f, .985f, 26, StatusUi.Gold);
        if (headingFont != null) title.font = headingFont;

        statsLevel = StatusUi.Label("Level", statsCard, "Level —", .06f, .845f, .6f, .915f, 30, StatusUi.Cream);
        statsLevel.fontStyle = FontStyles.Bold;
        statsXpTotal = StatusUi.Label("XP total", statsCard, "— XP", .45f, .845f, .94f, .915f, 24, StatusUi.Teal);
        statsXpTotal.alignment = TextAlignmentOptions.MidlineRight;

        var track = StatusUi.Panel("XP track", statsCard, .06f, .805f, .94f, .835f, new Color(.16f, .2f, .26f, 1f));
        statsXpFill = StatusUi.Panel("XP fill", track, 0f, 0f, 0f, 1f, xpBarColor);
        statsXpCaption = StatusUi.Label("XP caption", statsCard, "", .06f, .755f, .94f, .80f, 17, StatusUi.Muted);

        statsHearts = StatTile("Hearts", .06f, StatusUi.Rose);
        statsCrystals = StatTile("Crystals", .37f, new Color(.55f, .88f, 1f));
        statsGold = StatTile("Gold", .68f, StatusUi.Gold);
        StatusUi.Label("Hearts note", statsCard, "Hearts are your classroom standing (out of " + StudentStanding.StartingHearts + ").",
            .06f, .535f, .94f, .58f, 15, StatusUi.Muted);

        var recordsHeader = StatusUi.Label("Records header", statsCard, "QUEST RECORDS", .06f, .475f, .94f, .525f, 20, StatusUi.Gold);
        if (headingFont != null) recordsHeader.font = headingFont;
        statsRecords = StatusUi.Label("Records", statsCard, "", .06f, .30f, .94f, .475f, 17, StatusUi.Cream);
        statsRecords.alignment = TextAlignmentOptions.TopLeft;

        var activityHeader = StatusUi.Label("Activity header", statsCard, "RECENT ACTIVITY", .06f, .245f, .94f, .29f, 20, StatusUi.Gold);
        if (headingFont != null) activityHeader.font = headingFont;
        statsActivity = StatusUi.Label("Activity", statsCard, "", .06f, .075f, .94f, .245f, 16, StatusUi.Cream);
        statsActivity.alignment = TextAlignmentOptions.TopLeft;
        statsConnection = StatusUi.Label("Connection", statsCard, "", .06f, .015f, .94f, .07f, 14, StatusUi.Muted);
    }

    private TMP_Text StatTile(string caption, float x, Color accent)
    {
        var tile = StatusUi.Panel(caption + " tile", statsCard, x, .59f, x + .26f, .735f, StatusUi.Card);
        var value = StatusUi.Label("Value", tile, "—", .05f, .38f, .95f, .95f, 30, accent);
        value.alignment = TextAlignmentOptions.Center;
        value.fontStyle = FontStyles.Bold;
        var label = StatusUi.Label("Caption", tile, caption, .05f, .05f, .95f, .4f, 16, StatusUi.Muted);
        label.alignment = TextAlignmentOptions.Center;
        return value;
    }

    private void RenderStats()
    {
        if (statsCard == null || statsStatus == null) return;
        statsConnection.text = statsStatus.Connection;
        var saved = statsStatus.Ready ? statsStatus.Snapshot : null;
        if (saved == null)
        {
            statsLevel.text = "Level —";
            statsXpTotal.text = "— XP";
            statsXpCaption.text = "Loading your progress...";
            statsHearts.text = statsCrystals.text = statsGold.text = "—";
            SetStatsXpFill(0f);
        }
        else
        {
            // Wallet level, or the class-member level this page already loads if that is higher.
            long level = Math.Max(saved.Level, statsClassLevel);
            // Same progress rule as this page's existing XP bar: Level × 100 XP per level band.
            long band = Math.Max(1, level * 100);
            long into = saved.Xp % band;
            statsLevel.text = "Level " + Format(level);
            statsXpTotal.text = Format(saved.Xp) + " XP";
            statsXpCaption.text = Format(into) + " / " + Format(band) + " XP toward Level " + Format(level + 1);
            SetStatsXpFill((float)into / band);
            statsHearts.text = Format(saved.Hearts);
            statsCrystals.text = Format(saved.Crystals);
            statsGold.text = Format(saved.Gold);
        }
        statsRecords.text = QuestRecordsText();
        statsActivity.text = ActivityText();
    }

    private void SetStatsXpFill(float amount)
    {
        if (statsXpFill == null) return;
        statsXpFill.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
        statsXpFill.offsetMin = statsXpFill.offsetMax = Vector2.zero;
    }

    private string QuestRecordsText()
    {
        var lines = new List<string>();
        if (statsStatus.IsLocal && statsStatus.Ready && !string.IsNullOrEmpty(statsStatus.UserId))
        {
            try
            {
                // Read-only look at the device save that StudentStatusService already created for this student.
                var save = new LocalStudentStatusStore(StudentStatusService.DefaultLocalDirectory).Load(statsStatus.UserId);
                int cinderRuns = 0, delivered = 0;
                var crafts = new HashSet<string>();
                foreach (string receipt in save.receipts)
                {
                    if (receipt.StartsWith("reward/cinder-quay/", StringComparison.Ordinal)) cinderRuns++;
                    else if (receipt.StartsWith("reward/workshop/", StringComparison.Ordinal))
                    {
                        if (receipt.EndsWith("/delivery", StringComparison.Ordinal)) delivered++;
                        int craft = receipt.IndexOf("/craft/", StringComparison.Ordinal);
                        if (craft >= 0) crafts.Add(receipt.Substring(craft));
                    }
                }
                if (cinderRuns > 0)
                    lines.Add("Cinder Quay: Tidekeeper recovered " + cinderRuns + (cinderRuns == 1 ? " time" : " times"));
                if (crafts.Count > 0 || delivered > 0)
                    lines.Add("The Aurora's Repair: " + crafts.Count + "/3 crafts mastered" + (delivered > 0 ? " - repair kit delivered" : ""));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[StudentProfile] Could not read local quest records: " + exception.Message);
            }
        }
        lines.AddRange(statsCloudRecords);
        if (lines.Count == 0)
            return statsStatus.IsLocal || statsCloudRecordsLoaded ? "No quest records yet. Finish a quest to see it here!" : "Loading quest records...";
        if (lines.Count > 5) lines.RemoveRange(5, lines.Count - 5);
        return "- " + string.Join("\n- ", lines);
    }

    private string ActivityText()
    {
        var activity = statsStatus.Activity;
        if (activity.Count == 0) return statsStatus.HistoryStatus;
        var builder = new StringBuilder();
        for (int i = 0; i < activity.Count && i < 4; i++)
        {
            var item = activity[i];
            if (builder.Length > 0) builder.Append('\n');
            builder.Append("- ").Append(string.IsNullOrEmpty(item.Title) ? "Progress updated" : item.Title);
            var deltas = new List<string>();
            if (item.Xp != 0) deltas.Add((item.Xp > 0 ? "+" : "") + Format(item.Xp) + " XP");
            if (item.Crystals != 0) deltas.Add((item.Crystals > 0 ? "+" : "") + Format(item.Crystals) + " crystals");
            if (item.Hearts != 0) deltas.Add((item.Hearts > 0 ? "+" : "") + Format(item.Hearts) + " hearts");
            if (deltas.Count > 0) builder.Append("  (").Append(string.Join(", ", deltas)).Append(')');
        }
        return builder.ToString();
    }

    private static string PrettyQuestName(string questId)
    {
        if (string.IsNullOrWhiteSpace(questId)) return "Quest";
        var words = questId.Replace('_', ' ').Replace('-', ' ').Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
            words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
        return string.Join(" ", words);
    }

    private static string Format(long value) { return value.ToString("N0", CultureInfo.CurrentCulture); }

    private void SetAvatar(string avatarId, string hexColor)
    {
        if (avatarImage == null) return;
        ImagineQuest.Characters.CharacterPreviewViewport.Portrait(avatarImage,avatarId);
    }

    private void SignOut()
    {
        ClassSelection.ClearForSignOut();
        FirebaseAuth.DefaultInstance.SignOut();
        Debug.Log("User signed out");
        SceneTransition.LoadScene("WelcomePage");
    }
}



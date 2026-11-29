using System.Collections;
using System.Collections.Generic;
using Firebase.Auth;
using Firebase.Firestore;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay
{
    /// <summary>
    /// Student-facing arena entry shown only after a learner opens a class.
    /// </summary>
    public sealed class StudentQuestLobby : MonoBehaviour
    {
        private Button playButton;
        private TMP_Text buttonLabel;
        private TMP_Text statusLabel;
        private QuestLauncher launcher;
        private GameObject runtimeCard;
        private string requestUserId;

        private void Start()
        {
            if (SceneManager.GetActiveScene().name == "StudentHub")
            {
                HideLegacyHubLaunchButton();
                return;
            }

            launcher = GetComponent<QuestLauncher>() ?? gameObject.AddComponent<QuestLauncher>();
            BuildUi();
            StartCoroutine(RefreshRoutine());
        }

        private static void HideLegacyHubLaunchButton()
        {
            var legacyButton = QuestLobbyUi.FindSceneRect("StartPirateQuestButton");
            if (legacyButton != null)
                legacyButton.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            StopAllCoroutines();
        }

        private void OnDestroy()
        {
            if (runtimeCard != null)
                Destroy(runtimeCard);
        }

        private void BuildUi()
        {
            RectTransform contentPanel = QuestLobbyUi.FindSceneRect("ContentPanel");
            Transform parent = contentPanel != null ? contentPanel : transform;
            runtimeCard = QuestLobbyUi.CreatePanel("PirateQuestLobbyCard", parent,
                new Vector2(0.66f, 0.08f), new Vector2(0.97f, 0.78f));

            var eyebrow = QuestLobbyUi.CreateText("Eyebrow", runtimeCard.transform,
                new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.94f), 17f);
            eyebrow.text = "CLASS ADVENTURES";
            eyebrow.fontStyle = FontStyles.Bold;
            eyebrow.alignment = TextAlignmentOptions.MidlineLeft;
            eyebrow.color = QuestLobbyUi.MutedGold;

            var title = QuestLobbyUi.CreateText("Title", runtimeCard.transform,
                new Vector2(0.08f, 0.61f), new Vector2(0.92f, 0.82f), 27f);
            title.text = "Quest Arena";
            title.fontStyle = FontStyles.Bold;
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.color = QuestLobbyUi.Cream;

            statusLabel = QuestLobbyUi.CreateText("Status", runtimeCard.transform,
                new Vector2(0.08f, 0.29f), new Vector2(0.92f, 0.58f), 19f);
            statusLabel.alignment = TextAlignmentOptions.TopLeft;
            statusLabel.textWrappingMode = TextWrappingModes.Normal;
            statusLabel.color = new Color(0.90f, 0.84f, 0.72f, 0.94f);

            playButton = QuestLobbyUi.CreateButton("PlayPirateQuestButton", runtimeCard.transform,
                "ENTER ARENA", new Vector2(0.08f, 0.07f), new Vector2(0.92f, 0.23f));
            buttonLabel = playButton.GetComponentInChildren<TMP_Text>();
            playButton.onClick.AddListener(() => launcher.LaunchPirateQuest());
        }

        private IEnumerator RefreshRoutine()
        {
            var user = FirebaseAuth.DefaultInstance.CurrentUser;
            requestUserId = user != null ? user.UserId : string.Empty;
            if (string.IsNullOrWhiteSpace(requestUserId))
            {
                SetLocked("Sign in to view your assigned quest.", "SIGN IN TO PLAY");
                yield break;
            }

            string classId = ClassSelection.CurrentClassId;
            if (string.IsNullOrWhiteSpace(classId))
                classId = PlayerPrefs.GetString("SelectedClassId", string.Empty);
            if (string.IsNullOrWhiteSpace(classId))
            {
                SetLocked("Choose a class to see its assigned quest.", "SELECT A CLASS");
                yield break;
            }

            if (!SessionStillMatches())
                yield break;
            if (statusLabel != null)
                statusLabel.text = "Explore the ship and choose a quest at the glowing chart table. Your teacher controls which quests are available.";
            if (buttonLabel != null)
                buttonLabel.text = "ENTER ARENA";
            if (playButton != null)
                playButton.interactable = true;
        }

        private bool SessionStillMatches()
        {
            var current = FirebaseAuth.DefaultInstance.CurrentUser;
            return current != null && current.UserId == requestUserId && isActiveAndEnabled;
        }

        private void SetLocked(string message, string buttonText)
        {
            if (statusLabel != null)
                statusLabel.text = message;
            if (buttonLabel != null)
                buttonLabel.text = buttonText;
            if (playButton != null)
                playButton.interactable = false;

        }
    }

    /// <summary>
    /// Teacher assignment control integrated into the class command deck.
    /// </summary>
    public sealed class TeacherQuestLobby : MonoBehaviour
    {
        internal const string AssignmentId = "cinder-quay";
        internal const string QuestDefinitionId = "cinder-quay";

        private TMP_Text statusLabel;
        private Button toggleButton;
        private Button editQuestionsButton;
        private TMP_Text toggleLabel;
        private GameObject runtimeCard;
        private bool unlocked;
        private string classId;
        private string requestUserId;

        private void Start()
        {
            BuildUi();
            StartCoroutine(RefreshRoutine());
        }

        private void OnDisable()
        {
            StopAllCoroutines();
        }

        private void OnDestroy()
        {
            if (runtimeCard != null)
                Destroy(runtimeCard);
        }

        private void BuildUi()
        {
            RectTransform classPanel = QuestLobbyUi.FindSceneRect("StudentListPanel");
            Transform parent = classPanel != null ? classPanel : transform;
            runtimeCard = QuestLobbyUi.CreatePanel("TeacherQuestControl", parent,
                new Vector2(0.65f, 0.13f), new Vector2(0.96f, 0.73f));

            var eyebrow = QuestLobbyUi.CreateText("Eyebrow", runtimeCard.transform,
                new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.94f), 17f);
            eyebrow.text = "SELECT CLASS QUESTS";
            eyebrow.fontStyle = FontStyles.Bold;
            eyebrow.alignment = TextAlignmentOptions.MidlineLeft;
            eyebrow.color = QuestLobbyUi.MutedGold;

            var title = QuestLobbyUi.CreateText("Title", runtimeCard.transform,
                new Vector2(0.08f, 0.61f), new Vector2(0.92f, 0.82f), 27f);
            title.text = "Cinder Quay";
            title.fontStyle = FontStyles.Bold;
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.color = QuestLobbyUi.Cream;

            statusLabel = QuestLobbyUi.CreateText("Status", runtimeCard.transform,
                new Vector2(0.08f, 0.40f), new Vector2(0.92f, 0.59f), 18f);
            statusLabel.alignment = TextAlignmentOptions.TopLeft;
            statusLabel.textWrappingMode = TextWrappingModes.Normal;
            statusLabel.color = new Color(0.90f, 0.84f, 0.72f, 0.94f);

            toggleButton = QuestLobbyUi.CreateButton("TogglePirateQuestButton", runtimeCard.transform,
                "LOADING QUEST", new Vector2(0.08f, 0.23f), new Vector2(0.92f, 0.37f));
            toggleLabel = toggleButton.GetComponentInChildren<TMP_Text>();
            toggleButton.onClick.AddListener(() => StartCoroutine(ToggleRoutine()));
            editQuestionsButton = QuestLobbyUi.CreateButton("Edit Cinder Quay Questions", runtimeCard.transform,
                "EDIT QUESTIONS", new Vector2(.08f, .06f), new Vector2(.92f, .20f));
            editQuestionsButton.interactable = false;
            editQuestionsButton.onClick.AddListener(() => {
                var editor = GetComponent<CinderQuayQuestionEditor>() ?? gameObject.AddComponent<CinderQuayQuestionEditor>();
                editor.Open(classId);
            });
        }

        private IEnumerator RefreshRoutine()
        {
            var user = FirebaseAuth.DefaultInstance.CurrentUser;
            requestUserId = user != null ? user.UserId : string.Empty;
            if (string.IsNullOrWhiteSpace(requestUserId))
            {
                SetUnavailable("Sign in as the class teacher to manage quests.");
                yield break;
            }

            classId = ClassSelection.CurrentClassId;
            if (string.IsNullOrWhiteSpace(classId))
                classId = PlayerPrefs.GetString("SelectedClassId", string.Empty);
            if (string.IsNullOrWhiteSpace(classId))
            {
                SetUnavailable("Select a class before managing its quest.");
                yield break;
            }

            statusLabel.text = "Checking the current assignment...";
            toggleButton.interactable = false;
            var task = FirebaseFirestore.DefaultInstance.Collection("classes").Document(classId)
                .Collection("questAssignments").Document(AssignmentId).GetSnapshotAsync(Source.Server);
            yield return new WaitUntil(() => task.IsCompleted);

            if (!SessionStillMatches())
                yield break;

            if (task.IsFaulted || task.IsCanceled)
            {
                Debug.LogError("[TeacherQuestLobby] Could not read class quest assignment: " + task.Exception);
                SetUnavailable("Quest permissions need to be published to Firebase.");
                yield break;
            }

            unlocked = IsSelected(task.Result.Exists ? task.Result.ToDictionary() : null);
            Render();
        }

        private IEnumerator ToggleRoutine()
        {
            if (string.IsNullOrWhiteSpace(classId))
                yield break;

            toggleButton.interactable = false;
            editQuestionsButton.interactable = false;
            var user = FirebaseAuth.DefaultInstance.CurrentUser;
            if (user == null || user.UserId != requestUserId)
            {
                SetUnavailable("Sign in as the class teacher to manage quests.");
                yield break;
            }

            var ownerTask = FirebaseFirestore.DefaultInstance.Collection("classes").Document(classId)
                .GetSnapshotAsync();
            yield return new WaitUntil(() => ownerTask.IsCompleted);
            if (!SessionStillMatches())
                yield break;

            if (ownerTask.IsFaulted || ownerTask.IsCanceled || !ownerTask.Result.Exists ||
                !ownerTask.Result.ContainsField("ownerUid") ||
                ownerTask.Result.GetValue<string>("ownerUid") != user.UserId)
            {
                Debug.LogError("[TeacherQuestLobby] The current account could not verify ownership of " + classId + ".");
                SetUnavailable("Only this class's teacher can manage its quest.");
                yield break;
            }

            bool nextState = !unlocked;
            var payload = new Dictionary<string, object>
            {
                { "questId", QuestDefinitionId },
                { "title", "Cinder Quay" },
                { "questDefinitionId", QuestDefinitionId },
                { "questVersion", "1.0.0" },
                { "assignmentId", AssignmentId },
                { "state", nextState ? "open" : "draft" },
                { "isUnlocked", nextState },
                { "updatedAt", Timestamp.GetCurrentTimestamp() },
                { "updatedBy", user.UserId }
            };
            var task = FirebaseFirestore.DefaultInstance.Collection("classes").Document(classId)
                .Collection("questAssignments").Document(AssignmentId).SetAsync(payload, SetOptions.MergeAll);
            yield return new WaitUntil(() => task.IsCompleted);

            if (!SessionStillMatches())
                yield break;

            if (task.IsFaulted || task.IsCanceled)
            {
                Debug.LogError("[TeacherQuestLobby] Could not update class quest assignment: " + task.Exception);
                SetUnavailable("The quest could not be updated. Check Firebase permissions.");
                yield break;
            }

            unlocked = nextState;
            Render();
        }

        private bool SessionStillMatches()
        {
            var current = FirebaseAuth.DefaultInstance.CurrentUser;
            return current != null && current.UserId == requestUserId && isActiveAndEnabled;
        }

        internal static bool IsSelected(Dictionary<string, object> assignment)
        {
            return assignment != null &&
                   assignment.TryGetValue("questDefinitionId", out var questId) &&
                   questId is string id && id == QuestDefinitionId &&
                   assignment.TryGetValue("state", out var state) &&
                   state is string value && value == "open" &&
                   assignment.TryGetValue("isUnlocked", out var isUnlocked) &&
                   isUnlocked is bool selected && selected;
        }

        private void Render()
        {
            editQuestionsButton.interactable = unlocked;
            if (statusLabel != null)
            {
                statusLabel.text = unlocked
                    ? "Selected for this class. Students can play this quest from the arena's chart table."
                    : "Not selected. Students can explore the arena, but this quest is unavailable until you select it.";
            }
            if (toggleLabel != null)
                toggleLabel.text = unlocked ? "DESELECT QUEST" : "SELECT QUEST";
            if (toggleButton != null)
            {
                toggleButton.interactable = true;
                toggleButton.GetComponent<Image>().color = unlocked
                    ? new Color(0.15f, 0.35f, 0.22f) : new Color(0.43f, 0.28f, 0.075f);
            }
        }

        private void SetUnavailable(string message)
        {
            if (editQuestionsButton != null) editQuestionsButton.interactable = false;
            if (statusLabel != null)
                statusLabel.text = message;
            if (toggleLabel != null)
                toggleLabel.text = "QUEST SETUP REQUIRED";
            if (toggleButton != null)
                toggleButton.interactable = false;
        }
    }

    internal static class QuestLobbyUi
    {
        private static Sprite solidSprite;

        internal static readonly Color Cream = new Color(1f, 0.95f, 0.80f, 1f);
        internal static readonly Color MutedGold = new Color(0.88f, 0.70f, 0.38f, 1f);

        internal static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
            panel.transform.SetParent(parent, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;

            var image = panel.GetComponent<Image>();
            image.sprite = GetSolidSprite();
            image.color = new Color(0.075f, 0.055f, 0.035f, 0.96f);

            var outline = panel.GetComponent<Outline>();
            outline.effectColor = new Color(0.78f, 0.60f, 0.28f, 0.65f);
            outline.effectDistance = new Vector2(2f, -2f);
            return panel;
        }

        internal static TMP_Text CreateText(string name, Transform parent, Vector2 anchorMin,
            Vector2 anchorMax, float fontSize)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            var rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;

            var text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.color = Cream;
            text.raycastTarget = false;
            return text;
        }

        internal static Button CreateButton(string name, Transform parent, string label,
            Vector2 anchorMin, Vector2 anchorMax)
        {
            var buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button),
                typeof(Outline));
            buttonObject.transform.SetParent(parent, false);
            var rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;

            var image = buttonObject.GetComponent<Image>();
            image.sprite = GetSolidSprite();
            image.color = new Color(0.43f, 0.28f, 0.075f, 1f);
            var outline = buttonObject.GetComponent<Outline>();
            outline.effectColor = new Color(0.95f, 0.78f, 0.40f, 0.56f);
            outline.effectDistance = new Vector2(1f, -1f);

            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.16f, 1.09f, 0.92f, 1f);
            colors.pressedColor = new Color(0.75f, 0.72f, 0.68f, 1f);
            colors.disabledColor = new Color(0.55f, 0.52f, 0.48f, 0.72f);
            button.colors = colors;

            var text = CreateText("Label", buttonObject.transform, Vector2.zero, Vector2.one, 17f);
            text.text = label;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Cream;
            return button;
        }

        internal static RectTransform FindSceneRect(string objectName)
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
                {
                    if (rect != null && rect.name == objectName)
                        return rect;
                }
            }

            return null;
        }

        private static Sprite GetSolidSprite()
        {
            if (solidSprite != null)
                return solidSprite;
            solidSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f));
            return solidSprite;
        }
    }
}

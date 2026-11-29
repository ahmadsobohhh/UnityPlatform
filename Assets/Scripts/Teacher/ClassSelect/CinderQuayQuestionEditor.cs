using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Auth;
using Firebase.Firestore;
using ImagineQuest.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CinderQuayQuestionEditor : MonoBehaviour
{
    private GameObject overlay;
    private TMP_InputField prompt;
    private readonly TMP_InputField[] options = new TMP_InputField[3];
    private readonly Button[] correctButtons = new Button[3];
    private readonly List<Button> tabs = new List<Button>();
    private TMP_Text heading, promptLabel, message;
    private Button save, close;
    private CinderQuayQuestions draft;
    private string classId, owner;
    private long revision;
    private int selected;
    private bool busy;

    public async void Open(string selectedClass)
    {
        if (busy) return;
        if (overlay == null) Build();
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        classId = selectedClass;
        owner = FirebaseAuth.DefaultInstance.CurrentUser?.UserId;
        draft = null;
        heading.text = "CINDER QUAY QUESTIONS";
        message.text = "Loading this class's questions...";
        SetBusy(true);
        try
        {
            if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(classId))
                throw new InvalidOperationException("Sign in as a teacher and open your class first.");
            var classRef = FirebaseFirestore.DefaultInstance.Collection("classes").Document(classId);
            var classTask = classRef.GetSnapshotAsync(Source.Server);
            var assignmentTask = classRef.Collection("questAssignments").Document(TeacherQuestLobby.AssignmentId)
                .GetSnapshotAsync(Source.Server);
            await Task.WhenAll(classTask, assignmentTask);
            if (!Current()) return;
            RequireOwner(classTask.Result, owner);
            var data = assignmentTask.Result.Exists ? assignmentTask.Result.ToDictionary() : null;
            if (!TeacherQuestLobby.IsSelected(data))
                throw new InvalidOperationException("Select Cinder Quay for this class before editing its questions.");
            draft = CinderQuayQuestions.FromDocument(data);
            revision = CinderQuayQuestions.Revision(data);
            selected = 0;
            DisplayQuestion();
            message.text = "Edit all four questions, then save. Each question has three options and one correct answer.";
        }
        catch (Exception ex)
        {
            if (this != null) message.text = ex is InvalidOperationException ? ex.Message : "Questions could not be loaded. Close and try again.";
        }
        finally { if (this != null) SetBusy(false); }
    }

    private async void Save()
    {
        if (busy || draft == null || !Current()) return;
        CaptureQuestion();
        SetBusy(true);
        message.text = "Saving questions...";
        try
        {
            var questions = draft.ToFirestore();
            string teacher = owner;
            long expectedRevision = revision;
            var db = FirebaseFirestore.DefaultInstance;
            var classRef = db.Collection("classes").Document(classId);
            var assignmentRef = classRef.Collection("questAssignments").Document(TeacherQuestLobby.AssignmentId);
            await db.RunTransactionAsync(async transaction => {
                var classroom = await transaction.GetSnapshotAsync(classRef);
                var assignment = await transaction.GetSnapshotAsync(assignmentRef);
                RequireOwner(classroom, teacher);
                var data = assignment.Exists ? assignment.ToDictionary() : null;
                if (!TeacherQuestLobby.IsSelected(data))
                    throw new InvalidOperationException("Cinder Quay is no longer selected for this class.");
                if (CinderQuayQuestions.Revision(data) != expectedRevision)
                    throw new InvalidOperationException("These questions changed in another window. Close and reopen the editor to load the latest version.");
                transaction.Update(assignmentRef, new Dictionary<string, object> {
                    { "questions", questions }, { "questionsRevision", checked(expectedRevision + 1) },
                    { "questionsUpdatedBy", teacher }, { "questionsUpdatedAt", Timestamp.GetCurrentTimestamp() }
                });
                return true;
            });
            if (!Current()) return;
            revision++;
            message.text = "Saved. Students receive these questions the next time they enter Cinder Quay.";
        }
        catch (Exception ex)
        {
            if (this != null) message.text = ex is InvalidOperationException ? ex.Message : "Questions could not be saved. Your edits are still here; try again.";
        }
        finally { if (this != null) SetBusy(false); }
    }

    private static void RequireOwner(DocumentSnapshot classroom, string teacher)
    {
        if (!classroom.Exists || !classroom.ContainsField("ownerUid") || classroom.GetValue<string>("ownerUid") != teacher)
            throw new InvalidOperationException("Only this class's teacher can edit its questions.");
    }

    private bool Current() => this != null && isActiveAndEnabled && FirebaseAuth.DefaultInstance.CurrentUser?.UserId == owner;

    private void SelectQuestion(int index)
    {
        if (busy || draft == null) return;
        CaptureQuestion();
        selected = index;
        DisplayQuestion();
    }

    private void CaptureQuestion()
    {
        var question = draft.Items[selected];
        question.Prompt = prompt.text.Trim();
        for (int i = 0; i < 3; i++) question.Options[i] = options[i].text.Trim();
    }

    private void DisplayQuestion()
    {
        var question = draft.Items[selected];
        heading.text = "CINDER QUAY  /  " + CinderQuayQuestions.Names[selected].ToUpperInvariant();
        promptLabel.text = "Question · up to " + CinderQuayQuestions.PromptLimit(selected) + " characters";
        prompt.characterLimit = CinderQuayQuestions.PromptLimit(selected);
        prompt.SetTextWithoutNotify(question.Prompt);
        for (int i = 0; i < 3; i++)
        {
            options[i].characterLimit = CinderQuayQuestions.OptionLimit(selected);
            options[i].SetTextWithoutNotify(question.Options[i]);
        }
        for (int i = 0; i < tabs.Count; i++) tabs[i].image.color = i == selected ? new Color(.35f, .27f, .12f) : new Color(.17f, .13f, .08f);
        DisplayCorrectAnswer();
    }

    private void DisplayCorrectAnswer()
    {
        for (int i = 0; i < 3; i++)
        {
            bool correct = draft.Items[selected].CorrectOption == i;
            correctButtons[i].GetComponentInChildren<TMP_Text>().text = correct ? "CORRECT ANSWER" : "MARK CORRECT";
            correctButtons[i].image.color = correct ? new Color(.15f, .35f, .22f) : new Color(.27f, .19f, .10f);
        }
    }

    private void SetBusy(bool value)
    {
        busy = value;
        bool editable = !busy && draft != null;
        prompt.interactable = editable;
        foreach (var field in options) field.interactable = editable;
        foreach (var button in correctButtons) button.interactable = editable;
        foreach (var button in tabs) button.interactable = editable;
        save.interactable = editable;
        close.interactable = !busy;
    }

    private void Build()
    {
        var canvas = GetComponentInParent<Canvas>();
        overlay = QuestLobbyUi.CreatePanel("Cinder Quay Question Editor", canvas.transform, Vector2.zero, Vector2.one);
        overlay.GetComponent<Image>().color = new Color(.02f, .015f, .01f, .92f);
        var panel = QuestLobbyUi.CreatePanel("Question Editor", overlay.transform, new Vector2(.14f, .10f), new Vector2(.86f, .90f));
        heading = Text(panel.transform, "Heading", "CINDER QUAY QUESTIONS", .04f, .91f, .96f, .97f, 27);
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            float left = .04f + i * .235f;
            var tab = QuestLobbyUi.CreateButton("Edit " + CinderQuayQuestions.Names[i], panel.transform,
                CinderQuayQuestions.Names[i].ToUpperInvariant(), new Vector2(left, .81f), new Vector2(left + .215f, .88f));
            tab.onClick.AddListener(() => SelectQuestion(index));
            tabs.Add(tab);
        }
        promptLabel = Text(panel.transform, "Question Label", "Question", .04f, .75f, .96f, .79f, 19);
        prompt = Input(panel.transform, "Question", .04f, .61f, .96f, .75f, true);
        for (int i = 0; i < 3; i++)
        {
            int choice = i;
            float bottom = .49f - i * .11f;
            Text(panel.transform, "Option Label " + i, "Option " + (i + 1), .04f, bottom, .16f, bottom + .08f, 20);
            options[i] = Input(panel.transform, "Option " + (i + 1), .17f, bottom, .73f, bottom + .08f, false);
            correctButtons[i] = QuestLobbyUi.CreateButton("Correct Option " + (i + 1), panel.transform, "MARK CORRECT",
                new Vector2(.76f, bottom), new Vector2(.96f, bottom + .08f));
            correctButtons[i].onClick.AddListener(() => {
                if (busy || draft == null) return;
                draft.Items[selected].CorrectOption = choice;
                DisplayCorrectAnswer();
            });
        }
        message = Text(panel.transform, "Status", "", .04f, .145f, .96f, .235f, 19);
        message.textWrappingMode = TextWrappingModes.Normal;
        close = QuestLobbyUi.CreateButton("Close Editor", panel.transform, "CLOSE", new Vector2(.04f, .04f), new Vector2(.30f, .12f));
        close.onClick.AddListener(() => { if (!busy) overlay.SetActive(false); });
        save = QuestLobbyUi.CreateButton("Save Questions", panel.transform, "SAVE QUESTIONS", new Vector2(.64f, .04f), new Vector2(.96f, .12f));
        save.onClick.AddListener(Save);
    }

    private static TMP_Text Text(Transform parent, string name, string value, float x0, float y0, float x1, float y1, float size)
    {
        var text = QuestLobbyUi.CreateText(name, parent, new Vector2(x0, y0), new Vector2(x1, y1), size);
        text.text = value;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.richText = false;
        return text;
    }

    private static TMP_InputField Input(Transform parent, string name, float x0, float y0, float x1, float y1, bool multiline)
    {
        var background = QuestLobbyUi.CreatePanel(name, parent, new Vector2(x0, y0), new Vector2(x1, y1));
        background.GetComponent<Image>().color = new Color(.19f, .15f, .10f);
        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(background.transform, false);
        var rect = viewport.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(12, 8); rect.offsetMax = new Vector2(-12, -8);
        var text = Text(viewport.transform, "Text", "", 0, 0, 1, 1, 22);
        text.alignment = multiline ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
        var field = background.AddComponent<TMP_InputField>();
        field.targetGraphic = background.GetComponent<Image>();
        field.textViewport = rect;
        field.textComponent = text;
        field.lineType = multiline ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
        field.customCaretColor = true;
        field.caretColor = QuestLobbyUi.Cream;
        return field;
    }

    private void OnDestroy() { if (overlay != null) Destroy(overlay); }
}

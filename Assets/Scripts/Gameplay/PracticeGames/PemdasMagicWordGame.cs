using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay.PracticeGames
{
    /// <summary>One multiple-choice order-of-operations question. The correct option is the one equal to the expression.</summary>
    [Serializable]
    public sealed class MagicWordQuestion
    {
        public string expression;
        public int[] options;
        /// <summary>Worked solution shown after an answer, e.g. "× before +: 4 × 2 = 8, then 3 + 8 = 11."</summary>
        public string solution;

        public MagicWordQuestion() { }
        public MagicWordQuestion(string expression, int[] options, string solution)
        {
            this.expression = expression;
            this.options = options;
            this.solution = solution;
        }
    }

    [Serializable]
    public sealed class MagicWordPuzzle
    {
        public string title = "Trouve le mot magique";
        /// <summary>The word to type at the end.</summary>
        public string word;
        /// <summary>Letter earned by each question, in question order (a scramble of <see cref="word"/>).</summary>
        public string letters;
        public string clue;
        public List<MagicWordQuestion> questions = new List<MagicWordQuestion>();

        /// <summary>Six PEMDAS questions spelling the French verb FORGER (to forge) as an anagram.</summary>
        public static MagicWordPuzzle Default()
        {
            return new MagicWordPuzzle
            {
                word = "FORGER",
                letters = "RGFEOR",
                clue = "Clue: it is what a blacksmith does with hot metal at the anvil (a French verb).",
                questions = new List<MagicWordQuestion>
                {
                    new MagicWordQuestion("3+4*2", new[] { 14, 11, 10 },
                        "× comes before +: 4 × 2 = 8, then 3 + 8 = 11."),
                    new MagicWordQuestion("(6+2)*3", new[] { 24, 12, 18 },
                        "Brackets first: 6 + 2 = 8, then 8 × 3 = 24."),
                    new MagicWordQuestion("2^3+1", new[] { 7, 16, 9 },
                        "Exponent first: 2³ = 2 × 2 × 2 = 8, then 8 + 1 = 9."),
                    new MagicWordQuestion("20-12/4", new[] { 2, 17, 3 },
                        "÷ comes before -: 12 ÷ 4 = 3, then 20 - 3 = 17."),
                    new MagicWordQuestion("18/3*2", new[] { 12, 3, 9 },
                        "× and ÷ go from left to right: 18 ÷ 3 = 6, then 6 × 2 = 12."),
                    new MagicWordQuestion("5+(4-1)^2*2", new[] { 28, 41, 23 },
                        "Brackets: 4 - 1 = 3. Exponent: 3² = 9. Multiply: 9 × 2 = 18. Add: 5 + 18 = 23."),
                }
            };
        }

        public static MagicWordPuzzle FromJson(string json)
        {
            var puzzle = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<MagicWordPuzzle>(json);
            return puzzle != null && !string.IsNullOrEmpty(puzzle.word) && puzzle.questions != null && puzzle.questions.Count > 0
                ? puzzle : Default();
        }

        public string ToJson(bool pretty = true) { return JsonUtility.ToJson(this, pretty); }
    }

    /// <summary>"Find the magic word": each correct multiple-choice answer earns a letter of a scrambled word.</summary>
    public sealed class PemdasMagicWordGame : PracticeGameBase
    {
        public const string Id = "pemdas-magic-word";
        private static MagicWordPuzzle pendingPuzzle;

        private MagicWordPuzzle puzzle;
        private readonly List<TMP_Text> tray = new List<TMP_Text>();
        private readonly List<RectTransform> trayBoxes = new List<RectTransform>();
        private readonly Button[] optionButtons = new Button[3];
        private readonly List<int> correctIndex = new List<int>();
        private TMP_Text counter, expression, feedback, clue;
        private Button nextButton, confirmButton;
        private TMP_InputField wordInput;
        private RectTransform wordRow, questionArea;
        private int current = -1, firstTry, mistakes, answered;
        private bool currentMissed, currentDone, rootGlyph;
        private bool HasAllLetters => answered > 0 && answered == puzzle.questions.Count;

        public override string GameId => Id;
        protected override Vector2 CardSize => new Vector2(1320f, 900f);
        protected override string Title => puzzle != null && !string.IsNullOrEmpty(puzzle.title) ? puzzle.title : "Trouve le mot magique";
        protected override string Subtitle => "Answer each question to collect a letter. Then unscramble the letters to find the magic word!";

        public static PemdasMagicWordGame Open(Action<PracticeGameResult> onFinished)
        {
            return Open(MagicWordPuzzle.Default(), onFinished);
        }

        public static PemdasMagicWordGame Open(MagicWordPuzzle data, Action<PracticeGameResult> onFinished)
        {
            pendingPuzzle = data ?? MagicWordPuzzle.Default();
            try { return CreateOverlay<PemdasMagicWordGame>("Practice - Magic word", onFinished); }
            finally { pendingPuzzle = null; }
        }

        protected override void Build()
        {
            puzzle = pendingPuzzle ?? MagicWordPuzzle.Default();
            if (TitleText != null) TitleText.text = Title;
            rootGlyph = PemdasExpression.FontHasRoot(Font);
            if (!PrepareQuestions())
            {
                PracticeUi.Text("Puzzle error", Card, "This puzzle needs a correction. Please return and tell your teacher.",
                    40f, 180f, CardSize.x - 80f, 80f, 24f, PracticeUi.Rose, Font);
                return;
            }
            BuildTray();
            BuildQuestionArea();
            BuildFooter();
            ShowQuestion(0, false);
        }

        private bool PrepareQuestions()
        {
            if (string.IsNullOrWhiteSpace(puzzle.word) || puzzle.questions == null ||
                puzzle.word.Length != puzzle.questions.Count) return false;

            string word = puzzle.word.ToUpperInvariant();
            string letters = (puzzle.letters ?? "").ToUpperInvariant();
            char[] a = word.ToCharArray(), b = letters.ToCharArray();
            Array.Sort(a); Array.Sort(b);
            if (new string(a) != new string(b))
            {
                Debug.LogWarning("[MagicWord] 'letters' must be a scramble of the word with one letter per question; using the word itself.");
                letters = word;
            }
            puzzle.letters = letters;
            foreach (var question in puzzle.questions)
            {
                if (question?.options == null || question.options.Length > optionButtons.Length ||
                    !PemdasExpression.TryEvaluateInteger(question.expression, out int answer, out _, rootGlyph))
                    return false;
                int found = Array.IndexOf(question.options, answer);
                if (found < 0 || found != Array.LastIndexOf(question.options, answer)) return false;
                correctIndex.Add(found);
            }
            return true;
        }

        private void BuildTray()
        {
            int n = puzzle.letters.Length;
            const float box = 86f, gap = 14f;
            float total = n * box + (n - 1) * gap;
            float x = (CardSize.x - total) / 2f;
            PracticeUi.Text("Tray label", Card, "Collected letters", 0f, 128f, CardSize.x, 28f, 20f, PracticeUi.Muted, Font,
                TextAlignmentOptions.Center);
            for (int i = 0; i < n; i++)
            {
                var image = PracticeUi.Panel("Letter " + i, Card, x + i * (box + gap), 160f, box, box, new Color(.16f, .19f, .25f, 1f));
                var label = PracticeUi.FillText("Letter", image.rectTransform, "?", 50f, new Color(.4f, .45f, .52f), Font);
                label.fontStyle = FontStyles.Bold;
                label.richText = false;
                tray.Add(label);
                trayBoxes.Add(image.rectTransform);
            }
        }

        private void BuildQuestionArea()
        {
            questionArea = PracticeUi.Place("Question", Card, 40f, 270f, CardSize.x - 80f, 400f);
            PracticeUi.Fill(questionArea, PracticeUi.CellColor);
            float width = CardSize.x - 80f;
            counter = PracticeUi.Text("Counter", questionArea, "", 24f, 12f, width - 48f, 34f, 22f, PracticeUi.Teal, Font);
            expression = PracticeUi.Text("Expression", questionArea, "", 24f, 50f, width - 48f, 90f, 60f, PracticeUi.Cream, Font,
                TextAlignmentOptions.Center);
            PracticeUi.AutoSize(expression, 28f);
            const float optionWidth = 340f, gap = 40f;
            float startX = (width - (3 * optionWidth + 2 * gap)) / 2f;
            for (int i = 0; i < 3; i++)
            {
                int choice = i;
                optionButtons[i] = PracticeUi.Button("Option " + i, questionArea, "", startX + i * (optionWidth + gap), 154f,
                    optionWidth, 82f, Font, () => Pick(choice), null, 38f);
            }
            feedback = PracticeUi.Text("Feedback", questionArea, "", 24f, 250f, width - 330f, 136f, 24f, PracticeUi.Muted, Font);
            PracticeUi.AutoSize(feedback, 15f);
            nextButton = PracticeUi.Button("Next", questionArea, "Next question", width - 290f, 300f, 266f, 64f, Font, NextQuestion,
                PracticeUi.AccentFill, 26f);
        }

        private void BuildFooter()
        {
            wordRow = PracticeUi.Place("Word row", Card, 40f, 700f, CardSize.x - 80f, 64f);
            PracticeUi.Text("Word label", wordRow, "Magic word:", 0f, 0f, 210f, 64f, 28f, PracticeUi.Gold, Font);
            wordInput = PracticeUi.Input("Word input", wordRow, "Type the magic word", 220f, 0f, 650f, 64f, Font, 32f,
                TMP_InputField.ContentType.Standard, 24);
            wordInput.interactable = false;
            wordInput.onSubmit.AddListener(_ => ConfirmWord());
            confirmButton = PracticeUi.Button("Confirm word", wordRow, "Confirm", 890f, 0f, 230f, 64f, Font, ConfirmWord,
                PracticeUi.AccentFill, 28f);
            confirmButton.interactable = false;
            clue = PracticeUi.Text("Clue", Card, "Collect every letter to unlock the word entry.",
                40f, 784f, CardSize.x - 80f, 80f, 22f, PracticeUi.Muted, Font);
        }

        protected override void OnOpened()
        {
            if (current == 0 && !currentDone && optionButtons[0].gameObject.activeSelf) Select(optionButtons[0].gameObject);
        }

        private void ShowQuestion(int index, bool focus = true)
        {
            current = index;
            currentMissed = false;
            currentDone = false;
            var question = puzzle.questions[index];
            counter.text = "Question " + (index + 1) + " of " + puzzle.questions.Count + "   •   choose the right answer (keys 1, 2, 3)";
            PemdasExpression.TryParse(question.expression, rootGlyph, out _, out string display, out _);
            expression.text = display + " = ?";
            for (int i = 0; i < optionButtons.Length; i++)
            {
                bool exists = question.options != null && i < question.options.Length;
                optionButtons[i].gameObject.SetActive(exists);
                if (!exists) continue;
                optionButtons[i].interactable = true;
                optionButtons[i].image.color = PracticeUi.ButtonFill;
                PracticeUi.ButtonLabel(optionButtons[i]).text = (i + 1) + ")  " + question.options[i];
            }
            SetFeedback("Work it out step by step, then pick an answer.", PracticeUi.Muted);
            nextButton.gameObject.SetActive(false);
            if (focus && optionButtons[0].gameObject.activeSelf) Select(optionButtons[0].gameObject);
        }

        private void Update()
        {
            if (!IsOpen || InputBlocked || IsCompleted || TypingInField()) return;
            var keys = Keyboard.current;
            if (keys == null || current < 0 || currentDone) return;
            if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) Pick(0);
            else if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) Pick(1);
            else if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) Pick(2);
        }

        private void Pick(int choice)
        {
            if (!IsOpen || IsCompleted || current < 0 || currentDone || InputBlocked) return;
            var button = optionButtons[choice];
            if (!button.gameObject.activeSelf || !button.interactable) return;
            var question = puzzle.questions[current];
            int correct = correctIndex[current];
            string solution = string.IsNullOrEmpty(question.solution) ? "" : Glyphs(question.solution);
            if (choice == correct)
            {
                currentDone = true;
                answered++;
                if (!currentMissed) firstTry++;
                button.image.color = PracticeUi.GoodFill;
                foreach (var option in optionButtons) option.interactable = false;
                char letter = puzzle.letters[current];
                tray[current].text = letter.ToString();
                tray[current].color = PracticeUi.Gold;
                trayBoxes[current].GetComponent<Image>().color = new Color(.17f, .36f, .31f, 1f);
                StartCoroutine(PracticeUi.Pop(trayBoxes[current]));
                string answerFeedback = "Correct! You collected the letter " + letter + ".\n" + solution;
                if (HasAllLetters)
                {
                    counter.text = "All letters collected!";
                    expression.text = "? ? ?";
                    foreach (var option in optionButtons) option.gameObject.SetActive(false);
                    wordInput.interactable = true;
                    confirmButton.interactable = true;
                    clue.text = puzzle.clue ?? "";
                    SetFeedback(answerFeedback + "\nUnscramble the letters and enter the magic word.", PracticeUi.Teal);
                    Select(wordInput.gameObject);
                }
                else
                {
                    SetFeedback(answerFeedback, PracticeUi.Teal);
                    nextButton.gameObject.SetActive(true);
                    Select(nextButton.gameObject);
                }
                return;
            }
            mistakes++;
            currentMissed = true;
            button.interactable = false;
            button.image.color = PracticeUi.BadFill;
            StartCoroutine(PracticeUi.Shake(button.GetComponent<RectTransform>()));
            SetFeedback("Not quite. Here is how to work it out:\n" + solution + "\nNow choose the right answer.", PracticeUi.Rose);
            for (int i = 0; i < optionButtons.Length; i++)
                if (optionButtons[i].gameObject.activeSelf && optionButtons[i].interactable) { Select(optionButtons[i].gameObject); break; }
        }

        private void NextQuestion()
        {
            if (!IsOpen || !currentDone || IsCompleted || HasAllLetters || InputBlocked) return;
            ShowQuestion(current + 1);
        }

        private void ConfirmWord()
        {
            if (!IsOpen || InputBlocked || !HasAllLetters) return;
            if (IsCompleted) { Finish(true); return; }
            string typed = PracticeUi.Normalize(wordInput.text);
            if (typed.Length == 0)
            {
                SetFeedback("Type the magic word in the box, then press Confirm.", PracticeUi.Muted);
                Select(wordInput.gameObject);
                return;
            }
            if (typed == PracticeUi.Normalize(puzzle.word))
            {
                IsCompleted = true;
                wordInput.interactable = false;
                foreach (var option in optionButtons) option.interactable = false;
                nextButton.gameObject.SetActive(false);
                for (int i = 0; i < tray.Count && i < puzzle.word.Length; i++)
                {
                    tray[i].text = puzzle.word[i].ToString().ToUpperInvariant();
                    tray[i].color = PracticeUi.Gold;
                    StartCoroutine(PracticeUi.Pop(trayBoxes[i]));
                }
                counter.text = "Magic word found!";
                expression.text = puzzle.word.ToUpperInvariant();
                SetFeedback("The magic word is " + puzzle.word.ToUpperInvariant() + "! You answered " + firstTry + " of " +
                            puzzle.questions.Count + " questions on the first try. Press Finish to collect your reward.", PracticeUi.Gold);
                PracticeUi.ButtonLabel(confirmButton).text = "Finish";
                PracticeUi.ButtonLabel(CloseButton).text = "Finish";
                Select(confirmButton.gameObject);
                return;
            }
            mistakes++;
            StartCoroutine(PracticeUi.Shake(wordRow));
            SetFeedback("Not yet! Try putting the collected letters in a different order.", PracticeUi.Rose);
            Select(wordInput.gameObject);
        }

        private string Glyphs(string text)
        {
            return rootGlyph || text == null ? text : text.Replace("√", "sqrt ");
        }

        private void SetFeedback(string message, Color color)
        {
            feedback.text = message;
            feedback.color = color;
        }

        protected override PracticeGameResult CreateResult(bool completed)
        {
            return new PracticeGameResult(Id, firstTry, puzzle?.questions?.Count ?? 0, mistakes, completed && IsCompleted);
        }
    }
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay.PracticeGames
{
    /// <summary>One grid cell: an expression and the letter it unlocks. Plain fields so JsonUtility can load teacher edits.</summary>
    [Serializable]
    public sealed class MysteryPhraseCell
    {
        /// <summary>ASCII expression, e.g. "4+5(7-4)^2" or "sqrt(9)*2". The answer is computed from it.</summary>
        public string expression;
        /// <summary>Single character; " " for a word gap.</summary>
        public string letter;
        /// <summary>Pre-solved example cell (shown with its answer already filled in).</summary>
        public bool given;

        public MysteryPhraseCell() { }
        public MysteryPhraseCell(string expression, string letter, bool given = false)
        {
            this.expression = expression;
            this.letter = letter;
            this.given = given;
        }
    }

    /// <summary>
    /// "Décode la phrase mystère" worksheet data. Each phrase position is matched to a cell with the same
    /// letter; the slot shows that cell's answer as its code number (like the paper worksheet's key).
    /// </summary>
    [Serializable]
    public sealed class MysteryPhrasePuzzle
    {
        public string title = "Décode la phrase mystère";
        public string phrase;
        public List<MysteryPhraseCell> cells = new List<MysteryPhraseCell>();

        /// <summary>
        /// The teacher's order-of-operations worksheet, phrase "J'aime les maths".
        /// Two cells differ from the worksheet so the decode is unambiguous (see notes inline).
        /// </summary>
        public static MysteryPhrasePuzzle TeacherWorksheet()
        {
            return new MysteryPhrasePuzzle
            {
                phrase = "J'aime les maths",
                cells = new List<MysteryPhraseCell>
                {
                    new MysteryPhraseCell("4+5(7-4)^2", "J"),                       // 49
                    new MysteryPhraseCell("22*(3-2)^2+4-2*10-1", "'"),              // 5
                    new MysteryPhraseCell("8+3-5*2+8", "i"),                        // 9
                    new MysteryPhraseCell("7*6/3+3", " "),                          // 17
                    new MysteryPhraseCell("40+4/2*21/7+4", "e"),                    // 50
                    // Worksheet letter was a second apostrophe; the phrase has one apostrophe and two gaps.
                    new MysteryPhraseCell("49/(4+3)-6", " "),                       // 1
                    new MysteryPhraseCell("50+10*2+4-3+8-7-(6^2+8^2)/2", "s"),      // 22
                    new MysteryPhraseCell("sqrt(9)*2", "m"),                        // 6
                    new MysteryPhraseCell("6+3^2-24/3", "e"),                       // 7
                    new MysteryPhraseCell("(1+3)^2/4*2", "a"),                      // 8
                    new MysteryPhraseCell("(5^2+3)/14", "m"),                       // 2
                    // Worksheet had 3+2×5+8 = 21, the same code as the given "s" cell; +6 makes it 19.
                    new MysteryPhraseCell("3+2*5+6", "h"),                          // 19
                    new MysteryPhraseCell("(17-8)^2-3*12-5", "l"),                  // 40
                    new MysteryPhraseCell("(14*3+8)/25+1", "t"),                    // 3
                    new MysteryPhraseCell("sqrt(2*8)+10", "a"),                     // 14
                    new MysteryPhraseCell("21", "s", true),                         // 21 (example)
                }
            };
        }

        public static MysteryPhrasePuzzle FromJson(string json)
        {
            var puzzle = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<MysteryPhrasePuzzle>(json);
            return puzzle != null && puzzle.cells != null && puzzle.cells.Count > 0 && !string.IsNullOrEmpty(puzzle.phrase)
                ? puzzle : TeacherWorksheet();
        }

        public string ToJson(bool pretty = true) { return JsonUtility.ToJson(this, pretty); }

        public static char LetterOf(MysteryPhraseCell cell)
        {
            return cell == null || string.IsNullOrEmpty(cell.letter) ? ' ' : cell.letter[0];
        }
    }

    /// <summary>Order-of-operations "decode the mystery phrase" grid, built entirely at runtime.</summary>
    public sealed class PemdasMysteryPhraseGame : PracticeGameBase
    {
        public const string Id = "pemdas-mystery-phrase";
        private const string GeneralHint =
            "Remember: brackets first, then exponents (and √), then × and ÷ from left to right, then + and - from left to right.";

        private sealed class CellView
        {
            public MysteryPhraseCell Data;
            public int Answer;
            public RectTransform Rect;
            public Image Background;
            public TMP_InputField Input;
            public Button Check;
            public TMP_Text Status;
            public bool Solved;
            public int Attempts;
            public readonly List<int> Slots = new List<int>();
        }

        private sealed class SlotView
        {
            public char Character;
            public RectTransform Rect;
            public Image Background;
            public TMP_Text Letter;
            public TMP_Text Code;
            public bool Revealed;
        }

        private MysteryPhrasePuzzle puzzle;
        private readonly List<CellView> cells = new List<CellView>();
        private readonly List<SlotView> slots = new List<SlotView>();
        private TMP_Text feedback;
        private TMP_InputField phraseInput;
        private Button confirmButton;
        private RectTransform phraseRow;
        private bool rootGlyph;
        private int firstTry, mistakes;
        private bool AllCellsSolved => cells.Count > 0 && cells.TrueForAll(cell => cell.Solved);

        public override string GameId => Id;
        protected override Vector2 CardSize => new Vector2(1720f, 990f + Mathf.Max(0, Rows - 4) * 144f);
        protected override string Title => puzzle != null && !string.IsNullOrEmpty(puzzle.title) ? puzzle.title : "Décode la phrase mystère";
        protected override string Subtitle =>
            "Solve each expression. Its answer is the code number of the slot where its letter goes. Then type the mystery phrase!";

        public static PemdasMysteryPhraseGame Open(Action<PracticeGameResult> onFinished)
        {
            return Open(MysteryPhrasePuzzle.TeacherWorksheet(), onFinished);
        }

        public static PemdasMysteryPhraseGame Open(MysteryPhrasePuzzle data, Action<PracticeGameResult> onFinished)
        {
            pendingPuzzle = data ?? MysteryPhrasePuzzle.TeacherWorksheet();
            try { return CreateOverlay<PemdasMysteryPhraseGame>("Practice - Mystery phrase", onFinished); }
            finally { pendingPuzzle = null; }
        }

        private static MysteryPhrasePuzzle pendingPuzzle;

        private int Rows
        {
            get
            {
                var source = puzzle ?? pendingPuzzle;
                int count = source != null && source.cells != null ? source.cells.Count : 16;
                return Mathf.Max(1, (count + 3) / 4);
            }
        }

        protected override void Build()
        {
            puzzle = pendingPuzzle ?? MysteryPhrasePuzzle.TeacherWorksheet();
            if (TitleText != null) TitleText.text = Title;
            rootGlyph = PemdasExpression.FontHasRoot(Font);
            if (!PrepareCells())
            {
                PracticeUi.Text("Puzzle error", Card, "This worksheet needs a correction. Please return and tell your teacher.",
                    40f, 172f, CardSize.x - 80f, 80f, 24f, PracticeUi.Rose, Font);
                return;
            }
            BuildSlots();
            BuildGrid();
            BuildFooter();
            foreach (var cell in cells)
                if (cell.Data.given) Solve(cell, false);
            SetFeedback("Solve every expression to unlock the phrase. Type an answer and press Enter or Check.", PracticeUi.Muted);
        }

        protected override void OnOpened()
        {
            if (phraseInput != null) FocusNext(-1);
        }

        private bool PrepareCells()
        {
            if (string.IsNullOrWhiteSpace(puzzle.phrase) || puzzle.cells == null) return false;
            foreach (var data in puzzle.cells)
            {
                if (data == null) return false;
                var view = new CellView { Data = data };
                if (!PemdasExpression.TryEvaluateInteger(data.expression, out view.Answer, out _, rootGlyph)) return false;
                cells.Add(view);
            }
            if (TotalQuestions() == 0) return false;
            // Match each phrase position to an unused cell with the same letter (case-insensitive).
            var used = new bool[cells.Count];
            for (int p = 0; p < puzzle.phrase.Length; p++)
            {
                char target = char.ToLowerInvariant(puzzle.phrase[p]);
                slots.Add(new SlotView { Character = puzzle.phrase[p] });
                for (int c = 0; c < cells.Count; c++)
                {
                    if (used[c] || char.ToLowerInvariant(MysteryPhrasePuzzle.LetterOf(cells[c].Data)) != target) continue;
                    used[c] = true;
                    cells[c].Slots.Add(p);
                    break;
                }
            }
            for (int c = 0; c < cells.Count; c++)
                if (!used[c]) Debug.LogWarning("[MysteryPhrase] Cell '" + cells[c].Data.expression + "' has no place in the phrase.");
            var seen = new Dictionary<int, string>();
            foreach (var cell in cells)
            {
                if (seen.TryGetValue(cell.Answer, out var other))
                    Debug.LogWarning("[MysteryPhrase] Cells '" + other + "' and '" + cell.Data.expression + "' share the code " + cell.Answer + ".");
                else seen[cell.Answer] = cell.Data.expression;
            }
            return true;
        }

        private void BuildSlots()
        {
            int n = slots.Count;
            if (n == 0) return;
            float available = CardSize.x - 80f;
            float gap = 8f;
            float width = Mathf.Min(86f, (available - gap * (n - 1)) / n);
            float total = n * width + (n - 1) * gap;
            float x = (CardSize.x - total) / 2f;
            var codes = new Dictionary<int, int>();
            foreach (var cell in cells) foreach (int p in cell.Slots) codes[p] = cell.Answer;
            for (int p = 0; p < n; p++)
            {
                var slot = slots[p];
                bool gapSlot = slot.Character == ' ';
                slot.Background = PracticeUi.Panel("Phrase slot " + p, Card, x + p * (width + gap), 132f, width, 82f,
                    gapSlot ? new Color(.1f, .12f, .16f, 1f) : new Color(.16f, .19f, .25f, 1f));
                slot.Rect = slot.Background.rectTransform;
                slot.Letter = PracticeUi.FillText("Letter", slot.Rect, gapSlot ? "" : "_", 46f, PracticeUi.Gold, Font);
                slot.Letter.fontStyle = FontStyles.Bold;
                bool hasCode = codes.TryGetValue(p, out int code);
                slot.Code = PracticeUi.Text("Code", Card, hasCode ? code.ToString() : "", x + p * (width + gap), 218f, width, 30f,
                    22f, PracticeUi.Teal, Font, TextAlignmentOptions.Center);
                if (gapSlot) PracticeUi.Text("Gap", slot.Rect, "space", 0f, 52f, width, 26f, 15f, PracticeUi.Muted, Font, TextAlignmentOptions.Center);
                if (!hasCode) Reveal(p, false); // punctuation not covered by any cell is shown from the start
            }
        }

        private void BuildGrid()
        {
            const int columns = 4;
            const float cellWidth = 398f, cellHeight = 132f, gapX = 14f, gapY = 12f, top = 262f;
            float startX = (CardSize.x - (columns * cellWidth + (columns - 1) * gapX)) / 2f;
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                int index = i;
                float x = startX + (i % columns) * (cellWidth + gapX);
                float y = top + (i / columns) * (cellHeight + gapY);
                cell.Background = PracticeUi.Panel("Cell " + i, Card, x, y, cellWidth, cellHeight, PracticeUi.CellColor, true);
                cell.Rect = cell.Background.rectTransform;

                var badge = PracticeUi.Panel("Letter badge", cell.Rect, 10f, 10f, 64f, 64f, new Color(.27f, .19f, .08f, 1f));
                char letter = MysteryPhrasePuzzle.LetterOf(cell.Data);
                var badgeText = PracticeUi.FillText("Letter", badge.rectTransform, letter == ' ' ? "space" : letter.ToString(),
                    letter == ' ' ? 16f : 40f, PracticeUi.Gold, Font);
                badgeText.fontStyle = FontStyles.Bold;
                badgeText.richText = false;

                PemdasExpression.TryParse(cell.Data.expression, rootGlyph, out _, out string display, out _);
                var expression = PracticeUi.Text("Expression", cell.Rect, display, 84f, 6f, cellWidth - 92f, 74f, 30f,
                    PracticeUi.Cream, Font);
                PracticeUi.AutoSize(expression, 15f);

                PracticeUi.Text("Equals", cell.Rect, "=", 14f, 82f, 30f, 42f, 30f, PracticeUi.Muted, Font, TextAlignmentOptions.Center);
                cell.Input = PracticeUi.Input("Answer", cell.Rect, "answer", 48f, 82f, 150f, 42f, Font, 26f,
                    TMP_InputField.ContentType.Standard, 6);
                cell.Input.onSubmit.AddListener(_ => Check(index));
                cell.Check = PracticeUi.Button("Check", cell.Rect, "Check", 208f, 82f, 112f, 42f, Font, () => Check(index), null, 21f);
                cell.Status = PracticeUi.Text("Status", cell.Rect, "", 326f, 82f, 64f, 42f, 20f, PracticeUi.Teal, Font,
                    TextAlignmentOptions.Center);
            }
        }

        private void BuildFooter()
        {
            float y = 262f + Rows * 144f + 4f;
            feedback = PracticeUi.Text("Feedback", Card, "", 40f, y, CardSize.x - 80f, 56f, 22f, PracticeUi.Muted, Font,
                TextAlignmentOptions.MidlineLeft);
            PracticeUi.AutoSize(feedback, 15f);
            phraseRow = PracticeUi.Place("Phrase row", Card, 40f, y + 66f, CardSize.x - 80f, 60f);
            PracticeUi.Text("Phrase label", phraseRow, "Mystery phrase:", 0f, 0f, 250f, 60f, 26f, PracticeUi.Gold, Font);
            phraseInput = PracticeUi.Input("Phrase input", phraseRow, "Type the decoded phrase here", 260f, 0f, 900f, 60f, Font, 28f,
                TMP_InputField.ContentType.Standard, 60);
            phraseInput.interactable = false;
            phraseInput.onSubmit.AddListener(_ => ConfirmPhrase());
            confirmButton = PracticeUi.Button("Confirm phrase", phraseRow, "Confirm", 1180f, 0f, 220f, 60f, Font, ConfirmPhrase,
                PracticeUi.AccentFill, 26f);
            confirmButton.interactable = false;
        }

        private void Update()
        {
            if (!IsOpen || InputBlocked || phraseInput == null) return;
            var keys = Keyboard.current;
            // Tab hops to the next unsolved cell, like a worksheet.
            if (keys != null && keys.tabKey.wasPressedThisFrame && !IsCompleted)
            {
                int current = cells.FindIndex(c => c.Input != null && c.Input.isFocused);
                FocusNext(current);
            }
        }

        private void Check(int index)
        {
            if (!IsOpen || IsCompleted || InputBlocked || index < 0 || index >= cells.Count) return;
            var cell = cells[index];
            if (cell.Solved) return;
            if (!PemdasExpression.TryReadNumber(cell.Input.text, out double typed))
            {
                SetFeedback("Type a number first, then press Check.", PracticeUi.Muted);
                StartCoroutine(PracticeUi.Shake(cell.Rect, .25f, 6f));
                Select(cell.Input.gameObject);
                return;
            }
            cell.Attempts++;
            if (Math.Abs(typed - cell.Answer) < 1e-6)
            {
                if (cell.Attempts == 1) firstTry++;
                Solve(cell, true);
                if (AllCellsSolved)
                {
                    phraseInput.interactable = true;
                    confirmButton.interactable = true;
                    SetFeedback("Every letter is in place! Read the phrase, type it below and press Confirm.", PracticeUi.Teal);
                    Select(phraseInput.gameObject);
                }
                else
                {
                    char letter = MysteryPhrasePuzzle.LetterOf(cell.Data);
                    SetFeedback("Correct! The answer is " + cell.Answer + ", so " + (letter == ' ' ? "a space" : "\"" + letter + "\"") +
                                " goes in the slot numbered " + cell.Answer + ". Keep going!", PracticeUi.Teal);
                    FocusNext(index);
                }
                return;
            }
            mistakes++;
            cell.Background.color = PracticeUi.BadFill;
            cell.Status.text = "Try\nagain";
            cell.Status.color = PracticeUi.Rose;
            StartCoroutine(PracticeUi.Shake(cell.Rect));
            StartCoroutine(FadeBack(cell));
            SetFeedback(Glyphs("Not quite. " + (cell.Attempts == 1 ? GeneralHint : SpecificHint(cell.Data.expression) +
                " Work one step at a time and write each step down.")), PracticeUi.Rose);
            cell.Input.text = "";
            Select(cell.Input.gameObject);
        }

        private System.Collections.IEnumerator FadeBack(CellView cell)
        {
            float t = 0f;
            while (t < .9f && cell.Background != null && !cell.Solved)
            {
                t += Time.unscaledDeltaTime;
                cell.Background.color = Color.Lerp(PracticeUi.BadFill, PracticeUi.CellColor, t / .9f);
                yield return null;
            }
            if (cell.Background != null && !cell.Solved) cell.Background.color = PracticeUi.CellColor;
        }

        /// <summary>Swaps √ for "sqrt" when the font cannot draw it.</summary>
        private string Glyphs(string text)
        {
            return rootGlyph || text == null ? text : text.Replace("√", "sqrt ");
        }

        private static string SpecificHint(string expression)
        {
            string e = expression ?? "";
            if (e.Contains("sqrt") || e.Contains("√"))
                return "A square root comes before × and ÷: √9 = 3 because 3 × 3 = 9. Work out what is inside its brackets first.";
            if (e.Contains("^"))
                return "Do brackets first, then the exponent: 3² means 3 × 3 = 9 (not 3 × 2).";
            if (e.Contains("(") && (e.Contains("/") || e.Contains("*")))
                return "Start inside the brackets, then do × and ÷ from left to right before any + or -.";
            if (e.Contains("/") && e.Contains("*"))
                return "× and ÷ have the same rank: do them from left to right, in the order they appear.";
            return "Do every × and ÷ before + and -, then add and subtract from left to right.";
        }

        private void Solve(CellView cell, bool animate)
        {
            cell.Solved = true;
            cell.Background.color = PracticeUi.GoodFill;
            if (cell.Data.given) cell.Input.text = cell.Answer.ToString();
            cell.Input.interactable = false;
            cell.Check.interactable = false;
            PracticeUi.ButtonLabel(cell.Check).text = cell.Data.given ? "Example" : "Solved";
            cell.Status.text = "";
            foreach (int p in cell.Slots) Reveal(p, animate);
        }

        private void Reveal(int p, bool animate)
        {
            if (p < 0 || p >= slots.Count) return;
            var slot = slots[p];
            if (slot.Revealed) return;
            slot.Revealed = true;
            slot.Letter.text = slot.Character == ' ' ? "" : slot.Character.ToString();
            slot.Letter.richText = false;
            slot.Background.color = slot.Character == ' ' ? new Color(.12f, .26f, .24f, 1f) : new Color(.17f, .36f, .31f, 1f);
            if (animate && isActiveAndEnabled) StartCoroutine(PracticeUi.Pop(slot.Rect));
        }

        private void FocusNext(int after)
        {
            for (int step = 1; step <= cells.Count; step++)
            {
                int i = (after + step + cells.Count) % cells.Count;
                if (after < 0) i = step - 1;
                if (!cells[i].Solved) { Select(cells[i].Input.gameObject); return; }
            }
            if (phraseInput != null) Select(phraseInput.gameObject);
        }

        private void ConfirmPhrase()
        {
            if (!IsOpen || InputBlocked || !AllCellsSolved) return;
            if (IsCompleted) { Finish(true); return; }
            string typed = PracticeUi.Normalize(phraseInput.text);
            if (typed.Length == 0)
            {
                SetFeedback("Type the phrase you decoded in the box, then press Confirm.", PracticeUi.Muted);
                Select(phraseInput.gameObject);
                return;
            }
            if (typed == PracticeUi.Normalize(puzzle.phrase))
            {
                IsCompleted = true;
                for (int p = 0; p < slots.Count; p++) Reveal(p, true);
                phraseInput.interactable = false;
                foreach (var cell in cells) { cell.Input.interactable = false; cell.Check.interactable = false; }
                int total = TotalQuestions();
                SetFeedback("Phrase decoded: \"" + puzzle.phrase + "\"!  You solved " + firstTry + " of " + total +
                            " expressions on the first try. Press Finish to collect your reward.", PracticeUi.Gold);
                PracticeUi.ButtonLabel(confirmButton).text = "Finish";
                PracticeUi.ButtonLabel(CloseButton).text = "Finish";
                Select(confirmButton.gameObject);
                return;
            }
            mistakes++;
            StartCoroutine(PracticeUi.Shake(phraseRow));
            SetFeedback("Almost! Read the letters in the slots from left to right, with the gaps as spaces.", PracticeUi.Rose);
            Select(phraseInput.gameObject);
        }

        private int TotalQuestions()
        {
            int total = 0;
            foreach (var cell in cells) if (!cell.Data.given) total++;
            return total;
        }

        private void SetFeedback(string message, Color color)
        {
            if (feedback == null) return;
            feedback.text = message;
            feedback.color = color;
        }

        protected override PracticeGameResult CreateResult(bool completed)
        {
            return new PracticeGameResult(Id, firstTry, TotalQuestions(), mistakes, completed && IsCompleted);
        }
    }
}

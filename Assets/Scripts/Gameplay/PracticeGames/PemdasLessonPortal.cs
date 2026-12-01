using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay.PracticeGames
{
    /// <summary>One explanation card of a teaching portal lesson.</summary>
    [Serializable]
    public sealed class LessonCard
    {
        /// <summary>Big letters on the coloured badge, e.g. "P" or "M D".</summary>
        public string badge;
        public string heading;
        public string body;
        /// <summary>Worked example (TMP rich text allowed, e.g. 3&lt;sup&gt;2&lt;/sup&gt;).</summary>
        public string example;

        public LessonCard() { }
        public LessonCard(string badge, string heading, string body, string example)
        {
            this.badge = badge;
            this.heading = heading;
            this.body = body;
            this.example = example;
        }
    }

    /// <summary>A multiple-choice check question. The correct option is the one equal to the expression.</summary>
    [Serializable]
    public sealed class LessonCheck
    {
        /// <summary>ASCII expression (see <see cref="PemdasExpression"/>), e.g. "8+2*5".</summary>
        public string expression;
        public int[] options;
        public string solution;

        public LessonCheck() { }
        public LessonCheck(string expression, int[] options, string solution)
        {
            this.expression = expression;
            this.options = options;
            this.solution = solution;
        }
    }

    /// <summary>Content of one teaching portal: explanation cards, step-by-step puzzles and the key check.</summary>
    [Serializable]
    public sealed class PemdasLesson
    {
        public string id = PemdasLessonPortal.Id;
        public string title = "The Forger's Secret";
        public string subtitle = "Learn the order of operations, then pass the check to earn the key.";
        public string keyName = "Forge Key";
        /// <summary>
        /// Optional lesson video (null by default). When set, the lesson starts with a "Watch the lesson video" step.
        /// TODO: play it inside the overlay (UrlVideoSequencePlayer is a world-space panel); for now it opens in the browser.
        /// </summary>
        public string TeachingVideoUrl;
        public List<LessonCard> cards = new List<LessonCard>();
        /// <summary>ASCII expressions for the "solve it step by step" section (see <see cref="PemdasStepper"/>).</summary>
        public List<string> walkthroughs = new List<string>();
        public List<LessonCheck> checks = new List<LessonCheck>();

        /// <summary>Reward line shown on the key screen (set by the host).</summary>
        [NonSerialized] public string RewardText;
        /// <summary>Furthest section reached, so a student who leaves early can pick up where they were.</summary>
        [NonSerialized] public int ResumeSection;

        /// <summary>Teaching portal 1: PEMDAS / PEDMAS (BEDMAS).</summary>
        public static PemdasLesson OrderOfOperations()
        {
            return new PemdasLesson
            {
                id = "pemdas-lesson-order",
                title = "The Forger's Secret: PEMDAS",
                subtitle = "Learn the order of operations, then answer the check questions to earn the Forge Key.",
                keyName = "Forge Key",
                cards = new List<LessonCard>
                {
                    new LessonCard("PEMDAS", "One order for everyone",
                        "When a calculation has more than one operation, everyone follows the same order, so everyone gets the same answer. " +
                        "The order is called PEMDAS. Some people say PEDMAS or BEDMAS (B for Brackets). They all mean the same thing!\n" +
                        "Memory trick: Please Excuse My Dear Aunt Sally.",
                        "<color=#FFC45C>P</color>arentheses  >  <color=#FFC45C>E</color>xponents  >  <color=#FFC45C>M D</color>  ×  ÷  >  <color=#FFC45C>A S</color>  +  −"),
                    new LessonCard("P", "Parentheses (brackets) first",
                        "Anything inside ( ) or [ ] is solved before everything else. Brackets are like a VIP pass: they jump to the front of the line!",
                        "(2 + 3) × 4 = 5 × 4 = <color=#5FE0C8>20</color>     but     2 + 3 × 4 = 2 + 12 = <color=#5FE0C8>14</color>"),
                    new LessonCard("E", "Exponents next (and square roots)",
                        "An exponent tells you how many times to multiply a number by itself: 3<sup>2</sup> = 3 × 3 = 9 and 2<sup>3</sup> = 2 × 2 × 2 = 8. " +
                        "Square roots live here too: √9 = 3 because 3 × 3 = 9.",
                        "2 + 3<sup>2</sup> = 2 + 9 = <color=#5FE0C8>11</color>"),
                    new LessonCard("M D", "Multiply and Divide, left to right",
                        "× and ÷ are a team with equal power. Don't do every × first! Work from LEFT to RIGHT and do whichever one you meet first.",
                        "12 ÷ 3 × 2 = 4 × 2 = <color=#5FE0C8>8</color>"),
                    new LessonCard("A S", "Add and Subtract, left to right",
                        "+ and − are the last team. They also have equal power, so work from LEFT to RIGHT, just like reading a book.",
                        "10 − 4 + 3 = 6 + 3 = <color=#5FE0C8>9</color>"),
                },
                walkthroughs = new List<string> { "3+4*(6-2)^2", "20-12/4+5", "(8+4)/3*2" },
                checks = new List<LessonCheck>
                {
                    new LessonCheck("8+2*5", new[] { 50, 18, 20 }, "× comes before +: 2 × 5 = 10, then 8 + 10 = 18."),
                    new LessonCheck("(8+2)*5", new[] { 50, 18, 15 }, "Brackets first: 8 + 2 = 10, then 10 × 5 = 50."),
                    new LessonCheck("3^2+4", new[] { 10, 13, 49 }, "Exponent first: 3² = 3 × 3 = 9, then 9 + 4 = 13."),
                    new LessonCheck("24/4*2", new[] { 3, 12, 8 }, "÷ and × go left to right: 24 ÷ 4 = 6, then 6 × 2 = 12."),
                }
            };
        }

        /// <summary>Teaching portal 2 (shorter): exponents, square roots and the left-to-right rule.</summary>
        public static PemdasLesson ExponentsAndLeftToRight()
        {
            return new PemdasLesson
            {
                id = "pemdas-lesson-exponents",
                title = "Powers & the Left-to-Right Rule",
                subtitle = "Master exponents and the left-to-right rule, then pass the check to earn the Crypt Key.",
                keyName = "Crypt Key",
                cards = new List<LessonCard>
                {
                    new LessonCard("x<sup>2</sup>", "Exponents are repeated multiplication",
                        "The small raised number is the exponent. It says how many times the big number (the base) is multiplied by itself. " +
                        "5<sup>2</sup> is \"five squared\" and 2<sup>3</sup> is \"two cubed\".",
                        "5<sup>2</sup> = 5 × 5 = <color=#5FE0C8>25</color>        2<sup>3</sup> = 2 × 2 × 2 = <color=#5FE0C8>8</color>"),
                    new LessonCard("!", "Watch out for the exponent trap",
                        "5<sup>2</sup> does NOT mean 5 × 2 = 10. It means 5 × 5 = 25. When the base is in brackets, solve the brackets first, then the exponent.",
                        "(1 + 2)<sup>2</sup> = 3<sup>2</sup> = <color=#5FE0C8>9</color>"),
                    new LessonCard("√", "Square roots undo squares",
                        "√16 asks: which number times itself makes 16? 4 × 4 = 16, so √16 = 4. Square roots are solved at the same time as exponents.",
                        "√16 + 2 = 4 + 2 = <color=#5FE0C8>6</color>"),
                    new LessonCard("L > R", "The left-to-right rule",
                        "When operations from the same team meet (× with ÷, or + with −), go from LEFT to RIGHT, like reading a book.",
                        "20 − 5 + 3 = 15 + 3 = <color=#5FE0C8>18</color>     (not 20 − 8 = 12!)"),
                },
                walkthroughs = new List<string> { "2^3+18/3*2", "(5-3)^2*4-6", "40/2^3+3^2" },
                checks = new List<LessonCheck>
                {
                    new LessonCheck("2^3*2", new[] { 64, 16, 12 }, "Exponent first: 2³ = 2 × 2 × 2 = 8, then 8 × 2 = 16."),
                    new LessonCheck("30-10+5", new[] { 15, 25, 35 }, "+ and − go left to right: 30 − 10 = 20, then 20 + 5 = 25."),
                    new LessonCheck("sqrt(16)+2*3", new[] { 18, 10, 14 }, "Square root first: √16 = 4. Then × before +: 2 × 3 = 6. Last: 4 + 6 = 10."),
                }
            };
        }
    }

    /// <summary>
    /// The teaching portal: a closed-format interactive lesson. (a) explanation cards, (b) "solve it step by step" puzzles
    /// where the student clicks the operation to do next and the expression collapses, (c) a check that must be answered
    /// correctly (retries allowed, explanations shown) to earn the key, then a return portal.
    /// </summary>
    public sealed class PemdasLessonPortal : PracticeGameBase
    {
        public const string Id = "pemdas-lesson";
        private static PemdasLesson pendingLesson;
        private static readonly Color[] BadgeColors =
        {
            new Color(.55f, .36f, .1f), new Color(.16f, .42f, .5f), new Color(.42f, .24f, .6f),
            new Color(.2f, .45f, .28f), new Color(.6f, .22f, .26f)
        };

        private enum Section { Video, Learn, Steps, Check, Key }

        private PemdasLesson lesson;
        private Section section;
        private RectTransform page;
        private readonly List<Image> pills = new List<Image>();
        private readonly List<Section> pillSections = new List<Section>();
        private bool rootGlyph;
        private int cardIndex, walkIndex, checkIndex, firstTry, mistakes, stepNumber;
        private bool checkMissed, checkDone, stepBusy;
        private Coroutine stepRoutine;

        private List<PemdasStepper.Token> tokens;
        private RectTransform expressionRow;
        private readonly Dictionary<int, Graphic> tokenGraphics = new Dictionary<int, Graphic>();
        private TMP_Text stepFeedback, stepHistory, checkCounter, checkExpression, checkFeedback;
        private readonly Button[] checkOptions = new Button[3];
        private readonly List<int> checkCorrect = new List<int>();
        private Button nextButton;

        private RectTransform keyArt, keyGlow, returnPortal;
        private readonly List<RectTransform> sparkles = new List<RectTransform>();
        private RawImage[] returnLayers;
        private float keyTime = -1f;

        public override string GameId => Current != null && !string.IsNullOrEmpty(Current.id) ? Current.id : Id;
        protected override Vector2 CardSize => new Vector2(1320f, 900f);
        protected override string Title => Current != null ? Current.title : "The Order of Operations";
        protected override string Subtitle => Current != null ? Current.subtitle : "";
        // Begin() reads the title before Build() runs, so fall back to the lesson being opened.
        private PemdasLesson Current => lesson ?? pendingLesson;

        public static PemdasLessonPortal Open(Action<PracticeGameResult> onFinished)
        {
            return Open(PemdasLesson.OrderOfOperations(), onFinished);
        }

        public static PemdasLessonPortal Open(PemdasLesson data, Action<PracticeGameResult> onFinished)
        {
            pendingLesson = data ?? PemdasLesson.OrderOfOperations();
            try { return CreateOverlay<PemdasLessonPortal>("Teaching portal - " + pendingLesson.title, onFinished); }
            finally { pendingLesson = null; }
        }

        protected override void Build()
        {
            lesson = pendingLesson ?? PemdasLesson.OrderOfOperations();
            rootGlyph = PemdasExpression.FontHasRoot(Font);
            ValidateChecks();
            BuildPills();
            bool video = !string.IsNullOrWhiteSpace(lesson.TeachingVideoUrl);
            var start = video ? Section.Video : Section.Learn;
            if (lesson.ResumeSection > (int)start) start = (Section)Mathf.Min(lesson.ResumeSection, (int)Section.Check);
            Show(start);
        }

        private void ValidateChecks()
        {
            foreach (var check in lesson.checks)
            {
                int found = -1;
                if (check != null && check.options != null &&
                    PemdasExpression.TryEvaluateInteger(check.expression, out int answer, out _, rootGlyph))
                    found = Array.IndexOf(check.options, answer);
                if (found < 0) Debug.LogWarning("[Lesson] No option matches '" + check?.expression + "'.");
                checkCorrect.Add(found);
            }
        }

        private void BuildPills()
        {
            if (!string.IsNullOrWhiteSpace(lesson.TeachingVideoUrl)) pillSections.Add(Section.Video);
            pillSections.Add(Section.Learn);
            pillSections.Add(Section.Steps);
            pillSections.Add(Section.Check);
            pillSections.Add(Section.Key);
            const float width = 230f, gap = 14f;
            float total = pillSections.Count * width + (pillSections.Count - 1) * gap;
            float x = (CardSize.x - total) / 2f;
            for (int i = 0; i < pillSections.Count; i++)
            {
                var pill = PracticeUi.Panel("Step pill", Card, x + i * (width + gap), 128f, width, 44f, PracticeUi.CellColor);
                PracticeUi.FillText("Label", pill.rectTransform, PillName(pillSections[i]), 21f, PracticeUi.Cream, Font).fontStyle = FontStyles.Bold;
                pills.Add(pill);
            }
        }

        private static string PillName(Section value)
        {
            switch (value)
            {
                case Section.Video: return "VIDEO";
                case Section.Learn: return "1  LEARN";
                case Section.Steps: return "2  TRY IT";
                case Section.Check: return "3  CHECK";
                default: return "4  KEY";
            }
        }

        private void RefreshPills()
        {
            for (int i = 0; i < pills.Count; i++)
                pills[i].color = pillSections[i] == section ? PracticeUi.AccentFill
                    : pillSections[i] < section ? PracticeUi.GoodFill : PracticeUi.CellColor;
        }

        private void Show(Section next)
        {
            section = next;
            if (next != Section.Key && (int)next > lesson.ResumeSection) lesson.ResumeSection = (int)next;
            if (stepRoutine != null) { StopCoroutine(stepRoutine); stepRoutine = null; }
            stepBusy = false;
            if (page != null)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }
            page = PracticeUi.Place("Lesson page", Card, 40f, 190f, CardSize.x - 80f, 690f);
            tokenGraphics.Clear();
            nextButton = null;
            switch (next)
            {
                case Section.Video: BuildVideo(); break;
                case Section.Learn: BuildCard(); break;
                case Section.Steps: BuildSteps(); break;
                case Section.Check: BuildCheck(); break;
                default: BuildKey(); break;
            }
            RefreshPills();
        }

        protected override void OnOpened()
        {
            if (nextButton != null && nextButton.gameObject.activeInHierarchy) Select(nextButton.gameObject);
        }

        // ---------- Video (optional) ----------

        private void BuildVideo()
        {
            float width = page.rect.width > 0 ? page.rect.width : CardSize.x - 80f;
            PracticeUi.Text("Video heading", page, "Watch the lesson video", 0f, 30f, width, 64f, 44f, PracticeUi.Gold, Font,
                TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            PracticeUi.Text("Video copy", page, "Your teacher shared a video about this lesson. It opens in your browser. " +
                "Come back here when it is done, then start the lesson!", 120f, 110f, width - 240f, 100f, 28f, PracticeUi.Cream, Font,
                TextAlignmentOptions.Center);
            PracticeUi.Button("Watch", page, "Watch the video", (width - 520f) / 2f, 250f, 520f, 84f, Font,
                () => Application.OpenURL(lesson.TeachingVideoUrl), null, 30f);
            nextButton = PracticeUi.Button("Start lesson", page, "Start the lesson", (width - 520f) / 2f, 360f, 520f, 84f, Font,
                () => { cardIndex = 0; Show(Section.Learn); }, PracticeUi.AccentFill, 30f);
            Select(nextButton.gameObject);
        }

        // ---------- (a) Explanation cards ----------

        private void BuildCard()
        {
            const float width = 1240f;
            cardIndex = Mathf.Clamp(cardIndex, 0, Mathf.Max(0, lesson.cards.Count - 1));
            if (lesson.cards.Count == 0) { Show(Section.Steps); return; }
            var card = lesson.cards[cardIndex];
            var badge = PracticeUi.Panel("Badge", page, 0f, 10f, 230f, 230f, BadgeColors[cardIndex % BadgeColors.Length]);
            var badgeText = PracticeUi.FillText("Badge letters", badge.rectTransform, Glyphs(card.badge), 96f, PracticeUi.Cream, Font,
                TextAlignmentOptions.Center, 12f);
            badgeText.fontStyle = FontStyles.Bold;
            PracticeUi.AutoSize(badgeText, 34f);
            StartCoroutine(PracticeUi.Pop(badge.transform, .35f, .12f));
            var heading = PracticeUi.Text("Heading", page, Glyphs(card.heading), 270f, 10f, width - 270f, 64f, 44f, PracticeUi.Gold, Font);
            heading.fontStyle = FontStyles.Bold;
            PracticeUi.AutoSize(heading, 26f);
            var body = PracticeUi.Text("Body", page, Glyphs(card.body), 270f, 84f, width - 270f, 236f, 30f, PracticeUi.Cream, Font,
                TextAlignmentOptions.TopLeft);
            PracticeUi.AutoSize(body, 18f);
            var example = PracticeUi.Panel("Example", page, 0f, 340f, width, 180f, PracticeUi.CellColor);
            PracticeUi.Text("Example label", example.rectTransform, "EXAMPLE", 24f, 12f, 400f, 30f, 20f, PracticeUi.Teal, Font).fontStyle = FontStyles.Bold;
            var exampleText = PracticeUi.Text("Example text", example.rectTransform, Glyphs(card.example), 24f, 48f, width - 48f, 118f, 46f,
                PracticeUi.Cream, Font, TextAlignmentOptions.Center);
            PracticeUi.AutoSize(exampleText, 22f);
            PracticeUi.Text("Card counter", page, "Card " + (cardIndex + 1) + " of " + lesson.cards.Count +
                "   •   use the arrow keys or the buttons", 0f, 536f, width, 36f, 22f, PracticeUi.Muted, Font, TextAlignmentOptions.Center);
            bool canGoBack = cardIndex > 0 || pillSections.Contains(Section.Video);
            var back = PracticeUi.Button("Back", page, "Back", 0f, 600f, 260f, 74f, Font, PreviousCard, null, 28f);
            back.interactable = canGoBack;
            bool last = cardIndex >= lesson.cards.Count - 1;
            nextButton = PracticeUi.Button("Next", page, last ? "Try it yourself!" : "Next", width - 320f, 600f, 320f, 74f, Font,
                NextCard, PracticeUi.AccentFill, 28f);
            Select(nextButton.gameObject);
        }

        private void NextCard()
        {
            if (section != Section.Learn) return;
            if (cardIndex < lesson.cards.Count - 1) { cardIndex++; Show(Section.Learn); }
            // After a review, jump back to where the student was.
            else Show(lesson.ResumeSection >= (int)Section.Check ? Section.Check : Section.Steps);
        }

        private void PreviousCard()
        {
            if (section != Section.Learn) return;
            if (cardIndex > 0) { cardIndex--; Show(Section.Learn); }
            else if (pillSections.Contains(Section.Video)) Show(Section.Video);
        }

        // ---------- (b) Solve it step by step ----------

        private void BuildSteps()
        {
            const float width = 1240f;
            // Skip any malformed puzzles (teachers may edit them).
            while (walkIndex < lesson.walkthroughs.Count && PemdasStepper.Tokenize(lesson.walkthroughs[walkIndex]) == null)
            {
                Debug.LogWarning("[Lesson] Skipping step puzzle '" + lesson.walkthroughs[walkIndex] + "'.");
                walkIndex++;
            }
            if (walkIndex >= lesson.walkthroughs.Count) { checkIndex = 0; Show(Section.Check); return; }
            tokens = PemdasStepper.Tokenize(lesson.walkthroughs[walkIndex]);
            stepNumber = 0;
            PracticeUi.Text("Steps info", page, "Puzzle " + (walkIndex + 1) + " of " + lesson.walkthroughs.Count +
                "   •   Click the operation that must be done NEXT and watch the expression shrink!", 0f, 0f, width, 40f, 24f,
                PracticeUi.Teal, Font, TextAlignmentOptions.Center);
            expressionRow = PracticeUi.Place("Expression row", page, 0f, 56f, width, 160f);
            PracticeUi.Fill(expressionRow, PracticeUi.CellColor);
            stepFeedback = PracticeUi.Text("Step feedback", page, "", 0f, 232f, width, 80f, 28f, PracticeUi.Muted, Font,
                TextAlignmentOptions.Center);
            PracticeUi.AutoSize(stepFeedback, 16f);
            PracticeUi.Panel("History back", page, 120f, 322f, width - 240f, 254f, new Color(.06f, .08f, .11f, 1f));
            stepHistory = PracticeUi.Text("Step history", page, "", 150f, 332f, width - 300f, 234f, 26f, PracticeUi.Cream, Font,
                TextAlignmentOptions.TopLeft);
            PracticeUi.AutoSize(stepHistory, 14f);
            PracticeUi.Button("Review", page, "Review the cards", 0f, 600f, 320f, 74f, Font,
                () => { cardIndex = 0; Show(Section.Learn); }, null, 26f);
            nextButton = PracticeUi.Button("Next puzzle", page, walkIndex >= lesson.walkthroughs.Count - 1 ? "Check time!" : "Next puzzle",
                width - 320f, 600f, 320f, 74f, Font, NextWalkthrough, PracticeUi.AccentFill, 28f);
            nextButton.gameObject.SetActive(false);
            stepHistory.text = "Start:   " + PemdasStepper.Display(tokens);
            SetStepFeedback("Which operation comes first? Click it!", PracticeUi.Muted);
            RenderTokens(-1);
        }

        private void RenderTokens(int popIndex)
        {
            for (int i = expressionRow.childCount - 1; i >= 0; i--)
            {
                var child = expressionRow.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            tokenGraphics.Clear();
            const float gap = 10f, rowHeight = 160f;
            var widths = new List<float>();
            float total = 0f;
            for (int i = 0; i < tokens.Count; i++)
            {
                float w = TokenWidth(i);
                widths.Add(w);
                if (w > 0f) total += w + gap;
            }
            total -= gap;
            float scale = Mathf.Min(1f, (1240f - 40f) / Mathf.Max(1f, total));
            float x = (1240f - total * scale) / 2f;
            for (int i = 0; i < tokens.Count; i++)
            {
                float w = widths[i] * scale;
                if (w <= 0f) continue;
                var token = tokens[i];
                int index = i;
                if (token.Type == PemdasStepper.Kind.Operator)
                {
                    bool exponent = token.Op == '^';
                    string label = exponent ? tokens[i + 1].Value.ToString() : PemdasStepper.Symbol(token.Op);
                    float h = exponent ? 70f : 96f;
                    var button = PracticeUi.Button(exponent ? "Exponent" : "Operation", expressionRow, label, x,
                        exponent ? 14f : (rowHeight - h) / 2f, w, h, Font, null, PracticeUi.ButtonFill, exponent ? 40f : 56f);
                    var rect = button.GetComponent<RectTransform>();
                    button.onClick.AddListener(() => ClickOperation(index, rect));
                    var outline = button.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(PracticeUi.Gold.r, PracticeUi.Gold.g, PracticeUi.Gold.b, .6f);
                    outline.effectDistance = new Vector2(2f, -2f);
                    tokenGraphics[index] = button.image;
                    if (exponent) tokenGraphics[index + 1] = button.image;
                }
                else
                {
                    string label = token.Type == PemdasStepper.Kind.Number ? token.Value.ToString()
                        : token.Type == PemdasStepper.Kind.Open ? "(" : ")";
                    var text = PracticeUi.Text(token.Type == PemdasStepper.Kind.Number ? "Number" : "Bracket", expressionRow, label,
                        x, 20f, w, 120f, 66f * Mathf.Max(.7f, scale), token.Type == PemdasStepper.Kind.Number ? PracticeUi.Cream : PracticeUi.Muted,
                        Font, TextAlignmentOptions.Center);
                    text.fontStyle = FontStyles.Bold;
                    tokenGraphics[index] = text;
                    if (index == popIndex) StartCoroutine(PracticeUi.Pop(text.transform, .4f, .45f));
                }
                x += w + gap * scale;
            }
        }

        private float TokenWidth(int i)
        {
            var token = tokens[i];
            switch (token.Type)
            {
                case PemdasStepper.Kind.Number:
                    // The exponent's number is drawn inside its raised button.
                    if (i > 0 && tokens[i - 1].Type == PemdasStepper.Kind.Operator && tokens[i - 1].Op == '^') return 0f;
                    return 24f + 38f * token.Value.ToString().Length;
                case PemdasStepper.Kind.Operator:
                    return token.Op == '^' ? 30f + 24f * tokens[i + 1].Value.ToString().Length : 88f;
                default: return 36f;
            }
        }

        private void ClickOperation(int index, RectTransform rect)
        {
            if (!IsOpen || stepBusy || section != Section.Steps || InputBlocked || PemdasStepper.IsSolved(tokens)) return;
            var valid = PemdasStepper.NextOperators(tokens);
            if (!valid.Contains(index))
            {
                mistakes++;
                StartCoroutine(PracticeUi.Shake(rect));
                SetStepFeedback(PemdasStepper.Hint(tokens, index), PracticeUi.Rose);
                return;
            }
            stepBusy = true;
            stepRoutine = StartCoroutine(Collapse(index));
        }

        private IEnumerator Collapse(int index)
        {
            foreach (int part in new[] { index - 1, index, index + 1 })
                if (tokenGraphics.TryGetValue(part, out var graphic) && graphic != null)
                    graphic.color = graphic is TMP_Text ? PracticeUi.Teal : PracticeUi.GoodFill;
            string rule = PemdasStepper.RuleName(tokens, index);
            float wait = 0f;
            while (wait < .45f) { wait += Time.unscaledDeltaTime; yield return null; }
            int at = PemdasStepper.Apply(tokens, index, out string worked);
            stepNumber++;
            stepHistory.text += "\nStep " + stepNumber + ":   " + worked + "      <color=#9FB3C2>(" + rule + ")</color>";
            RenderTokens(at);
            if (PemdasStepper.IsSolved(tokens))
            {
                SetStepFeedback("Solved! The answer is " + tokens[0].Value + ". Great work!", PracticeUi.Gold);
                nextButton.gameObject.SetActive(true);
                Select(nextButton.gameObject);
            }
            else SetStepFeedback("Yes! " + worked + ". What comes next?", PracticeUi.Teal);
            stepBusy = false;
            stepRoutine = null;
        }

        private void NextWalkthrough()
        {
            if (section != Section.Steps || !PemdasStepper.IsSolved(tokens)) return;
            walkIndex++;
            if (walkIndex < lesson.walkthroughs.Count) Show(Section.Steps);
            else { checkIndex = 0; Show(Section.Check); }
        }

        private void SetStepFeedback(string message, Color color)
        {
            stepFeedback.text = message;
            stepFeedback.color = color;
        }

        // ---------- (c) Check for the key ----------

        private void BuildCheck()
        {
            const float width = 1240f;
            if (lesson.checks.Count == 0) { Show(Section.Key); return; }
            checkIndex = Mathf.Clamp(checkIndex, 0, lesson.checks.Count - 1);
            checkCounter = PracticeUi.Text("Check counter", page, "", 0f, 0f, width, 40f, 24f, PracticeUi.Teal, Font, TextAlignmentOptions.Center);
            var area = PracticeUi.Panel("Check area", page, 0f, 50f, width, 150f, PracticeUi.CellColor);
            checkExpression = PracticeUi.FillText("Check expression", area.rectTransform, "", 70f, PracticeUi.Cream, Font);
            checkExpression.fontStyle = FontStyles.Bold;
            PracticeUi.AutoSize(checkExpression, 30f);
            const float optionWidth = 340f, gap = 40f;
            float startX = (width - (3 * optionWidth + 2 * gap)) / 2f;
            for (int i = 0; i < 3; i++)
            {
                int choice = i;
                checkOptions[i] = PracticeUi.Button("Option " + i, page, "", startX + i * (optionWidth + gap), 226f, optionWidth, 92f, Font,
                    () => Pick(choice), null, 42f);
            }
            checkFeedback = PracticeUi.Text("Check feedback", page, "", 60f, 340f, width - 120f, 150f, 28f, PracticeUi.Muted, Font,
                TextAlignmentOptions.Center);
            PracticeUi.AutoSize(checkFeedback, 16f);
            PracticeUi.Button("Review", page, "Review the cards", 0f, 600f, 320f, 74f, Font,
                () => { cardIndex = 0; Show(Section.Learn); }, null, 26f);
            nextButton = PracticeUi.Button("Next question", page, "", width - 320f, 600f, 320f, 74f, Font, NextCheck, PracticeUi.AccentFill, 28f);
            ShowCheck(checkIndex);
        }

        private void ShowCheck(int index)
        {
            checkIndex = index;
            checkMissed = checkDone = false;
            var check = lesson.checks[index];
            checkCounter.text = "Key check " + (index + 1) + " of " + lesson.checks.Count +
                "   •   answer correctly to earn the " + lesson.keyName + "   (keys 1, 2, 3)";
            PemdasExpression.TryParse(check.expression, rootGlyph, out _, out string display, out _);
            checkExpression.text = display + " = ?";
            for (int i = 0; i < checkOptions.Length; i++)
            {
                bool exists = check.options != null && i < check.options.Length;
                checkOptions[i].gameObject.SetActive(exists);
                if (!exists) continue;
                checkOptions[i].interactable = true;
                checkOptions[i].image.color = PracticeUi.ButtonFill;
                PracticeUi.ButtonLabel(checkOptions[i]).text = (i + 1) + ")  " + check.options[i];
            }
            SetCheckFeedback("Work it out step by step, then choose your answer.", PracticeUi.Muted);
            PracticeUi.ButtonLabel(nextButton).text = index >= lesson.checks.Count - 1 ? "Get my key!" : "Next question";
            nextButton.gameObject.SetActive(false);
            if (checkOptions[0].gameObject.activeSelf) Select(checkOptions[0].gameObject);
        }

        private void Pick(int choice)
        {
            if (!IsOpen || section != Section.Check || checkDone || InputBlocked) return;
            var button = checkOptions[choice];
            if (!button.gameObject.activeSelf || !button.interactable) return;
            var check = lesson.checks[checkIndex];
            int correct = checkCorrect[checkIndex];
            string solution = Glyphs(check.solution ?? "");
            if (choice == correct || correct < 0)
            {
                checkDone = true;
                if (!checkMissed) firstTry++;
                button.image.color = PracticeUi.GoodFill;
                foreach (var option in checkOptions) option.interactable = false;
                StartCoroutine(PracticeUi.Pop(button.transform));
                SetCheckFeedback("Correct!  " + solution, PracticeUi.Teal);
                nextButton.gameObject.SetActive(true);
                Select(nextButton.gameObject);
                return;
            }
            mistakes++;
            checkMissed = true;
            button.interactable = false;
            button.image.color = PracticeUi.BadFill;
            StartCoroutine(PracticeUi.Shake(button.GetComponent<RectTransform>()));
            SetCheckFeedback("Not quite. Here is how it works:\n" + solution + "\nNow try again: you can do it!", PracticeUi.Rose);
            for (int i = 0; i < checkOptions.Length; i++)
                if (checkOptions[i].gameObject.activeSelf && checkOptions[i].interactable) { Select(checkOptions[i].gameObject); break; }
        }

        private void NextCheck()
        {
            if (section != Section.Check || !checkDone) return;
            if (checkIndex < lesson.checks.Count - 1) ShowCheck(checkIndex + 1);
            else Show(Section.Key);
        }

        private void SetCheckFeedback(string message, Color color)
        {
            checkFeedback.text = message;
            checkFeedback.color = color;
        }

        // ---------- The key and the way back ----------

        private void BuildKey()
        {
            const float width = 1240f;
            IsCompleted = true;
            lesson.ResumeSection = 0;
            PracticeUi.ButtonLabel(CloseButton).text = "Finish";
            var heading = PracticeUi.Text("Key heading", page, "You earned the " + lesson.keyName + "!", 0f, 0f, width, 70f, 54f,
                PracticeUi.Gold, Font, TextAlignmentOptions.Center);
            heading.fontStyle = FontStyles.Bold;
            PracticeUi.AutoSize(heading, 30f);

            // A big golden key, built from the portal textures so no art assets are needed.
            var stage = PracticeUi.Place("Key stage", page, 120f, 90f, 460f, 360f);
            keyGlow = Layer("Key glow", stage, PortalTextures.Glow, 460f, new Color(1f, .78f, .32f, .55f));
            keyArt = new GameObject("Key", typeof(RectTransform)).GetComponent<RectTransform>();
            keyArt.SetParent(stage, false);
            keyArt.anchorMin = keyArt.anchorMax = keyArt.pivot = new Vector2(.5f, .5f);
            keyArt.sizeDelta = Vector2.zero;
            var gold = new Color(1f, .8f, .3f);
            var bow = Layer("Key bow", keyArt, PortalTextures.Ring, 190f, gold);
            bow.anchoredPosition = new Vector2(-105f, 0f);
            var bowCore = Layer("Key bow glow", keyArt, PortalTextures.Glow, 120f, new Color(1f, .9f, .55f, .8f));
            bowCore.anchoredPosition = new Vector2(-105f, 0f);
            Bar("Key shaft", new Vector2(65f, 0f), new Vector2(250f, 30f), gold);
            Bar("Key tooth", new Vector2(165f, -38f), new Vector2(30f, 52f), gold);
            Bar("Key tooth", new Vector2(115f, -32f), new Vector2(26f, 38f), gold);
            var gem = Bar("Key gem", new Vector2(-105f, 0f), new Vector2(40f, 40f), PracticeUi.Teal);
            gem.localRotation = Quaternion.Euler(0f, 0f, 45f);
            sparkles.Clear();
            for (int i = 0; i < 7; i++)
            {
                var spark = Bar("Sparkle", Vector2.zero, new Vector2(16f, 16f), PracticeUi.Cream);
                spark.SetParent(stage, false);
                spark.localRotation = Quaternion.Euler(0f, 0f, 45f);
                sparkles.Add(spark);
            }
            keyArt.localScale = Vector3.zero;

            // The return portal grows beside it.
            var portalStage = PracticeUi.Place("Return portal stage", page, 680f, 90f, 440f, 360f);
            var tint = PracticeUi.Teal;
            returnPortal = new GameObject("Return portal", typeof(RectTransform)).GetComponent<RectTransform>();
            returnPortal.SetParent(portalStage, false);
            returnPortal.anchorMin = returnPortal.anchorMax = returnPortal.pivot = new Vector2(.5f, .5f);
            returnPortal.sizeDelta = Vector2.zero;
            returnLayers = new[]
            {
                Layer("Halo", returnPortal, PortalTextures.Glow, 420f, new Color(tint.r, tint.g, tint.b, .35f)).GetComponent<RawImage>(),
                Layer("Void", returnPortal, PortalTextures.Disc, 300f, new Color(.02f, .06f, .09f, .95f)).GetComponent<RawImage>(),
                Layer("Swirl A", returnPortal, PortalTextures.Swirl, 296f, new Color(tint.r, tint.g, tint.b, .9f)).GetComponent<RawImage>(),
                Layer("Swirl B", returnPortal, PortalTextures.Swirl, 230f, new Color(.55f, .75f, 1f, .75f)).GetComponent<RawImage>(),
                Layer("Core", returnPortal, PortalTextures.Glow, 180f, new Color(.85f, 1f, .97f, .8f)).GetComponent<RawImage>(),
                Layer("Rim", returnPortal, PortalTextures.Ring, 320f, new Color(.8f, 1f, .95f, 1f)).GetComponent<RawImage>(),
            };
            returnPortal.localScale = Vector3.zero;
            PracticeUi.Text("Portal caption", page, "A portal has opened to take you back!", 640f, 462f, 520f, 40f, 24f, PracticeUi.Muted, Font,
                TextAlignmentOptions.Center);
            PracticeUi.Text("Key caption", page, "Keep it safe!", 120f, 462f, 460f, 40f, 24f, PracticeUi.Muted, Font, TextAlignmentOptions.Center);
            var reward = PracticeUi.Text("Reward", page, string.IsNullOrEmpty(lesson.RewardText) ? "" : lesson.RewardText,
                0f, 512f, width, 50f, 34f, PracticeUi.Gold, Font, TextAlignmentOptions.Center);
            reward.fontStyle = FontStyles.Bold;
            nextButton = PracticeUi.Button("Step through", page, "Step through the portal", (width - 560f) / 2f, 586f, 560f, 88f, Font,
                () => Finish(true), PracticeUi.AccentFill, 34f);
            Select(nextButton.gameObject);
            keyTime = 0f;

            RectTransform Bar(string name, Vector2 offset, Vector2 size, Color color)
            {
                var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.raycastTarget = false;
                image.color = color;
                var rect = image.rectTransform;
                rect.SetParent(keyArt, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = offset;
                rect.sizeDelta = size;
                return rect;
            }
        }

        private static RectTransform Layer(string name, Transform parent, Texture texture, float size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.texture = texture;
            image.color = color;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(size, size);
            return rect;
        }

        private void AnimateKey(float dt)
        {
            if (section != Section.Key || keyTime < 0f || keyArt == null) return;
            keyTime += dt;
            float pop = keyTime < .7f ? EaseOutBack(Mathf.Clamp01(keyTime / .7f)) : 1f;
            float bob = Mathf.Sin(keyTime * 2.2f);
            keyArt.localScale = Vector3.one * pop * (1f + .03f * bob);
            keyArt.localRotation = Quaternion.Euler(0f, 0f, -18f + 6f * Mathf.Sin(keyTime * 1.6f));
            keyArt.anchoredPosition = new Vector2(0f, 8f * bob);
            float glow = .5f + .2f * Mathf.Sin(keyTime * 3f);
            keyGlow.localScale = Vector3.one * Mathf.Min(1f, keyTime * 2f) * (1f + .08f * Mathf.Sin(keyTime * 2.4f));
            keyGlow.GetComponent<RawImage>().color = new Color(1f, .78f, .32f, glow);
            for (int i = 0; i < sparkles.Count; i++)
            {
                float angle = keyTime * (.9f + i * .08f) + i * Mathf.PI * 2f / sparkles.Count;
                float radius = 150f + 25f * Mathf.Sin(keyTime * 2f + i);
                sparkles[i].anchoredPosition = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * .7f);
                sparkles[i].localScale = Vector3.one * Mathf.Clamp01(keyTime - .4f) * (.6f + .4f * Mathf.Abs(Mathf.Sin(keyTime * 4f + i)));
            }
            float grow = Mathf.Clamp01((keyTime - .9f) / 1.2f);
            returnPortal.localScale = Vector3.one * (grow <= 0f ? 0f : EaseOutBack(grow));
            if (returnLayers != null)
            {
                returnLayers[2].rectTransform.localRotation = Quaternion.Euler(0f, 0f, keyTime * 60f);
                returnLayers[3].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -keyTime * 95f);
                returnLayers[5].rectTransform.localScale = Vector3.one * (1f + .04f * Mathf.Sin(keyTime * 3.1f));
            }
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        private void Update()
        {
            if (!IsOpen) return;
            AnimateKey(Time.unscaledDeltaTime);
            if (InputBlocked || TypingInField()) return;
            var keys = Keyboard.current;
            if (keys == null) return;
            if (section == Section.Learn)
            {
                if (keys.rightArrowKey.wasPressedThisFrame) NextCard();
                else if (keys.leftArrowKey.wasPressedThisFrame) PreviousCard();
            }
            else if (section == Section.Check && !checkDone)
            {
                if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) Pick(0);
                else if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) Pick(1);
                else if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) Pick(2);
            }
        }

        private string Glyphs(string text)
        {
            return rootGlyph || text == null ? text : text.Replace("√", "sqrt ");
        }

        protected override PracticeGameResult CreateResult(bool completed)
        {
            return new PracticeGameResult(GameId, firstTry, lesson != null ? lesson.checks.Count : 0, mistakes, completed && IsCompleted);
        }
    }
}

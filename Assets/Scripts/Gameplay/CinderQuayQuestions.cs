using System;
using System.Collections;
using System.Collections.Generic;

namespace ImagineQuest.Gameplay
{
    public sealed class CinderQuayQuestion
    {
        public string Prompt;
        public string[] Options;
        public int CorrectOption;
        public string Explanation;
    }

    public sealed class CinderQuayQuestions
    {
        public static readonly string[] Ids = { "anvil", "workbench", "forge", "vault" };
        public static readonly string[] Names = { "Anvil", "Workbench", "Forge", "Vault" };
        public CinderQuayQuestion[] Items;

        public static int PromptLimit(int question) => question == 3 ? 80 : 180;
        public static int OptionLimit(int question) => question == 3 ? 24 : 90;

        public static CinderQuayQuestions Defaults()
        {
            var result = new CinderQuayQuestions { Items = new CinderQuayQuestion[4] };
            for (int i = 0; i < 3; i++)
                result.Items[i] = new CinderQuayQuestion {
                    Prompt = WorkshopBladeTrial.Questions[i], Options = (string[])WorkshopBladeTrial.Options[i].Clone(),
                    CorrectOption = WorkshopBladeTrial.Keys[i], Explanation = WorkshopBladeTrial.Explanations[i]
                };
            result.Items[3] = new CinderQuayQuestion {
                Prompt = "OFFER  2 × 3", Options = new[] { "4", "6", "8" }, CorrectOption = 1
            };
            return result;
        }

        public void Validate()
        {
            if (Items == null || Items.Length != 4) throw new InvalidOperationException("All four questions are required.");
            for (int i = 0; i < Items.Length; i++)
            {
                var question = Items[i];
                if (question == null || string.IsNullOrWhiteSpace(question.Prompt) || question.Prompt.Length > PromptLimit(i))
                    throw new InvalidOperationException(Names[i] + " needs a question of up to " + PromptLimit(i) + " characters.");
                if (question.Options == null || question.Options.Length != 3 || question.CorrectOption < 0 || question.CorrectOption > 2)
                    throw new InvalidOperationException(Names[i] + " needs three options and a correct answer.");
                var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string option in question.Options)
                {
                    if (string.IsNullOrWhiteSpace(option) || option.Length > OptionLimit(i))
                        throw new InvalidOperationException(Names[i] + " options must contain 1–" + OptionLimit(i) + " characters.");
                    if (!unique.Add(option.Trim()))
                        throw new InvalidOperationException(Names[i] + " must have three different options.");
                }
            }
        }

        public List<object> ToFirestore()
        {
            Validate();
            var result = new List<object>();
            for (int i = 0; i < Items.Length; i++)
                result.Add(new Dictionary<string, object> {
                    { "id", Ids[i] }, { "prompt", Items[i].Prompt.Trim() },
                    { "options", new List<string>(Items[i].Options) }, { "correctOption", Items[i].CorrectOption }
                });
            return result;
        }

        public static CinderQuayQuestions FromDocument(IDictionary<string, object> document)
        {
            if (document == null || !document.TryGetValue("questions", out var value)) return Defaults();
            if (!(value is IList rows) || rows.Count != 4)
                throw new InvalidOperationException("The class question set is incomplete. Ask your teacher to save all four questions.");
            var result = new CinderQuayQuestions { Items = new CinderQuayQuestion[4] };
            for (int i = 0; i < 4; i++)
            {
                if (!(rows[i] is IDictionary<string, object> row) ||
                    !row.TryGetValue("id", out var id) || !(id is string key) || key != Ids[i] ||
                    !row.TryGetValue("prompt", out var prompt) || !(prompt is string text) ||
                    !row.TryGetValue("options", out var options) || !(options is IList choices) || choices.Count != 3 ||
                    !row.TryGetValue("correctOption", out var correct))
                    throw new InvalidOperationException("The class questions could not be read. Ask your teacher to save them again.");
                long answer = correct is long number ? number : correct is int small ? small : -1;
                if (answer < 0 || answer > 2) throw new InvalidOperationException("A class question has an invalid correct answer.");
                var question = new CinderQuayQuestion { Prompt = text, Options = new string[3], CorrectOption = (int)answer };
                for (int j = 0; j < 3; j++) question.Options[j] = choices[j] as string;
                question.Explanation = "The correct answer is " + question.Options[question.CorrectOption] + ".";
                result.Items[i] = question;
            }
            result.Validate();
            return result;
        }

        public static long Revision(IDictionary<string, object> document)
        {
            if (!document.TryGetValue("questionsRevision", out var value)) return 0;
            long revision = value is long number ? number : value is int small ? small : -1;
            if (revision < 0) throw new InvalidOperationException("The class question revision is invalid.");
            return revision;
        }
    }
}

using System.Collections;
using System.Linq;
using ImagineQuest.Gameplay.PracticeGames;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class PracticePortalCompletionTests
{
    private PracticeGameBase game;

    [UnityTest]
    public IEnumerator MagicWordUnlocksOnlyAfterTheLastCorrectAnswer()
    {
        var puzzle = MagicWordPuzzle.Default();
        PracticeGameResult result = null;
        game = PemdasMagicWordGame.Open(puzzle, completed => result = completed);
        yield return null;

        var input = Find<TMP_InputField>("Word input");
        var confirm = Find<Button>("Confirm word");
        AssertGuessBlocked(input, confirm, puzzle.word);
        Find<Button>("Option 0").onClick.Invoke(); // 14 is incorrect for the first question.
        AssertGuessBlocked(input, confirm, puzzle.word);

        var correctChoices = new[] { 1, 0, 2, 1, 0, 2 };
        for (int i = 0; i < correctChoices.Length; i++)
        {
            Find<Button>("Option " + correctChoices[i]).onClick.Invoke();
            if (i == correctChoices.Length - 1) break;
            AssertGuessBlocked(input, confirm, puzzle.word);
            Find<Button>("Next").onClick.Invoke();
        }

        Assert.IsTrue(input.interactable);
        Assert.IsTrue(confirm.interactable);
        input.SetTextWithoutNotify(puzzle.word);
        input.onSubmit.Invoke(puzzle.word);
        Assert.IsTrue(game.IsCompleted);
        Assert.IsNull(result);
        confirm.onClick.Invoke();
        Assert.That(result?.Completed, Is.True);
        Assert.AreEqual(puzzle.questions.Count, result.Total);
        Assert.AreEqual(1, result.Mistakes);
    }

    [UnityTest]
    public IEnumerator MysteryPhraseRequiresAllQuestionsAndCountsTheGivenCellAsSolved()
    {
        var puzzle = MysteryPhrasePuzzle.TeacherWorksheet();
        PracticeGameResult result = null;
        game = PemdasMysteryPhraseGame.Open(puzzle, completed => result = completed);
        yield return null;

        var input = Find<TMP_InputField>("Phrase input");
        var confirm = Find<Button>("Confirm phrase");
        AssertGuessBlocked(input, confirm, puzzle.phrase);
        var mathAnswers = new[] { 49, 5, 9, 17, 50, 1, 22, 6, 7, 8, 2, 19, 40, 3, 14 };
        Assert.IsFalse(Find<RectTransform>("Cell 15").Find("Answer").GetComponent<TMP_InputField>().interactable);
        for (int i = 0; i < mathAnswers.Length; i++)
        {
            var cell = Find<RectTransform>("Cell " + i);
            var answer = cell.Find("Answer").GetComponent<TMP_InputField>();
            answer.SetTextWithoutNotify(mathAnswers[i].ToString());
            cell.Find("Check").GetComponent<Button>().onClick.Invoke();
            if (i < mathAnswers.Length - 1) AssertGuessBlocked(input, confirm, puzzle.phrase);
        }

        Assert.IsTrue(input.interactable);
        Assert.IsTrue(confirm.interactable);
        input.SetTextWithoutNotify(puzzle.phrase);
        confirm.onClick.Invoke();
        Assert.IsTrue(game.IsCompleted);
        Find<Button>("Leave").onClick.Invoke();
        Assert.That(result?.Completed, Is.True);
        Assert.AreEqual(mathAnswers.Length, result.Total);
        Assert.AreEqual(mathAnswers.Length, result.Correct);
    }

    private void AssertGuessBlocked(TMP_InputField input, Button confirm, string answer)
    {
        Assert.IsFalse(input.interactable);
        Assert.IsFalse(confirm.interactable);
        input.SetTextWithoutNotify(answer);
        input.onSubmit.Invoke(answer);
        confirm.onClick.Invoke();
        Assert.IsFalse(game.IsCompleted);
    }

    private T Find<T>(string childName) where T : Component =>
        game.GetComponentsInChildren<T>(true).Single(component => component.name == childName);

    [UnityTearDown]
    public IEnumerator ClosePractice()
    {
        if (game != null) game.Abort();
        yield return null;
    }
}

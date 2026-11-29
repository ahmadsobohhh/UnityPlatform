using System;
using System.Collections.Generic;
using ImagineQuest.Gameplay;
using NUnit.Framework;

public class CinderQuayQuestionTests
{
    [Test]
    public void ExistingClassesUseTheOriginalFourQuestions()
    {
        var questions = CinderQuayQuestions.FromDocument(new Dictionary<string, object>());
        Assert.AreEqual(4, questions.Items.Length);
        Assert.AreEqual(WorkshopBladeTrial.Questions[0], questions.Items[0].Prompt);
        Assert.AreEqual("OFFER  2 × 3", questions.Items[3].Prompt);
        CollectionAssert.AreEqual(new[] { "4", "6", "8" }, questions.Items[3].Options);
        Assert.AreEqual(1, questions.Items[3].CorrectOption);
    }

    [Test]
    public void SavedQuestionsRoundTripAndDriveAllThreeStationAnswers()
    {
        var questions = CinderQuayQuestions.Defaults();
        for (int i = 0; i < 4; i++)
        {
            questions.Items[i].Prompt = "Choose blue at " + CinderQuayQuestions.Names[i];
            questions.Items[i].Options = new[] { "Red", "Green", "Blue" };
            questions.Items[i].CorrectOption = 2;
        }
        var rows = questions.ToFirestore();
        foreach (Dictionary<string, object> row in rows) row["correctOption"] = 2L;
        var loaded = CinderQuayQuestions.FromDocument(new Dictionary<string, object> { { "questions", rows } });
        var trial = new WorkshopBladeTrial();
        trial.Configure(loaded);
        for (int i = 0; i < 3; i++)
        {
            Assert.IsTrue(trial.TryAnswer(i, 2, out bool correct));
            Assert.IsTrue(correct);
            Assert.AreEqual("The correct answer is Blue.", trial.Question(i).Explanation);
            Assert.IsFalse(trial.TryAnswer(i, 2, out _));
        }
        Assert.AreEqual(3, trial.Correct);
        Assert.AreEqual(40, trial.Damage);
        Assert.AreEqual(2, loaded.Items[3].CorrectOption);
        Assert.AreEqual("Blue", loaded.Items[3].Options[2]);
        var original = new WorkshopBladeTrial();
        original.TryAnswer(0, 2, out bool originalCorrect);
        Assert.IsFalse(originalCorrect, "A customized class must not change the shared defaults.");
    }

    [Test]
    public void BlankDuplicateOversizedAndInvalidAnswersCannotBeSaved()
    {
        var questions = CinderQuayQuestions.Defaults();
        questions.Items[0].Prompt = " ";
        Assert.Throws<InvalidOperationException>(() => questions.ToFirestore());
        questions = CinderQuayQuestions.Defaults();
        questions.Items[3].Options[0] = "6";
        Assert.Throws<InvalidOperationException>(() => questions.ToFirestore());
        questions = CinderQuayQuestions.Defaults();
        questions.Items[3].Options[0] = new string('x', 25);
        Assert.Throws<InvalidOperationException>(() => questions.ToFirestore());
        questions = CinderQuayQuestions.Defaults();
        questions.Items[1].CorrectOption = 3;
        Assert.Throws<InvalidOperationException>(() => questions.ToFirestore());
    }

    [Test]
    public void MalformedSavedQuestionsAreRejectedAndMissingRevisionIsSupported()
    {
        Assert.AreEqual(0, CinderQuayQuestions.Revision(new Dictionary<string, object>()));
        Assert.Throws<InvalidOperationException>(() => CinderQuayQuestions.FromDocument(
            new Dictionary<string, object> { { "questions", new List<object>() } }));
        var rows = CinderQuayQuestions.Defaults().ToFirestore();
        ((Dictionary<string, object>)rows[0])["correctOption"] = 1.5;
        Assert.Throws<InvalidOperationException>(() => CinderQuayQuestions.FromDocument(
            new Dictionary<string, object> { { "questions", rows } }));
    }
}

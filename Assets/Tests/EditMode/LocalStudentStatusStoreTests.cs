using System;
using System.IO;
using ImagineQuest.Student;
using NUnit.Framework;
using UnityEngine;

public sealed class LocalStudentStatusStoreTests
{
    private string directory;
    private LocalStudentStatusStore store;
    private static LocalStatusReward Reward(string receipt, int xp = 25) =>
        new LocalStatusReward { Receipt = receipt, Xp = xp, Title = "Craft mastered", Detail = "Local workshop" };

    [SetUp]
    public void SetUp()
    {
        directory = Path.Combine(Application.temporaryCachePath, "LocalStatusTests-" + Guid.NewGuid().ToString("N"));
        store = new LocalStudentStatusStore(directory);
    }

    [TearDown]
    public void TearDown()
    {
        Assert.That(Path.GetFullPath(directory), Does.StartWith(Path.GetFullPath(Application.temporaryCachePath) + Path.DirectorySeparatorChar + "LocalStatusTests-"));
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }

    [Test]
    public void FreshLocalStudentStartsAtFiftyHeartsAndZeroXp()
    {
        var saved = store.Load("student-a");
        Assert.AreEqual(50, saved.hearts); Assert.AreEqual(0, saved.xp);
        Assert.IsTrue(File.Exists(store.FilePath("student-a")));
        Assert.That(Path.GetFileName(store.FilePath("student-a")), Does.Not.Contain("student-a"));
    }

    [Test]
    public void CorrectCraftPersistsAcrossStoreInstancesAndCannotBeAwardedTwice()
    {
        var saved = store.Award("a", new[] { Reward("craft/0") }, out long awarded);
        Assert.AreEqual(25, awarded); Assert.AreEqual(25, saved.xp); Assert.AreEqual(50, saved.hearts);
        store = new LocalStudentStatusStore(directory);
        saved = store.Award("a", new[] { Reward("craft/0") }, out awarded);
        Assert.AreEqual(0, awarded); Assert.AreEqual(25, saved.xp); Assert.AreEqual(1, saved.activity.Count);
        Assert.IsTrue(File.Exists(store.FilePath("a") + ".bak"));
    }

    [Test]
    public void ThreeCraftsAndDeliveryAwardExactlyOneHundredSeventyFiveXp()
    {
        var rewards = new[] { Reward("craft/0"), Reward("craft/1"), Reward("craft/2"), Reward("delivery", 100) };
        Assert.AreEqual(175, store.Award("a", rewards, out long awarded).xp);
        Assert.AreEqual(175, awarded);
        Assert.AreEqual(175, store.Award("a", rewards, out awarded).xp);
        Assert.AreEqual(0, awarded);
    }

    [Test]
    public void ProfilesKeepIndependentStandingAndRewards()
    {
        store.Award("a", new[] { Reward("craft/0") }, out _);
        store.AdjustHearts("a", "teacher-1", -5, "Classroom standing", out _);
        Assert.AreEqual(50, store.Load("b").hearts); Assert.AreEqual(0, store.Load("b").xp);
        Assert.AreEqual(45, store.Load("a").hearts); Assert.AreEqual(25, store.Load("a").xp);
    }

    [Test]
    public void TeacherStandingAdjustmentsAreBoundedAndDeduplicateRetries()
    {
        Assert.Throws<InvalidOperationException>(() => store.AdjustHearts("a", "too-high", 1, "Reason", out _));
        Assert.Throws<ArgumentException>(() => store.AdjustHearts("a", "no-reason", -1, "", out _));
        Assert.AreEqual(49, store.AdjustHearts("a", "once", -1, "Late arrival", out bool applied).hearts);
        Assert.IsTrue(applied);
        Assert.AreEqual(49, store.AdjustHearts("a", "once", -1, "Late arrival", out applied).hearts);
        Assert.IsFalse(applied);
    }

    [Test]
    public void ZeroHeartsResetXpAndDoNotAllowReplayingAlreadyRewardedCrafts()
    {
        store.Award("a", new[] { Reward("craft/0") }, out _);
        var saved = store.AdjustHearts("a", "reset", -50, "A fresh start", out _);
        Assert.AreEqual(0, saved.hearts); Assert.AreEqual(0, saved.xp); Assert.AreEqual(1, saved.epoch);
        Assert.AreEqual(0, store.Award("a", new[] { Reward("craft/1") }, out long awarded).xp);
        Assert.AreEqual(0, awarded);
        store.AdjustHearts("a", "restore", 5, "Standing restored", out _);
        saved = store.Award("a", new[] { Reward("craft/0") }, out awarded);
        Assert.AreEqual(0, awarded); Assert.AreEqual(0, saved.xp); Assert.AreEqual(5, saved.hearts);
        Assert.AreEqual(25, store.Award("a", new[] { Reward("new-assignment/craft/0") }, out _).xp);
    }

    [Test]
    public void CinderQuayGoldXpAndCrystalsPersistAndCompletionRetriesAreIdempotent()
    {
        var reward = Reward("cinder-quay/run-1", 250);
        reward.Gold = 197;
        store.AdjustHearts("a", "teacher", -3, "Classroom standing", out _);
        var saved = store.Award("a", new[] { reward }, out long awarded);
        Assert.AreEqual(250, awarded);
        Assert.AreEqual(250, saved.xp);
        Assert.AreEqual(50, saved.crystals);
        Assert.AreEqual(197, saved.gold);
        Assert.AreEqual(47, saved.hearts);
        store = new LocalStudentStatusStore(directory);
        saved = store.Award("a", new[] { reward }, out awarded);
        Assert.AreEqual(0, awarded);
        Assert.AreEqual(197, saved.gold);
        Assert.AreEqual(50, saved.crystals);
        Assert.AreEqual(0, store.Load("b").gold);
    }

    [Test]
    public void CrystalConversionCarriesRemaindersAcrossRewards()
    {
        store.Award("a", new[] { Reward("first", 3) }, out _);
        var saved = store.Award("a", new[] { Reward("second", 3) }, out _);
        Assert.AreEqual(6, saved.xp);
        Assert.AreEqual(1, saved.crystals);
        saved = store.Award("a", new[] { Reward("third", 4) }, out _);
        Assert.AreEqual(10, saved.xp);
        Assert.AreEqual(2, saved.crystals);
    }

    [Test]
    public void OlderSavesWithoutGoldLoadAndGoldOnlyRewardsPersist()
    {
        var saved = store.Load("a");
        string json = JsonUtility.ToJson(saved).Replace("\"gold\":0,", "");
        File.WriteAllText(store.FilePath("a"), json);
        Assert.AreEqual(0, store.Load("a").gold);
        var reward = Reward("gold-only", 0);
        reward.Gold = 10;
        store.Award("a", new[] { reward }, out _);
        Assert.AreEqual(10, new LocalStudentStatusStore(directory).Load("a").gold);
        store.AdjustHearts("a", "reset", -50, "A fresh start", out _);
        Assert.AreEqual(0, store.Load("a").gold);
    }

    [Test]
    public void CorruptOrWrongOwnerSaveIsPreservedInsteadOfReset()
    {
        store.Load("a"); string path = store.FilePath("a");
        foreach (string invalid in new[] { "not json", "{\"schemaVersion\":1,\"ownerId\":\"someone-else\",\"hearts\":50}" })
        {
            File.WriteAllText(path, invalid);
            Assert.Throws<InvalidDataException>(() => store.Load("a"));
            Assert.AreEqual(invalid, File.ReadAllText(path));
        }
    }

    [Test]
    public void RecentActivityIsBoundedWhileOldRewardReceiptsStillPreventFarming()
    {
        for (int i = 0; i < 20; i++) store.Award("a", new[] { Reward("craft/" + i) }, out _);
        var saved = store.Award("a", new[] { Reward("craft/0") }, out long awarded);
        Assert.AreEqual(0, awarded); Assert.AreEqual(500, saved.xp);
        Assert.AreEqual(12, saved.activity.Count); Assert.AreEqual(20, saved.receipts.Count);
    }

    [Test]
    public void PowerSpendingPersistsWithoutChangingOtherRewardsOrChargingRetries()
    {
        var reward = Reward("run", 400); reward.Gold = 100;
        store.Award("a", new[] { reward }, out _);
        var now = new DateTime(2026, 11, 29);
        store.UsePower("a", "use-1", "lunch", now, out _);
        store = new LocalStudentStatusStore(directory);
        var saved = store.UsePower("a", "use-1", "lunch", now, out _);
        Assert.AreEqual(70, saved.crystals);
        Assert.AreEqual(400, saved.xp); Assert.AreEqual(100, saved.gold);
        Assert.AreEqual(50, saved.hearts); Assert.AreEqual(1, saved.powerUses.Count);
        Assert.AreEqual(-10, saved.activity[0].crystals);
        saved = store.Award("a", new[] { Reward("next", 5) }, out _);
        Assert.AreEqual(71, saved.crystals);
        Assert.AreEqual(0, store.Load("b").powerUses.Count);
        Assert.Throws<InvalidOperationException>(() => store.UsePower("a", "use-1", "evaluation", now, out _));
    }

    [Test]
    public void InsufficientFundsAndUnknownPowersCannotSpend()
    {
        var now = DateTime.Now;
        store.Award("a", new[] { Reward("run", 45) }, out _);
        Assert.Throws<InvalidOperationException>(() => store.UsePower("a", "use", "lunch", now, out _));
        Assert.Throws<ArgumentException>(() => store.UsePower("a", "use", "unknown", now, out _));
        Assert.AreEqual(9, store.Load("a").crystals);
        Assert.AreEqual(0, store.Load("a").powerUses.Count);
    }

    [Test]
    public void ReportCardLimitSurvivesReloadAndResetsInSeptember()
    {
        store.Award("a", new[] { Reward("run", 1000) }, out _);
        store.UsePower("a", "annual-1", "report-card", new DateTime(2026, 9, 1), out _);
        store = new LocalStudentStatusStore(directory);
        Assert.Throws<InvalidOperationException>(() => store.UsePower("a", "annual-2", "report-card", new DateTime(2027, 8, 31), out _));
        var saved = store.UsePower("a", "annual-3", "report-card", new DateTime(2027, 9, 1), out _);
        Assert.AreEqual(100, saved.crystals);
        saved = store.UsePower("a", "evaluation", "evaluation", new DateTime(2027, 9, 1), out _);
        Assert.AreEqual(80, saved.crystals);
        store.AdjustHearts("a", "reset", -50, "Reset", out _);
        Assert.AreEqual(3, store.Load("a").powerUses.Count);
    }

    [Test]
    public void ConcurrentUsesCannotOverdrawBalance()
    {
        store.Award("a", new[] { Reward("run", 50) }, out _);
        int successes = 0;
        System.Threading.Tasks.Parallel.For(0, 2, i => {
            try {
                store.UsePower("a", "concurrent-" + i, "lunch", DateTime.Now, out _);
                System.Threading.Interlocked.Increment(ref successes);
            } catch (InvalidOperationException) { }
        });
        Assert.AreEqual(1, successes);
        Assert.AreEqual(0, store.Load("a").crystals);
    }
}

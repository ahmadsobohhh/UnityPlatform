using System.Collections;
using System.Linq;
using System.Reflection;
using ImagineQuest.Gameplay;
using ImagineQuest.Student;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class ShipQuestMenuMergeTests
{
    [UnityTest]
    public IEnumerator ChartKeepsMainRaidAndBriefingAlongsideRepairWorkshop()
    {
        QuestSession.Instance?.Clear();
        yield return SceneManager.LoadSceneAsync("QuestArena");
        yield return WaitForShip();
        var buttons = OpenChart();
        var names = new[] { "Play Cinder Quay", "Read Cinder Quay briefing", "Play assigned workshop", "Close Quest Selection" };
        foreach (var name in names)
            Assert.That(buttons.Count(button => button.name == name), Is.EqualTo(1), name);
        var routes = buttons.Where(button => names.Contains(button.name)).ToArray();
        Canvas.ForceUpdateCanvases();
        for (int i = 0; i < routes.Length; i++) for (int j = i + 1; j < routes.Length; j++)
            Assert.IsFalse(Bounds(routes[i]).Overlaps(Bounds(routes[j])), routes[i].name + " overlaps " + routes[j].name);

        routes.Single(button => button.name == "Read Cinder Quay briefing").onClick.Invoke();
        var journal = GameObject.Find("Navigator Journal");
        Assert.IsNotNull(journal);
        Assert.IsNull(GameObject.Find("Quest Selection"));
        var briefing = journal.transform.Find("Journal Card/Journal Copy").GetComponent<TMP_Text>();
        Assert.That(briefing.text, Does.Contain("Bram's forge").And.Contain("Tidekeeper").And.Contain("Aurora"));
        Canvas.ForceUpdateCanvases();
        briefing.ForceMeshUpdate();
        Assert.IsFalse(briefing.isTextOverflowing);
        var back = buttons.Single(button => button.name == "Close Journal");
        Assert.AreEqual("BACK TO CHART", back.GetComponentInChildren<TMP_Text>().text);
        back.onClick.Invoke();
        Assert.IsFalse(journal.activeSelf);
        Assert.IsNotNull(GameObject.Find("Quest Selection"));

        buttons.Single(button => button.name == "Play assigned workshop").onClick.Invoke();
        yield return WaitForScene("BlacksmithRoom");
        var repair = Object.FindFirstObjectByType<BlacksmithRoomBootstrap>();
        Assert.IsNotNull(repair.GetComponent<BlacksmithQuestService>(), "The repair route must retain saved craft progression.");
        Assert.IsNotNull(GameObject.Find("Workshop UI").GetComponent<StudentStatusView>());

        yield return SceneManager.LoadSceneAsync("QuestArena");
        yield return WaitForShip();
        OpenChart();
        // Exercise the departure used after assignment approval without a live class lookup.
        var ship = Object.FindFirstObjectByType<CelestialClockQuestBootstrap>();
        typeof(CelestialClockQuestBootstrap).GetMethod("SailToCinderQuay", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ship, null);
        yield return WaitForScene("BlacksmithRoom");
        var raid = Object.FindFirstObjectByType<BlacksmithRoomBootstrap>();
        Assert.IsNull(raid.GetComponent<BlacksmithQuestService>(), "Main's raid must stay independent of repair rewards.");
        Assert.IsNotNull(GameObject.Find("Cinder Quay UI"));
    }

    private static Button[] OpenChart()
    {
        var ship = Object.FindFirstObjectByType<CelestialClockQuestBootstrap>();
        typeof(CelestialClockQuestBootstrap).GetMethod("OpenQuestPicker", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ship, null);
        return GameObject.Find("Quest Arena Interface").GetComponentsInChildren<Button>(true);
    }
    private static IEnumerator WaitForShip()
    {
        yield return new WaitForSecondsRealtime(4.3f);
        Assert.IsFalse(SceneTransition.IsTransitioning);
        Assert.IsNotNull(Object.FindFirstObjectByType<CelestialClockQuestBootstrap>());
    }
    private static IEnumerator WaitForScene(string scene)
    {
        float deadline = Time.realtimeSinceStartup + 15;
        while ((SceneManager.GetActiveScene().name != scene || SceneTransition.IsTransitioning) && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
        Assert.IsFalse(SceneTransition.IsTransitioning);
        yield return null;
    }
    private static Rect Bounds(Button button)
    {
        var corners = new Vector3[4]; ((RectTransform)button.transform).GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
    [TearDown]
    public void ClearContext() => QuestSession.Instance?.Clear();
}

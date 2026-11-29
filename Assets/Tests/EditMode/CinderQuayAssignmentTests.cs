using System.Collections.Generic;
using System.Reflection;
using ImagineQuest.Gameplay;
using NUnit.Framework;

public class CinderQuayAssignmentTests
{
    [TestCase("cinder-quay", "open", true, true)]
    [TestCase("cinder-quay", "draft", false, false)]
    [TestCase("cinder-quay", "open", false, false)]
    [TestCase("cinder-quay", "draft", true, false)]
    [TestCase("celestial-clock", "open", true, false)]
    public void RequiresSelectedCinderQuay(string quest, string state, bool unlocked, bool expected)
    {
        var data = new Dictionary<string, object>
        {
            { "questDefinitionId", quest }, { "state", state }, { "isUnlocked", unlocked }
        };
        Assert.AreEqual(expected, IsSelected(data));
    }

    [Test]
    public void MissingOrMalformedAssignmentsStayUnavailable()
    {
        Assert.IsFalse(IsSelected(null));
        Assert.IsFalse(IsSelected(new Dictionary<string, object>()));
        Assert.IsFalse(IsSelected(new Dictionary<string, object>
        {
            { "questDefinitionId", "cinder-quay" }, { "state", "open" }, { "isUnlocked", "true" }
        }));
    }

    private static bool IsSelected(Dictionary<string, object> data)
    {
        var method = typeof(TeacherQuestLobby).GetMethod("IsSelected", BindingFlags.Static | BindingFlags.NonPublic);
        return (bool)method.Invoke(null, new object[] { data });
    }
}

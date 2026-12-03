namespace ImagineQuest.Gameplay
{
    /// <summary>
    /// Carries the story beat across a scene load between the ship (QuestArena) and a quest world.
    /// The quest sets <see cref="ReturningFromQuest"/> before loading the ship; the ship consumes it to
    /// play the "Aurora emerges from the portal" arrival and Captain Esme's greeting.
    /// </summary>
    public static class QuestPortalHandoff
    {
        internal const string RewardsPausedMessage = "Rewards are paused until your teacher restores your Hearts.";

        /// <summary>Set by a quest world right before it loads the ship through its return portal.</summary>
        public static bool ReturningFromQuest { get; private set; }

        /// <summary>True when the quest was completed (as opposed to leaving early).</summary>
        public static bool QuestCompleted { get; private set; }

        public static string QuestTitle { get; private set; } = "";
        public static int XpEarned { get; private set; }
        public static int GoldEarned { get; private set; }
        public static bool RewardsPausedForHearts { get; private set; }

        /// <summary>Set by the ship right before it loads a quest world through the departure portal.</summary>
        public static bool ArrivingThroughPortal { get; private set; }

        public static void MarkReturning(string questTitle, bool completed, int xp, int gold, bool rewardsPausedForHearts = false)
        {
            ReturningFromQuest = true;
            QuestCompleted = completed;
            QuestTitle = questTitle ?? "";
            XpEarned = xp;
            GoldEarned = gold;
            RewardsPausedForHearts = rewardsPausedForHearts;
        }

        public static void MarkDeparting() => ArrivingThroughPortal = true;

        /// <summary>Reads and clears the return flag (call once in the ship scene).</summary>
        public static bool ConsumeReturn()
        {
            bool value = ReturningFromQuest;
            ReturningFromQuest = false;
            return value;
        }

        /// <summary>Reads and clears the arrival flag (call once in the quest world).</summary>
        public static bool ConsumeArrival()
        {
            bool value = ArrivingThroughPortal;
            ArrivingThroughPortal = false;
            return value;
        }
    }
}

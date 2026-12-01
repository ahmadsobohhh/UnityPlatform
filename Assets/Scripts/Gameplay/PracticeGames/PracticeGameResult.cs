using System;

namespace ImagineQuest.Gameplay.PracticeGames
{
    /// <summary>Outcome of one closed-format practice game.</summary>
    [Serializable]
    public sealed class PracticeGameResult
    {
        /// <summary>Stable id of the game that produced this result (e.g. "pemdas-mystery-phrase").</summary>
        public string GameId;
        /// <summary>Questions answered correctly on the first try.</summary>
        public int Correct;
        /// <summary>Number of questions in the game (pre-solved example cells are not counted).</summary>
        public int Total;
        /// <summary>Wrong answers submitted before finding the right one.</summary>
        public int Mistakes;
        /// <summary>True when the student finished the game (decoded the phrase / found the word).</summary>
        public bool Completed;

        public PracticeGameResult(string gameId, int correct, int total, int mistakes, bool completed)
        {
            GameId = gameId;
            Correct = correct;
            Total = total;
            Mistakes = mistakes;
            Completed = completed;
        }

        public float Accuracy => Total <= 0 ? 0f : (float)Correct / Total;

        public override string ToString()
        {
            return GameId + ": " + Correct + "/" + Total + " first try, " + Mistakes + " mistakes, " +
                   (Completed ? "completed" : "left early");
        }
    }
}

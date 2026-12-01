using UnityEngine;

namespace ImagineQuest.Gameplay.PracticeGames
{
    /// <summary>
    /// Hidden placeholder that a host scene can treat as its "modal" while a practice overlay is open.
    /// If the host closes/replaces its modal (e.g. Esc opens the pause menu), the placeholder is disabled
    /// and the linked game is closed too, so the two never get out of sync.
    /// </summary>
    public sealed class PracticeGameModalLink : MonoBehaviour
    {
        public PracticeGameBase Game;

        /// <summary>True only while the host (not the game) is closing the overlay.</summary>
        public bool ClosingFromHost { get; private set; }

        private void OnDisable()
        {
            var game = Game;
            Game = null;
            if (game == null || !game.IsOpen) return;
            ClosingFromHost = true;
            try { game.Abort(); }
            finally { ClosingFromHost = false; }
        }
    }
}

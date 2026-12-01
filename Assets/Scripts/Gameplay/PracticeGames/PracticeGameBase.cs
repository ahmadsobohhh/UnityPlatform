using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay.PracticeGames
{
    /// <summary>
    /// Shared shell for self-contained practice overlays: its own ScreenSpaceOverlay canvas on top of
    /// everything, an EventSystem using the new Input System, an unlocked cursor while open, and a single
    /// <see cref="Action{PracticeGameResult}"/> callback when the student finishes or leaves.
    /// </summary>
    public abstract class PracticeGameBase : MonoBehaviour
    {
        public const int OverlaySortingOrder = 5000;

        private Action<PracticeGameResult> onFinished;
        private CursorLockMode previousLockState;
        private bool previousCursorVisible;
        private bool cursorCaptured;

        protected RectTransform Root { get; private set; }
        protected RectTransform Card { get; private set; }
        protected TMP_FontAsset Font { get; private set; }
        protected TMP_Text TitleText { get; private set; }
        protected TMP_Text SubtitleText { get; private set; }
        protected Button CloseButton { get; private set; }

        public bool IsOpen { get; private set; }
        public bool IsCompleted { get; protected set; }
        public abstract string GameId { get; }
        protected abstract Vector2 CardSize { get; }
        protected abstract string Title { get; }
        protected abstract string Subtitle { get; }

        /// <summary>True while another overlay (e.g. game settings) owns the keyboard.</summary>
        protected static bool InputBlocked => GameSettingsOverlay.BlocksInput;

        protected static T CreateOverlay<T>(string name, Action<PracticeGameResult> finished) where T : PracticeGameBase
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OverlaySortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
            var game = go.AddComponent<T>();
            game.onFinished = finished;
            game.Begin();
            return game;
        }

        private void Begin()
        {
            EnsureEventSystem();
            previousLockState = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            cursorCaptured = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Font = TMP_Settings.defaultFontAsset;

            Root = PracticeUi.Stretch("Practice dim", transform);
            PracticeUi.Fill(Root, PracticeUi.Dim, true);
            var size = CardSize;
            Card = new GameObject("Practice card", typeof(RectTransform)).GetComponent<RectTransform>();
            Card.SetParent(Root, false);
            Card.anchorMin = Card.anchorMax = Card.pivot = new Vector2(.5f, .5f);
            Card.sizeDelta = size;
            PracticeUi.Fill(Card, PracticeUi.CardColor, true);
            var border = Card.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(PracticeUi.Gold.r, PracticeUi.Gold.g, PracticeUi.Gold.b, .55f);
            border.effectDistance = new Vector2(3f, -3f);

            TitleText = PracticeUi.Text("Title", Card, Title, 40f, 22f, size.x - 300f, 60f, 44f, PracticeUi.Gold, Font);
            TitleText.fontStyle = FontStyles.Bold;
            SubtitleText = PracticeUi.Text("Subtitle", Card, Subtitle, 40f, 82f, size.x - 80f, 40f, 21f, PracticeUi.Muted, Font);
            CloseButton = PracticeUi.Button("Leave", Card, "Leave", size.x - 210f, 26f, 170f, 52f, Font, OnCloseClicked);

            Build();
            IsOpen = true;
            FitCard();
            StartCoroutine(OpenedNextFrame());
        }

        // Focus is given a frame later so the key that opened the game (E / Space) is not typed into a field.
        private System.Collections.IEnumerator OpenedNextFrame()
        {
            yield return null;
            if (IsOpen) OnOpened();
        }

        /// <summary>Builds the game-specific content inside <see cref="Card"/>.</summary>
        protected abstract void Build();
        protected virtual void OnOpened() { }
        protected abstract PracticeGameResult CreateResult(bool completed);

        private void OnCloseClicked() { Finish(IsCompleted); }

        /// <summary>Closes the overlay. Safe to call more than once; the callback runs exactly once.</summary>
        protected void Finish(bool completed)
        {
            if (!IsOpen) return;
            IsOpen = false;
            RestoreCursor();
            var result = CreateResult(completed);
            var callback = onFinished;
            onFinished = null;
            Destroy(gameObject);
            if (callback == null) return;
            try { callback(result); }
            catch (Exception exception) { Debug.LogException(exception); }
        }

        /// <summary>Closes the game without completing it (e.g. the host scene paused or closed).</summary>
        public void Abort() { Finish(IsCompleted); }

        protected virtual void LateUpdate()
        {
            if (!IsOpen) return;
            // The host scene may try to re-lock the cursor (e.g. on click); keep it free while open.
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
            FitCard();
        }

        private void FitCard()
        {
            if (Root == null || Card == null) return;
            var area = Root.rect;
            var size = CardSize;
            if (area.width <= 0f || area.height <= 0f) return;
            float scale = Mathf.Min(1f, area.width / (size.x + 32f), area.height / (size.y + 32f));
            Card.localScale = new Vector3(scale, scale, 1f);
        }

        private void RestoreCursor()
        {
            if (!cursorCaptured) return;
            cursorCaptured = false;
            Cursor.lockState = previousLockState;
            Cursor.visible = previousCursorVisible;
        }

        protected virtual void OnDestroy()
        {
            // Scene teardown: never call back into a host that is being destroyed, just release the cursor.
            if (IsOpen) { IsOpen = false; RestoreCursor(); }
        }

        protected static void Select(GameObject target)
        {
            var system = EventSystem.current;
            if (system == null || target == null) return;
            system.SetSelectedGameObject(null);
            system.SetSelectedGameObject(target);
            var field = target.GetComponent<TMP_InputField>();
            if (field != null) field.ActivateInputField();
        }

        protected static bool TypingInField()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.GetComponent<TMP_InputField>() != null;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var existing = FindAnyObjectByType<EventSystem>();
            if (existing != null)
            {
                if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
                if (!existing.enabled) existing.enabled = true;
                return;
            }
            new GameObject("Practice Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}

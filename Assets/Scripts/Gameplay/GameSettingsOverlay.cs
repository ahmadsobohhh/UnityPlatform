using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay
{
    /// <summary>
    /// Self-contained settings screen (own overlay canvas) usable from any pause menu.
    /// Callers keep their pause panel open underneath and ignore game input while
    /// <see cref="BlocksInput"/> is true. Esc or the Done button closes it.
    /// </summary>
    public sealed class GameSettingsOverlay : MonoBehaviour
    {
        private static readonly Color Ink = new Color(.035f, .065f, .09f, .97f);
        private static readonly Color Gold = new Color(1f, .73f, .32f);
        private static readonly Color Cream = new Color(.94f, .93f, .85f);
        private static readonly Color Teal = new Color(.33f, .9f, .83f);
        private static readonly Color Idle = new Color(.12f, .22f, .27f);
        private static readonly Color Chosen = new Color(.10f, .43f, .35f);

        private static GameSettingsOverlay current;
        private static int closedFrame = -1;

        public static bool IsOpen => current != null;

        /// <summary>True while open and on the frame it closed (so the Esc that closed it is not reused).</summary>
        public static bool BlocksInput => current != null || Time.frameCount == closedFrame;

        private Action onClosed;
        private Transform card;
        private CursorLockMode previousLock;
        private bool previousVisible;
        private Button[] perspectiveButtons, difficultyButtons;
        private Button invertButton;
        private bool rebuilding;
        private readonly System.Collections.Generic.List<(Slider slider, Func<float> read)> sliders =
            new System.Collections.Generic.List<(Slider, Func<float>)>();

        public static void Open(Action onClosed = null)
        {
            if (current != null) return;
            var root = new GameObject("Game Settings Overlay");
            current = root.AddComponent<GameSettingsOverlay>();
            current.onClosed = onClosed;
            current.Build();
        }

        public static void Close()
        {
            if (current == null) return;
            var closing = current;
            current = null;
            closedFrame = Time.frameCount;
            GameplaySettings.Flush();
            Cursor.lockState = closing.previousLock;
            Cursor.visible = closing.previousVisible;
            Destroy(closing.gameObject);
            closing.onClosed?.Invoke();
        }

        private void Build()
        {
            previousLock = Cursor.lockState;
            previousVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (EventSystem.current == null)
                new GameObject("Settings Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasObject = new GameObject("Settings Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 1;

            var dim = CelestialClockQuestBootstrap.CreateFullOverlay("Settings dim", canvasObject.transform, new Color(.008f, .018f, .03f, .82f));
            card = Panel("Settings card", dim.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(860, 760), Ink);
            Panel("Gold rule", card, new Vector2(.5f, 1), Vector2.zero, new Vector2(860, 4), Gold);
            var title = Label("SETTINGS", 40, 30, 500, 44, 32, Gold);
            title.fontStyle = FontStyles.Bold;
            Label("Changes apply right away and are saved on this computer.", 40, 78, 780, 26, 17, Cream);

            float y = 130;
            Label("VIEW", 40, y, 200, 30, 19, Teal);
            perspectiveButtons = new[]
            {
                Choice("FIRST PERSON", 300, y - 6, 250, () => GameplaySettings.Perspective = CameraPerspective.FirstPerson),
                Choice("THIRD PERSON", 565, y - 6, 250, () => GameplaySettings.Perspective = CameraPerspective.ThirdPerson),
            };
            y += 70;
            AddSlider("1ST PERSON FIELD OF VIEW", y, GameplaySettings.MinFov, GameplaySettings.MaxFov,
                () => GameplaySettings.FirstPersonFov, v => GameplaySettings.FirstPersonFov = v, v => Mathf.RoundToInt(v) + "°");
            y += 70;
            AddSlider("3RD PERSON FIELD OF VIEW", y, GameplaySettings.MinFov, GameplaySettings.MaxFov,
                () => GameplaySettings.ThirdPersonFov, v => GameplaySettings.ThirdPersonFov = v, v => Mathf.RoundToInt(v) + "°");
            y += 70;
            AddSlider("MOUSE SENSITIVITY", y, GameplaySettings.MinSensitivity, GameplaySettings.MaxSensitivity,
                () => GameplaySettings.MouseSensitivity, v => GameplaySettings.MouseSensitivity = v,
                v => (v / GameplaySettings.DefaultSensitivity).ToString("0.0") + "×");
            y += 70;
            AddSlider("CROSSHAIR SIZE", y, GameplaySettings.MinCrosshair, GameplaySettings.MaxCrosshair,
                () => GameplaySettings.CrosshairScale, v => GameplaySettings.CrosshairScale = v, v => v.ToString("0.0") + "×");
            y += 74;
            Label("DIFFICULTY", 40, y, 220, 30, 19, Teal);
            difficultyButtons = new[]
            {
                Choice("EASY", 300, y - 6, 165, () => GameplaySettings.Difficulty = GameDifficulty.Easy),
                Choice("NORMAL", 475, y - 6, 165, () => GameplaySettings.Difficulty = GameDifficulty.Normal),
                Choice("HARD", 650, y - 6, 165, () => GameplaySettings.Difficulty = GameDifficulty.Hard),
            };
            y += 46;
            Label("Easy: weaker skeletons + 3 healing potions.  Hard: tougher skeletons + 1 potion. Applies on the next fight.", 40, y, 790, 44, 15, Cream);
            y += 54;
            Label("INVERT MOUSE Y", 40, y, 260, 30, 19, Teal);
            invertButton = Choice("OFF", 300, y - 6, 165, () => GameplaySettings.InvertY = !GameplaySettings.InvertY);

            var reset = CelestialClockQuestBootstrap.CreateButton("Reset", card, "RESET DEFAULTS", Vector2.up, Vector2.up,
                new Vector2(40, -690), new Vector2(320, 52), Idle);
            reset.onClick.AddListener(() => { GameplaySettings.ResetToDefaults(); Refresh(); });
            var done = CelestialClockQuestBootstrap.CreateButton("Done", card, "DONE", Vector2.up, Vector2.up,
                new Vector2(500, -690), new Vector2(320, 52), Chosen);
            done.onClick.AddListener(Close);
            Refresh();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(done.gameObject);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
        }

        private void Refresh()
        {
            rebuilding = true;
            foreach (var (slider, read) in sliders) slider.value = read();
            rebuilding = false;
            Mark(perspectiveButtons, (int)GameplaySettings.Perspective);
            Mark(difficultyButtons, (int)GameplaySettings.Difficulty);
            invertButton.GetComponentInChildren<TMP_Text>().text = GameplaySettings.InvertY ? "ON" : "OFF";
            invertButton.GetComponent<Image>().color = GameplaySettings.InvertY ? Chosen : Idle;
        }

        private static void Mark(Button[] buttons, int selected)
        {
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].GetComponent<Image>().color = i == selected ? Chosen : Idle;
        }

        private Button Choice(string label, float x, float y, float width, Action apply)
        {
            var button = CelestialClockQuestBootstrap.CreateButton(label, card, label, Vector2.up, Vector2.up,
                new Vector2(x, -y), new Vector2(width, 44), Idle);
            button.onClick.AddListener(() => { apply(); Refresh(); });
            return button;
        }

        private void AddSlider(string label, float y, float min, float max, Func<float> read, Action<float> write, Func<float, string> format)
        {
            Label(label, 40, y, 260, 30, 19, Teal);
            var valueText = Label("", 730, y, 90, 30, 19, Cream);
            valueText.alignment = TextAlignmentOptions.TopRight;

            var root = new GameObject(label + " slider", typeof(RectTransform), typeof(Slider));
            root.transform.SetParent(card, false);
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(300, -(y + 4));
            rect.sizeDelta = new Vector2(410, 24);

            var track = Panel("Track", root.transform, new Vector2(0, .5f), Vector2.zero, Vector2.zero, new Color(.2f, .28f, .32f));
            Stretch(track, new Vector2(0, .3f), new Vector2(1, .7f));
            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(root.transform, false);
            Stretch(fillArea.transform, new Vector2(0, .3f), new Vector2(1, .7f));
            var fill = Panel("Fill", fillArea.transform, Vector2.zero, Vector2.zero, Vector2.zero, Teal);
            Stretch(fill, Vector2.zero, Vector2.one);
            var handleArea = new GameObject("Handle Area", typeof(RectTransform));
            handleArea.transform.SetParent(root.transform, false);
            Stretch(handleArea.transform, Vector2.zero, Vector2.one);
            var handle = Panel("Handle", handleArea.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(22, 0), Gold);
            var handleRect = handle.GetComponent<RectTransform>();
            handleRect.anchorMin = new Vector2(0, 0); handleRect.anchorMax = new Vector2(0, 1);
            handleRect.sizeDelta = new Vector2(22, 8);
            handle.GetComponent<Image>().raycastTarget = true;

            var slider = root.GetComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handleRect;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = read();
            valueText.text = format(slider.value);
            slider.onValueChanged.AddListener(v =>
            {
                valueText.text = format(v);
                if (!rebuilding) write(v);
            });
            sliders.Add((slider, read));
        }

        private TMP_Text Label(string copy, float x, float y, float w, float h, int size, Color color)
        {
            var text = CelestialClockQuestBootstrap.CreateText(copy.Length > 30 ? "Copy" : copy, card, Vector2.up, Vector2.up,
                new Vector2(x, -y), new Vector2(w, h), size, TextAlignmentOptions.TopLeft, color);
            text.text = copy;
            text.raycastTarget = false;
            return text;
        }

        private static Transform Panel(string name, Transform parent, Vector2 anchor, Vector2 offset, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = offset;
            r.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return go.transform;
        }

        private static void Stretch(Transform target, Vector2 min, Vector2 max)
        {
            var r = (RectTransform)target;
            r.anchorMin = min; r.anchorMax = max;
            r.pivot = new Vector2(.5f, .5f);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            if (current == this) { current = null; closedFrame = Time.frameCount; }
        }
    }
}

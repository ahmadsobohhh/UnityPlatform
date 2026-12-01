// Script: SceneTransition
// Path: Assets/Scripts/Shared/SceneTransition.cs
// Purpose: Performs animated scene changes and transition timing control.
//
// Gameplay zones get a "voyage" transition: an iris closes, a loading card shows the
// destination with a spinning ship's wheel, a live progress bar and a tip, then the
// iris opens on the new zone. Menu pages get a quick iris without the card.

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneTransition : MonoBehaviour
{
    public static SceneTransition Instance { get; private set; }
    public static bool IsTransitioning => Instance != null && Instance.busy;

    [SerializeField] private float defaultFadeTime = 0.5f;

    private struct Zone
    {
        public string Title, Subtitle;
        public Color Accent;
        public Zone(string title, string subtitle, Color accent) { Title = title; Subtitle = subtitle; Accent = accent; }
    }

    private static readonly Dictionary<string, Zone> Zones = new Dictionary<string, Zone>
    {
        { "QuestArena", new Zone("THE AURORA", "Setting sail on the quest deck", new Color(.36f, .78f, 1f)) },
        { "BlacksmithRoom", new Zone("CINDER QUAY", "The Blacksmith's Forge & the Tide Crypt", new Color(1f, .55f, .22f)) },
        { "CelestialClockQuest", new Zone("THE CELESTIAL CLOCK", "Where the stars keep time", new Color(.62f, .5f, 1f)) },
        { "PirateQuest", new Zone("PIRATE'S COVE", "Adventure on the high seas", new Color(.3f, .9f, .6f)) },
    };

    private static readonly string[] Tips =
    {
        "Jump and strike at the same time for a CRITICAL hit!",
        "PEMDAS: Parentheses, Exponents, then × and ÷ left to right, then + and − left to right.",
        "Answer all three forge questions correctly to forge the gem-covered Quaykeeper.",
        "Hold the right mouse button to block a skeleton's attack.",
        "Fill your Arcane bar by landing hits, then press F to unleash a burst!",
        "Glinting shimmers hide portals. Walk close to wake them up.",
        "Press 1, 2 or 3 to drink a potion in the crypt.",
        "Stuck? Stand still for a moment and Bram will give you a clue.",
        "Press M to open the big map and see your checkpoints.",
        "Change field of view, mouse speed and difficulty in Settings (Esc).",
    };

    private Canvas canvas;
    private Image overlay;
    private RawImage iris;
    private CanvasGroup card;
    private RectTransform wheel, barFill;
    private TMP_Text title, subtitle, tip, percent;
    private Image accentRule;
    private Texture2D irisTexture, wheelTexture;
    private bool busy;
    private int tipIndex = -1;

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildOverlay();
    }

    private void BuildOverlay()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        gameObject.AddComponent<GraphicRaycaster>();

        // Solid backstop used while the loading card is up (and as the legacy fade).
        var go = new GameObject("FadeOverlay");
        go.transform.SetParent(transform, false);
        overlay = go.AddComponent<Image>();
        overlay.color = new Color(0, 0, 0, 0);
        overlay.raycastTarget = false;
        Stretch(overlay.rectTransform);

        // The iris: a square image with a transparent circular hole; zooming its UVs resizes the hole.
        irisTexture = BuildIrisTexture();
        var irisObject = new GameObject("Iris", typeof(RectTransform), typeof(RawImage));
        irisObject.transform.SetParent(transform, false);
        iris = irisObject.GetComponent<RawImage>();
        iris.texture = irisTexture;
        iris.raycastTarget = false;
        var irisRect = iris.rectTransform;
        irisRect.anchorMin = irisRect.anchorMax = irisRect.pivot = new Vector2(.5f, .5f);
        irisRect.sizeDelta = new Vector2(2600, 2600);
        SetIris(1f);

        BuildCard();
    }

    private void BuildCard()
    {
        var cardObject = new GameObject("Loading card", typeof(RectTransform), typeof(CanvasGroup));
        cardObject.transform.SetParent(transform, false);
        Stretch((RectTransform)cardObject.transform);
        card = cardObject.GetComponent<CanvasGroup>();
        card.alpha = 0;
        card.blocksRaycasts = false;

        wheelTexture = BuildWheelTexture();
        var wheelObject = new GameObject("Ship's wheel", typeof(RectTransform), typeof(RawImage));
        wheelObject.transform.SetParent(cardObject.transform, false);
        wheel = (RectTransform)wheelObject.transform;
        wheel.anchorMin = wheel.anchorMax = wheel.pivot = new Vector2(.5f, .5f);
        wheel.anchoredPosition = new Vector2(0, 170);
        wheel.sizeDelta = new Vector2(190, 190);
        var wheelImage = wheelObject.GetComponent<RawImage>();
        wheelImage.texture = wheelTexture;
        wheelImage.color = new Color(1f, .82f, .48f);
        wheelImage.raycastTarget = false;

        title = Label("Destination", cardObject.transform, new Vector2(0, 20), new Vector2(1400, 90), 66, new Color(1f, .93f, .78f));
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 10;
        accentRule = new GameObject("Accent rule", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        accentRule.transform.SetParent(cardObject.transform, false);
        var rule = accentRule.rectTransform;
        rule.anchorMin = rule.anchorMax = rule.pivot = new Vector2(.5f, .5f);
        rule.anchoredPosition = new Vector2(0, -36);
        rule.sizeDelta = new Vector2(260, 3);
        accentRule.raycastTarget = false;
        subtitle = Label("Subtitle", cardObject.transform, new Vector2(0, -78), new Vector2(1200, 44), 28, new Color(.95f, .78f, .5f));
        subtitle.characterSpacing = 4;

        var barBack = new GameObject("Progress back", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        barBack.transform.SetParent(cardObject.transform, false);
        var back = barBack.rectTransform;
        back.anchorMin = back.anchorMax = back.pivot = new Vector2(.5f, .5f);
        back.anchoredPosition = new Vector2(0, -170);
        back.sizeDelta = new Vector2(620, 12);
        barBack.color = new Color(1, 1, 1, .12f);
        barBack.raycastTarget = false;
        var fill = new GameObject("Progress fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        fill.transform.SetParent(back, false);
        barFill = fill.rectTransform;
        barFill.anchorMin = Vector2.zero;
        barFill.anchorMax = new Vector2(0, 1);
        barFill.pivot = new Vector2(0, .5f);
        barFill.offsetMin = barFill.offsetMax = Vector2.zero;
        fill.color = new Color(1f, .78f, .35f);
        fill.raycastTarget = false;
        percent = Label("Percent", cardObject.transform, new Vector2(0, -205), new Vector2(400, 34), 22, new Color(1, 1, 1, .7f));

        tip = Label("Tip", cardObject.transform, new Vector2(0, -330), new Vector2(1300, 90), 27, new Color(.86f, .93f, 1f));
        tip.textWrappingMode = TextWrappingModes.Normal;
    }

    private static TMP_Text Label(string name, Transform parent, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        var rect = (RectTransform)textObject.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void EnsureInstance()
    {
        if (Instance != null) return;
        var go = new GameObject("SceneTransition");
        go.AddComponent<SceneTransition>();
    }

    public static void LoadScene(string sceneName, float fadeTime = -1f)
    {
        // A focused standalone preview can intentionally contain just one scene.
        // Do not start a fade (and then terminate the player) if a legacy route
        // points at a hub scene that is not part of that build. The editor keeps
        // its normal flexible scene-loading behaviour for authoring workflows.
        if (!Application.isEditor && !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"[SceneTransition] Cannot load '{sceneName}' because it is not included in this build.");
            return;
        }

        EnsureInstance();
        if (Instance.busy) return;
        float t = fadeTime < 0 ? Instance.defaultFadeTime : fadeTime;
        Instance.StartCoroutine(Instance.DoTransition(sceneName, t));
    }

    private IEnumerator DoTransition(string sceneName, float fadeTime)
    {
        busy = true;
        overlay.raycastTarget = true;
        bool zone = Zones.TryGetValue(sceneName, out var destination);
        float closeTime = Mathf.Max(.25f, fadeTime * (zone ? 1.3f : 1f));

        // 1. Close the iris on the centre of the screen.
        float elapsed = 0f;
        while (elapsed < closeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / closeTime);
            SetIris(1f - t * t * (3 - 2 * t));
            yield return null;
        }
        SetIris(0f);
        overlay.color = zone ? new Color(.02f, .03f, .06f, 1f) : Color.black;

        // 2. Loading card for gameplay zones.
        if (zone) ShowCard(destination);
        AsyncOperation load = null;
        try { load = SceneManager.LoadSceneAsync(sceneName); }
        catch (System.Exception error) { Debug.LogException(error); }
        if (load == null)
        {
            SceneManager.LoadScene(sceneName);
        }
        else
        {
            load.allowSceneActivation = false;
            float shown = 0f, minimum = zone ? 1.1f : 0f, displayed = 0f;
            while (load.progress < .9f || shown < minimum)
            {
                shown += Time.unscaledDeltaTime;
                float target = Mathf.Clamp01(load.progress / .9f);
                displayed = Mathf.MoveTowards(displayed, Mathf.Min(target, minimum > 0 ? shown / minimum : 1f), Time.unscaledDeltaTime * 1.6f);
                if (zone) AnimateCard(shown, displayed);
                yield return null;
            }
            if (zone)
            {
                // Finish the bar before switching.
                while (displayed < 1f)
                {
                    shown += Time.unscaledDeltaTime;
                    displayed = Mathf.MoveTowards(displayed, 1f, Time.unscaledDeltaTime * 3f);
                    AnimateCard(shown, displayed);
                    yield return null;
                }
            }
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;
        }
        yield return null;

        // 3. Fade the card and open the iris on the new zone.
        if (zone)
        {
            elapsed = 0f;
            while (elapsed < .25f)
            {
                elapsed += Time.unscaledDeltaTime;
                card.alpha = 1f - Mathf.Clamp01(elapsed / .25f);
                wheel.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 90f);
                yield return null;
            }
            card.alpha = 0f;
        }
        overlay.color = new Color(0, 0, 0, 0);
        float openTime = Mathf.Max(.3f, fadeTime * (zone ? 1.5f : 1f));
        elapsed = 0f;
        while (elapsed < openTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / openTime);
            SetIris(t * t * (3 - 2 * t));
            yield return null;
        }
        SetIris(1f);
        overlay.raycastTarget = false;
        busy = false;
    }

    private void ShowCard(Zone zone)
    {
        tipIndex = (tipIndex + 1 + Random.Range(0, Tips.Length - 1)) % Tips.Length;
        title.text = zone.Title;
        subtitle.text = zone.Subtitle;
        tip.text = "<b>TIP</b>   " + Tips[tipIndex];
        accentRule.color = zone.Accent;
        barFill.GetComponent<Image>().color = Color.Lerp(zone.Accent, new Color(1f, .8f, .4f), .35f);
        AnimateCard(0f, 0f);
    }

    private void AnimateCard(float shown, float progress)
    {
        card.alpha = Mathf.Clamp01(shown / .2f);
        float rise = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shown / .45f));
        title.rectTransform.anchoredPosition = new Vector2(0, 20 - 24 * rise);
        title.characterSpacing = 10 + 14 * rise;
        accentRule.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(20, 260, 1 - rise), 3);
        // The wheel turns like a helmsman steering, with a gentle sway.
        wheel.localRotation = Quaternion.Euler(0, 0, -shown * 90f + Mathf.Sin(shown * 2.2f) * 12f);
        barFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1);
        percent.text = Mathf.RoundToInt(progress * 100) + "%";
    }

    /// <summary>1 = fully open (hole covers the screen), 0 = closed (black).</summary>
    private void SetIris(float open)
    {
        if (iris == null) return;
        iris.enabled = open < .999f;
        // The texture's hole has radius .25 of its width. Shrinking the UV window enlarges the hole.
        // At width .22 the hole is far larger than the screen; at width 40 it is a pin-prick.
        float width = Mathf.Lerp(40f, .22f, Mathf.Pow(Mathf.Clamp01(open), .6f));
        iris.uvRect = new Rect(.5f - width / 2, .5f - width / 2, width, width);
        iris.color = open <= .001f ? Color.black : Color.white;
    }

    private static Texture2D BuildIrisTexture()
    {
        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Iris", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size - .5f, v = (y + .5f) / size - .5f;
                float r = Mathf.Sqrt(u * u + v * v);
                // Black outside the hole, with a warm gold rim just inside the edge.
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.235f, .25f, r));
                float rim = Mathf.Exp(-Mathf.Pow((r - .247f) / .006f, 2));
                var colour = Color.Lerp(Color.black, new Color(1f, .75f, .35f), rim);
                pixels[y * size + x] = new Color(colour.r, colour.g, colour.b, Mathf.Max(alpha, rim * .9f));
            }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static Texture2D BuildWheelTexture()
    {
        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Ship wheel", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size * 2 - 1, v = (y + .5f) / size * 2 - 1;
                float r = Mathf.Sqrt(u * u + v * v);
                float angle = Mathf.Atan2(v, u);
                // Eight spokes with handles, an outer rim and a hub.
                float spokeAngle = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, Mathf.Round(angle * Mathf.Rad2Deg / 45f) * 45f));
                float spokeWidth = r < .78f ? 4.2f / Mathf.Max(r, .15f) : 10f / Mathf.Max(r, .15f);
                bool spoke = r > .12f && r < .97f && spokeAngle < spokeWidth;
                bool handle = r > .78f && r < .97f && spokeAngle < 9f / r;
                bool rim = r > .58f && r < .70f;
                bool hub = r < .2f && r > .08f;
                float a = spoke || handle || rim || hub ? 1f : 0f;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (irisTexture != null) Destroy(irisTexture);
        if (wheelTexture != null) Destroy(wheelTexture);
    }
}

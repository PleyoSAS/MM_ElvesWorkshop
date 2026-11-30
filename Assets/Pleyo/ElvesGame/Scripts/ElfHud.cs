using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>HUD of one screen in the MM Skipping Rope style (white soft-3D rounded cards, Fredoka font, dark ink text):
/// timer card, side panel (gifts, unfinished, teams), tutorial / results card, big outlined countdown, invisible operator
/// Quit button (top right). Canvas bound to the screen camera, scaled from 1920x1080 (1080p / 4K).</summary>
public class ElfHud : MonoBehaviour
{
    static readonly Color Card = new Color(1f, 1f, 1f, 0.95f);
    static readonly Color ShadowCol = new Color32(0xCB, 0xD5, 0xE1, 204);

    TextMeshProUGUI _timer, _message, _big;



    GameObject _timerCard, _messageCard;

    public void Build(Camera cam, Action onQuit)
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        ElfAssets art = ElfArt.Assets;
        if (art != null && art.TimerBoard != null)
        {
            // Christmas board (ElfHudArt): gold text, thick brown outline, on the wood (below the hanging ring).
            _timerCard = SpriteBox(transform, "TimerCard", art.TimerBoard, new Vector2(0f, TIMER_RAISE), new Vector2(TIMER_W, TIMER_W * 0.5625f));
            _timer = Text(_timerCard.transform, "Timer", 100f, TextAlignmentOptions.Center, TimerGold);
            PlaceIn(_timer.rectTransform, new Vector2(0f, -TIMER_W * 0.035f), new Vector2(TIMER_W * 0.72f, TIMER_W * 0.3f));
            if (art.FontTimer != null) _timer.fontSharedMaterial = art.FontTimer;
        }
        else
        {
            _timerCard = CardBox(transform, "TimerCard", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(260f, 110f));
            _timer = Text(_timerCard.transform, "Timer", 76f, TextAlignmentOptions.Center, ElfArt.Ink);
        }


        _messageCard = CardBox(transform, "MessageCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1400f, 380f));
        _message = Text(_messageCard.transform, "Message", 58f, TextAlignmentOptions.Center, ElfArt.Ink);
        _message.rectTransform.offsetMin = new Vector2(40f, 24f);
        _message.rectTransform.offsetMax = new Vector2(-40f, -24f);
        _message.textWrappingMode = TextWrappingModes.Normal;
        _messageCard.SetActive(false);

        _big = Text(transform, "Big", 230f, TextAlignmentOptions.Center, Color.white);
        RectTransform bigRect = _big.rectTransform;
        bigRect.anchorMin = bigRect.anchorMax = new Vector2(0.5f, 0.5f);
        bigRect.sizeDelta = new Vector2(1400f, 400f);
        bigRect.anchoredPosition = new Vector2(0f, 150f);
        if (ElfArt.Assets != null && ElfArt.Assets.FontBlackOutline != null) _big.fontSharedMaterial = ElfArt.Assets.FontBlackOutline;
        _big.gameObject.SetActive(false);

        // Invisible operator Quit button, top right corner.
        GameObject quit = new GameObject("QuitButton", typeof(RectTransform));
        quit.transform.SetParent(transform, false);
        RectTransform q = (RectTransform)quit.transform;
        q.anchorMin = q.anchorMax = q.pivot = new Vector2(1f, 1f);
        q.sizeDelta = new Vector2(140f, 140f);
        quit.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        quit.AddComponent<Button>().onClick.AddListener(() => onQuit());

        BuildStats();
        BuildSplash();
        BuildBoard();
        BuildEnding();
    }

    #region Tutorial
    // Compact card at the top of the screen (the machines stay visible under it): red ribbon title + player tiles on
    // one row, candy-cane time gauge, then two small panels (toy stages on a moving belt; finished gift vs unfinished /
    // traps crossed out). Where to jump is shown in the world (ElfGameTutorialCue: halo + letter on each button).
    const float TUTO_W = 1240f, TUTO_H = 270f, TUTO_GAUGE_W = 1180f, TUTO_TILE = 74f, TUTO_TILE_GAP = 28f;
    static readonly Color RibbonRed = new Color32(0xC8, 0x10, 0x2E, 255);
    static readonly Color CheckGreen = new Color32(0x22, 0xC5, 0x5E, 255);
    static readonly Color CrossRed = new Color32(0xEF, 0x44, 0x44, 255);
    static Texture2D _candyTexture, _beltTexture;
    GameObject _tutorial;
    RectTransform _tutorialGauge;
    RawImage _tutorialCandy, _tutorialBelt;
    Image[] _chips;
    GameObject[] _chipChecks;
    Color[] _chipColors;
    float[] _pulse;
    RectTransform _tutGift;
    readonly System.Collections.Generic.List<RectTransform> _tutSteps = new System.Collections.Generic.List<RectTransform>();

    /// <summary>The player's tile bounces (he just jumped).</summary>
    public void PulseTile(int i) { if (_pulse != null && i < _pulse.Length) _pulse[i] = 1f; }

    /// <summary>Tutorial card (compact, top of the screen): "Jump once to join!" ribbon and one tile per player of this
    /// screen (grey until the player jumped, then his color with a green check), a candy-cane time gauge, the toy stages
    /// on a belt, and the gifts not to load crossed out next to a finished one. Pictures: ElfIcons.</summary>
    public void BuildTutorial(string[] letters, Color[] colors, Sprite[] steps, Sprite[] traps = null)
    {
        ElfAssets a = ElfArt.Assets;
        _tutorial = CardBox(transform, "Tutorial", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(TUTO_W, TUTO_H));
        _tutorial.transform.SetSiblingIndex(_white.transform.GetSiblingIndex());
        Transform card = _tutorial.transform;
        float top = TUTO_H * 0.5f, left = -TUTO_W * 0.5f, right = TUTO_W * 0.5f;

        // Player tiles, right of the title row.
        int n = letters.Length;
        _chips = new Image[n];
        _chipChecks = new GameObject[n];
        _chipColors = colors;
        _pulse = new float[n];
        float rowY = top - 22f - 37f;
        for (int i = 0; i < n; i++)
        {
            float x = right - 28f - TUTO_TILE * 0.5f - (n - 1 - i) * (TUTO_TILE + TUTO_TILE_GAP);
            Image tile = Rounded(card, "Tile" + letters[i], Color.grey, 3f);
            Place((RectTransform)tile.transform, new Vector2(x, rowY), new Vector2(TUTO_TILE, TUTO_TILE));
            TextMeshProUGUI letter = Text(tile.transform, "Letter", 46f, TextAlignmentOptions.Center, Color.white);
            if (a != null && a.FontBlackOutline != null) letter.fontSharedMaterial = a.FontBlackOutline;
            letter.text = letters[i];
            _chips[i] = tile;
            _chipChecks[i] = CheckBadge(tile.transform, new Vector2(TUTO_TILE * 0.5f - 4f, -TUTO_TILE * 0.5f + 4f), 34f);
            _chipChecks[i].SetActive(false);
        }

        // Title in a red ribbon, centred on the card (pushed left only if it would reach the tiles).
        float tilesLeft = right - 28f - n * TUTO_TILE - (n - 1) * TUTO_TILE_GAP;
        float ribbonW = Mathf.Min(720f, tilesLeft - 30f - (left + 28f));
        Image ribbon = Rounded(card, "Ribbon", RibbonRed, 2.4f);
        Place((RectTransform)ribbon.transform, new Vector2(left + 28f + ribbonW * 0.5f, rowY), new Vector2(ribbonW, 76f));
        Image ribbonShade = Rounded(ribbon.transform, "Shade", new Color(0f, 0f, 0f, 0.18f), 4f);
        Place((RectTransform)ribbonShade.transform, new Vector2(0f, -32f), new Vector2(ribbonW - 16f, 10f));
        TextMeshProUGUI title = Text(ribbon.transform, "Title", 42f, TextAlignmentOptions.Center, Color.white);
        title.rectTransform.offsetMin = new Vector2(20f, 6f);
        title.rectTransform.offsetMax = new Vector2(-20f, -6f);
        title.text = ElfLoc.Get("TUTO_JOIN");
        title.enableAutoSizing = true;
        title.fontSizeMin = 24f;
        title.fontSizeMax = 42f;
        // The ribbon hugs its title.
        ribbonW = Mathf.Min(ribbonW, title.GetPreferredValues(title.text, 10000f, 76f).x + 70f);
        float ribbonX = Mathf.Max(left + 28f + ribbonW * 0.5f, Mathf.Min(0f, tilesLeft - 30f - ribbonW * 0.5f));
        Place((RectTransform)ribbon.transform, new Vector2(ribbonX, rowY), new Vector2(ribbonW, 76f));
        Place((RectTransform)ribbonShade.transform, new Vector2(0f, -32f), new Vector2(ribbonW - 16f, 10f));

        // Candy-cane time gauge under the row (stripes scroll).
        float gaugeY = rowY - 37f - 22f;
        Image back = Rounded(card, "GaugeBack", new Color32(0xE2, 0xE8, 0xF0, 255), 3f);
        Place((RectTransform)back.transform, new Vector2(0f, gaugeY), new Vector2(TUTO_GAUGE_W, 18f));
        _tutorialCandy = new GameObject("Gauge", typeof(RectTransform)).AddComponent<RawImage>();
        _tutorialCandy.transform.SetParent(back.transform, false);
        _tutorialCandy.texture = Stripes(ref _candyTexture, new Color32(0xE1, 0x1D, 0x48, 255), Color.white, true);
        _tutorialCandy.raycastTarget = false;
        _tutorialGauge = _tutorialCandy.rectTransform;
        _tutorialGauge.anchorMin = new Vector2(0f, 0f);
        _tutorialGauge.anchorMax = new Vector2(0f, 1f);
        _tutorialGauge.pivot = new Vector2(0f, 0.5f);
        _tutorialGauge.anchoredPosition = Vector2.zero;
        _tutorialGauge.sizeDelta = new Vector2(TUTO_GAUGE_W, 0f);

        // Two panels.
        float panelH = 124f, panelY = gaugeY - 9f - 14f - panelH * 0.5f, panelW = (TUTO_GAUGE_W - 20f) * 0.5f;
        Image stepsPanel = Rounded(card, "StepsPanel", ElfIcons.Panel, 0.8f);
        Place((RectTransform)stepsPanel.transform, new Vector2(-(panelW + 20f) * 0.5f, panelY), new Vector2(panelW, panelH));
        Image giftsPanel = Rounded(card, "GiftsPanel", ElfIcons.Panel, 0.8f);
        Place((RectTransform)giftsPanel.transform, new Vector2((panelW + 20f) * 0.5f, panelY), new Vector2(panelW, panelH));
        const float icon = 70f, captionW = 150f;
        float iconsCentre = -captionW * 0.5f;

        // Toy stages on a moving belt (the stages light up one after the other).
        if (steps != null)
        {
            int count = steps.Length;
            float spacing = icon + 26f, x0 = iconsCentre - (count - 1) * spacing * 0.5f;
            _tutorialBelt = new GameObject("Belt", typeof(RectTransform)).AddComponent<RawImage>();
            _tutorialBelt.transform.SetParent(stepsPanel.transform, false);
            _tutorialBelt.texture = Stripes(ref _beltTexture, new Color32(0x57, 0x53, 0x4E, 255), new Color32(0xA8, 0xA2, 0x9E, 255), false);
            _tutorialBelt.raycastTarget = false;
            float beltW = (count - 1) * spacing + icon + 20f;
            Place(_tutorialBelt.rectTransform, new Vector2(iconsCentre, -icon * 0.5f - 2f), new Vector2(beltW, 12f));
            _tutorialBelt.uvRect = new Rect(0f, 0f, beltW / 16f, 1f);
            for (int s = 0; s < count; s++)
            {
                if (steps[s] == null) continue;
                RectTransform step = (RectTransform)Child(stepsPanel.transform, "Step" + s, Vector2.zero, steps[s], Color.white).transform;
                ((Image)step.GetComponent<Image>()).preserveAspect = true;
                Place(step, new Vector2(x0 + s * spacing, 8f), new Vector2(icon, icon));
                _tutSteps.Add(step);
                if (s == count - 1) continue;
                TextMeshProUGUI arrow = Text(stepsPanel.transform, "Arrow", 34f, TextAlignmentOptions.Center, new Color32(0xB4, 0x53, 0x09, 255));
                Place(arrow.rectTransform, new Vector2(x0 + (s + 0.5f) * spacing, 8f), new Vector2(26f, 50f));
                arrow.text = ">";
            }
        }
        Caption(stepsPanel.transform, ElfLoc.Get("TUTO_STEPS_SHORT"), panelW, captionW);

        // Finished gift (green check) | unfinished gift and traps crossed out: don't load them.
        // The crossed pictures are bigger than the cross (it hid them), drawn closer together.
        int crossed = 1 + (traps != null ? traps.Length : 0);
        const float big = 96f, bigGap = 4f;
        float gx = iconsCentre - (crossed * (big + bigGap) - bigGap + icon + 30f) * 0.5f + icon * 0.5f;
        Sprite finished = steps != null && steps.Length > 0 ? steps[steps.Length - 1] : (a != null ? a.GiftIcon : null);
        if (finished != null)
        {
            Image done = Child(giftsPanel.transform, "Finished", Vector2.zero, finished, Color.white);
            done.preserveAspect = true;
            Place((RectTransform)done.transform, new Vector2(gx, 4f), new Vector2(icon, icon));
            CheckBadge(done.transform, new Vector2(icon * 0.5f - 6f, -icon * 0.5f + 8f), 32f);
        }
        Image line = Child(giftsPanel.transform, "Separator", Vector2.zero, WhiteSprite(), new Color32(0xCB, 0xD5, 0xE1, 255));
        Place((RectTransform)line.transform, new Vector2(gx + icon * 0.5f + 15f, 4f), new Vector2(3f, icon - 10f));
        float cx = gx + icon * 0.5f + 30f + big * 0.5f;
        Image gift = Child(giftsPanel.transform, "Unfinished", Vector2.zero, a != null ? a.GiftIcon : null, a != null && a.GiftIcon != null ? ElfArt.Unfinished : new Color(0f, 0f, 0f, 0f));
        gift.preserveAspect = true;
        Place((RectTransform)gift.transform, new Vector2(cx, 4f), new Vector2(big, big));
        TextMeshProUGUI mark = Text(gift.transform, "Mark", 56f, TextAlignmentOptions.Center, new Color(1f, 0.2f, 0.2f));
        if (a != null && a.FontBlackOutline != null) mark.fontSharedMaterial = a.FontBlackOutline;
        mark.text = "?";
        _tutGift = (RectTransform)gift.transform;
        Cross(gift.transform, big * 0.6f);
        if (traps != null)
            for (int k = 0; k < traps.Length; k++)
            {
                if (traps[k] == null) continue;
                Image trap = Child(giftsPanel.transform, "Trap" + k, Vector2.zero, traps[k], Color.white);
                trap.preserveAspect = true;
                Place((RectTransform)trap.transform, new Vector2(cx + (k + 1) * (big + bigGap), 4f), new Vector2(big, big));
                Cross(trap.transform, big * 0.6f);
            }
        Caption(giftsPanel.transform, ElfLoc.Get("TUTO_DONT"), panelW, captionW);
        _tutorial.SetActive(false);
    }

    /// <summary>Shows the tutorial card: remaining time (1 to 0) and which players of this screen jumped.</summary>
    public void SetTutorial(bool show, float remaining01, bool[] jumped, float alpha = 1f)
    {
        if (_tutorial == null) return;
        if (_tutorial.activeSelf != show) _tutorial.SetActive(show);
        if (!show) return;
        float t = Time.time;
        float fill = Mathf.Clamp01(remaining01);
        _tutorialGauge.sizeDelta = new Vector2(TUTO_GAUGE_W * fill, 0f);
        _tutorialCandy.uvRect = new Rect(-t * 1.5f, 0f, TUTO_GAUGE_W * fill / 18f, 1f);
        if (_tutorialBelt != null) { Rect r = _tutorialBelt.uvRect; r.x = -t * 2f; _tutorialBelt.uvRect = r; }
        // Living pictures: the toy stages light up one after the other, the unfinished gift wobbles.
        for (int s = 0; s < _tutSteps.Count; s++)
        {
            float k = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Repeat(t * 1.2f, _tutSteps.Count + 1f) - s - 0.5f) * 2f);
            _tutSteps[s].localScale = Vector3.one * (1f + k * 0.25f);
        }
        if (_tutGift != null) _tutGift.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 5f) * 7f);
        CanvasGroup group = _tutorial.GetComponent<CanvasGroup>();
        if (group == null) group = _tutorial.AddComponent<CanvasGroup>();
        group.alpha = alpha; // fade in / out
        RectTransform cardRect = (RectTransform)_tutorial.transform;
        cardRect.anchoredPosition = new Vector2(0f, -16f + (1f - alpha) * 60f); // slides down from the top edge
        for (int i = 0; i < _chips.Length && i < jumped.Length; i++)
        {
            _chips[i].color = jumped[i] ? _chipColors[i] : new Color32(0x9C, 0xA3, 0xAF, 255);
            if (_chipChecks[i].activeSelf != jumped[i]) _chipChecks[i].SetActive(jumped[i]);
            // Bounce at each jump: grows and hops up, then settles.
            _pulse[i] = Mathf.MoveTowards(_pulse[i], 0f, Time.deltaTime * 3f);
            float bounce = Mathf.Sin((1f - _pulse[i]) * Mathf.PI) * (_pulse[i] > 0f ? 1f : 0f);
            _chips[i].transform.localScale = Vector3.one * ((jumped[i] ? 1.06f : 1f) + bounce * 0.35f);
        }
    }

    /// <summary>Rounded (sliced) image, plain if the rounded sprite is missing.</summary>
    static Image Rounded(Transform parent, string name, Color color, float pixelsPerUnit)
    {
        ElfAssets a = ElfArt.Assets;
        Image image = Child(parent, name, Vector2.zero, a != null && a.Rounded != null ? a.Rounded : WhiteSprite(), color);
        if (a != null && a.Rounded != null) { image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = pixelsPerUnit; }
        return image;
    }

    /// <summary>Green round badge with a white check mark (two bars), at a corner of its parent.</summary>
    static GameObject CheckBadge(Transform parent, Vector2 position, float size)
    {
        ElfAssets a = ElfArt.Assets;
        Image disc = Child(parent, "Check", Vector2.zero, a != null && a.Disc != null ? a.Disc : WhiteSprite(), Color.white);
        Place((RectTransform)disc.transform, position, new Vector2(size, size));
        Image inner = Child(disc.transform, "Green", Vector2.zero, disc.sprite, CheckGreen);
        Place((RectTransform)inner.transform, Vector2.zero, new Vector2(size * 0.8f, size * 0.8f));
        float bar = size * 0.12f;
        Image shortBar = Child(inner.transform, "Short", Vector2.zero, WhiteSprite(), Color.white);
        Place((RectTransform)shortBar.transform, new Vector2(-size * 0.12f, -size * 0.04f), new Vector2(bar, size * 0.26f));
        shortBar.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image longBar = Child(inner.transform, "Long", Vector2.zero, WhiteSprite(), Color.white);
        Place((RectTransform)longBar.transform, new Vector2(size * 0.06f, size * 0.03f), new Vector2(bar, size * 0.46f));
        longBar.transform.localRotation = Quaternion.Euler(0f, 0f, -40f);
        return disc.gameObject;
    }

    /// <summary>Red outlined cross over a picture (don't load it).</summary>
    static void Cross(Transform parent, float size)
    {
        foreach (float angle in new[] { 45f, -45f })
        {
            Image outline = Child(parent, "CrossOutline", Vector2.zero, WhiteSprite(), Color.white);
            Place((RectTransform)outline.transform, Vector2.zero, new Vector2(size * 0.17f, size * 1.0f));
            outline.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
        foreach (float angle in new[] { 45f, -45f })
        {
            Image bar = Child(parent, "Cross", Vector2.zero, WhiteSprite(), CrossRed);
            Place((RectTransform)bar.transform, Vector2.zero, new Vector2(size * 0.1f, size * 0.93f));
            bar.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    /// <summary>Short caption at the right of a panel.</summary>
    static void Caption(Transform panel, string text, float panelW, float width)
    {
        TextMeshProUGUI caption = Text(panel, "Caption", 30f, TextAlignmentOptions.Right, ElfArt.Ink);
        Place(caption.rectTransform, new Vector2(panelW * 0.5f - 18f - width * 0.5f, 0f), new Vector2(width, 104f));
        caption.textWrappingMode = TextWrappingModes.Normal;
        caption.enableAutoSizing = true;
        caption.fontSizeMin = 18f;
        caption.fontSizeMax = 30f;
        caption.text = text;
    }

    /// <summary>Repeating stripes (diagonal: candy cane; straight: belt slats), point-filtered edges kept soft.</summary>
    static Texture2D Stripes(ref Texture2D cache, Color32 a, Color32 b, bool diagonal)
    {
        if (cache != null) return cache;
        const int n = 32;
        cache = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        Color32[] pixels = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int u = diagonal ? (x + y) % n : x;
                pixels[y * n + x] = diagonal ? (u < n / 2 ? a : b) : (u < n * 3 / 4 ? a : b);
            }
        cache.SetPixels32(pixels);
        cache.Apply();
        return cache;
    }

    static void Place(RectTransform r, Vector2 position, Vector2 size)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = position;
        r.sizeDelta = size;
    }
    #endregion

    #region Splash and stats
    GameObject _splash, _statsCard;
    TextMeshProUGUI _giftsText, _unfinishedText;

    /// <summary>Splash: the game logo (ElfAssets.Logo, else the title in big outlined letters) over the scene.</summary>
    void BuildSplash()
    {
        ElfAssets a = ElfArt.Assets;
        _splash = new GameObject("Splash", typeof(RectTransform));
        _splash.transform.SetParent(transform, false);
        Place((RectTransform)_splash.transform, new Vector2(0f, 60f), new Vector2(1400f, 700f));
        _splash.AddComponent<CanvasGroup>();
        if (a != null && a.Logo != null)
        {
            Image logo = _splash.AddComponent<Image>();
            logo.sprite = a.Logo;
            logo.preserveAspect = true;
            logo.raycastTarget = false;
        }
        else
        {
            TextMeshProUGUI title = Text(_splash.transform, "Title", 190f, TextAlignmentOptions.Center, ElfArt.HudGold);
            if (a != null && a.FontBlackOutline != null) title.fontSharedMaterial = a.FontBlackOutline;
            title.textWrappingMode = TextWrappingModes.Normal;
            title.text = ElfLoc.Get("TITLE");
        }
        _splash.SetActive(false);
    }

    /// <summary>t: 0 to 1 over the splash (pops in, stays, fades out at the end); outside [0, 1) hides it.</summary>
    public void SetSplash(float t)
    {
        bool show = t >= 0f && t < 1f;
        if (_splash.activeSelf != show) _splash.SetActive(show);
        if (!show) return;
        float pop = Mathf.Clamp01(t / 0.15f);
        _splash.transform.localScale = Vector3.one * (0.6f + 0.4f * (1f - Mathf.Pow(1f - pop, 3f)) + Mathf.Sin(pop * Mathf.PI) * 0.08f);
        _splash.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01((1f - t) / 0.12f);
    }

    /// <summary>Two small white squares on both sides of the timer: a gift with the gifts delivered written over it
    /// (left), a grey gift with "?" and the unfinished gifts loaded (right). Shown with the timer.</summary>
    void BuildStats()
    {
        _statsCard = new GameObject("GiftStats", typeof(RectTransform));
        _statsCard.transform.SetParent(transform, false);
        RectTransform root = (RectTransform)_statsCard.transform;
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = Vector2.zero;
        ElfAssets a = ElfArt.Assets;
        if (a != null && a.GiftTagLeft != null && a.GiftTagRight != null && a.TimerBoard != null)
        {
            float x = TIMER_W * 0.5f + TAG_W * 0.5f - 14f;
            _giftsText = StatTag(root, a.GiftTagLeft, -x, -5f, Color.white, false, out _giftsTag);
            _unfinishedText = StatTag(root, a.GiftTagRight, x, 5f, ElfArt.Unfinished, true, out _unfinishedTag);
        }
        else
        {
            _giftsText = StatSquare(root, -200f, Color.white, false);
            _unfinishedText = StatSquare(root, 200f, ElfArt.Unfinished, true);
        }
        _statsCard.SetActive(false);
    }

    public static readonly Color TimerGold = new Color32(0xFF, 0xD8, 0x4D, 255);
    const float TIMER_W = 460f, TAG_W = 320f;
    // Top HUD raised (hanging ring above the screen edge) so the elves under it stay visible.
    const float TIMER_RAISE = TIMER_W * 0.105f;
    public static readonly Color UnfinishedRed = new Color(1f, 0.24f, 0.2f);
    Transform _giftsTag, _unfinishedTag;

    /// <summary>Image of its sprite (native aspect), hung at the top centre.</summary>
    static GameObject SpriteBox(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return go;
    }

    /// <summary>Gift tag (ElfHudArt, tilted by angle degrees) beside the timer board: gift icon on the paper next to
    /// the eyelet, big white count with a thick black outline. Mirrored tag (eyelet on the right): same order, icon first.</summary>
    TextMeshProUGUI StatTag(Transform root, Sprite sprite, float x, float angle, Color iconTint, bool mark, out Transform tag)
    {
        ElfAssets a = ElfArt.Assets;
        float h = TAG_W * 0.5f;
        GameObject box = SpriteBox(root, mark ? "Unfinished" : "Gifts", sprite, new Vector2(x, -TIMER_W * 0.105f + TIMER_RAISE - 6f), new Vector2(TAG_W, h));
        RectTransform rect = (RectTransform)box.transform;
        rect.pivot = new Vector2(0.5f, 1f);
        rect.localEulerAngles = new Vector3(0f, 0f, angle);
        tag = box.transform;
        // Paper of the tag (ElfHudArt.DrawTag, 512 px wide): from 104 to 486, eyelet at 142 (mirrored for the right
        // tag). Icon on the left, count on the right on both tags.
        bool mirrored = mark;
        float iconX = mirrored ? 130f : 225f, countX = mirrored ? 280f : 385f, countW = mirrored ? 150f : 190f;
        float paper = TAG_W / 512f;
        Image icon = Child(box.transform, "Icon", Vector2.zero, a != null ? a.GiftIcon : null, a != null && a.GiftIcon != null ? iconTint : new Color(0f, 0f, 0f, 0f));
        icon.preserveAspect = true;
        PlaceIn((RectTransform)icon.transform, new Vector2((iconX - 256f) * paper, -2f), new Vector2(h * 0.72f, h * 0.72f));
        if (mark)
        {
            TextMeshProUGUI q = Text(icon.transform, "Mark", 40f, TextAlignmentOptions.TopRight, new Color(1f, 0.2f, 0.2f));
            if (a != null && a.FontBlackOutline != null) q.fontSharedMaterial = a.FontBlackOutline;
            q.text = "?";
        }
        TextMeshProUGUI text = Text(box.transform, "Count", 74f, TextAlignmentOptions.Center, mark ? UnfinishedRed : Color.white); // unfinished count in red
        if (a != null && a.FontBlackOutline != null) text.fontSharedMaterial = a.FontBlackOutline;
        PlaceIn(text.rectTransform, new Vector2((countX - 256f) * paper, -2f), new Vector2(countW * paper, h * 0.8f));
        text.enableAutoSizing = true; // 3 digits still fit
        text.fontSizeMin = 40f;
        text.fontSizeMax = 74f;
        return text;
    }

    TextMeshProUGUI StatSquare(Transform root, float x, Color iconTint, bool mark)
    {
        ElfAssets a = ElfArt.Assets;
        GameObject box = CardBox(root, mark ? "Unfinished" : "Gifts", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, -24f), new Vector2(110f, 110f));
        Image icon = Child(box.transform, "Icon", Vector2.zero, a != null ? a.GiftIcon : null, a != null && a.GiftIcon != null ? iconTint : new Color(0f, 0f, 0f, 0f));
        icon.preserveAspect = true;
        PlaceIn((RectTransform)icon.transform, Vector2.zero, new Vector2(92f, 92f));
        if (mark)
        {
            TextMeshProUGUI q = Text(icon.transform, "Mark", 40f, TextAlignmentOptions.TopRight, new Color(1f, 0.2f, 0.2f));
            if (a != null && a.FontBlackOutline != null) q.fontSharedMaterial = a.FontBlackOutline;
            q.text = "?";
        }
        TextMeshProUGUI text = Text(box.transform, "Count", 58f, TextAlignmentOptions.Center, Color.white);
        if (a != null && a.FontBlackOutline != null) text.fontSharedMaterial = a.FontBlackOutline;
        PlaceIn(text.rectTransform, new Vector2(0f, -6f), new Vector2(110f, 80f));
        return text;
    }

    float _giftPop, _unfinishedPop;
    int _lastGifts = -1, _lastUnfinished = -1;

    public void ShowStats(bool show) { if (_statsCard.activeSelf != show) _statsCard.SetActive(show); }

    public void SetStats(int gifts, int unfinished)
    {
        // Punch at each change: the number pops, its tag gives a small bounce.
        if (gifts != _lastGifts) { if (_lastGifts >= 0) _giftPop = 1f; _lastGifts = gifts; }
        if (unfinished != _lastUnfinished) { if (_lastUnfinished >= 0) _unfinishedPop = 1f; _lastUnfinished = unfinished; }
        _giftPop = Mathf.MoveTowards(_giftPop, 0f, Time.deltaTime * 3f);
        _unfinishedPop = Mathf.MoveTowards(_unfinishedPop, 0f, Time.deltaTime * 3f);
        _giftsText.transform.localScale = Vector3.one * (1f + Mathf.Sin(_giftPop * Mathf.PI) * 0.35f); // pops at each gift
        _unfinishedText.transform.localScale = Vector3.one * (1f + Mathf.Sin(_unfinishedPop * Mathf.PI) * 0.35f);
        if (_giftsTag != null) _giftsTag.localScale = Vector3.one * (1f + Mathf.Sin(_giftPop * Mathf.PI) * 0.08f);
        if (_unfinishedTag != null) _unfinishedTag.localScale = Vector3.one * (1f + Mathf.Sin(_unfinishedPop * Mathf.PI) * 0.08f);
        string g = gifts.ToString(), u = unfinished.ToString();
        if (_giftsText.text != g) _giftsText.text = g;
        if (_unfinishedText.text != u) _unfinishedText.text = u;
    }
    #endregion


    #region Ceremony board
    GameObject _board;
    TextMeshProUGUI _boardGifts, _boardUnfinished;

    /// <summary>End board (ElfAssets.CeremonyBoard, top centre): "Gifts delivered" and the score in big letters on the
    /// main board, unfinished gifts (grey gift icon + "?", score) on the hanging plank.</summary>
    void BuildBoard()
    {
        ElfAssets a = ElfArt.Assets;
        const float W = 640f, H = W * 1342f / 2000f;
        _board = new GameObject("CeremonyBoard", typeof(RectTransform));
        _board.transform.SetParent(transform, false);
        RectTransform r = (RectTransform)_board.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0f, -10f);
        r.sizeDelta = new Vector2(W, H);
        Image image = _board.AddComponent<Image>();
        image.sprite = a != null ? a.CeremonyBoard : null;
        image.color = image.sprite != null ? Color.white : new Color32(0x6B, 0x3F, 0x22, 255);
        image.raycastTarget = false;
        Color cream = new Color32(0xFF, 0xEB, 0xC8, 255);
        // Main board (interior around the middle of the picture).
        _boardGifts = Text(_board.transform, "Gifts", 56f, TextAlignmentOptions.Center, cream);
        PlaceIn(_boardGifts.rectTransform, new Vector2(0f, -0.005f * H), new Vector2(0.66f * W, 0.36f * H));
        _boardGifts.lineSpacing = -20f;
        if (a != null && a.FontBlackOutline != null) _boardGifts.fontSharedMaterial = a.FontBlackOutline;
        // Hanging plank: icon + unfinished gifts.
        Image icon = Child(_board.transform, "UnfinishedIcon", Vector2.zero, a != null ? a.GiftIcon : null, a != null && a.GiftIcon != null ? ElfArt.Unfinished : new Color(0f, 0f, 0f, 0f));
        icon.preserveAspect = true;
        PlaceIn((RectTransform)icon.transform, new Vector2(-0.17f * W, -0.326f * H), new Vector2(0.075f * H * 1.6f, 0.075f * H * 1.6f));
        TextMeshProUGUI mark = Text(icon.transform, "Mark", 46f, TextAlignmentOptions.Center, new Color(1f, 0.2f, 0.2f));
        if (a != null && a.FontBlackOutline != null) mark.fontSharedMaterial = a.FontBlackOutline;
        mark.text = "?";
        _boardUnfinished = Text(_board.transform, "Unfinished", 19f, TextAlignmentOptions.Left, cream);
        _boardUnfinished.textWrappingMode = TextWrappingModes.NoWrap;
        PlaceIn(_boardUnfinished.rectTransform, new Vector2(0.045f * W, -0.326f * H), new Vector2(0.36f * W, 0.1f * H));
        _boardUnfinished.enableAutoSizing = true;
        _boardUnfinished.fontSizeMin = 16f;
        _boardUnfinished.fontSizeMax = 32f;
        _board.SetActive(false);
    }

    static void PlaceIn(RectTransform r, Vector2 fromCentre, Vector2 size)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = fromCentre;
        r.sizeDelta = size;
    }

    /// <summary>Shows the end board with the final scores (pops in); hide with show = false.</summary>
    public void ShowBoard(bool show, int gifts, int unfinished)
    {
        if (_board.activeSelf != show) _board.SetActive(show);
        if (!show) return;
        _boardGifts.text = $"<size=62%>{ElfLoc.Get("GIFTS")}</size>\n<size=320%><color=#FACC15>{gifts}</color></size>";
        _boardUnfinished.text = $"{ElfLoc.Get("UNFINISHED")}  <size=140%>{unfinished}</size>";
        _boardPop = Mathf.MoveTowards(_boardPop, 1f, Time.deltaTime * 3f);
        float k = 1f - Mathf.Pow(1f - _boardPop, 3f);
        _board.transform.localScale = Vector3.one * (0.6f + 0.4f * k + Mathf.Sin(_boardPop * Mathf.PI) * 0.06f);
    }

    float _boardPop;
    #endregion
    #region Ending (white fade, podium gauge, iris)
    Image _white, _gauge;
    RectTransform _iris;
    GameObject _gaugeRoot;
    TextMeshProUGUI _gaugeText;

    void BuildEnding()
    {
        ElfAssets a = ElfArt.Assets;
        // Round gauge of the podium (top centre, in place of the timer).
        _gaugeRoot = new GameObject("PodiumGauge", typeof(RectTransform));
        _gaugeRoot.transform.SetParent(transform, false);
        RectTransform gr = (RectTransform)_gaugeRoot.transform;
        gr.anchorMin = gr.anchorMax = new Vector2(1f, 1f); // top right (the end board takes the top centre)
        gr.pivot = new Vector2(1f, 1f);
        gr.anchoredPosition = new Vector2(-40f, -30f);
        gr.sizeDelta = new Vector2(170f, 170f);
        Image back = _gaugeRoot.AddComponent<Image>();
        back.sprite = a != null ? a.Disc : null;
        back.color = Card;
        back.raycastTarget = false;
        Shadow shadow = _gaugeRoot.AddComponent<Shadow>();
        shadow.effectColor = ShadowCol;
        shadow.effectDistance = new Vector2(0f, -6f);
        _gauge = Child(_gaugeRoot.transform, "Fill", new Vector2(150f, 150f), a != null ? a.Disc : null, ElfArt.HudGold);
        _gauge.type = Image.Type.Filled;
        _gauge.fillMethod = Image.FillMethod.Radial360;
        _gauge.fillOrigin = (int)Image.Origin360.Top;
        _gauge.fillClockwise = false;
        Child(_gaugeRoot.transform, "Inner", new Vector2(112f, 112f), a != null ? a.Disc : null, Color.white);
        _gaugeText = Text(_gaugeRoot.transform, "Seconds", 64f, TextAlignmentOptions.Center, ElfArt.Ink);
        _gaugeRoot.SetActive(false);

        // White fade (full screen).
        GameObject white = new GameObject("White", typeof(RectTransform));
        white.transform.SetParent(transform, false);
        RectTransform wr = (RectTransform)white.transform;
        wr.anchorMin = Vector2.zero;
        wr.anchorMax = Vector2.one;
        wr.offsetMin = wr.offsetMax = Vector2.zero;
        _white = white.AddComponent<Image>();
        _white.color = new Color(1f, 1f, 1f, 0f);
        _white.raycastTarget = false;
        white.SetActive(false);

        // Iris: a black square with a round hole, surrounded by black bands; it shrinks to close the screen.
        GameObject iris = new GameObject("Iris", typeof(RectTransform));
        iris.transform.SetParent(transform, false);
        _iris = (RectTransform)iris.transform;
        _iris.anchorMin = _iris.anchorMax = new Vector2(0.5f, 0.5f);
        Image hole = iris.AddComponent<Image>();
        hole.sprite = HoleSprite();
        hole.color = Color.black;
        hole.raycastTarget = false;
        Band(_iris, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(8000f, 8000f));
        Band(_iris, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f), new Vector2(8000f, 8000f));
        Band(_iris, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(8000f, 0f));
        Band(_iris, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(8000f, 0f));
        iris.SetActive(false);
    }

    public void SetWhite(float alpha)
    {
        bool show = alpha > 0f;
        if (_white.gameObject.activeSelf != show) _white.gameObject.SetActive(show);
        _white.color = new Color(1f, 1f, 1f, alpha);
    }

    /// <summary>open: 1 = fully open (hidden), 0 = closed (black screen).</summary>
    public void SetIris(float open)
    {
        bool show = open < 1f;
        if (_iris.gameObject.activeSelf != show) _iris.gameObject.SetActive(show);
        if (!show) return;
        Rect r = ((RectTransform)transform).rect;
        float size = Mathf.Sqrt(r.width * r.width + r.height * r.height) * 1.05f * open * open; // eased: slows at the end
        _iris.sizeDelta = new Vector2(size, size);
    }

    /// <summary>Podium round gauge: fill 1 to 0 and the seconds left; fill &lt; 0 hides it.</summary>
    public void SetPodiumGauge(float fill, int seconds)
    {
        bool show = fill >= 0f;
        if (_gaugeRoot.activeSelf != show) _gaugeRoot.SetActive(show);
        if (!show) return;
        _gauge.fillAmount = fill;
        _gaugeText.text = Mathf.Max(0, seconds).ToString();
    }

    static Image Child(Transform parent, string name, Vector2 size, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        ((RectTransform)go.transform).sizeDelta = size;
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static void Band(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
    {
        GameObject go = new GameObject("Band", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = anchorMin;
        r.anchorMax = anchorMax;
        r.pivot = pivot;
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = size;
        Image image = go.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
    }

    static Sprite _whiteSprite, _holeSprite;

    static Sprite WhiteSprite()
    {
        if (_whiteSprite == null) _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
        return _whiteSprite;
    }

    /// <summary>Black square with a transparent round hole (soft edge), for the iris.</summary>
    static Sprite HoleSprite()
    {
        if (_holeSprite != null) return _holeSprite;
        const int n = 256;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color32[] pixels = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                byte alpha = (byte)(Mathf.Clamp01((d - (n * 0.5f - 2f)) / 2f) * 255f);
                pixels[y * n + x] = new Color32(255, 255, 255, alpha);
            }
        t.SetPixels32(pixels);
        t.Apply();
        _holeSprite = Sprite.Create(t, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
        return _holeSprite;
    }
    #endregion

    /// <summary>A centre message is up (event title, countdown, card): the elves then stay under the UI.</summary>
    public bool MessageShown => (_messageCard != null && _messageCard.activeSelf) || (_big != null && _big.gameObject.activeSelf);

    /// <summary>Top HUD (timer board, gift tags) opacity: faded out while the villain sneaks in.</summary>
    public void SetTopAlpha(float alpha)
    {
        foreach (GameObject go in new[] { _timerCard, _statsCard })
        {
            if (go == null) continue;
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            if (group == null) { if (alpha >= 1f) continue; group = go.AddComponent<CanvasGroup>(); }
            group.alpha = alpha;
        }
    }

    public void SetTimer(string text)
    {
        bool show = !string.IsNullOrEmpty(text);
        if (_timerCard.activeSelf != show) _timerCard.SetActive(show);
        if (show) _timer.text = text;
    }

    public const float CARD_W = 380f, SQUARE_W = 170f, ROW_H = 150f, GAP = 14f;
    public static readonly Color BestCard = new Color32(0xFF, 0xF1, 0x7A, 255); // leading team: yellow paper

    /// <summary>Bottom row: delivered gifts (gift icon), unfinished gifts loaded (grey gift + "?"), and per team a square
    /// with its step, its players' letters and its score (yellow card = leading team).</summary>
    /// <summary>Gift stat board content: icon (tinted; "?" mark for unfinished) + text. x advanced by the card width.</summary>
    public static TextMeshProUGUI StatCard(Transform parent, string name, ref float x, Sprite icon, Color iconTint, bool questionMark, Color textColor)
    {
        Transform card = WoodCard(parent, name, new Vector2(x, 0f), new Vector2(CARD_W, ROW_H), name.Length);
        x += CARD_W + GAP;
        GameObject iconGo = new GameObject("Icon", typeof(RectTransform));
        iconGo.transform.SetParent(card, false);
        RectTransform ir = (RectTransform)iconGo.transform;
        ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0f, 0.5f);
        ir.anchoredPosition = new Vector2(8f, 0f);
        ir.sizeDelta = new Vector2(100f, 100f);
        Image image = iconGo.AddComponent<Image>();
        image.sprite = icon;
        image.preserveAspect = true;
        image.color = icon != null ? iconTint : new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = false;
        if (questionMark)
        {
            TextMeshProUGUI q = Text(iconGo.transform, "Mark", 80f, TextAlignmentOptions.Center, new Color(1f, 0.2f, 0.2f));
            if (ElfArt.Assets != null && ElfArt.Assets.FontBlackOutline != null) q.fontSharedMaterial = ElfArt.Assets.FontBlackOutline;
            q.text = "?";
        }
        TextMeshProUGUI text = Text(card, "Text", 30f, TextAlignmentOptions.Left, textColor);
        text.rectTransform.offsetMin = new Vector2(116f, 4f);
        text.rectTransform.offsetMax = new Vector2(-8f, -4f);
        text.lineSpacing = -10f;
        return text;
    }

    public static readonly Color PaperCol = new Color32(0xFF, 0xD9, 0xA6, 255);
    public static readonly Color WoodInk = new Color32(0x2B, 0x17, 0x0B, 255);

    /// <summary>Wooden board (UI/WoodPanel.png) with a sheet of paper pinned on it, slightly tilted (like the paper
    /// notes of a workshop). Returns the paper (content parent; its Image color changes for the leading team).</summary>
    public static Transform WoodCard(Transform parent, string name, Vector2 position, Vector2 size, int seed)
    {
        ElfAssets a = ElfArt.Assets;
        GameObject wood = new GameObject(name, typeof(RectTransform));
        wood.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)wood.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image woodImage = wood.AddComponent<Image>();
        woodImage.raycastTarget = false;
        if (a != null && a.WoodPanel != null) { woodImage.sprite = a.WoodPanel; woodImage.type = Image.Type.Sliced; }
        else woodImage.color = new Color32(0x8B, 0x55, 0x2B, 255);
        Shadow shadow = wood.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -6f);

        GameObject paper = new GameObject("Paper", typeof(RectTransform));
        paper.transform.SetParent(wood.transform, false);
        RectTransform p = (RectTransform)paper.transform;
        p.anchorMin = Vector2.zero;
        p.anchorMax = Vector2.one;
        p.offsetMin = new Vector2(16f, 16f);
        p.offsetMax = new Vector2(-16f, -16f);
        p.localRotation = Quaternion.Euler(0f, 0f, (seed % 3 - 1) * 1.5f);
        Image paperImage = paper.AddComponent<Image>();
        paperImage.color = PaperCol;
        paperImage.raycastTarget = false;
        if (a != null && a.Paper != null) { paperImage.sprite = a.Paper; paperImage.type = Image.Type.Sliced; }
        Shadow paperShadow = paper.AddComponent<Shadow>();
        paperShadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
        paperShadow.effectDistance = new Vector2(2f, -3f);
        return paper.transform;
    }

    /// <summary>Card message (tutorial, results), or a big outlined text (countdown, GO) when big is true.</summary>
    public void SetMessage(string text, bool big = false)
    {
        bool show = !string.IsNullOrEmpty(text);
        if (_messageCard.activeSelf != (show && !big)) _messageCard.SetActive(show && !big);
        if (_big.gameObject.activeSelf != (show && big)) _big.gameObject.SetActive(show && big);
        TextMeshProUGUI target = big ? _big : _message;
        if (show && target.text != text) target.text = text;
    }

    float _bigShake;

    /// <summary>0 to 1: the big text shakes, wobbles, pulses and flashes red / orange (machine malfunction).</summary>
    public void SetBigShake(float amount)
    {
        if (amount <= 0f && _bigShake <= 0f) return;
        _bigShake = amount;
        RectTransform r = _big.rectTransform;
        float t = Time.time;
        r.anchoredPosition = new Vector2(0f, 150f) + (amount > 0f ? new Vector2(UnityEngine.Random.Range(-14f, 14f), UnityEngine.Random.Range(-10f, 10f)) * amount : Vector2.zero);
        r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 31f) * 7f * amount);
        r.localScale = Vector3.one * (amount > 0f ? 0.72f + Mathf.Abs(Mathf.Sin(t * 11f)) * 0.12f * amount : 1f); // smaller than the countdown
        _big.color = amount > 0f ? (Mathf.PingPong(t * 8f, 1f) > 0.5f ? new Color(1f, 0.25f, 0.15f, 0.8f) : new Color(1f, 0.7f, 0.1f, 0.8f)) : Color.white; // slightly see-through
    }

    GameObject _speech;
    Image _speechIcon;
    TextMeshProUGUI _speechText;

    RectTransform _villainBubble, _villainTail;
    Image _villainIcon;
    TextMeshProUGUI _villainText;
    const float VB_W = 420f, VB_H = 320f;

    /// <summary>Villain's comic bubble (sneak intervention): white oval with a dark outline, its tail pointing down-right
    /// at his head (viewport point), above-left of it, kept inside the screen; text over a gift icon. Pops with appear
    /// (0-1); 0: hidden.</summary>
    static Sprite _tailSprite;

    /// <summary>White triangle, base at the bottom, apex at the top centre (bubble tail).</summary>
    static Sprite TailSprite()
    {
        if (_tailSprite != null) return _tailSprite;
        const int W = 64, H = 96;
        Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float half = (1f - (y + 0.5f) / H) * W * 0.5f; // half width at this height
                float d = Mathf.Abs(x + 0.5f - W * 0.5f) - half;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d)));
            }
        t.Apply();
        _tailSprite = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 100f);
        return _tailSprite;
    }

    public void SetVillainBubble(string text, Sprite icon, float appear, Vector2 head)
    {
        if (appear <= 0f) { if (_villainBubble != null) _villainBubble.gameObject.SetActive(false); return; }
        if (_villainBubble == null)
        {
            Sprite disc = ElfArt.Assets != null ? ElfArt.Assets.Disc : null;
            Color ink = new Color32(0x1E, 0x18, 0x22, 255);
            GameObject root = new GameObject("VillainBubble", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            _villainBubble = (RectTransform)root.transform;
            _villainBubble.anchorMin = _villainBubble.anchorMax = Vector2.zero;
            _villainBubble.pivot = new Vector2(0.5f, 0.5f);
            _villainBubble.sizeDelta = new Vector2(VB_W, VB_H);
            // Tail (triangles: dark outline, then white over the oval outline, under the white oval).
            Sprite tri = TailSprite();
            Image tailOut = Child(root.transform, "TailOutline", new Vector2(96f, 130f), tri, ink);
            Image tail = Child(root.transform, "Tail", new Vector2(74f, 112f), tri, Color.white);
            ((RectTransform)tailOut.transform).pivot = ((RectTransform)tail.transform).pivot = new Vector2(0.5f, 0f);
            Image outline = Child(root.transform, "Outline", new Vector2(VB_W + 12f, VB_H + 12f), disc, ink);
            Image oval = Child(root.transform, "Oval", new Vector2(VB_W, VB_H), disc, Color.white);
            Shadow shadow = outline.gameObject.AddComponent<Shadow>();
            shadow.effectColor = ShadowCol;
            shadow.effectDistance = new Vector2(0f, -8f);
            tail.transform.SetSiblingIndex(oval.transform.GetSiblingIndex() - 1); // over the outline, under the oval
            _villainTail = (RectTransform)tailOut.transform;
            _villainText = Text(root.transform, "Text", 46f, TextAlignmentOptions.Center, ink);
            PlaceIn(_villainText.rectTransform, new Vector2(0f, 58f), new Vector2(VB_W * 0.78f, VB_H * 0.42f));
            _villainText.enableAutoSizing = true;
            _villainText.fontSizeMin = 28f;
            _villainText.fontSizeMax = 50f;
            _villainTail = (RectTransform)tailOut.transform;
            _villainIcon = Child(root.transform, "Gift", Vector2.zero, null, Color.white);
            _villainIcon.preserveAspect = true;
            PlaceIn((RectTransform)_villainIcon.transform, new Vector2(0f, -62f), new Vector2(118f, 118f));
        }
        GameObject go = _villainBubble.gameObject;
        if (!go.activeSelf) go.SetActive(true);
        _villainText.text = text;
        _villainIcon.sprite = icon;
        _villainIcon.enabled = icon != null;
        Vector2 canvas = ((RectTransform)transform).rect.size;
        Vector2 headPx = new Vector2(head.x * canvas.x, head.y * canvas.y);
        Vector2 centre = headPx + new Vector2(-VB_W * 0.55f, VB_H * 0.62f);
        centre.x = Mathf.Clamp(centre.x, VB_W * 0.5f + 20f, canvas.x - VB_W * 0.5f - 20f);
        centre.y = Mathf.Clamp(centre.y, VB_H * 0.5f + 20f, canvas.y - VB_H * 0.5f - 20f);
        _villainBubble.anchoredPosition = centre;
        // Tail: from inside the oval toward the head (its base hidden by the oval).
        Vector2 toHead = headPx - centre;
        Vector2 dir = toHead.sqrMagnitude > 1f ? toHead.normalized : new Vector2(0.6f, -0.8f);
        Vector2 basePos = new Vector2(dir.x * VB_W * 0.36f, dir.y * VB_H * 0.36f);
        Quaternion turn = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
        _villainTail.anchoredPosition = basePos;
        _villainTail.localRotation = turn;
        RectTransform whiteTail = (RectTransform)_villainBubble.Find("Tail");
        whiteTail.anchoredPosition = basePos;
        whiteTail.localRotation = turn;
        float a = Mathf.Clamp01(appear);
        float pop = 1f - Mathf.Pow(1f - a, 3f) + Mathf.Sin(a * Mathf.PI) * 0.12f; // springy pop
        _villainBubble.localScale = Vector3.one * pop;
    }

    /// <summary>Santa's speech bubble over the belt (bottom of the screen): pops in with "appear" (0-1); "suck" (0-1)
    /// shrinks it into "target" (viewport point: Santa leaving through his chimney). appear 0: hidden.</summary>
    public void SetSpeech(string text, Sprite icon, float appear, float suck, Vector2 target)
    {
        if (appear <= 0f || suck >= 1f) { if (_speech != null) _speech.SetActive(false); return; }
        if (_speech == null)
        {
            _speech = CardBox(transform, "SantaSpeech", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1180f, 230f));
            GameObject iconGo = new GameObject("Gift", typeof(RectTransform));
            iconGo.transform.SetParent(_speech.transform, false);
            RectTransform ir = (RectTransform)iconGo.transform;
            ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f);
            ir.anchoredPosition = new Vector2(125f, 0f);
            ir.sizeDelta = new Vector2(190f, 190f);
            _speechIcon = iconGo.AddComponent<Image>();
            _speechIcon.raycastTarget = false;
            _speechText = Text(_speech.transform, "Text", 50f, TextAlignmentOptions.Center, new Color32(0x33, 0x2A, 0x38, 255));
            _speechText.rectTransform.offsetMin = new Vector2(240f, 18f);
            _speechText.rectTransform.offsetMax = new Vector2(-30f, -18f);
            _speechText.enableAutoSizing = true;
            _speechText.fontSizeMin = 30f;
            _speechText.fontSizeMax = 54f;
        }
        if (!_speech.activeSelf) _speech.SetActive(true);
        _speechText.text = text;
        _speechIcon.sprite = icon;
        _speechIcon.enabled = icon != null;
        RectTransform r = (RectTransform)_speech.transform;
        Vector2 canvas = ((RectTransform)transform).rect.size;
        Vector2 home = new Vector2(0f, 190f), to = new Vector2((target.x - 0.5f) * canvas.x, target.y * canvas.y);
        float pop = 1f - Mathf.Pow(1f - Mathf.Clamp01(appear), 3f) + Mathf.Sin(Mathf.Clamp01(appear) * Mathf.PI) * 0.12f; // springy pop
        float k = suck * suck;
        r.anchoredPosition = Vector2.Lerp(home, to, k);
        r.localScale = Vector3.one * pop * (1f - k * 0.95f);
        r.localRotation = Quaternion.Euler(0f, 0f, k * 540f); // spins as it shrinks (not upside down while still big)
    }

    static GameObject CardBox(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = go.AddComponent<Image>();
        image.color = Card;
        image.raycastTarget = false;
        if (ElfArt.Assets != null && ElfArt.Assets.Rounded != null)
        {
            image.sprite = ElfArt.Assets.Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.6f;
        }
        Shadow shadow = go.AddComponent<Shadow>();
        shadow.effectColor = ShadowCol;
        shadow.effectDistance = new Vector2(0f, -6f);
        return go;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, float fontSize, TextAlignmentOptions alignment, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (ElfArt.Assets != null && ElfArt.Assets.Font != null) tmp.font = ElfArt.Assets.Font;
        else tmp.fontStyle = FontStyles.Bold;
        tmp.fontSize = fontSize;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }
}

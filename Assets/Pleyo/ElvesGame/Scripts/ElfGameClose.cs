using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small close cross in the top right corner (Player Template sprite window_close), only when the Pleyo config is in
/// debug mode ("DebugMode": true). A click quits the game the proper way (QuitGame: template ApplicationQuit ->
/// MMApplicationQuit stops the sensors, then Application.Quit). Debug mode off: no cross shown (the invisible corner
/// of ElfGame.Update stays as before).
/// </summary>
public partial class ElfGame
{
    GameObject _closeCross;

    static bool IsDebugMode()
    {
        try { return PleyoDLL.Interface.PleyoDLL_ConfigurationFileExtended.IsDebugMode(); }
        catch { return false; }
    }

    void SetupCloseCross()
    {
        bool debug = IsDebugMode();
        Debug.Log($"ElfGame: debug mode {debug}, close cross {(debug ? "shown" : "hidden")}");
        if (!debug) return;

        _closeCross = new GameObject("CloseCross", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = _closeCross.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000; // over every HUD
        // Main display (the game window, where the mouse clicks are read; same corner as the invisible one of Update).
        canvas.targetDisplay = 0;

        GameObject button = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
        button.transform.SetParent(_closeCross.transform, false);
        RectTransform rt = (RectTransform)button.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-12f, -12f);
        rt.sizeDelta = new Vector2(44f, 44f);
        Image image = button.GetComponent<Image>();
        Sprite cross = _assets != null ? _assets.CloseCross : null;
        if (cross != null)
        {
            image.sprite = cross;
            image.preserveAspect = true;
        }
        else
        {
            // No sprite: a red square with a white X.
            image.color = new Color(0.8f, 0.12f, 0.12f, 0.9f);
            foreach (float angle in new[] { 45f, -45f })
            {
                GameObject bar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
                bar.transform.SetParent(button.transform, false);
                RectTransform b = (RectTransform)bar.transform;
                b.sizeDelta = new Vector2(34f, 6f);
                b.localRotation = Quaternion.Euler(0f, 0f, angle);
                bar.GetComponent<Image>().raycastTarget = false;
            }
        }
        button.GetComponent<Button>().onClick.AddListener(() => { Debug.Log("ElfGame: close cross clicked, quitting"); QuitGame(); });
    }
}

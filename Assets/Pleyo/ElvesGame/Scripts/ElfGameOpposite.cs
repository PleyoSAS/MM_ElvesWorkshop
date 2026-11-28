using UnityEngine;

/// <summary>
/// 2 screens on the ring: the two lines face each other across the ring (screen 1 on the 1st quarter, screen 2 on the
/// 3rd), so the socle and the empty quarters are seen by both cameras. The belt runs the whole ring: in the empty
/// quarters the toys speed up (_gapSpeed) to reach the next players quickly, slowing down again before them.
/// </summary>
public partial class ElfGame
{
    [Header("2 screens: lines face to face")]
    [SerializeField] bool _oppositeLines = true;
    [Tooltip("Belt speed (x the normal speed) in the empty quarters between the two lines.")]
    [SerializeField] float _gapSpeed = 4f;

    bool OppositeLines => _oppositeLines && _screens.Count == 2 && ElfPath.Current == ElfPath.Layout.Ring;

    /// <summary>Quarter of the ring (path segment of _screenWidth) where a screen's machines stand.</summary>
    int Quarter(int screen) { return OppositeLines ? screen * 2 : screen; }

    /// <summary>Belt speed factor at path distance x: _gapSpeed in a quarter without machines (smooth ramps at its ends).</summary>
    float SpeedMult(float x)
    {
        if (!OppositeLines || _screenWidth <= 0f) return 1f;
        int q = Mathf.FloorToInt(x / _screenWidth);
        if (q % 2 == 0) return 1f; // a quarter with machines
        float inside = Mathf.Min(x - q * _screenWidth, (q + 1) * _screenWidth - x);
        return Mathf.Lerp(1f, _gapSpeed, Mathf.SmoothStep(0f, 1f, inside / 2.5f));
    }
}

using System.IO;
using UnityEngine;

/// <summary>Editor tool: records the game cameras (Screen0_Camera, Screen1_Camera... tiled in a grid) as numbered JPG
/// frames at a fixed frame rate (Time.captureFramerate), to make a video with ffmpeg. Added from a script in Play mode.
/// Runs after every other LateUpdate (poses, ears), so each frame shows what the game shows.</summary>
[DefaultExecutionOrder(10000)]
public class ElfVideoCapture : MonoBehaviour
{
    public string Folder;
    public int Fps = 30, TileWidth = 1280, Quality = 88;
    RenderTexture _tile, _frame;
    Texture2D _read;
    int _index;

    void Start()
    {
        Time.captureFramerate = Fps;
        Directory.CreateDirectory(Folder);
    }

    void LateUpdate()
    {
        Camera[] cams = new Camera[8];
        int n = 0;
        foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (c.isActiveAndEnabled && c.name.StartsWith("Screen") && c.name.EndsWith("_Camera"))
            {
                int i;
                if (int.TryParse(c.name.Substring(6, c.name.Length - 13), out i) && i >= 0 && i < cams.Length) { cams[i] = c; n = Mathf.Max(n, i + 1); }
            }
        if (n == 0) return;
        // Each screen at 16:9: side by side up to 3 screens, a 2x2 grid for 4.
        int cols = n <= 3 ? n : 2, rows = (n + cols - 1) / cols;
        int tw = TileWidth, th = TileWidth * 9 / 16;
        if (_frame == null || _frame.width != cols * tw || _frame.height != rows * th)
        {
            if (_frame != null) _frame.Release();
            _frame = new RenderTexture(cols * tw, rows * th, 24);
            _read = new Texture2D(cols * tw, rows * th, TextureFormat.RGB24, false);
        }
        if (_tile == null || _tile.width != tw || _tile.height != th) { if (_tile != null) _tile.Release(); _tile = new RenderTexture(tw, th, 24); }
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = _frame;
        GL.Clear(true, true, Color.black);
        for (int i = 0; i < n; i++)
        {
            Camera c = cams[i];
            if (c == null) continue;
            RenderTexture old = c.targetTexture;
            Rect oldRect = c.rect;
            c.targetTexture = _tile;
            c.rect = new Rect(0, 0, 1, 1);
            c.Render();
            c.targetTexture = old;
            c.rect = oldRect;
            int x = (i % cols) * tw, y = (rows - 1 - i / cols) * th;
            Graphics.CopyTexture(_tile, 0, 0, 0, 0, tw, th, _frame, 0, 0, x, y);
        }
        RenderTexture.active = _frame;
        _read.ReadPixels(new Rect(0, 0, _frame.width, _frame.height), 0, 0);
        _read.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(Path.Combine(Folder, (_index++).ToString("D5") + ".jpg"), _read.EncodeToJPG(Quality));
    }

    void OnDestroy() { Time.captureFramerate = 0; if (_tile != null) _tile.Release(); if (_frame != null) _frame.Release(); }
}

using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Test options of a build, from the command line (nothing changes without them):
/// -elfTiled: all screens tiled in the one window (like _forceTiledDisplays);
/// -elfAutoplay: every player jumps by himself on the config beat (random phase, a few missed beats);
/// -elfEnd &lt;seconds&gt;: the play ends that many seconds after the start (to test the ceremony and the flight);
/// -elfShots &lt;folder&gt; [seconds]: a screenshot of the window every N seconds (default 12) + a line "ElfTest" in the
/// Player.log with the machines, scores and toys at that moment.
/// </summary>
public partial class ElfGame
{
    static readonly string[] TestArgs = System.Environment.GetCommandLineArgs();
    static bool HasArg(string name) { return System.Array.IndexOf(TestArgs, name) >= 0; }
    static string ArgValue(string name) { int i = System.Array.IndexOf(TestArgs, name); return i >= 0 && i + 1 < TestArgs.Length ? TestArgs[i + 1] : null; }

    bool _autoplay;
    string _shotsFolder;
    float _shotsEvery = 12f, _nextShot, _testStart = -1f, _endAfter;
    int _shotIndex;
    readonly System.Collections.Generic.Dictionary<int, float> _autoNext = new System.Collections.Generic.Dictionary<int, float>();

    void InitTest()
    {
        _autoplay = HasArg("-elfAutoplay");
        if (float.TryParse(ArgValue("-elfEnd") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float end)) _endAfter = end;
        _shotsFolder = ArgValue("-elfShots");
        if (_shotsFolder != null)
        {
            Directory.CreateDirectory(_shotsFolder);
            if (float.TryParse(ArgValue(_shotsFolder) ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float every) && every > 1f) _shotsEvery = every;
        }
    }

    void UpdateTest(float time)
    {
        if (_testStart < 0f) { _testStart = Time.realtimeSinceStartup; _nextShot = _shotsEvery; }
        if (_endAfter > 0f && Time.realtimeSinceStartup - _testStart >= _endAfter) _ownGameOver = true;
        if (_autoplay && _endTime <= 0f)
        {
            float period = 60f / _configBpm;
            foreach (int id in _byTrampoline.Keys)
            {
                if (!_autoNext.TryGetValue(id, out float next)) next = time + 1f + Random.value * period;
                if (time < next) { _autoNext[id] = next; continue; }
                if (Random.value > 0.08f) SimulateJump(id, time);
                _autoNext[id] = time + period * Random.Range(0.95f, 1.05f);
            }
        }
        if (_shotsFolder == null || Time.realtimeSinceStartup - _testStart < _nextShot) return;
        _nextShot += _shotsEvery;
        string file = Path.Combine(_shotsFolder, $"shot_{++_shotIndex:00}.png");
        ScreenCapture.CaptureScreenshot(file);
        StringBuilder sb = new StringBuilder($"ElfTest: shot {_shotIndex} t={Time.realtimeSinceStartup - _testStart:0}s state={GetGameState()} gifts={Gifts} unfinished={UnfinishedLoaded} toys={_toys.Count}");
        foreach (ElfStation st in _stations)
        {
            sb.Append($"\n  {st.Name} x={st.MachineX:0.0} lane={st.Lane} processed={st.Processed} active={st.HasActiveHuman()} players=");
            for (int m = 0; m < st.Members.Count; m++) sb.Append(GetPlayerLetter(st.Members[m]));
        }
        Debug.Log(sb.ToString());
    }
}

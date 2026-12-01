using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 6 players on the same screen (and only then): every player has his own step on every toy. The screen's 6 machines
/// (one player each) are "chained" (ElfStation.Chain): no lanes, each machine does its own part of every toy, and a step
/// shared by several chained machines of the screen (e.g. Paint x4) is only done once all of them did their part (counted per screen). A toy thus takes 6
/// steps on that screen, one per player; dots in front of it show whose part is done (player color) or still to do (grey).
/// 1 to 5 players on a screen: unchanged (lanes, one machine per toy).
/// </summary>
public partial class ElfGame
{
    const int CHAIN_PLAYERS = 6;

    // Screen -> its chained machines, in line order.
    readonly Dictionary<int, List<ElfStation>> _chainScreens = new Dictionary<int, List<ElfStation>>();
    int _chainVersion;
    static readonly Color[] PipColors = new Color[CHAIN_PLAYERS];
    static readonly bool[] PipDone = new bool[CHAIN_PLAYERS];

    /// <summary>Marks the machines of every screen with 6 one-player machines (Carve / Paint / Wrap, not the claw) as
    /// chained. Called after the build and after the role switch (players moved).</summary>
    void UpdateChains()
    {
        _chainScreens.Clear();
        _chainVersion++;
        Dictionary<int, List<ElfStation>> byScreen = new Dictionary<int, List<ElfStation>>();
        foreach (ElfStation station in _stations)
        {
            station.Chain = false;
            station.ChainScreen.Clear();
            station.ChainGroup.Clear();
            station.ChainScreenId = -1;
            if (station.IsLoader) continue;
            int s = ScreenOf(station.MachineX);
            if (!byScreen.TryGetValue(s, out List<ElfStation> list)) byScreen[s] = list = new List<ElfStation>();
            list.Add(station);
        }
        foreach (KeyValuePair<int, List<ElfStation>> pair in byScreen)
        {
            List<ElfStation> list = pair.Value;
            if (list.Count != CHAIN_PLAYERS || !list.TrueForAll(st => st.Members.Count == 1)) continue;
            list.Sort((a, b) => a.MachineX.CompareTo(b.MachineX));
            foreach (ElfStation station in list)
            {
                station.Chain = true;
                station.ChainScreenId = pair.Key;
                station.ChainScreen.AddRange(list);
                // Parts of a step are counted per screen: this screen's machines doing the same step.
                foreach (ElfStation other in list) if (other.Steps == station.Steps) station.ChainGroup.Add(other);
            }
            _chainScreens[pair.Key] = list;
            Debug.Log($"ElfGame: screen {pair.Key + 1} has {CHAIN_PLAYERS} players: {CHAIN_PLAYERS} steps per toy ("
                + string.Join(", ", list.ConvertAll(st => $"{st.Name} {GetPlayerLetter(st.Members[0])}")) + ")");
        }
        foreach (ElfStation station in _stations) station.Lane = station.Chain ? -1 : station.BaseLane;
    }

    /// <summary>Dots in front of a toy on a 6-player screen: one per machine of the screen, colored once its part is done.</summary>
    void RefreshPips(ElfToy toy)
    {
        if (_chainScreens.Count == 0) return; // usual case: no dots
        int s = ScreenOf(toy.X);
        if (toy.Ghost || !toy.IsMoving || !_chainScreens.TryGetValue(s, out List<ElfStation> list)) { toy.SetPips(0, null, null, -1); return; }
        int mask = 0;
        for (int i = 0; i < list.Count; i++)
        {
            ElfStation station = list[i];
            PipDone[i] = (toy.ChainHits & (1 << station.Index)) != 0;
            PipColors[i] = station.Members.Count > 0 ? GetPlayerColor(station.Members[0]) : Color.white;
            if (PipDone[i]) mask |= 1 << i;
        }
        toy.SetPips(list.Count, PipColors, PipDone, ((_chainVersion * 8 + s) << CHAIN_PLAYERS) | mask);
    }
}

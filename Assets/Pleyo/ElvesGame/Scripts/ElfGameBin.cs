using System.Collections;
using UnityEngine;

/// <summary>Bin at the end of the belt: the falling toys are tossed into it; one that still misses it (left lying on the
/// end of the belt, on the bin's edge or on the floor) vanishes in a little puff once it has settled.</summary>
public partial class ElfGame
{
    Bounds? _binBounds;
    bool _binSearched;

    /// <summary>The bin's floor (collider "Bottom" near the end of the belt): its bounds, null when there is none.</summary>
    Bounds? Bin()
    {
        if (_binSearched) return _binBounds;
        _binSearched = true;
        Vector3 end = ElfPath.At(_endX).position;
        float best = 6f;
        Collider[] colliders = _bin != null ? _bin.GetComponentsInChildren<Collider>() : FindObjectsByType<Collider>(FindObjectsSortMode.None);
        foreach (Collider c in colliders)
        {
            if (c.name != "Bottom" || c.attachedRigidbody != null) continue;
            float d = Vector3.Distance(c.bounds.center, end);
            if (d < best) { best = d; _binBounds = c.bounds; }
        }
        return _binBounds;
    }

    Vector3? BinFloor()
    {
        Bounds? bin = Bin();
        if (!bin.HasValue) return null;
        return new Vector3(bin.Value.center.x, bin.Value.max.y, bin.Value.center.z);
    }

    IEnumerator BinCheck(ElfToy toy)
    {
        yield return new WaitForSeconds(1.6f);
        Bounds? bin = Bin();
        if (!bin.HasValue || toy == null || toy.Root == null) yield break;
        Vector3 p = ElfArt.GetBounds(toy.Root.gameObject).center;
        Bounds inside = bin.Value;
        inside.Expand(new Vector3(-0.1f, 0f, -0.1f));
        if (p.x > inside.min.x && p.x < inside.max.x && p.z > inside.min.z && p.z < inside.max.z && p.y < inside.max.y + 0.9f) yield break; // in the bin
        yield return VanishBinned(toy); // missed it
    }

    /// <summary>A toy of the bin goes in a little puff (missed the bin, or a see-through toy of the countdown at "Go!").</summary>
    IEnumerator VanishBinned(ElfToy toy)
    {
        if (toy == null || toy.Root == null) yield break;
        Transform r = toy.Root;
        ElfArt.Sparkle(ElfArt.GetBounds(r.gameObject).center, new Color(1f, 0.9f, 0.6f));
        Vector3 scale = r.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
        {
            if (r == null) yield break;
            r.localScale = scale * (1f - t);
            yield return null;
        }
        _binned.Remove(toy);
        toy.Destroy();
    }
}

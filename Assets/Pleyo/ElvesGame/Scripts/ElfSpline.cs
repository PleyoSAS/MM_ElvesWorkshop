using System.Collections.Generic;
using UnityEngine;

/// <summary>Editable path: its children are the points (move them in the Scene view, add / remove / reorder children to
/// change the path). A smooth curve passes through every point (Catmull-Rom). Drawn in the editor: line, numbered
/// spheres. Used by ElfSplineWalker (Dark Santa).</summary>
public class ElfSpline : MonoBehaviour
{
    public Color GizmoColor = new Color(0.6f, 0.2f, 1f);
    [Tooltip("Back to the first point after the last one.")]
    public bool Closed;

    readonly List<Vector3> _points = new List<Vector3>();

    public int PointCount => transform.childCount;

    void Collect()
    {
        _points.Clear();
        foreach (Transform child in transform) _points.Add(child.position);
    }

    /// <summary>Point on the curve, t from 0 (first point) to 1 (last point, or back to the first if closed).</summary>
    public Vector3 Evaluate(float t)
    {
        Collect();
        int n = _points.Count;
        if (n == 0) return transform.position;
        if (n == 1) return _points[0];
        int segments = Closed ? n : n - 1;
        float f = Mathf.Clamp01(t) * segments;
        int i = Mathf.Min(Mathf.FloorToInt(f), segments - 1);
        float u = f - i;
        Vector3 p0 = Point(i - 1), p1 = Point(i), p2 = Point(i + 1), p3 = Point(i + 2);
        return 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u);
    }

    Vector3 Point(int i)
    {
        int n = _points.Count;
        if (Closed) return _points[((i % n) + n) % n];
        return _points[Mathf.Clamp(i, 0, n - 1)];
    }

    /// <summary>Approximate length (m).</summary>
    public float Length(int samples = 100)
    {
        float length = 0f;
        Vector3 previous = Evaluate(0f);
        for (int i = 1; i <= samples; i++)
        {
            Vector3 p = Evaluate(i / (float)samples);
            length += Vector3.Distance(previous, p);
            previous = p;
        }
        return length;
    }

    void OnDrawGizmos()
    {
        Collect();
        if (_points.Count == 0) return;
        Gizmos.color = GizmoColor;
        Vector3 previous = Evaluate(0f);
        for (int i = 1; i <= 80; i++)
        {
            Vector3 p = Evaluate(i / 80f);
            Gizmos.DrawLine(previous, p);
            previous = p;
        }
        for (int i = 0; i < _points.Count; i++)
        {
            Gizmos.DrawSphere(_points[i], 0.25f);
#if UNITY_EDITOR
            UnityEditor.Handles.Label(_points[i] + Vector3.up * 0.5f, (i + 1).ToString());
#endif
        }
    }
}

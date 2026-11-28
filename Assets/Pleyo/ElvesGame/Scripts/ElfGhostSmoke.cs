using UnityEngine;

/// <summary>Shadowy smoke around the dark ghost (Dark_Ghost): dark puffs drifting up and away from its body, left
/// behind as it walks (world space). Built at start, sized from the body's bounds.</summary>
public class ElfGhostSmoke : MonoBehaviour
{
    public Color Color = new Color(0.3f, 0.06f, 0.5f, 0.55f); // purple: seen in the grey scene
    [Tooltip("Puffs per second.")]
    public float Rate = 40f;
    public float Size = 1f;

    void Start()
    {
        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        GameObject go = new GameObject("GhostSmoke");
        go.transform.SetParent(transform, false);
        go.transform.position = b.center;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        float h = Mathf.Max(0.5f, b.size.y);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape; // sizes in metres, not scaled by the (giant) ghost
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f * h / 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f * h * Size, 0.36f * h * Size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = Color;
        main.gravityModifier = -0.04f;
        main.maxParticles = 400;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = Rate;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(b.size.x * 0.6f, b.size.y * 0.85f, b.size.z * 0.6f) / Mathf.Max(0.001f, go.transform.lossyScale.x); // the shape follows the ghost's scale
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) }
        };
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
        ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = ElfArt.SmokeMaterial();
        renderer.sortingFudge = -10f;
        ps.Play();
    }
}

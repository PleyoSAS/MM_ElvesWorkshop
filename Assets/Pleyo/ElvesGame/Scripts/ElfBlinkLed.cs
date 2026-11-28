using UnityEngine;

/// <summary>Blinking LED (hazard box placeholder): the LED renderer's emission and its light go on and off.</summary>
public class ElfBlinkLed : MonoBehaviour
{
    public Renderer Led;
    public Light Light;
    [ColorUsage(false, true)] public Color Color = new Color(4f, 0.1f, 0.05f);
    [Tooltip("Blinks per second.")]
    public float Rate = 2f;
    [Range(0f, 1f)] public float OnShare = 0.5f;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock _block;
    float _lightIntensity;

    void Awake()
    {
        _block = new MaterialPropertyBlock();
        if (Light != null) _lightIntensity = Light.intensity;
    }

    /// <summary>Light intensity when on (for a light set up after Awake).</summary>
    public void SetIntensity(float intensity) { _lightIntensity = intensity; }

    void Update()
    {
        bool on = Mathf.Repeat(Time.time * Rate, 1f) < OnShare;
        if (Led != null)
        {
            Led.GetPropertyBlock(_block);
            _block.SetColor(EmissionId, on ? Color : Color.black);
            Led.SetPropertyBlock(_block);
        }
        if (Light != null) Light.intensity = on ? _lightIntensity : 0f;
    }
}

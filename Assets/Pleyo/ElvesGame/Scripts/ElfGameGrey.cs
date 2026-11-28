using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Test (Dark Santa's visit): the scene turns grey (global Volume, saturation -100) except Dark Santa's boxes, their
/// LED and the players' colors (elves, button caps, player boards). Those are moved to the "DarkSantaColor" layer, which
/// renderer features (ElfGame > Desat Features, Render Objects at "After Rendering Post Processing") draw again after
/// the grey pass, in color.
/// </summary>
public partial class ElfGame
{
    const string COLOR_LAYER = "DarkSantaColor";
    float _desat;
    Volume _desatVolume;
    Volume _redVolume;
    float _desatRefresh;
    readonly Dictionary<GameObject, int> _colorKept = new Dictionary<GameObject, int>();
    readonly List<UniversalAdditionalCameraData> _desatCameras = new List<UniversalAdditionalCameraData>();

    /// <summary>0: normal, 1: grey scene.</summary>
    void SetDesaturation(float amount)
    {
        _desat = amount;
        int layer = LayerMask.NameToLayer(COLOR_LAYER);
        if (amount <= 0f)
        {
            if (_redVolume != null) { Destroy(_redVolume.profile); _redVolume = null; }
            if (_desatVolume != null) { Destroy(_desatVolume.profile); Destroy(_desatVolume.gameObject); _desatVolume = null; }
            foreach (KeyValuePair<GameObject, int> kept in _colorKept) if (kept.Key != null) kept.Key.layer = kept.Value;
            _colorKept.Clear();
            foreach (UniversalAdditionalCameraData data in _desatCameras) if (data != null) data.renderPostProcessing = false;
            _desatCameras.Clear();
            foreach (ScriptableRendererFeature f in _desatFeatures) if (f != null && f.isActive) f.SetActive(false);
            return;
        }
        if (_desatVolume == null)
        {
            GameObject go = new GameObject("DarkSantaGrey");
            go.transform.SetParent(_world, false);
            // Same layer as the scene's post-processing volume (the cameras' volume mask includes it).
            foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None)) { go.layer = v.gameObject.layer; break; }
            _desatVolume = go.AddComponent<Volume>();
            _desatVolume.isGlobal = true;
            _desatVolume.priority = 100f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(-100f);
            _desatVolume.profile = profile;
            // Red pulse volume (weight driven every frame).
            _redVolume = go.AddComponent<Volume>();
            _redVolume.isGlobal = true;
            _redVolume.priority = 101f;
            _redVolume.weight = 0f;
            VolumeProfile redProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorCurves curves = redProfile.Add<ColorCurves>(true);
            Vector2 bounds = new Vector2(0f, 1f);
            curves.green.Override(new TextureCurve(AnimationCurve.Linear(0f, 0f, 1f, 0.45f), 0f, false, in bounds));
            curves.blue.Override(new TextureCurve(AnimationCurve.Linear(0f, 0f, 1f, 0.42f), 0f, false, in bounds));
            _redVolume.profile = redProfile;
            foreach (ScriptableRendererFeature f in _desatFeatures) if (f != null) f.SetActive(true);
            foreach (Camera cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                if (data != null && !data.renderPostProcessing) { data.renderPostProcessing = true; _desatCameras.Add(data); }
            }
            _desatRefresh = 0f;
        }
        _desatVolume.weight = amount;
        // The red alarm lights are lost in the grey (saturation comes after the color filter in URP): the picture pulses
        // red instead with the alarm waves, through green / blue curves (applied after the saturation).
        if (_redVolume != null)
            _redVolume.weight = amount * Mathf.Clamp01(Mathf.Sin(Time.time * 6f) * 2f + 0.5f) * _darkSantaLightLevel * 0.8f;
        if (layer < 0) return;
        // Kept in color (new boxes appear meanwhile: refreshed a few times per second).
        _desatRefresh -= Time.deltaTime;
        if (_desatRefresh > 0f) return;
        _desatRefresh = 0.25f;
        foreach (ElfToy toy in ElfToy.ByRoot.Values) if (toy.IsHazard && toy.Root != null) KeepColor(toy.Root, layer);
        foreach (ElfToy toy in _heldHazards) if (toy.Root != null) KeepColor(toy.Root, layer);
        foreach (ElfToy toy in _toys) if (toy.IsHazard && toy.Root != null) KeepColor(toy.Root, layer);
        foreach (ElfStation station in _stations) if (station.Held != null && station.Held.IsHazard && station.Held.Root != null) KeepColor(station.Held.Root, layer);
        foreach (ElfStation station in _stations)
        {
            foreach (ElfAvatar avatar in station.Avatars) if (avatar.Root != null) KeepColor(avatar.Root, layer);
            if (station.Root != null)
                foreach (Transform t in station.Root.GetComponentsInChildren<Transform>())
                    if (t.name == "Cap") KeepColor(t, layer);
        }
        if (_boardsRoot != null) KeepColor(_boardsRoot, layer);
        foreach (GameObject tube in _tubes) if (tube != null) KeepColor(tube.transform, layer); // the vacuum tube and its lights
        if (_santaWalker != null) KeepColor(_santaWalker.transform, layer); // the villain and his purple smoke
        foreach (GameObject burst in ElfSplineWalker.Bursts) if (burst != null) KeepColor(burst.transform, layer);
    }

    void KeepColor(Transform root, int layer)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            GameObject go = t.gameObject;
            if (go.layer == layer) continue;
            _colorKept[go] = go.layer;
            go.layer = layer;
        }
    }
}

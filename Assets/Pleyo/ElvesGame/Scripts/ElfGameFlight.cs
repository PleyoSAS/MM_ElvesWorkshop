using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// End of the game, after the ceremony: the SantaFlight scene (ElfSantaFlight), loaded additively while "Time's up!"
/// shows, then plays under every screen camera, then the circle closes and the game closes. With several screens it is
/// a panorama: all cameras sit at the same pose and screen k gets the off-axis projection of slice k of N, so side by
/// side the screens show one continuous view (same horizon, sky, fog and lights; no vignette, which would darken the seams).
/// Skipped when the scene is missing (not in the build) or not loaded in time (the circle closes on the ceremony).
/// </summary>
public partial class ElfGame
{
    // Workshop fog, put back after the flight (the scene has its own, light and far).
    bool _keepFog;
    Color _keepFogColor;
    FogMode _keepFogMode;
    float _keepFogStart, _keepFogEnd;

    readonly System.Collections.Generic.List<Light> _flightLights = new System.Collections.Generic.List<Light>();
    readonly System.Collections.Generic.List<UnityEngine.Rendering.Volume> _flightVolumes = new System.Collections.Generic.List<UnityEngine.Rendering.Volume>();

    void LoadSantaFlight()
    {
        if (!_santaFlight || string.IsNullOrEmpty(_santaFlightScene) || !Application.CanStreamedLevelBeLoaded(_santaFlightScene)) return;
        AsyncOperation load = SceneManager.LoadSceneAsync(_santaFlightScene, LoadSceneMode.Additive);
        if (load == null) return;
        load.completed += _ =>
        {
            Scene scene = SceneManager.GetSceneByName(_santaFlightScene);
            if (!scene.IsValid()) return;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (_flight == null) _flight = root.GetComponentInChildren<ElfSantaFlight>(true);
            // The panorama (copies of the village) is built before the lights are put off below, so the copies' lights are too.
            if (_flight != null && _cameras.Count > 0)
            {
                Camera first = _cameras[0];
                _flight.Configure(_cameras.Count, first.pixelWidth / Mathf.Max(1f, first.pixelHeight));
            }
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                // Its lights and volumes stay off until the flight starts (else the workshop light changes during "Time's up!").
                foreach (Light l in root.GetComponentsInChildren<Light>()) if (l.enabled) { l.enabled = false; _flightLights.Add(l); }
                foreach (UnityEngine.Rendering.Volume v in root.GetComponentsInChildren<UnityEngine.Rendering.Volume>()) if (v.enabled) { v.enabled = false; _flightVolumes.Add(v); }
            }
        };
    }

    /// <summary>Flight phase (ft: seconds since it started); returns the white over the screens. Ends _flightOver.</summary>
    float UpdateSantaFlight(float ft)
    {
        if (_flight == null || _flight.ViewCamera == null) { _flightOver = true; return 1f; } // not loaded: ceremony
        if (!_flightStarted)
        {
            _flightStarted = true;
            _flightFlags.Clear();
            _flightFov.Clear();
            foreach (Camera cam in _cameras)
            {
                _flightFlags.Add(cam.clearFlags);
                _flightFov.Add(cam.fieldOfView);
                if (_flight.Sky == null) continue;
                cam.clearFlags = CameraClearFlags.Skybox;
                Skybox sky = cam.GetComponent<Skybox>();
                if (sky == null) sky = cam.gameObject.AddComponent<Skybox>();
                sky.material = _flight.Sky;
                sky.enabled = true;
            }
            _keepFog = RenderSettings.fog;
            _keepFogColor = RenderSettings.fogColor;
            _keepFogMode = RenderSettings.fogMode;
            _keepFogStart = RenderSettings.fogStartDistance;
            _keepFogEnd = RenderSettings.fogEndDistance;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = _flight.FogColor;
            RenderSettings.fogStartDistance = _flight.FogStart;
            RenderSettings.fogEndDistance = _flight.FogEnd;
            foreach (Light l in _flightLights) if (l != null) l.enabled = true;
            foreach (UnityEngine.Rendering.Volume v in _flightVolumes) if (v != null) v.enabled = true;
            if (_flight.Screens > 1) SetVignettes(false);
            Debug.Log($"ElfFlight: start screens={_flight.Screens} duration={_flight.Duration:0.0}s t={Time.realtimeSinceStartup - _testStart:0.0}");
            _flight.Play();
            PlaySfx(_sounds.SantaLaugh != null && _sounds.SantaLaugh.Clip != null ? _sounds.SantaLaugh : null);
        }
        Camera view = _flight.ViewCamera;
        for (int i = 0; i < _cameras.Count; i++)
        {
            Camera cam = _cameras[i];
            cam.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
            cam.fieldOfView = view.fieldOfView;
            if (_cameras.Count > 1)
            {
                // Screen i of N shows slice i of the wide view: the projection is shifted sideways by whole screen widths
                // (m02 = 2 per screen, centred), the camera does not move, so every depth lines up across the seams.
                Matrix4x4 projection = Matrix4x4.Perspective(cam.fieldOfView, cam.pixelWidth / Mathf.Max(1f, cam.pixelHeight), cam.nearClipPlane, cam.farClipPlane);
                projection[0, 2] = 2f * (i - (_cameras.Count - 1) * 0.5f);
                cam.projectionMatrix = projection;
            }
        }
        float white = 1f - ft / 0.35f; // (its own white at the end: replaced by the closing circle)
        if (_flight.Done) EndSantaFlight(ft);
        return white;
    }

    void EndSantaFlight(float ft)
    {
        _flightOver = true;
        _flightSeconds = ft;
        RenderSettings.fog = _keepFog;
        RenderSettings.fogColor = _keepFogColor;
        RenderSettings.fogMode = _keepFogMode;
        RenderSettings.fogStartDistance = _keepFogStart;
        RenderSettings.fogEndDistance = _keepFogEnd;
        for (int i = 0; i < _cameras.Count; i++)
        {
            Camera cam = _cameras[i];
            if (i < _flightFlags.Count) { cam.clearFlags = _flightFlags[i]; cam.fieldOfView = _flightFov[i]; }
            cam.ResetProjectionMatrix();
            Skybox sky = cam.GetComponent<Skybox>();
            if (sky != null) sky.enabled = false;
        }
        SetVignettes(true);
        Scene scene = SceneManager.GetSceneByName(_santaFlightScene);
        if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        _flight = null;
    }

    readonly System.Collections.Generic.List<KeyValuePair<UnityEngine.Rendering.Universal.Vignette, float>> _keepVignettes = new System.Collections.Generic.List<KeyValuePair<UnityEngine.Rendering.Universal.Vignette, float>>();

    /// <summary>Panorama: vignette off during the flight (it would darken the edge of every screen, seams included),
    /// on = put back.</summary>
    void SetVignettes(bool on)
    {
        if (on)
        {
            foreach (var v in _keepVignettes) if (v.Key != null) v.Key.intensity.value = v.Value;
            _keepVignettes.Clear();
            return;
        }
        foreach (UnityEngine.Rendering.Volume volume in FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (volume.profile != null && volume.profile.TryGet(out UnityEngine.Rendering.Universal.Vignette vignette))
            {
                _keepVignettes.Add(new System.Collections.Generic.KeyValuePair<UnityEngine.Rendering.Universal.Vignette, float>(vignette, vignette.intensity.value));
                vignette.intensity.value = 0f;
            }
    }
}

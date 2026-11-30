using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// End of the game, after the ceremony: the SantaFlight scene (ElfSantaFlight), loaded additively while "Time's up!"
/// shows, plays under every screen camera (same view on all screens), then fades to white and the game closes.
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
            {
                if (_flight == null) _flight = root.GetComponentInChildren<ElfSantaFlight>(true);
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
            _flight.Play();
            PlaySfx(_sounds.SantaLaugh != null && _sounds.SantaLaugh.Clip != null ? _sounds.SantaLaugh : null);
        }
        Camera view = _flight.ViewCamera;
        foreach (Camera cam in _cameras)
        {
            cam.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
            cam.fieldOfView = view.fieldOfView;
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
            Skybox sky = cam.GetComponent<Skybox>();
            if (sky != null) sky.enabled = false;
        }
        Scene scene = SceneManager.GetSceneByName(_santaFlightScene);
        if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        _flight = null;
    }
}

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Check of the end-screen crown (ElfAvatar.AttachCrownToHead): every elf look (letters A..L: face, hair, hat) in an
/// empty scene in Play mode (real Animator and skinning), celebrating with the crown on, rendered close up from the front
/// and from the side at two moments of the dance (PNG). Menu "Elves Workshop/Crown Shots" or batch (no -quit):
/// -executeMethod ElfCrownShots.Run -crownShotsOut &lt;folder&gt; (the editor exits when done).
/// </summary>
[InitializeOnLoad]
public static class ElfCrownShots
{
    const string FLAG = "ElfCrownShots.Run", OUT = "ElfCrownShots.Out";
    static readonly float[] SHOT_TIMES = { 1.2f, 2.4f };

    static ElfCrownShots()
    {
        if (SessionState.GetBool(FLAG, false)) EditorApplication.update += Step;
    }

    [MenuItem("Elves Workshop/Crown Shots")]
    public static void Run()
    {
        string outDir = "Temp/CrownShots";
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-crownShotsOut") outDir = args[i + 1];
        Directory.CreateDirectory(outDir);
        SessionState.SetString(OUT, Path.GetFullPath(outDir));
        SessionState.SetBool(FLAG, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.update -= Step;
        EditorApplication.update += Step;
        EditorApplication.EnterPlaymode();
    }

    static List<ElfAvatar> _elves;
    static Camera _cam;
    static RenderTexture _rt;
    static float _start = -1f;
    static int _shot;

    static void Step()
    {
        if (!EditorApplication.isPlaying) return;
        if (_elves == null) Setup();
        float t = Time.time - _start;
        foreach (ElfAvatar elf in _elves) elf.Tick(Time.deltaTime, Time.time);
        if (_shot < SHOT_TIMES.Length && t >= SHOT_TIMES[_shot])
        {
            Shoot(_shot + 1);
            _shot++;
        }
        if (_shot >= SHOT_TIMES.Length)
        {
            Debug.Log($"ElfCrownShots: done -> {SessionState.GetString(OUT, "")}");
            SessionState.SetBool(FLAG, false);
            EditorApplication.update -= Step;
            if (Application.isBatchMode) EditorApplication.Exit(0);
            else EditorApplication.ExitPlaymode();
        }
    }

    static void Setup()
    {
        ElfAssets assets = AssetDatabase.LoadAssetAtPath<ElfAssets>("Assets/Pleyo/ElvesGame/ElfAssets.asset");
        ElfArt.Assets = assets;
        GameObject rig = new GameObject("CrownShotRig");
        Light sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(rig.transform);
        sun.type = LightType.Directional;
        sun.intensity = 1.6f;
        sun.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
        RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
        _cam = new GameObject("ShotCamera").AddComponent<Camera>();
        _cam.transform.SetParent(rig.transform);
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = new Color(0.25f, 0.1f, 0.1f);
        _cam.fieldOfView = 30f;
        _rt = new RenderTexture(720, 720, 24);
        _cam.targetTexture = _rt;
        _elves = new List<ElfAvatar>();
        string letters = "ABCDEFGHIJKL";
        for (int i = 0; i < letters.Length; i++)
        {
            ElfAvatar elf = new ElfAvatar();
            elf.Build(rig.transform, new Vector3(i * 20f, 0f, 0f), Color.HSVToRGB(i / 12f, 0.8f, 0.9f), letters[i].ToString(), false, null);
            elf.ShowNow();
            elf.SetCrownNow(true);
            elf.Celebrate(); // end screen: crown on the head bone
            _elves.Add(elf);
        }
        _start = Time.time;
    }

    static void Shoot(int pose)
    {
        string outDir = SessionState.GetString(OUT, "Temp/CrownShots");
        string letters = "ABCDEFGHIJKL";
        for (int i = 0; i < _elves.Count; i++)
        {
            Animator anim = _elves[i].Root.GetComponentInChildren<Animator>();
            Transform head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : _elves[i].Root;
            Vector3 focus = head.position + Vector3.up * 0.7f;
            foreach (var view in new[] { ("front", new Vector3(0f, 0.6f, -6f)), ("profile", new Vector3(6f, 0.6f, 0f)) })
            {
                _cam.transform.position = focus + view.Item2;
                _cam.transform.LookAt(focus);
                _cam.Render();
                RenderTexture.active = _rt;
                Texture2D tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(outDir, $"crown_{letters[i]}_{view.Item1}_pose{pose}.png"), tex.EncodeToPNG());
                Object.Destroy(tex);
            }
        }
    }
}

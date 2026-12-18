using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the XMage decision aura AssetBundle for tts-playground (play-area/engine/focus-aura.lua): the glow TTS lays
/// round whatever the game is waiting on (the card a player decides about, the Pass Priority button, the prompt
/// plate), in the color of the player it waits on, so it can be found at once on a cluttered table.
///
/// One prefab, one looping effect per TTS player color (effect 0, "Off", shows nothing; Lua plays the seat's). Each
/// color is a child: a flat quad with the Decision Aura shader (a bright band hugging the ringed rectangle, a soft
/// shimmering halo that breathes and fades out before the quad's edge, a highlight running round the rim; nothing
/// over the rectangle itself), sparks rising from the rectangle's edge, and a soft point light in the color,
/// pulsing, that lights the table round it. At scale 1 it rings a card; Lua scales it to ring anything else, and
/// the shader keeps the glow's width. A tiny collider sunk below is all it has to touch: clicks reach the card.
///
/// Menu: Assets > Build XMage Decision Aura. Output: AssetBundles/xmage-decision-aura-N.unity3d (N = Version: a new
/// file name each build, as TTS caches a bundle by its URL).
/// Batch mode (with the project closed in the editor):
///   Unity.exe -batchmode -quit -projectPath &lt;this project&gt; -executeMethod XMageDecisionAura.Build
/// </summary>
public static class XMageDecisionAura
{
    private const int Version = 4;
    private const string BundleName = "xmage-decision-aura";
    private const string Folder = "Assets/XMage/";
    private const string MaterialFolder = Folder + "Aura Materials/";
    private const string PrefabPath = Folder + "XMage Decision Aura.prefab";
    private const string ClipPath = Folder + "Aura Light.anim";
    private const string BoxPath = Folder + "Aura Box.asset";
    private const string OutputPath = "AssetBundles";

    /// <summary>A TTS card's half size at scale 1 (world units), and how far the glow reaches past it.</summary>
    private static readonly Vector2 CardHalf = new Vector2(1.08f, 1.52f);
    private const float Margin = 0.68f;

    /// <summary>
    /// TTS's player colors (Color.fromString), as light: the dark ones lifted, since an additive glow of black is
    /// nothing. Their order is the looping effects' order after "Off".
    /// </summary>
    private static readonly KeyValuePair<string, Color>[] Seats =
    {
        new KeyValuePair<string, Color>("White", new Color(1f, 1f, 1f)),
        new KeyValuePair<string, Color>("Brown", new Color(0.75f, 0.45f, 0.22f)),
        new KeyValuePair<string, Color>("Red", new Color(0.95f, 0.16f, 0.14f)),
        new KeyValuePair<string, Color>("Orange", new Color(0.98f, 0.45f, 0.12f)),
        new KeyValuePair<string, Color>("Yellow", new Color(0.95f, 0.92f, 0.2f)),
        new KeyValuePair<string, Color>("Green", new Color(0.22f, 0.8f, 0.2f)),
        new KeyValuePair<string, Color>("Teal", new Color(0.15f, 0.8f, 0.7f)),
        new KeyValuePair<string, Color>("Blue", new Color(0.15f, 0.55f, 1f)),
        new KeyValuePair<string, Color>("Purple", new Color(0.68f, 0.22f, 1f)),
        new KeyValuePair<string, Color>("Pink", new Color(1f, 0.48f, 0.85f)),
        new KeyValuePair<string, Color>("Grey", new Color(0.72f, 0.72f, 0.75f)),
        new KeyValuePair<string, Color>("Black", new Color(0.5f, 0.5f, 0.56f)),
    };

    [MenuItem("Assets/Build XMage Decision Aura")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder.TrimEnd('/')))
        {
            AssetDatabase.CreateFolder(Folder.TrimEnd('/'), "Aura Materials");
        }
        AnimationClip pulse = SavePulse();

        GameObject root = new GameObject("XMage Decision Aura");
        try
        {
            TTSAssetBundleEffects effects = root.AddComponent<TTSAssetBundleEffects>();
            effects.LoopingEffects = new List<TTSAssetBundleEffects.TTSLoopingEffect>
            {
                new TTSAssetBundleEffects.TTSLoopingEffect { Name = "Off", GameObjects = new List<TTSAssetBundleEffects.TTSGameObject>() },
            };
            effects.TriggerEffects = new List<TTSAssetBundleEffects.TTSTriggerEffect>();
            foreach (KeyValuePair<string, Color> seat in Seats)
            {
                GameObject glow = AddColor(root, seat.Key, seat.Value, pulse);
                effects.LoopingEffects.Add(new TTSAssetBundleEffects.TTSLoopingEffect
                {
                    Name = seat.Key,
                    GameObjects = new List<TTSAssetBundleEffects.TTSGameObject> { new TTSAssetBundleEffects.TTSGameObject { gameObject = glow } },
                });
            }

            // The root's own box: TTS gives a bundle whose root has no mesh a box of its own, drawn. This one is the
            // glow's size (a thin slab over everything it covers) and draws nothing (XMage/Invisible): it is there for
            // TTS, and for the object's bounds while debugging (a highlight, getBounds).
            Vector2 half = CardHalf + new Vector2(Margin, Margin);
            root.AddComponent<MeshFilter>().sharedMesh = SaveBox(new Vector3(half.x * 2, 0.04f, half.y * 2));
            MeshRenderer box = root.AddComponent<MeshRenderer>();
            box.sharedMaterial = SaveMaterial("XMage/Invisible", "Box", Color.clear);
            box.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            box.receiveShadows = false;

            // TTS wants a collider; a tiny one below the card catches no click meant for the card.
            BoxCollider collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, -0.3f, 0f);
            collider.size = new Vector3(0.02f, 0.02f, 0.02f);

            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        if (!Directory.Exists(OutputPath))
        {
            Directory.CreateDirectory(OutputPath);
        }
        string name = BundleName + "-" + Version;
        AssetBundleBuild build = new AssetBundleBuild { assetBundleName = name, assetNames = new[] { PrefabPath } };
        BuildPipeline.BuildAssetBundles(OutputPath, new[] { build }, BuildAssetBundleOptions.None,
            EditorUserBuildSettings.selectedStandaloneTarget);

        // TTS wants the bundle alone, named .unity3d (as the kit's own Build AssetBundles leaves it).
        string built = Path.Combine(OutputPath, name);
        string bundle = built + ".unity3d";
        if (File.Exists(bundle))
        {
            File.Delete(bundle);
        }
        File.Move(built, bundle);
        foreach (string leftover in new[] { built + ".manifest", Path.Combine(OutputPath, "AssetBundles"), Path.Combine(OutputPath, "AssetBundles.manifest") })
        {
            if (File.Exists(leftover))
            {
                File.Delete(leftover);
            }
        }
        Debug.Log("XMage decision aura built into " + Path.GetFullPath(bundle));
    }

    /// <summary>One seat color's glow: inactive until its looping effect plays.</summary>
    private static GameObject AddColor(GameObject root, string seat, Color color, AnimationClip pulse)
    {
        GameObject glow = new GameObject(seat);
        glow.transform.SetParent(root.transform, false);

        // The halo: a flat quad lying face up, the card plus the glow's width each side.
        Vector2 half = CardHalf + new Vector2(Margin, Margin);
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.name = "Halo";
        quad.transform.SetParent(glow.transform, false);
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        quad.transform.localScale = new Vector3(half.x * 2, half.y * 2, 1f);
        MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
        Material halo = SaveMaterial("XMage/Decision Aura", "Halo " + seat, color);
        halo.SetFloat("_Margin", Margin);
        renderer.sharedMaterial = halo;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        AddSparks(glow, SaveMaterial("XMage/Aura Spark", "Spark " + seat, color));

        // The shine: a soft light in the color just above, pulsing, lighting the table and cards round it.
        GameObject lamp = new GameObject("Light");
        lamp.transform.SetParent(glow.transform, false);
        lamp.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        Light light = lamp.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = 4.5f;
        light.intensity = 1.2f;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;
        Animation animation = lamp.AddComponent<Animation>();
        animation.AddClip(pulse, pulse.name);
        animation.clip = pulse;
        animation.playAutomatically = true;
        animation.wrapMode = WrapMode.Loop;

        glow.SetActive(false);
        return glow;
    }

    /// <summary>A box mesh `size` across, centred, saved as an asset so the bundle carries it.</summary>
    private static Mesh SaveBox(Vector3 size)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh source = cube.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(cube);
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BoxPath);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, BoxPath);
        }
        mesh.Clear();
        Vector3[] vertices = source.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = Vector3.Scale(vertices[i], size);
        }
        mesh.vertices = vertices;
        mesh.normals = source.normals;
        mesh.uv = source.uv;
        mesh.triangles = source.triangles;
        mesh.RecalculateBounds();
        mesh.name = "Aura Box";
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>The light's slow pulse, in step with the halo's breathing (a legacy clip on the light's own object).</summary>
    private static AnimationClip SavePulse()
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, ClipPath);
        }
        clip.ClearCurves();
        clip.legacy = true;
        clip.name = "Aura Light";
        clip.wrapMode = WrapMode.Loop;
        float period = 2f * Mathf.PI / 3f; // the shader's _Pulse of 3
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 0.8f), new Keyframe(period / 4f, 1.5f), new Keyframe(period * 3f / 4f, 0.5f), new Keyframe(period, 0.8f));
        clip.SetCurve("", typeof(Light), "m_Intensity", curve);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static Material SaveMaterial(string shaderName, string name, Color color)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            throw new FileNotFoundException("XMage decision aura: no shader " + shaderName);
        }
        string path = MaterialFolder + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_Color", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>Sparks rising from the ringed rectangle's edge, fading as they go: a looping particle system.</summary>
    private static void AddSparks(GameObject parent, Material material)
    {
        GameObject sparks = new GameObject("Sparks");
        sparks.transform.SetParent(parent.transform, false);
        ParticleSystem system = sparks.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 1f, 1f, 0.7f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 160;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 30f;

        // From the rectangle's edge: the edges of a flat box its size (stretched with the object, the sparks not).
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.BoxEdge;
        shape.scale = new Vector3(CardHalf.x * 2 + 0.06f, 0.001f, CardHalf.y * 2 + 0.06f);

        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

        ParticleSystem.ColorOverLifetimeModule fadeOut = system.colorOverLifetime;
        fadeOut.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        fadeOut.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystemRenderer renderer = sparks.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}

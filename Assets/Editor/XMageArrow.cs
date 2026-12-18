using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the XMage arrow AssetBundle for tts-playground (play-area/engine/arrow-objects.lua): one arrow between two
/// things on the table, drawn whole by the Arrow shader from the object's transform. The object lies at the arrow's
/// start with its z axis toward the end; its scale is (line width, arc height, length), so Lua moves, bends and
/// stretches an arrow with one transform, which TTS shares with every player.
///
/// One looping effect per look (effect 0, "Off", shows nothing): solid, dashed or dotted (dashes and dots tight,
/// normal or sparse), with a filled, outline or two-line head, named "solid-filled", "dashed-tight-lines", ... in
/// that order (arrow-objects.lua M.variants builds the same list). The object's tint is its color and opacity.
/// The root carries an invisible box the arrow's size (TTS draws a box of its own on a bundle whose root has no
/// mesh; its bounds help debugging) and a tiny collider below its start, so no click is caught.
///
/// Menu: Assets > Build XMage Arrow. Output: AssetBundles/xmage-arrow-N.unity3d (N = Version).
/// Batch mode (with the project closed in the editor):
///   Unity.exe -batchmode -quit -projectPath &lt;this project&gt; -executeMethod XMageArrow.Build
/// </summary>
public static class XMageArrow
{
    private const int Version = 1;
    private const string BundleName = "xmage-arrow";
    private const string Folder = "Assets/XMage/";
    private const string MaterialFolder = Folder + "Arrow Materials/";
    private const string PrefabPath = Folder + "XMage Arrow.prefab";
    private const string RibbonPath = Folder + "Arrow Ribbon.asset";
    private const string BoxPath = Folder + "Arrow Box.asset";
    private const string OutputPath = "AssetBundles";
    private const int Segments = 64;

    private static readonly string[] Heads = { "filled", "empty", "lines" };
    private static readonly KeyValuePair<string, float>[] Spacings =
    {
        new KeyValuePair<string, float>("tight", 0.65f),
        new KeyValuePair<string, float>("normal", 1f),
        new KeyValuePair<string, float>("sparse", 1.6f),
    };

    [MenuItem("Assets/Build XMage Arrow")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder.TrimEnd('/')))
        {
            AssetDatabase.CreateFolder(Folder.TrimEnd('/'), "Arrow Materials");
        }
        Mesh ribbon = SaveRibbon();
        Mesh box = SaveBox();

        GameObject root = new GameObject("XMage Arrow");
        try
        {
            root.AddComponent<MeshFilter>().sharedMesh = box;
            MeshRenderer boxRenderer = root.AddComponent<MeshRenderer>();
            boxRenderer.sharedMaterial = SaveMaterial("Box", "XMage/Invisible", 0, 0, 0);
            boxRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            TTSAssetBundleEffects effects = root.AddComponent<TTSAssetBundleEffects>();
            effects.TriggerEffects = new List<TTSAssetBundleEffects.TTSTriggerEffect>();
            effects.LoopingEffects = new List<TTSAssetBundleEffects.TTSLoopingEffect>
            {
                new TTSAssetBundleEffects.TTSLoopingEffect { Name = "Off", GameObjects = new List<TTSAssetBundleEffects.TTSGameObject>() },
            };
            for (int head = 0; head < Heads.Length; head++)
            {
                AddVariant(root, effects, ribbon, "solid-" + Heads[head], 0, 5, head);
            }
            for (int style = 1; style <= 2; style++)
            {
                string styleName = style == 1 ? "dashed" : "dotted";
                float period = style == 1 ? 5f : 3.2f;
                foreach (KeyValuePair<string, float> spacing in Spacings)
                {
                    for (int head = 0; head < Heads.Length; head++)
                    {
                        AddVariant(root, effects, ribbon, styleName + "-" + spacing.Key + "-" + Heads[head], style,
                            period * spacing.Value, head);
                    }
                }
            }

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
        Debug.Log("XMage arrow built into " + Path.GetFullPath(bundle));
    }

    private static void AddVariant(GameObject root, TTSAssetBundleEffects effects, Mesh ribbon, string name, int style,
        float period, int head)
    {
        GameObject variant = new GameObject(name);
        variant.transform.SetParent(root.transform, false);
        variant.AddComponent<MeshFilter>().sharedMesh = ribbon;
        MeshRenderer renderer = variant.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = SaveMaterial(name, "XMage/Arrow", style, period, head);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        variant.SetActive(false);
        effects.LoopingEffects.Add(new TTSAssetBundleEffects.TTSLoopingEffect
        {
            Name = name,
            GameObjects = new List<TTSAssetBundleEffects.TTSGameObject> { new TTSAssetBundleEffects.TTSGameObject { gameObject = variant } },
        });
    }

    private static Material SaveMaterial(string name, string shaderName, int style, float period, int head)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            throw new FileNotFoundException("XMage arrow: no shader " + shaderName);
        }
        string path = MaterialFolder + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        if (material.HasProperty("_Style"))
        {
            material.SetFloat("_Style", style);
            material.SetFloat("_Period", period);
            material.SetFloat("_Head", head);
            material.SetColor("_Color", new Color(1f, 1f, 1f, 0.85f));
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// The ribbon: t = 0..1 along the arrow (uv.x), its two edges (uv.y 0 and 1); the vertex shader places it. Its
    /// vertices follow the arc so its bounds hold the arrow, widened since the shader turns it to the camera.
    /// </summary>
    private static Mesh SaveRibbon()
    {
        Mesh mesh = LoadMesh(RibbonPath);
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int i = 0; i <= Segments; i++)
        {
            float t = (float)i / Segments;
            for (int side = 0; side <= 1; side++)
            {
                vertices.Add(new Vector3(side - 0.5f, 4 * t * (1 - t), t));
                uvs.Add(new Vector2(t, side));
            }
            if (i < Segments)
            {
                int a = i * 2;
                triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
        }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        // Generous bounds: the ribbon is turned toward the camera and widened for the head in the shader.
        mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0.5f), new Vector3(40f, 2f, 1.5f));
        mesh.name = "Arrow Ribbon";
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>The root's invisible box: the arrow's extent (x -0.5..0.5, y 0..1, z 0..1 before scaling).</summary>
    private static Mesh SaveBox()
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh source = cube.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(cube);
        Mesh mesh = LoadMesh(BoxPath);
        Vector3[] vertices = source.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = vertices[i] + new Vector3(0f, 0.5f, 0.5f);
        }
        mesh.vertices = vertices;
        mesh.normals = source.normals;
        mesh.uv = source.uv;
        mesh.triangles = source.triangles;
        mesh.RecalculateBounds();
        mesh.name = "Arrow Box";
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Mesh LoadMesh(string path)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        return mesh;
    }
}

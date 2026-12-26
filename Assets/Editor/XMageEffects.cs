using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Curve = UnityEngine.ParticleSystem.MinMaxCurve;
using Object = UnityEngine.Object;

/// <summary>
/// Builds the effects of the table for tts-playground (play-area/engine/effects.lua): what a spell or a creature does, shown for
/// a moment where it happens. One prefab, of which TTS keeps a few to put where one is due. Trigger effects play once
/// (countered, fizzled, impact, shockwave, portal, vanish, appear, corrupt, life); looping ones are what flies from a spell to
/// what it hits, one for each color of magic ("bolt:R"), moved by the script and leaving a trail; looping effect 0 is "Off".
/// All of it is particles with small shaders of their own; nothing is lit, collides or catches a click.
///
/// Menu: Assets > Build XMage Effects. Output: AssetBundles/xmage-effects-N.unity3d (N = Version, as TTS keeps a bundle by name).
/// Batch mode: Unity.exe -batchmode -quit -projectPath &lt;this project&gt; -executeMethod XMageEffects.Build
/// </summary>
public static class XMageEffects
{
    private const int Version = 3;
    private const string Folder = "Assets/XMage/";
    private const string Materials = Folder + "Effect Materials/";
    private const string PrefabPath = Folder + "XMage Effects.prefab";

    /// <summary>A card's size on the table.</summary>
    private static readonly Vector3 Card = new Vector3(2.2f, 0.02f, 3.05f);

    private static readonly KeyValuePair<string, Color>[] Bolts =
    {
        new KeyValuePair<string, Color>("bolt:W", new Color(1f, 0.93f, 0.7f)),
        new KeyValuePair<string, Color>("bolt:U", new Color(0.25f, 0.6f, 1f)),
        new KeyValuePair<string, Color>("bolt:B", new Color(0.55f, 0.25f, 0.75f)),
        new KeyValuePair<string, Color>("bolt:R", new Color(1f, 0.36f, 0.14f)),
        new KeyValuePair<string, Color>("bolt:G", new Color(0.35f, 0.9f, 0.35f)),
        new KeyValuePair<string, Color>("bolt:C", new Color(0.8f, 0.82f, 0.88f)),
        new KeyValuePair<string, Color>("bolt:life", new Color(0.55f, 1f, 0.6f)),
    };

    private static Material spark, smoke, ring, thinRing, portal;

    [MenuItem("Assets/Build XMage Effects")]
    public static void Build()
    {
        Directory.CreateDirectory(Materials);
        spark = Save("XMage/Aura Spark", "Spark");
        spark.SetColor("_Color", Color.white);
        smoke = Save("XMage/Smoke", "Smoke");
        ring = Save("XMage/Ring", "Ring");
        ring.SetFloat("_Width", 0.05f);
        ring.SetFloat("_Wake", 0.5f);
        ring.SetFloat("_Strength", 2.4f);
        thinRing = Save("XMage/Ring", "Thin Ring");
        thinRing.SetFloat("_Width", 0.06f);
        thinRing.SetFloat("_Wake", 0.22f);
        thinRing.SetFloat("_Strength", 1.8f);
        portal = Save("XMage/Portal", "Portal");

        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "XMage Effects";
        Object.DestroyImmediate(root.GetComponent<Collider>());
        root.GetComponent<MeshRenderer>().sharedMaterial = Save("XMage/Invisible", "Nothing");
        root.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, -0.3f, 0f);
        collider.size = new Vector3(0.02f, 0.02f, 0.02f);
        try
        {
            TTSAssetBundleEffects effects = root.AddComponent<TTSAssetBundleEffects>();
            effects.LoopingEffects = new List<TTSAssetBundleEffects.TTSLoopingEffect>
            {
                new TTSAssetBundleEffects.TTSLoopingEffect { Name = "Off", GameObjects = new List<TTSAssetBundleEffects.TTSGameObject>() },
            };
            effects.TriggerEffects = new List<TTSAssetBundleEffects.TTSTriggerEffect>();
            foreach (KeyValuePair<string, Color> bolt in Bolts)
            {
                effects.LoopingEffects.Add(new TTSAssetBundleEffects.TTSLoopingEffect { Name = bolt.Key, GameObjects = Shown(Bolt(root, bolt.Key, bolt.Value)) });
            }
            void Trigger(string name, float duration, Action<GameObject> fill)
            {
                GameObject child = new GameObject(name);
                child.transform.SetParent(root.transform, false);
                fill(child);
                child.SetActive(false);
                effects.TriggerEffects.Add(new TTSAssetBundleEffects.TTSTriggerEffect
                {
                    Name = name, Duration = duration, GameObjects = Shown(child), Particles = new List<TTSAssetBundleEffects.TTSParticle>(),
                    Sound = new TTSAssetBundleEffects.TTSSound(), Animation = new TTSAssetBundleEffects.TTSAnimation(),
                    Animator = new TTSAssetBundleEffects.TTSAnimator(),
                });
            }
            Trigger("countered", 1.5f, Countered);
            Trigger("fizzled", 2.2f, Fizzled);
            Trigger("impact", 0.9f, parent => Impact(parent, new Color(1f, 0.9f, 0.75f)));
            Trigger("shockwave", 1.6f, Shockwave);
            Trigger("portal", 1.5f, parent => Portal(parent, 1.4f));
            Trigger("vanish", 1.3f, Vanish);
            Trigger("appear", 1.1f, Appear);
            Trigger("corrupt", 1.8f, Corrupt);
            Trigger("life", 1.2f, Life);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        XMageSoundCues.Pack("xmage-effects-" + Version, PrefabPath);
    }

    // A counterspell: blue rings close on the spell, it flashes, and breaks into shards that fly off.
    private static void Countered(GameObject parent)
    {
        Color blue = new Color(0.25f, 0.6f, 1f);
        ParticleSystem close = System(parent, "Close", thinRing, blue, 0.35f, 0f, 7f, 2, Curve01(1f, 0.3f), Fade(0f, 1f, 1f));
        Flat(close);
        Burst(close, 1, 1, 2, 0.1f);
        ParticleSystem flash = System(parent, "Flash", spark, new Color(0.75f, 0.9f, 1f), 0.4f, 0f, 9f, 2, Curve01(0.4f, 1f), Fade(1f, 0.7f, 0f));
        Delay(flash, 0.34f);
        ParticleSystem shards = System(parent, "Shards", spark, new Color(0.45f, 0.75f, 1f), 1.0f, 9f, 0.34f, 110, Curve01(1f, 0.3f), Fade(1f, 0.9f, 0f));
        Delay(shards, 0.34f);
        Box(shards, Card);
        Outwards(shards, 11f, 4f);
        Stretch(shards, 5f);
        Drag(shards, 0.13f);
        ParticleSystem wave = System(parent, "Wave", thinRing, blue, 0.6f, 0f, 13f, 1, Curve01(0.2f, 1f), Fade(1f, 0.6f, 0f));
        Delay(wave, 0.34f);
        Flat(wave);
    }

    // A spell with nothing left to do: a few sparks sputter and drop, and it goes up in grey smoke.
    private static void Fizzled(GameObject parent)
    {
        ParticleSystem puffs = System(parent, "Puffs", smoke, new Color(0.62f, 0.62f, 0.66f, 0.55f), 1.5f, 0f, 1.8f, 26, Curve01(0.5f, 1.4f), Fade(0f, 1f, 0f));
        Box(puffs, Card * 0.8f);
        Spin(puffs);
        Rise(puffs, 0.5f, 1.3f, 0.25f);
        Over(puffs, 0.6f, 40);
        ParticleSystem sputter = System(parent, "Sputter", spark, new Color(1f, 0.62f, 0.25f), 0.6f, 2.4f, 0.16f, 30, Curve01(1f, 0.2f), Fade(1f, 0.8f, 0f));
        Box(sputter, Card);
        Outwards(sputter, 1.6f, 2.4f);
        ParticleSystem.MainModule main = sputter.main;
        main.gravityModifier = 0.9f;
        Over(sputter, 0.5f, 50);
    }

    // What a bolt does where it lands.
    private static void Impact(GameObject parent, Color color)
    {
        System(parent, "Flash", spark, color, 0.28f, 0f, 6.5f, 2, Curve01(0.5f, 1f), Fade(1f, 0.6f, 0f));
        ParticleSystem sparks = System(parent, "Sparks", spark, color, 0.6f, 8f, 0.3f, 60, Curve01(1f, 0.2f), Fade(1f, 0.8f, 0f));
        Outwards(sparks, 9f, 4.5f);
        Stretch(sparks, 3f);
        Drag(sparks, 0.12f);
        ParticleSystem wave = System(parent, "Wave", thinRing, color, 0.45f, 0f, 7f, 1, Curve01(0.2f, 1f), Fade(0.8f, 0.4f, 0f));
        Flat(wave);
    }

    // Something for the whole board: a wave from the middle that runs over all of it, with the dust it raises.
    private static void Shockwave(GameObject parent)
    {
        Color pale = new Color(0.8f, 0.88f, 1f);
        System(parent, "Flash", spark, pale, 0.45f, 0f, 20f, 2, Curve01(0.3f, 1f), Fade(1f, 0.6f, 0f));
        ParticleSystem wave = System(parent, "Wave", ring, pale, 1.05f, 0f, 52f, 1, EaseOut(), Fade(1f, 1f, 0f));
        Flat(wave);
        ParticleSystem second = System(parent, "Second", thinRing, pale, 1.15f, 0f, 38f, 1, EaseOut(), Fade(0.9f, 0.7f, 0f));
        Delay(second, 0.12f);
        Flat(second);
        ParticleSystem dust = System(parent, "Dust", smoke, new Color(0.78f, 0.82f, 0.9f, 0.5f), 1.2f, 30f, 3.4f, 140, Curve01(0.5f, 1.6f), Fade(0.9f, 0.7f, 0f));
        ParticleSystem.ShapeModule shape = dust.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.rotation = new Vector3(90f, 0f, 0f);
        shape.radius = 1f;
        shape.radiusThickness = 0f;
        Drag(dust, 0.05f);
        Spin(dust);
    }

    // A hole that opens, stays and closes; a card falls in, or out.
    private static void Portal(GameObject parent, float time)
    {
        Color violet = new Color(0.55f, 0.4f, 1f);
        var open = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1.06f), new Keyframe(0.28f, 1f), new Keyframe(0.76f, 1f), new Keyframe(1f, 0f));
        ParticleSystem hole = System(parent, "Hole", portal, violet, time, 0f, 4.6f, 1, new Curve(1f, open), Fade(1f, 1f, 1f));
        Flat(hole);
        ParticleSystem motes = System(parent, "Motes", spark, violet, 0.7f, 0f, 0.14f, 80, Curve01(1f, 0.2f), Fade(0f, 1f, 0f));
        ParticleSystem.ShapeModule shape = motes.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.rotation = new Vector3(90f, 0f, 0f);
        shape.radius = 2f;
        shape.radiusThickness = 0.1f;
        ParticleSystem.VelocityOverLifetimeModule velocity = motes.velocityOverLifetime;
        velocity.enabled = true;
        velocity.orbitalY = new Curve(2.2f);
        velocity.radial = new Curve(-1.2f);
        velocity.y = new Curve(0.35f);
        Over(motes, time * 0.7f, 70);
    }

    // A card comes apart into light.
    private static void Vanish(GameObject parent)
    {
        Color pale = new Color(0.7f, 0.9f, 1f);
        ParticleSystem glow = System(parent, "Glow", spark, pale, 0.6f, 0f, 9f, 3, Curve01(0.8f, 1.1f), Fade(0f, 1f, 0f));
        Flat(glow);
        ParticleSystem motes = System(parent, "Motes", spark, pale, 1.1f, 0f, 0.4f, 260, Curve01(1f, 0.1f), Fade(0.4f, 1f, 0f));
        Box(motes, Card);
        Rise(motes, 0.8f, 3.4f, 0.8f);
        Over(motes, 0.35f, 700);
    }

    // And together again.
    private static void Appear(GameObject parent)
    {
        Color pale = new Color(0.7f, 0.9f, 1f);
        ParticleSystem motes = System(parent, "Motes", spark, pale, 0.6f, 0f, 0.4f, 260, Curve01(0.3f, 1f), Fade(0.2f, 1f, 0f));
        Box(motes, Card + new Vector3(1.4f, 0f, 1.4f));
        ParticleSystem.ShapeModule shape = motes.shape;
        shape.position = new Vector3(0f, 1.2f, 0f);
        ParticleSystem.VelocityOverLifetimeModule velocity = motes.velocityOverLifetime;
        velocity.enabled = true;
        velocity.y = new Curve(-2.1f);
        velocity.radial = new Curve(-1.1f);
        Over(motes, 0.35f, 700);
        ParticleSystem glow = System(parent, "Glow", spark, pale, 0.5f, 0f, 9f, 3, Curve01(1.1f, 0.8f), Fade(0f, 1f, 0f));
        Delay(glow, 0.45f);
        Flat(glow);
    }

    // Deathtouch: black rot creeps over the card.
    private static void Corrupt(GameObject parent)
    {
        ParticleSystem rot = System(parent, "Rot", smoke, new Color(0.02f, 0.04f, 0.02f, 0.95f), 1.3f, 0f, 1.6f, 90, Curve01(0.2f, 1.2f), Fade(0f, 1f, 0f));
        Box(rot, Card * 0.85f);
        Spin(rot);
        Rise(rot, 0.1f, 0.5f, 0.2f);
        Over(rot, 0.5f, 140);
        ParticleSystem spores = System(parent, "Spores", spark, new Color(0.45f, 0.85f, 0.2f), 1f, 0f, 0.24f, 60, Curve01(1f, 0.3f), Fade(0f, 0.9f, 0f));
        Box(spores, Card);
        Rise(spores, 0.5f, 1.4f, 0.3f);
        Over(spores, 0.6f, 90);
    }

    // Life gained.
    private static void Life(GameObject parent)
    {
        Color green = new Color(0.55f, 1f, 0.6f);
        ParticleSystem wave = System(parent, "Wave", thinRing, green, 0.6f, 0f, 7f, 1, Curve01(0.3f, 1f), Fade(0.8f, 0.4f, 0f));
        Flat(wave);
        ParticleSystem motes = System(parent, "Motes", spark, green, 1f, 0f, 0.36f, 60, Curve01(1f, 0.3f), Fade(0f, 1f, 0f));
        Box(motes, Card);
        Rise(motes, 0.8f, 2f, 0.2f);
    }

    // What flies from a spell to what it hits: a bright head, and a trail that stays behind as it is moved.
    private static GameObject Bolt(GameObject root, string name, Color color)
    {
        GameObject bolt = new GameObject(name);
        bolt.transform.SetParent(root.transform, false);
        ParticleSystem head = System(bolt, "Head", spark, Color.Lerp(color, Color.white, 0.45f), 0.12f, 0f, 2.8f, 6, Curve01(1f, 0.8f), Fade(1f, 1f, 0.4f));
        Endless(head, 30f);
        ParticleSystem trail = System(bolt, "Trail", spark, color, 0.55f, 0f, 1.7f, 600, Curve01(1f, 0.1f), Fade(1f, 0.55f, 0f));
        ParticleSystem.MainModule main = trail.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        Endless(trail, 0f);
        ParticleSystem.EmissionModule emission = trail.emission;
        emission.rateOverDistance = 9f;
        ParticleSystem crumbs = System(bolt, "Crumbs", spark, color, 0.8f, 0.9f, 0.26f, 300, Curve01(1f, 0.2f), Fade(1f, 0.7f, 0f));
        main = crumbs.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        Outwards(crumbs, 0.9f, 0.6f);
        Endless(crumbs, 0f);
        emission = crumbs.emission;
        emission.rateOverDistance = 5f;
        bolt.SetActive(false);
        return bolt;
    }

    private static List<TTSAssetBundleEffects.TTSGameObject> Shown(GameObject child)
    {
        return new List<TTSAssetBundleEffects.TTSGameObject> { new TTSAssetBundleEffects.TTSGameObject { gameObject = child } };
    }

    private static ParticleSystem System(GameObject parent, string name, Material material, Color color, float lifetime, float speed, float size, int count, Curve sizes, Gradient fade)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent.transform, false);
        ParticleSystem system = child.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = system.main;
        main.loop = false;
        main.playOnAwake = true;
        main.duration = 2f;
        main.startLifetime = count > 2 ? new Curve(lifetime * 0.7f, lifetime) : new Curve(lifetime);
        main.startSpeed = speed;
        main.startSize = count > 2 ? new Curve(size * 0.6f, size) : new Curve(size);
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = Mathf.Max(count, 200);
        Burst(system, count, count, 1, 0f);
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule growth = system.sizeOverLifetime;
        growth.enabled = true;
        growth.size = sizes;
        ParticleSystem.ColorOverLifetimeModule colors = system.colorOverLifetime;
        colors.enabled = true;
        colors.color = fade;
        ParticleSystemRenderer renderer = child.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.maxParticleSize = 10f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return system;
    }

    private static void Burst(ParticleSystem system, int least, int most, int times, float every)
    {
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)least, (short)most, times, Mathf.Max(every, 0.01f)) });
    }

    // Not all at once, but over `time` seconds, `rate` a second.
    private static void Over(ParticleSystem system, float time, float rate)
    {
        ParticleSystem.MainModule main = system.main;
        main.duration = time;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.SetBursts(new ParticleSystem.Burst[0]);
        emission.rateOverTime = rate;
    }

    private static void Endless(ParticleSystem system, float rate)
    {
        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.SetBursts(new ParticleSystem.Burst[0]);
        emission.rateOverTime = rate;
    }

    private static void Delay(ParticleSystem system, float seconds)
    {
        ParticleSystem.MainModule main = system.main;
        main.startDelay = seconds;
    }

    private static void Flat(ParticleSystem system)
    {
        system.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
    }

    private static void Stretch(ParticleSystem system, float length)
    {
        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = length;
        renderer.velocityScale = 0.02f;
    }

    private static void Box(ParticleSystem system, Vector3 size)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = size;
        ParticleSystem.MainModule main = system.main;
        main.startSpeed = 0f;
    }

    // Away from the middle at about `speed`, and up at most `up`.
    private static void Outwards(ParticleSystem system, float speed, float up)
    {
        ParticleSystem.MainModule main = system.main;
        main.startSpeed = 0f;
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = new Curve(-speed, speed);
        velocity.y = new Curve(0f, up);
        velocity.z = new Curve(-speed, speed);
    }

    private static void Rise(ParticleSystem system, float least, float most, float drift)
    {
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = new Curve(-drift, drift);
        velocity.y = new Curve(least, most);
        velocity.z = new Curve(-drift, drift);
    }

    private static void Drag(ParticleSystem system, float dampen)
    {
        ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.6f;
        limit.dampen = dampen;
    }

    private static void Spin(ParticleSystem system)
    {
        ParticleSystem.MainModule main = system.main;
        main.startRotation = new Curve(0f, Mathf.PI * 2f);
        ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new Curve(-0.7f, 0.7f);
    }

    private static Curve Curve01(float from, float to) { return new Curve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to)); }

    private static Curve EaseOut() { return new Curve(1f, new AnimationCurve(new Keyframe(0f, 0.04f, 0f, 2.4f), new Keyframe(1f, 1f, 0.35f, 0f))); }

    private static Gradient Fade(float begin, float middle, float end)
    {
        Gradient fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(begin, 0f), new GradientAlphaKey(middle, 0.3f), new GradientAlphaKey(end, 1f) });
        return fade;
    }

    private static Material Save(string shaderName, string name)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null) throw new FileNotFoundException("XMage effects: no shader " + shaderName);
        string path = Materials + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        EditorUtility.SetDirty(material);
        return material;
    }
}

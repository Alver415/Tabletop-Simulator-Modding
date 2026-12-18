using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the XMage sound-cue AssetBundle for tts-playground (play-area/engine/sounds.lua): one prefab with a
/// TTSAssetBundleEffects whose trigger effects are named after the cue ids tts-xmage sends, each playing one clip as
/// positional (3D) sound, on a small cube. TTS spawns one copy just above each player's hand zone, hidden from
/// every color, so a cue is loud at its own seat and faint across the table.
///
/// Menu: Assets > Build XMage Sound Cues. Output: AssetBundles/xmage-sound-cues.unity3d.
/// Batch mode (with the project closed in the editor):
///   Unity.exe -batchmode -quit -projectPath &lt;this project&gt; -executeMethod XMageSoundCues.Build
/// </summary>
public static class XMageSoundCues
{
    private const string BundleName = "xmage-sound-cues";
    private const string PrefabPath = "Assets/Audio/XMage Sound Cues.prefab";
    private const string OutputPath = "AssetBundles";
    private const string Audio = "Assets/Audio/";

    /// <summary>Positional (3D) sound: louder near the board. False plays the clip at full volume for everyone.</summary>
    private const bool Positional = true;

    /// <summary>Cue id (must match tts-xmage's Cue ids) → clip. Swap a clip here and rebuild.</summary>
    private static readonly string[,] Cues =
    {
        { "turn_start", "JDSherbert - Pixel Game Essentials SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Pixel Game Essentials SFX Pack - Checkpoint 1.wav" },
        { "respond", "JDSherbert - Ultimate UI SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Ultimate UI SFX Pack - Popup Open - 1.wav" },
        { "decision", "JDSherbert - Ultimate UI SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Ultimate UI SFX Pack - Select - 1.wav" },
        { "attacked", "JDSherbert - Tabletop Games SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Tabletop Games SFX Pack - Piece Impact - 2.wav" },
        { "afk_warning", "JDSherbert - Pixel UI SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Pixel UI SFX Pack - Cursor 3 (Square).wav" },
        { "refused", "JDSherbert - Ultimate UI SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Ultimate UI SFX Pack - Error - 1.wav" },
        { "life_loss", "JDSherbert - Pixel Game Essentials SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Pixel Game Essentials SFX Pack - Damage 1.wav" },
        { "life_gain", "JDSherbert - Pixel Game Essentials SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Pixel Game Essentials SFX Pack - Powerup 1.wav" },
        { "opponent_cast", "JDSherbert - Ultimate UI SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Ultimate UI SFX Pack - Swipe - 1.wav" },
        { "game_start", "JDSherbert - Tabletop Games SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Tabletop Games SFX Pack - Deck Shuffle - 1.wav" },
        { "victory", "JDSherbert - Pixel Game Essentials SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Pixel Game Essentials SFX Pack - Level Complete 1.wav" },
        { "defeat", "JDSherbert - Pixel Game Essentials SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Pixel Game Essentials SFX Pack - Level Fail 1.wav" },
        { "chat", "JDSherbert - Wooden UI SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - Wooden UI SFX Pack - Cursor - 1.wav" },
    };

    [MenuItem("Assets/Build XMage Sound Cues")]
    public static void Build()
    {
        // A plain small cube, so the board can be seen and handled while working on it; in play TTS hides it from
        // every color (sounds.lua).
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "XMage Sound Cues";
        root.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
        try
        {
            TTSAssetBundleEffects effects = root.AddComponent<TTSAssetBundleEffects>();
            effects.LoopingEffects = new List<TTSAssetBundleEffects.TTSLoopingEffect>();
            effects.TriggerEffects = new List<TTSAssetBundleEffects.TTSTriggerEffect>();
            for (int i = 0; i < Cues.GetLength(0); i++)
            {
                string path = Audio + Cues[i, 1];
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null)
                {
                    throw new FileNotFoundException("XMage sound cue '" + Cues[i, 0] + "': no clip at " + path);
                }
                effects.TriggerEffects.Add(new TTSAssetBundleEffects.TTSTriggerEffect
                {
                    Name = Cues[i, 0],
                    Duration = Mathf.Max(0.1f, clip.length),
                    GameObjects = new List<TTSAssetBundleEffects.TTSGameObject>(),
                    Particles = new List<TTSAssetBundleEffects.TTSParticle>(),
                    Sound = new TTSAssetBundleEffects.TTSSound { Audio = clip, Positional3D = Positional },
                    Animation = new TTSAssetBundleEffects.TTSAnimation(),
                    Animator = new TTSAssetBundleEffects.TTSAnimator(),
                });
            }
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
        AssetBundleBuild build = new AssetBundleBuild
        {
            assetBundleName = BundleName,
            assetNames = new[] { PrefabPath },
        };
        BuildPipeline.BuildAssetBundles(OutputPath, new[] { build }, BuildAssetBundleOptions.None,
            EditorUserBuildSettings.selectedStandaloneTarget);

        // TTS wants the bundle alone, named .unity3d (as the kit's own Build AssetBundles leaves it).
        string built = Path.Combine(OutputPath, BundleName);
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
        Debug.Log("XMage sound cues: " + Cues.GetLength(0) + " cues built into " + Path.GetFullPath(bundle));
    }
}

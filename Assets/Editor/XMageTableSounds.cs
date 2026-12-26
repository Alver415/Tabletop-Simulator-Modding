using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the sounds of the table itself for tts-playground (play-area/engine/sounds.lua, `happen`): what everyone hears
/// as cards are drawn, spells cast and creatures hit. Each is one clip of the packs in Assets/Audio, cut to what is heard
/// of it, played at another pitch and brought to its own loudness, once for each volume the table's host can choose (TTS
/// sets no volume for a bundle's sounds): the trigger effect "&lt;sound&gt;:&lt;volume&gt;". Not positional: everyone hears them alike.
///
/// Menu: Assets > Build XMage Table Sounds. Output: AssetBundles/xmage-table-sounds.unity3d.
/// Batch mode (with the project closed in the editor):
///   Unity.exe -batchmode -quit -projectPath &lt;this project&gt; -executeMethod XMageTableSounds.Build
/// </summary>
public static class XMageTableSounds
{
    private const string Made = "Assets/Audio/XMage Table Sounds";
    private const string Audio = "Assets/Audio/JDSherbert - {0} SFX Pack (FREE)/Mono/wav (HD)/JDSherbert - {0} SFX Pack - {1}.wav";
    private const string Pixel = "Pixel Game Essentials";
    private const string Tabletop = "Tabletop Games";
    private const string Ultimate = "Ultimate UI";

    /// <summary>What the loudest 50 ms of a sound of loudness 1 measure (RMS), at each volume: quiet, normal, loud.</summary>
    private static readonly float[] Volumes = { 0.12f, 0.32f, 0.75f };

    private const float Peak = 0.95f;

    private sealed class Sound
    {
        public readonly string Name;
        public readonly string Clip;
        public readonly float Pitch;
        public readonly float Loudness;

        /// <summary>Swap a clip, its pitch (2 is an octave up, and half as long) or its loudness here and rebuild.</summary>
        public Sound(string name, string pack, string clip, float pitch, float loudness)
        {
            Name = name;
            Clip = string.Format(Audio, pack, clip);
            Pitch = pitch;
            Loudness = loudness;
        }
    }

    private static readonly Sound[] Sounds =
    {
        // Cards.
        new Sound("draw", Tabletop, "Deck Deal - 1", 1.1f, 0.5f),
        new Sound("slide", Tabletop, "Deck Deal - 2", 0.95f, 0.45f),
        new Sound("permanent", Tabletop, "Piece Impact - 1", 1.3f, 0.6f),
        new Sound("land", Tabletop, "Piece Impact - 1", 0.85f, 0.75f),
        new Sound("token", Ultimate, "Popup Open - 1", 1.35f, 0.5f),
        new Sound("counter", Ultimate, "Cursor - 5", 1.0f, 0.45f),
        // The stack: a rising swipe, two short tones, and three ways to leave it.
        new Sound("cast", Ultimate, "Swipe - 1", 1.15f, 0.65f),
        new Sound("activated", Ultimate, "Select - 1", 1.0f, 0.5f),
        new Sound("triggered", Ultimate, "Select - 2", 1.0f, 0.55f),
        new Sound("resolved", Ultimate, "Popup Close - 1", 1.2f, 0.35f),
        new Sound("countered", Pixel, "Box Break 1", 1.15f, 0.8f),
        new Sound("fizzled", Ultimate, "Cancel - 1", 0.9f, 0.6f),
        // Combat, and how a permanent leaves.
        new Sound("attack", Ultimate, "Swipe - 2", 0.7f, 0.8f),
        new Sound("hit_small", Tabletop, "Piece Impact - 2", 1.3f, 0.8f),
        new Sound("hit", Tabletop, "Piece Impact - 2", 1.0f, 1.0f),
        new Sound("hit_large", Tabletop, "Piece Impact - 2", 0.65f, 1.4f),
        new Sound("destroyed", Pixel, "Box Break 1", 0.7f, 0.8f),
        new Sound("sacrificed", Ultimate, "Cancel - 2", 0.7f, 0.65f),
        new Sound("exiled", Ultimate, "Swipe - 2", 1.5f, 0.6f),
        // The effects (XMageEffects).
        new Sound("bolt", Ultimate, "Swipe - 1", 1.5f, 0.6f),
        new Sound("blast", Pixel, "Box Break 1", 0.45f, 1.2f),
        new Sound("portal", Ultimate, "Swipe - 2", 0.5f, 0.8f),
    };

    [MenuItem("Assets/Build XMage Table Sounds")]
    public static void Build()
    {
        Directory.CreateDirectory(Made);
        var clips = new List<KeyValuePair<string, string>>();
        foreach (Sound sound in Sounds)
        {
            float[] samples = Shape(Read(sound.Clip, out int rate), sound.Pitch, rate);
            float loudest = Loudest(samples, rate / 20);
            for (int volume = 1; volume <= Volumes.Length; volume++)
            {
                string path = Made + "/" + sound.Name + " " + volume + ".wav";
                Write(path, samples, rate, Volumes[volume - 1] * sound.Loudness / loudest);
                clips.Add(new KeyValuePair<string, string>(sound.Name + ":" + volume, path));
            }
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        XMageSoundCues.Bundle("xmage-table-sounds-2", "XMage Table Sounds", clips, false);
    }

    /// <summary>The clip at <paramref name="path"/> as loud as the loudest here, saved as "Cue <paramref name="name"/>": its path.</summary>
    internal static string Loud(string name, string path)
    {
        Directory.CreateDirectory(Made);
        float[] samples = Shape(Read(path, out int rate), 1f, rate);
        string loud = Made + "/Cue " + name + ".wav";
        Write(loud, samples, rate, Volumes[Volumes.Length - 1] / Loudest(samples, rate / 20));
        return loud;
    }

    /// <summary>The samples of a PCM .wav file with one channel.</summary>
    private static float[] Read(string path, out int rate)
    {
        byte[] file = File.ReadAllBytes(path);
        int bits = 0;
        rate = 0;
        for (int at = 12; at + 8 <= file.Length;)
        {
            string id = System.Text.Encoding.ASCII.GetString(file, at, 4);
            int size = BitConverter.ToInt32(file, at + 4);
            if (id == "fmt ")
            {
                if (BitConverter.ToInt16(file, at + 10) != 1)
                {
                    throw new InvalidDataException(path + " is not mono.");
                }
                rate = BitConverter.ToInt32(file, at + 12);
                bits = BitConverter.ToInt16(file, at + 22);
            }
            else if (id == "data")
            {
                int width = bits / 8;
                var samples = new float[size / width];
                for (int i = 0; i < samples.Length; i++)
                {
                    int from = at + 8 + i * width;
                    samples[i] = bits == 24
                        ? ((file[from] << 8 | file[from + 1] << 16 | file[from + 2] << 24) >> 8) / 8388608f
                        : BitConverter.ToInt16(file, from) / 32768f;
                }
                return samples;
            }
            at += 8 + size + (size & 1);
        }
        throw new InvalidDataException(path + " has no samples.");
    }

    /// <summary>What is heard of <paramref name="samples"/>, at another pitch, faded out at its end.</summary>
    private static float[] Shape(float[] samples, float pitch, int rate)
    {
        const float silence = 0.004f;
        int first = Array.FindIndex(samples, sample => Mathf.Abs(sample) > silence);
        int last = Array.FindLastIndex(samples, sample => Mathf.Abs(sample) > silence);
        var shaped = new float[Mathf.CeilToInt((last - first) / pitch)];
        int fade = Mathf.Min(shaped.Length, rate / 50);
        for (int i = 0; i < shaped.Length; i++)
        {
            float at = first + i * pitch;
            int whole = (int)at;
            float next = whole + 1 < samples.Length ? samples[whole + 1] : 0;
            shaped[i] = Mathf.Lerp(samples[whole], next, at - whole) * Mathf.Min(1f, (shaped.Length - i) / (float)fade);
        }
        return shaped;
    }

    /// <summary>The loudest <paramref name="window"/> samples in a row (RMS).</summary>
    private static float Loudest(float[] samples, int window)
    {
        double sum = 0;
        double most = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            sum += samples[i] * samples[i] - (i >= window ? samples[i - window] * samples[i - window] : 0);
            most = Math.Max(most, sum);
        }
        return Mathf.Sqrt((float)(most / window));
    }

    /// <summary>Writes 16-bit samples, each times <paramref name="gain"/>; what would clip is bent instead.</summary>
    private static void Write(string path, float[] samples, int rate, float gain)
    {
        using (var writer = new BinaryWriter(File.Create(path)))
        {
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + samples.Length * 2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(samples.Length * 2);
            foreach (float sample in samples)
            {
                float value = sample * gain;
                float size = Mathf.Abs(value);
                const float knee = 0.6f;
                if (size > knee)
                {
                    size = knee + (Peak - knee) * (float)Math.Tanh((size - knee) / (Peak - knee));
                }
                writer.Write((short)(Mathf.Sign(value) * size * 32767f));
            }
        }
    }
}

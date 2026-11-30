// NPC Voices - turns a Piper WAV file (16-bit PCM) into a Unity AudioClip.
using System;
using System.IO;
using UnityEngine;

namespace NpcVoices
{
    public static class WavClip
    {
        /// <summary>Reads a 16-bit PCM WAV file; returns null if the file is missing or not in that format.</summary>
        public static AudioClip Load(string path)
        {
            if (!File.Exists(path))
                return null;
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length < 44 || bytes[0] != 'R' || bytes[1] != 'I' || bytes[2] != 'F' || bytes[3] != 'F')
                return null;

            int channels = 1, rate = 22050, bits = 16;
            int pos = 12;
            // Reason: chunks are walked by id, as the "data" chunk is not always at byte 44
            while (pos + 8 <= bytes.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(bytes, pos, 4);
                int size = BitConverter.ToInt32(bytes, pos + 4);
                int body = pos + 8;
                if (id == "fmt ")
                {
                    channels = BitConverter.ToInt16(bytes, body + 2);
                    rate = BitConverter.ToInt32(bytes, body + 4);
                    bits = BitConverter.ToInt16(bytes, body + 14);
                }
                else if (id == "data")
                {
                    if (bits != 16 || channels < 1)
                        return null;
                    size = Mathf.Min(size, bytes.Length - body);
                    int count = size / 2;
                    float[] samples = new float[count];
                    for (int i = 0; i < count; i++)
                        samples[i] = BitConverter.ToInt16(bytes, body + i * 2) / 32768f;
                    AudioClip clip = AudioClip.Create("NPC Voice", count / channels, channels, rate, false);
                    clip.SetData(samples, 0);
                    return clip;
                }
                pos = body + size + (size & 1);
            }
            return null;
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace MissileCircus
{
    /// Everything a player build needs to reference. Filled by Editor/Setup, never by hand.
    public sealed class CircusAssets : ScriptableObject
    {
        public Shader[] shaders = Array.Empty<Shader>();
        public ComputeShader[] computes = Array.Empty<ComputeShader>();
        public AudioClip[] clips = Array.Empty<AudioClip>();
        public ThemeStyleSheet theme;
        public StyleSheet style;
        public Texture2D[] thumbnails = Array.Empty<Texture2D>();
        public TextAsset buildInfo;

        public Shader Shader(string name)
        {
            foreach (var s in shaders) if (s && s.name == name) return s;
            throw new InvalidOperationException("Missing shader " + name);
        }
        public ComputeShader Compute(string name)
        {
            foreach (var s in computes) if (s && s.name == name) return s;
            throw new InvalidOperationException("Missing compute shader " + name);
        }
        public AudioClip Clip(string name)
        {
            foreach (var s in clips) if (s && s.name == name) return s;
            return null;
        }
    }
}

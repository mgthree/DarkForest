using System;
using UnityEngine;

namespace Game.EnvironmentRendering
{
    public sealed class EnvironmentArt : ScriptableObject
    {
        [Serializable]
        public struct Slice
        {
            public int offset;
            [HideInInspector] public byte[] occupied;
        }

        public Texture2D albedo;
        public Texture2D surface;
        public Texture2D emission;
        public Texture2DArray masks;
        public Slice[] slices;
        public bool hasDepthMap;
        public bool usesKeySlices;
        [HideInInspector] public byte[] depthPixels;

        public int Width => albedo.width;
        public int Height => albedo.height;

        public int SliceAt(int offset)
        {
            if (offset < slices[0].offset) return -1;
            for (int i = slices.Length - 1; i >= 0; i--)
                if (slices[i].offset <= offset) return i;
            return -1;
        }
    }
}

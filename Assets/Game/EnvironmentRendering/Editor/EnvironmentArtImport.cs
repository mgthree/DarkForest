using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.EnvironmentRendering.Editor
{
    public static class EnvironmentArtImport
    {
        [MenuItem("Assets/环境美术/导入 V0.3 通道", true)]
        private static bool CanImport() => Selection.assetGUIDs.Any(guid =>
            AssetDatabase.GUIDToAssetPath(guid).EndsWith(".aseprite", StringComparison.OrdinalIgnoreCase));

        [MenuItem("Assets/环境美术/导入 V0.3 通道")]
        private static void ImportSelection()
        {
            foreach (string guid in Selection.assetGUIDs)
            {
                string source = AssetDatabase.GUIDToAssetPath(guid);
                if (source.EndsWith(".aseprite", StringComparison.OrdinalIgnoreCase))
                    Import(source);
            }
        }

        public static EnvironmentArt Import(string source)
        {
            var layers = ReadLayers(source, out int width, out int height);
            if (!layers.TryGetValue("Color", out Color32[] albedo))
                throw new InvalidDataException(source + " 缺少 Color 图层");
            layers.TryGetValue("Depth", out Color32[] depth);
            layers.TryGetValue("Material", out Color32[] material);
            layers.TryGetValue("Emission", out Color32[] emission);
            layers.TryGetValue("Mask", out Color32[] mask);
            mask = mask ?? albedo;
            int count = width * height;
            var depthPixels = new byte[count];
            var surface = new Color32[count];
            for (int i = 0; i < count; i++)
            {
                byte r = depth != null && depth[i].a >= 128 ? depth[i].r : (byte)0;
                byte g = material != null && material[i].a >= 128 ? material[i].r : (byte)0;
                if (r > 29 || g > 3)
                    throw new InvalidDataException(source + " 的 Depth/Material 通道值超出范围");
                depthPixels[i] = r;
                surface[i] = new Color32(r, g, 0, mask[i].a);
            }

            var keys = new SortedDictionary<int, Color32[]>();
            foreach (var layer in layers)
            {
                if (!layer.Key.StartsWith("Slice_", StringComparison.Ordinal)) continue;
                if (layer.Key.Length != 8 || !int.TryParse(layer.Key.Substring(6), out int index) || index < 0 || index > 29)
                    throw new InvalidDataException("无效的切片名 " + layer.Key);
                keys.Add(index, layer.Value);
            }
            bool explicitSlices = keys.Count > 0;
            if (!explicitSlices) keys.Add(0, mask);
            var masks = new Texture2DArray(width, height, keys.Count, TextureFormat.RGBA32, false, true)
                { name = "Key Slice Masks", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var slices = new EnvironmentArt.Slice[keys.Count];
            int slice = 0;
            foreach (var key in keys)
            {
                var occupancy = new byte[count];
                var texture = new Color32[count];
                for (int i = 0; i < count; i++)
                {
                    bool solid = key.Value[i].a >= 128 && mask[i].a >= 128;
                    occupancy[i] = solid ? (byte)1 : (byte)0;
                    texture[i] = new Color32(0, 0, 0, solid ? (byte)255 : (byte)0);
                }
                masks.SetPixels32(texture, slice);
                slices[slice++] = new EnvironmentArt.Slice { offset = key.Key, occupied = occupancy };
            }
            masks.Apply(false, true);

            string path = Path.ChangeExtension(source, ".EnvironmentArt.asset");
            var art = AssetDatabase.LoadAssetAtPath<EnvironmentArt>(path);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<EnvironmentArt>();
                AssetDatabase.CreateAsset(art, path);
            }
            var old = new UnityEngine.Object[] { art.albedo, art.surface, art.emission, art.masks };
            art.albedo = MakeTexture(width, height, albedo, "Albedo", false);
            art.surface = MakeTexture(width, height, surface, "Surface Data", true);
            art.emission = emission == null ? null : MakeTexture(width, height, emission, "Emission", false);
            art.masks = masks;
            art.slices = slices;
            art.hasDepthMap = depth != null;
            art.usesKeySlices = explicitSlices;
            art.depthPixels = depthPixels;
            foreach (var texture in new UnityEngine.Object[] { art.albedo, art.surface, art.emission, art.masks })
                if (texture != null) AssetDatabase.AddObjectToAsset(texture, art);
            foreach (var texture in old)
                if (texture != null && AssetDatabase.GetAssetPath(texture) == path)
                    UnityEngine.Object.DestroyImmediate(texture, true);
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssetIfDirty(art);
            return art;
        }

        private static Texture2D MakeTexture(int width, int height, Color32[] pixels, string name, bool linear)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, linear)
                { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Dictionary<string, Color32[]> ReadLayers(string path, out int width, out int height)
        {
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream);
            reader.ReadUInt32();
            if (reader.ReadUInt16() != 0xa5e0 || reader.ReadUInt16() != 1)
                throw new InvalidDataException("V0.3 物件源需为单帧 Aseprite");
            width = reader.ReadUInt16();
            height = reader.ReadUInt16();
            if (reader.ReadUInt16() != 32 || width < 1 || height < 1 || width > 4096 || height > 4096)
                throw new InvalidDataException("请使用 32 位 RGBA，且单件不超过 4096×4096");
            stream.Position = 128;
            uint frameBytes = reader.ReadUInt32();
            if (reader.ReadUInt16() != 0xf1fa || frameBytes < 16 || 128L + frameBytes > stream.Length)
                throw new InvalidDataException("损坏的 Aseprite 帧");
            uint chunks = reader.ReadUInt16();
            stream.Position = 140;
            uint extended = reader.ReadUInt32();
            if (chunks == 65535) chunks = extended;
            var names = new List<string>();
            var result = new Dictionary<string, Color32[]>(StringComparer.Ordinal);
            for (int i = 0; i < chunks; i++)
            {
                long start = stream.Position;
                uint size = reader.ReadUInt32();
                ushort type = reader.ReadUInt16();
                long end = start + size;
                if (size < 6 || end > 128L + frameBytes) throw new InvalidDataException("无效的 Aseprite 数据块");
                if (type == 0x2004)
                {
                    var flags = reader.ReadUInt16();
                    var kind = reader.ReadUInt16();
                    var child = reader.ReadUInt16();
                    stream.Position = start + 16;
                    int blend = reader.ReadUInt16();
                    int opacity = reader.ReadByte();
                    stream.Position = start + 22;
                    string name = System.Text.Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadUInt16()));
                    if (IsChannel(name) && (kind != 0 || child != 0 || blend != 0 || opacity != 255))
                        throw new InvalidDataException(name + " 需为根级、普通混合、100% 不透明图层");
                    names.Add(name);
                }
                else if (type == 0x2005)
                {
                    int layer = reader.ReadUInt16();
                    int x = reader.ReadInt16(), y = reader.ReadInt16();
                    byte opacity = reader.ReadByte();
                    int format = reader.ReadUInt16();
                    string name = names[layer];
                    if (IsChannel(name))
                    {
                        if (opacity != 255 || (format != 0 && format != 2))
                            throw new InvalidDataException(name + " 需使用普通像素图层");
                        stream.Position = start + 22;
                        int w = reader.ReadUInt16(), h = reader.ReadUInt16();
                        if (w < 1 || h < 1 || w > 4096 || h > 4096)
                            throw new InvalidDataException("无效的 Aseprite 图层尺寸");
                        var raw = ReadCel(reader, format, end, checked(w * h * 4));
                        var pixels = new Color32[width * height];
                        for (int cy = 0; cy < h; cy++)
                        for (int cx = 0; cx < w; cx++)
                        {
                            int px = x + cx, py = height - 1 - (y + cy);
                            if (px < 0 || px >= width || py < 0 || py >= height) continue;
                            int at = (cy * w + cx) * 4;
                            pixels[py * width + px] = new Color32(raw[at], raw[at + 1], raw[at + 2], raw[at + 3]);
                        }
                        result.Add(name, pixels);
                    }
                }
                stream.Position = end;
            }
            return result;
        }

        private static bool IsChannel(string name) =>
            name == "Color" || name == "Depth" || name == "Mask" || name == "Material" ||
            name == "Emission" || name.StartsWith("Slice_", StringComparison.Ordinal);

        private static byte[] ReadCel(BinaryReader reader, int format, long end, int expected)
        {
            var data = reader.ReadBytes(checked((int)(end - reader.BaseStream.Position)));
            if (format == 0)
            {
                if (data.Length != expected) throw new InvalidDataException("Aseprite 像素数与尺寸不一致");
                return data;
            }
            if (data.Length < 6) throw new InvalidDataException("Aseprite 压缩数据不完整");
            using var payload = new MemoryStream(data, 2, data.Length - 6);
            using var inflater = new DeflateStream(payload, CompressionMode.Decompress);
            var output = new byte[expected];
            int offset = 0;
            while (offset < expected)
            {
                int read = inflater.Read(output, offset, expected - offset);
                if (read == 0) throw new InvalidDataException("Aseprite 解压数据不足");
                offset += read;
            }
            if (inflater.ReadByte() != -1) throw new InvalidDataException("Aseprite 解压数据过长");
            return output;
        }
    }
}

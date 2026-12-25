using System;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// Reads the meshes of a downloaded GLB (vinish.dev / 3dassets.dev / innerscene / mint.gg) straight from the file. manifest.json (Tools/AssetPipeline/vinish_unpack.py)
    /// says where each accessor sits in the binary chunk. No UnityEngine types here, so the reading can be checked
    /// outside Unity; VinishAssets.cs turns the arrays into Mesh assets.
    /// </summary>
    public static class TavernGlb
    {
        [Serializable] public sealed class Manifest
        {
            public string model, name, selected, copyright, glb;
            public float[] size, min;
            public long binOffset;
            public int binLength;
            public View[] views;
            public Accessor[] accessors;
            public MeshData[] meshes;
            public NodeData[] nodes;
            public int[] roots;
            public MaterialData[] materials;
        }
        [Serializable] public sealed class View { public int byteOffset, byteLength, byteStride; }
        [Serializable] public sealed class Accessor { public int bufferView, byteOffset, componentType, count; public string type; public bool normalized; }
        [Serializable] public sealed class MeshData { public Primitive[] primitives; }
        [Serializable] public sealed class Primitive { public int material, indices, position, normal, tangent, uv; }
        [Serializable] public sealed class NodeData
        {
            public string name;
            public int mesh;
            public bool flipped;
            public int[] children;
            public float[] translation, rotation, scale;
        }
        [Serializable] public sealed class MaterialData
        {
            public int index;
            public string name, extensions, baseMap, normal, mask, emissive, alphaMode, note;
            public float[] emissiveFactor, baseColorFactor;
            public float emissiveStrength, metallicFactor, roughnessFactor, alphaCutoff;
            public bool doubleSided;
        }

        public const int SByte = 5120, Byte = 5121, Short = 5122, UnsignedShort = 5123, UnsignedInt = 5125, Float = 5126;

        public static int Components(string type) => type == "SCALAR" ? 1 : type == "VEC2" ? 2 : type == "VEC3" ? 3 : type == "VEC4" ? 4 : 0;

        /// <summary>count × components floats, already de-interleaved and de-quantized (KHR_mesh_quantization).</summary>
        public static float[] ReadFloats(byte[] glb, Manifest manifest, int index)
        {
            var accessor = manifest.accessors[index];
            int components = Components(accessor.type);
            int width = Width(accessor.componentType);
            if (width == 0) throw new NotSupportedException($"{manifest.model}: accessor {index} has no supported component type");
            var view = manifest.views[accessor.bufferView];
            int stride = view.byteStride != 0 ? view.byteStride : components * width;
            int start = (int)manifest.binOffset + view.byteOffset + accessor.byteOffset;
            var values = new float[accessor.count * components];
            for (int i = 0, at = start; i < accessor.count; i++, at += stride)
                for (int c = 0; c < components; c++)
                    values[i * components + c] = Value(glb, at + c * width, accessor.componentType, accessor.normalized);
            return values;
        }

        static int Width(int componentType) => componentType switch
        {
            SByte or Byte => 1,
            Short or UnsignedShort => 2,
            UnsignedInt or Float => 4,
            _ => 0,
        };

        static float Value(byte[] glb, int at, int componentType, bool normalized)
        {
            switch (componentType)
            {
                case SByte: { sbyte v = unchecked((sbyte)glb[at]); return normalized ? Math.Max(v / 127f, -1f) : v; }
                case Byte: { byte v = glb[at]; return normalized ? v / 255f : v; }
                case Short: { short v = BitConverter.ToInt16(glb, at); return normalized ? Math.Max(v / 32767f, -1f) : v; }
                case UnsignedShort: { ushort v = BitConverter.ToUInt16(glb, at); return normalized ? v / 65535f : v; }
                case UnsignedInt: { uint v = BitConverter.ToUInt32(glb, at); return v; }
                default: return BitConverter.ToSingle(glb, at);
            }
        }

        public static int[] ReadIndices(byte[] glb, Manifest manifest, int index)
        {
            var accessor = manifest.accessors[index];
            int width = accessor.componentType == Byte ? 1 : accessor.componentType == UnsignedShort ? 2 : accessor.componentType == UnsignedInt ? 4 : 0;
            if (width == 0) throw new NotSupportedException($"{manifest.model}: accessor {index} is not an index buffer");
            var view = manifest.views[accessor.bufferView];
            int start = (int)manifest.binOffset + view.byteOffset + accessor.byteOffset;
            var values = new int[accessor.count];
            for (int i = 0, at = start; i < accessor.count; i++, at += width)
                values[i] = width == 1 ? glb[at] : width == 2 ? BitConverter.ToUInt16(glb, at) : (int)BitConverter.ToUInt32(glb, at);
            return values;
        }
    }
}

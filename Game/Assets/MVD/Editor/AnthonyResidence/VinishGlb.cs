using System;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// Reads the meshes of a vinish.dev GLB straight from the file. manifest.json (Tools/AssetPipeline/vinish_unpack.py)
    /// says where each accessor sits in the binary chunk. No UnityEngine types here, so the reading can be checked
    /// outside Unity; VinishAssets.cs turns the arrays into Mesh assets.
    /// </summary>
    public static class VinishGlb
    {
        [Serializable] public sealed class Manifest
        {
            public string model, name, selected, copyright;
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
        [Serializable] public sealed class Accessor { public int bufferView, byteOffset, componentType, count; public string type; }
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

        public const int Float = 5126, UnsignedShort = 5123, UnsignedInt = 5125;

        public static int Components(string type) => type == "SCALAR" ? 1 : type == "VEC2" ? 2 : type == "VEC3" ? 3 : type == "VEC4" ? 4 : 0;

        /// <summary>count × components floats, already de-interleaved.</summary>
        public static float[] ReadFloats(byte[] glb, Manifest manifest, int index)
        {
            var accessor = manifest.accessors[index];
            if (accessor.componentType != Float) throw new NotSupportedException($"{manifest.model}: accessor {index} is not float32");
            int components = Components(accessor.type);
            var view = manifest.views[accessor.bufferView];
            int stride = view.byteStride != 0 ? view.byteStride : components * 4;
            int start = (int)manifest.binOffset + view.byteOffset + accessor.byteOffset;
            var values = new float[accessor.count * components];
            for (int i = 0, at = start; i < accessor.count; i++, at += stride)
                for (int c = 0; c < components; c++)
                    values[i * components + c] = BitConverter.ToSingle(glb, at + c * 4);
            return values;
        }

        public static int[] ReadIndices(byte[] glb, Manifest manifest, int index)
        {
            var accessor = manifest.accessors[index];
            int width = accessor.componentType == UnsignedShort ? 2 : accessor.componentType == UnsignedInt ? 4 : 0;
            if (width == 0) throw new NotSupportedException($"{manifest.model}: accessor {index} is not an index buffer");
            var view = manifest.views[accessor.bufferView];
            int start = (int)manifest.binOffset + view.byteOffset + accessor.byteOffset;
            var values = new int[accessor.count];
            for (int i = 0, at = start; i < accessor.count; i++, at += width)
                values[i] = width == 2 ? BitConverter.ToUInt16(glb, at) : (int)BitConverter.ToUInt32(glb, at);
            return values;
        }
    }
}

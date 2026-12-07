using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace TryFurniture
{
    internal sealed class FurnitureContactShadows : IDisposable
    {
        private const string ResourceFolder = "FurnitureShadows/";
        private const float Padding = 0.28f;
        private readonly Material[] materials = new Material[4];
        private Mesh quad;
        private Texture2D genericMask;

        internal void Add(Transform root, Vector3 size, Vector3 modelOffset, int index)
        {
            var material = materials[index];
            if (!material)
            {
                var name = index switch { 0 => "sofa", 1 => "armchair", 2 => "table", _ => "generic" };
                var shader = Resources.Load<Shader>(ResourceFolder + "ContactShadow");
                var mask = index == 3 ? genericMask ??= CreateMask() : Resources.Load<Texture2D>(ResourceFolder + name);
                if (!shader || !mask) return;
                material = new Material(shader) { mainTexture = mask, name = name + " contact shadow" };
                materials[index] = material;
            }

            if (!quad) quad = CreateQuad();
            var shadow = new GameObject("Floor Contact Shadow");
            shadow.transform.SetParent(root, false);
            shadow.transform.localPosition = new Vector3(modelOffset.x, 0.002f, modelOffset.z);
            shadow.transform.localScale = new Vector3(size.x + 2 * Padding, 1, size.z + 2 * Padding);
            shadow.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = shadow.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static Texture2D CreateMask()
        {
            const int size = 64;
            var mask = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var u = Mathf.Abs(2f * x / (size - 1) - 1);
                var v = Mathf.Abs(2f * y / (size - 1) - 1);
                var radius = Mathf.Pow(Mathf.Pow(u, 4) + Mathf.Pow(v, 4), 0.25f);
                var alpha = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.28f, 1, radius));
                pixels[y * size + x] = new Color32(0, 0, 0, (byte)(90 * alpha));
            }
            mask.SetPixels32(pixels);
            mask.Apply(false, true);
            return mask;
        }

        private static Mesh CreateQuad()
        {
            var mesh = new Mesh { name = "Furniture Shadow Quad" };
            mesh.vertices = new[] {
                new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f),
                new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f)
            };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Dispose()
        {
            if (quad) Object.Destroy(quad);
            if (genericMask) Object.Destroy(genericMask);
            foreach (var material in materials)
                if (material) Object.Destroy(material);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KaijuBeatCity.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace KaijuBeatCity.EditorTools
{
    /// <summary>
    /// Run this after art/export.py. It sets how models and textures are imported, makes the materials,
    /// and lists every model in CityArt so the game can find it.
    /// </summary>
    public static class ArtBuilder
    {
        public const string Materials = "Assets/Art/Materials";
        public const string CatalogPath = "Assets/Art/CityArt.asset";
        const string Models = "Assets/Art/Models";
        const string Textures = "Assets/Art/Textures";

        // Same as WINDOW_LIGHT in art/kit.py, and the strength the palette's light is divided by.
        const float WindowLight = 2.6f, PaletteLight = 2f;

        static readonly string[] Facades = { "Brick", "BrickDark", "Stone", "Concrete", "Plaster", "Glass", "GlassWarm", "HouseBlue", "HouseRose", "HouseCream" };
        static readonly string[] Tiles = { "Asphalt", "Paving", "Tar", "Shingle", "ShingleRed", "Cement", "Siding", "Lawn" };

        [MenuItem("Kaiju Beat City/Rebuild art")]
        public static void Rebuild()
        {
            Directory.CreateDirectory(Materials);
            AssetDatabase.Refresh();
            ImportTextures();
            MakeReflection();
            Dictionary<string, Material> materials = MakeMaterials();
            ImportModels(materials);
            FillCatalog();
            AssetDatabase.SaveAssets();
        }

        static void ImportTextures()
        {
            foreach (string path in Directory.GetFiles(Textures).Where(p => !p.EndsWith(".meta")))
            {
                var importer = AssetImporter.GetAtPath(path.Replace('\\', '/')) as TextureImporter;
                string name = Path.GetFileNameWithoutExtension(path);
                if (importer == null || name == "NightReflection")
                {
                    continue;
                }
                bool palette = name.StartsWith("Palette"), effect = name.StartsWith("Fx");
                importer.textureType = name.EndsWith("Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !effect;
                importer.mipmapEnabled = !palette;
                importer.filterMode = palette ? FilterMode.Point : FilterMode.Trilinear;
                importer.anisoLevel = palette || effect ? 0 : 8;
                importer.wrapMode = effect || palette ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                importer.maxTextureSize = 4096;
                importer.textureCompression = palette ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
                importer.alphaIsTransparency = false;
                importer.SaveAndReimport();
            }
        }

        /// <summary>What metal and puddles mirror when nothing on screen is there: night sky above, city lights at the horizon.</summary>
        static void MakeReflection()
        {
            string path = $"{Textures}/NightReflection.exr";
            const int width = 512, height = 256;
            var random = new System.Random(4);
            var image = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
            Color top = Hex("04070F"), middle = Hex("0F1F3C"), horizon = Hex("2F567E"), wall = Hex("141C30");
            var skyline = new int[width];
            for (int x = 0; x < width; x++)
            {
                skyline[x] = x % 9 == 0 || x == 0 ? 138 + random.Next(26) : skyline[x - 1];
            }
            for (int y = 0; y < height; y++)
            {
                float up = Mathf.Sin((y / (float)height - 0.5f) * Mathf.PI);
                for (int x = 0; x < width; x++)
                {
                    Color color = up < 0.2f ? Color.Lerp(horizon, middle, up / 0.2f) : Color.Lerp(middle, top, (up - 0.2f) / 0.42f);
                    if (y < skyline[x])
                    {
                        color = wall * 0.6f;
                        if (y > 116 && y % 3 == 0 && x % 2 == 0 && random.NextDouble() < 0.45)
                        {
                            color = random.NextDouble() < 0.12 ? Hex("12DCE6") * 3f : Hex("FFB45E") * (float)(1.5 + random.NextDouble() * 3.0);
                        }
                    }
                    image.SetPixel(x, y, color);
                }
            }
            File.WriteAllBytes(path, image.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
            Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureShape = TextureImporterShape.TextureCube;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
            settings.seamlessCubemap = true;
            importer.SetTextureSettings(settings);
            importer.maxTextureSize = 128;
            importer.sRGBTexture = false;
            importer.SaveAndReimport();
        }

        static Dictionary<string, Material> MakeMaterials()
        {
            var made = new Dictionary<string, Material>();
            foreach (string name in Facades)
            {
                made[name] = Textured(name, WindowLight);
                made[name].SetVector("_Windows", new Vector4(8f, 16f, 0f, 0f));
            }
            made["Shops"] = Textured("Shops", WindowLight);
            foreach (string name in Tiles)
            {
                made[name] = Textured(name, 0f);
            }
            made["Asphalt"].SetFloat("_Wet", 1f);
            made["Paving"].SetFloat("_Wet", 0.7f);
            made["Paint"] = Painted("Paint", 0f, 0f, 0f);
            made["Metal"] = Painted("Metal", 0.65f, 0f, 0f);
            made["Lights"] = Painted("Lights", 0f, PaletteLight, 0f);
            made["Neon"] = Painted("Neon", 0f, PaletteLight, 1f);
            made["WompSkin"] = Textured("WompSkin", 0f);
            made["WompSkin"].SetFloat("_Smoothness", 0.46f);
            made["WompSkin"].SetFloat("_BumpScale", 1.15f);

            Glowing("GlowRing", "FxBeam", 2.2f, 0f);
            Glowing("GlowBeam", "FxBeam", 5f, 1f);
            Glowing("GlowShot", "FxBeam", 4f, 0.5f);
            Glowing("GlowSpark", "FxSpark", 5f, 0.6f);

            Material dust = Asset("Dust", "Universal Render Pipeline/Particles/Unlit");
            dust.SetTexture("_BaseMap", Texture("FxDust"));
            dust.SetFloat("_Surface", 1f);
            dust.SetFloat("_Blend", 0f);
            dust.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            dust.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            dust.SetFloat("_ZWrite", 0f);
            dust.SetFloat("_SoftParticlesEnabled", 1f);
            dust.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 2.5f, 0f, 0f));
            dust.EnableKeyword("_SOFTPARTICLES_ON");
            dust.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dust.SetOverrideTag("RenderType", "Transparent");
            dust.renderQueue = (int)RenderQueue.Transparent;

            Asset("NightSky", "Kaiju/Night Sky");
            return made;
        }

        static Material Textured(string name, float light)
        {
            Material material = Asset(name, "Kaiju/World");
            material.SetTexture("_BaseMap", Texture(name + "Color"));
            material.SetTexture("_BumpMap", Texture(name + "Normal"));
            Texture2D glow = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Textures}/{name}Glow.jpg");
            material.SetTexture("_GlowMap", glow);
            material.SetFloat("_GlowStrength", glow != null ? light : 0f);
            return material;
        }

        static Material Painted(string name, float metal, float light, float neon)
        {
            Material material = Asset(name, "Kaiju/World");
            material.SetTexture("_BaseMap", Texture("PaletteColor"));
            material.SetTexture("_GlowMap", Texture("PaletteGlow"));
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_GlowStrength", light);
            material.SetFloat("_Neon", neon);
            return material;
        }

        static void Glowing(string name, string shape, float strength, float core)
        {
            Material material = Asset(name, "Kaiju/Glow");
            material.SetTexture("_MainTex", Texture(shape));
            material.SetColor("_Tint", new Color(strength, strength, strength, 1f));
            material.SetFloat("_Core", core);
        }

        static Texture2D Texture(string name)
        {
            foreach (string end in new[] { "png", "jpg" })
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Textures}/{name}.{end}");
                if (texture != null)
                {
                    return texture;
                }
            }
            throw new FileNotFoundException($"There is no texture called {name}. Run art/export.py first.");
        }

        static Material Asset(string name, string shader)
        {
            string path = $"{Materials}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find(shader);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void ImportModels(Dictionary<string, Material> materials)
        {
            foreach (string path in Directory.GetFiles(Models, "*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = importer.importLights = importer.importBlendShapes = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.isReadable = false;
                importer.meshCompression = ModelImporterMeshCompression.Off;
                importer.optimizeMeshPolygons = importer.optimizeMeshVertices = true;
                importer.indexFormat = ModelImporterIndexFormat.Auto;
                foreach (KeyValuePair<string, Material> pair in materials)
                {
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
                }
                importer.SaveAndReimport();
            }
        }

        static void FillCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CityArt>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CityArt>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            Dictionary<string, MeshRenderer> buildings = Parts("Buildings"), street = Parts("Street"), props = Parts("Props");
            catalog.Houses = Blocks(buildings, "Suburb", 3);
            catalog.MidRises = Blocks(buildings, "MidRise", 3);
            catalog.Towers = Blocks(buildings, "Tower", 3);
            ShareBetween(catalog.MidRises, "MidRise1", 1f);
            ShareBetween(catalog.Towers, "TowerOffice", 2f);
            catalog.Billboards = Blocks(props, "Billboard", 1);
            catalog.Streets = Enumerable.Range(0, 3).Select(i => Model(street, $"Street{i}", 3)).ToArray();
            catalog.Lots = Enumerable.Range(0, 4).Select(i => Model(street, $"Lot{i}", 2)).ToArray();
            catalog.Chunks = Enumerable.Range(0, 3).Select(i => Shape(props[$"Chunk{i}"])).ToArray();
            catalog.Skyline = Shape(street["Skyline"]);
            EditorUtility.SetDirty(catalog);
        }

        static Dictionary<string, MeshRenderer> Parts(string model)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{model}.fbx");
            return root.GetComponentsInChildren<MeshRenderer>().ToDictionary(part => part.name);
        }

        static CityArt.Block[] Blocks(Dictionary<string, MeshRenderer> parts, string start, int levels)
        {
            string end = levels > 1 ? "_L0" : "";
            return parts.Keys
                .Where(name => name.StartsWith(start) && !name.Contains("_P") && name.EndsWith(end))
                .Select(name => name.Substring(0, name.Length - end.Length))
                .OrderBy(name => name, StringComparer.Ordinal)
                .Select(name => Block(parts, name, levels))
                .ToArray();
        }

        /// <summary>The same building with different signs counts as only a few buildings, however many signs there are.</summary>
        static void ShareBetween(CityArt.Block[] blocks, string start, float asMany)
        {
            CityArt.Block[] same = blocks.Where(block => block.Name.StartsWith(start)).ToArray();
            foreach (CityArt.Block block in same)
            {
                block.Share = asMany / same.Length;
            }
        }

        static CityArt.Block Block(Dictionary<string, MeshRenderer> parts, string name, int levels)
        {
            MeshRenderer[] pieces = parts.Where(p => p.Key.StartsWith(name + "_P")).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value).ToArray();
            CityArt.Model model = Model(parts, name, levels);
            Bounds bounds = model.Levels[0].Mesh.bounds;
            return new CityArt.Block
            {
                Name = name,
                Levels = model.Levels,
                // A block's shops and signs may stick out, but only the walls can be hit.
                HalfWidth = Mathf.Min(bounds.extents.x, 3.7f),
                HalfDepth = Mathf.Min(bounds.extents.z, 4f),
                Height = bounds.max.y,
                Pieces = pieces.Select(Shape).ToArray(),
                PieceCenters = pieces.Select(p => p.transform.localPosition).ToArray()
            };
        }

        static CityArt.Model Model(Dictionary<string, MeshRenderer> parts, string name, int levels)
        {
            return new CityArt.Model
            {
                Name = name,
                Levels = Enumerable.Range(0, levels).Select(i => Shape(parts[levels > 1 ? $"{name}_L{i}" : name])).ToArray()
            };
        }

        static CityArt.Shape Shape(MeshRenderer part)
        {
            return new CityArt.Shape { Mesh = part.GetComponent<MeshFilter>().sharedMesh, Materials = part.sharedMaterials };
        }

        static Color Hex(string code)
        {
            ColorUtility.TryParseHtmlString("#" + code, out Color color);
            return color.linear;
        }
    }
}

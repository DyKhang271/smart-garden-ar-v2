using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using SmartGarden.Twin;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SmartGarden.Editor
{
    // Converts the supplied, uncompressed GLB into build-time Unity assets.
    // Whole plants are assembled from geometry in this file, with one mesh
    // per animated leaf branch and batched meshes for the static parts.
    public static class RealisticTomatoImporter
    {
        const string Art = "Assets/_Project/Art/TomatoRealistic/";
        const string Resources = "Assets/_Project/Resources/Twins/";
        const float PlantScale = 1.18f;
        const uint GlbMagic = 0x46546C67, JsonChunk = 0x4E4F534A, BinaryChunk = 0x004E4942;
        static readonly string[] MaterialNames =
        {
            "Terracotta", "Soil", "Bamboo", "Stem", "Stake Tie", "Mature Leaf", "Young Leaf",
            "Petiole", "Red Fruit", "Golden Fruit", "Green Fruit", "Petals", "Anther",
            "Enclosure", "Probe", "Indicator", "Fastener"
        };

        [MenuItem("SmartGarden/Twin/Import Realistic Tomato GLB")]
        public static void Build()
        {
            var source = new Source(Art + "SmartGarden_TomatoPlant_Realistic_PBR.glb");
            var generated = Art + "Generated/";
            Directory.CreateDirectory(generated);
            AssetDatabase.Refresh();
            var materials = CreateMaterials(source, generated + "Surfaces.asset");
            var fruit = ImportFruitSlots(source, new Assets(generated + "TomatoFruitMeshes.asset"));
            BuildPrefab(source, materials, fruit, false, generated);
            BuildPrefab(source, materials, fruit, true, generated);
            AssetDatabase.SaveAssets();
        }

        static Material[] CreateMaterials(Source source, string path)
        {
            var existing = new Assets(path);
            var output = new Material[source.Document["materials"].Count()];
            var textures = new Dictionary<int, Texture2D>();
            for (int index = 0; index < output.Length; index++)
            {
                var spec = source.Document["materials"][index];
                var pbr = spec["pbrMetallicRoughness"];
                bool leaf = IsLeaf(index);
                var shader = Shader.Find(leaf ? "SmartGarden/Tomato Foliage" : "Universal Render Pipeline/Lit");
                if (!shader) throw new InvalidOperationException("Missing shader for realistic tomato");
                var material = new Material(shader) { name = MaterialNames[index] };
                var color = ReadColor(pbr?["baseColorFactor"]);
                // Tone down the exposed stalk and petioles under Unity's
                // portrait light. Keep their diffuse finish close to the blade.
                if (index == 3 || index == 7) color = color.linear;
                material.SetColor("_BaseColor", color);
                if (pbr?["baseColorTexture"]?["index"] is JToken textureIndex)
                {
                    int image = (int)source.Document["textures"][(int)textureIndex]["source"];
                    if (!textures.TryGetValue(image, out var texture))
                    {
                        texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = MaterialNames[index] + " texture" };
                        if (!texture.LoadImage(source.Image(image))) throw new InvalidDataException("Invalid embedded tomato texture");
                        if (index == 9 || index == 10) RipenessPalette(texture, index == 9);
                        texture.Apply(true, !leaf);
                        texture.wrapMode = leaf ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                        texture.filterMode = FilterMode.Trilinear;
                        textures[image] = texture = existing.Put(texture);
                    }
                    material.SetTexture("_BaseMap", texture);
                }
                if (leaf)
                    material.SetFloat("_Cutoff", (float?)spec["alphaCutoff"] ?? .45f);
                else
                {
                    material.SetFloat("_Metallic", (float?)pbr?["metallicFactor"] ?? 0);
                    material.SetFloat("_Smoothness", 1 - ((float?)pbr?["roughnessFactor"] ?? 1));
                    if ((bool?)spec["doubleSided"] == true) material.SetFloat("_Cull", (int)CullMode.Off);
                    if (spec["emissiveFactor"] is JToken emission)
                    {
                        material.SetColor("_EmissionColor", ReadColor(emission));
                        material.EnableKeyword("_EMISSION");
                    }
                }
                output[index] = existing.Put(material);
            }
            return output;
        }

        static Color ReadColor(JToken values) => values == null ? Color.white :
            new Color((float)values[0], (float)values[1], (float)values[2], (float?)values.ElementAtOrDefault(3) ?? 1).gamma;

        static void RipenessPalette(Texture2D texture, bool golden)
        {
            var pixels = texture.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color.RGBToHSV(pixels[i], out float hue, out float saturation, out float value);
                float variation = Mathf.DeltaAngle(20, hue * 360) / 360;
                float newHue = (golden ? .115f : .235f) + variation * (golden ? .48f : .32f);
                pixels[i] = Color.HSVToRGB(newHue, Mathf.Clamp(saturation * .83f, .45f, .86f),
                    Mathf.Clamp01(value * (golden ? 1.07f : .76f)));
            }
            texture.SetPixels32(pixels);
        }

        static TomatoFruitSlot[] ImportFruitSlots(Source source, Assets assets)
        {
            var plant = source.Node("Plant_Root");
            var plantMatrix = LocalMatrix(plant);
            Vector3 soil = Point(plantMatrix.GetColumn(3));
            var result = new List<TomatoFruitSlot>();
            foreach (int index in plant["children"].Values<int>())
            {
                var truss = source.Nodes[index];
                if (!((string)truss["name"] ?? "").StartsWith("Fruit_Truss_", StringComparison.Ordinal)) continue;
                var trussMatrix = plantMatrix * LocalMatrix(truss);
                foreach (int child in truss["children"].Values<int>())
                {
                    var fruit = source.Nodes[child];
                    string name = (string)fruit["name"] ?? "";
                    if (!name.StartsWith("Fruit_", StringComparison.Ordinal)) continue;
                    // The fruit node holds the body and the modelled calyx.
                    // Scale out from the authored calyx joint, so a smaller
                    // fruit still touches the same pedicel on the truss.
                    int calyx = (int)fruit["children"].Last;
                    var joint = trussMatrix * LocalMatrix(fruit) * LocalMatrix(source.Nodes[calyx]);
                    Vector3 anchor = Point(joint.GetColumn(3));
                    var data = new MeshData();
                    Collect(source, child, trussMatrix, anchor, data, false, includeFruit: true);
                    var mesh = CreateMesh((string)truss["name"] + "_" + name, data);
                    if (!data.Triangles.ContainsKey(7) || !data.Triangles.ContainsKey(8) || mesh.subMeshCount != 2)
                        throw new InvalidDataException("Expected the supplied fruit body and calyx");
                    result.Add(new TomatoFruitSlot { attachment = anchor - soil, mesh = assets.Put(mesh) });
                }
            }
            if (result.Count == 0) throw new InvalidDataException("No authored fruit clusters imported");
            return result.ToArray();
        }

        static void BuildPrefab(Source source, Material[] materials, TomatoFruitSlot[] fruit, bool low, string generated)
        {
            string name = low ? "RealisticTomato_LOD" : "RealisticTomato";
            var assets = new Assets(generated + name + "Meshes.asset");
            var root = new GameObject(name);
            try
            {
                var plant = source.Node("Plant_Root");
                var plantMatrix = LocalMatrix(plant);
                var botanical = new GameObject("AboveSoil").transform;
                botanical.SetParent(root.transform, false);
                botanical.localPosition = Point(plantMatrix.GetColumn(3));
                var pivots = new List<Transform>();
                int leafletCount = 0;
                var stand = new MeshData();
                var trunk = new MeshData();
                var model = source.Node("SmartGarden_Tomato_DigitalTwin");
                foreach (int child in model["children"].Values<int>())
                    if ((string)source.Nodes[child]["name"] != "Plant_Root")
                        Collect(source, child, Matrix4x4.identity, Vector3.zero, stand, low);
                foreach (int child in plant["children"].Values<int>())
                {
                    var node = source.Nodes[child];
                    string part = (string)node["name"] ?? "";
                    if (!part.StartsWith("Leaf_", StringComparison.Ordinal))
                    {
                        Collect(source, child, plantMatrix, botanical.localPosition, trunk, low);
                        continue;
                    }
                    int branch = int.Parse(part.Substring(5), System.Globalization.CultureInfo.InvariantCulture);
                    if (low && branch <= 14 && branch % 2 == 0) continue;
                    Vector3 anchor = Point((plantMatrix * LocalMatrix(node)).GetColumn(3));
                    var pivot = new GameObject(part).transform;
                    pivot.SetParent(botanical, false);
                    pivot.localPosition = anchor - botanical.localPosition;
                    var leaves = new MeshData();
                    Collect(source, child, plantMatrix, anchor, leaves, low);
                    leafletCount += leaves.Leaflets;
                    AddRenderer(pivot.gameObject, leaves, assets, materials);
                    pivots.Add(pivot);
                }
                // Keep the supplied pot, saucer, soil, stake and hardware in
                // separately named renderers, batched by material inside each group.
                AddRenderer(new GameObject("Pot, stake and hardware"), stand, assets, materials, root.transform);
                AddRenderer(new GameObject("Stem and flowers"), trunk, assets, materials, botanical);
                root.AddComponent<RealisticTomatoVisual>().Configure(botanical, pivots.ToArray(), leafletCount,
                    fruit, new[] { materials[8], materials[9], materials[10], materials[7] });
                PrefabUtility.SaveAsPrefabAsset(root, Resources + name + ".prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static bool IsLeaf(int materialIndex) => materialIndex == 5 || materialIndex == 6;

        static void Collect(Source source, int index, Matrix4x4 parent, Vector3 origin, MeshData target, bool low, bool includeFruit = false)
        {
            var node = source.Nodes[index];
            string name = (string)node["name"] ?? "";
            // Measured fruits are rendered by FruitPhotoAppearance. The
            // active water spout also belongs to the existing twin runtime.
            if ((!includeFruit && name.StartsWith("Fruit_", StringComparison.Ordinal) &&
                !name.StartsWith("Fruit_Truss_", StringComparison.Ordinal)) || name == "Actuator_WaterPipe") return;
            var matrix = parent * LocalMatrix(node);
            if (node["mesh"] is JToken mesh)
                foreach (var primitive in source.Document["meshes"][(int)mesh]["primitives"])
                    target.Add(source, primitive, matrix, origin, low);
            if (node["children"] is JToken children)
                foreach (int child in children.Values<int>()) Collect(source, child, matrix, origin, target, low, includeFruit);
        }

        static void AddRenderer(GameObject go, MeshData data, Assets assets, Material[] materials, Transform parent = null)
        {
            if (parent) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = assets.Put(CreateMesh(go.name, data));
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = data.Triangles.Keys.OrderBy(i => i).Select(i => materials[i]).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static Mesh CreateMesh(string name, MeshData data)
        {
            var mesh = new Mesh { name = name, indexFormat = data.Vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(data.Vertices);
            mesh.SetNormals(data.Normals);
            mesh.SetUVs(0, data.Uvs);
            mesh.SetColors(data.Colors);
            var slots = data.Triangles.Keys.OrderBy(x => x).ToArray();
            mesh.subMeshCount = slots.Length;
            for (int i = 0; i < slots.Length; i++) mesh.SetTriangles(data.Triangles[slots[i]], i, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Matrix4x4 LocalMatrix(JToken node)
        {
            if (node["matrix"] is not JToken matrix) return Matrix4x4.identity;
            var result = new Matrix4x4();
            for (int i = 0; i < 16; i++) result[i] = (float)matrix[i];
            return result;
        }

        static Vector3 Reflect(Vector3 vector) => new Vector3(vector.x, vector.y, -vector.z);
        static Vector3 Point(Vector3 vector) => Reflect(vector) * PlantScale;

        sealed class MeshData
        {
            internal readonly List<Vector3> Vertices = new List<Vector3>(), Normals = new List<Vector3>();
            internal readonly List<Vector2> Uvs = new List<Vector2>();
            internal readonly List<Color32> Colors = new List<Color32>();
            internal readonly Dictionary<int, List<int>> Triangles = new Dictionary<int, List<int>>();
            internal int Leaflets;

            internal void Add(Source source, JToken primitive, Matrix4x4 transform, Vector3 origin, bool low)
            {
                int material = (int)primitive["material"];
                if (material >= 8 && material <= 10) material = 8;
                bool blade = IsLeaf(material);
                if (blade) Leaflets++;
                var attributes = primitive["attributes"];
                var points = source.Buffer((int)attributes["POSITION"], 5126, 12);
                var normals = source.Buffer((int)attributes["NORMAL"], 5126, 12);
                var uv = source.Buffer((int)attributes["TEXCOORD_0"], 5126, 8);
                int offset = Vertices.Count;
                var normalMatrix = transform.inverse.transpose;
                byte tone = blade ? (byte)(48 + (Leaflets * 79 + (int)(Mathf.Abs(origin.y + origin.x) * 1717)) % 160) : (byte)255;
                void Vertex(int i)
                {
                    Vertices.Add(Point(transform.MultiplyPoint3x4(points.Vector(i))) - origin);
                    Normals.Add(Reflect(normalMatrix.MultiplyVector(normals.Vector(i))).normalized);
                    Uvs.Add(new Vector2(uv.Float(i, 0), 1 - uv.Float(i, 1)));
                    Colors.Add(new Color32(tone, 255, 255, 255));
                }
                if (!Triangles.TryGetValue(material, out var triangles))
                    Triangles.Add(material, triangles = new List<int>());
                void Face(int a, int b, int c)
                {
                    triangles.Add(offset + a); triangles.Add(offset + c); triangles.Add(offset + b);
                }

                if (low && blade && points.Count == 117)
                {
                    // Each authored blade is a regular 9 by 13 curved grid.
                    // Sample every second row and column for the phone AR version.
                    var original = source.Buffer((int)primitive["indices"], 5123, 2);
                    bool reverse = original.Index(1) > original.Index(2);
                    for (int row = 0; row < 13; row += 2)
                        for (int column = 0; column < 9; column += 2) Vertex(row * 9 + column);
                    for (int row = 0; row < 6; row++)
                        for (int column = 0; column < 4; column++)
                        {
                            int a = row * 5 + column;
                            if (reverse) { Face(a, a + 5, a + 1); Face(a + 1, a + 5, a + 6); }
                            else { Face(a, a + 1, a + 5); Face(a + 1, a + 6, a + 5); }
                        }
                }
                else
                {
                    for (int i = 0; i < points.Count; i++) Vertex(i);
                    var indices = source.Buffer((int)primitive["indices"], 5123, 2);
                    for (int i = 0; i < indices.Count; i += 3) Face(indices.Index(i), indices.Index(i + 1), indices.Index(i + 2));
                }
            }
        }

        sealed class Assets
        {
            readonly string path;
            readonly Dictionary<string, Object> entries;
            bool hasMain;
            internal Assets(string assetPath)
            {
                path = assetPath;
                entries = AssetDatabase.LoadAllAssetsAtPath(path).ToDictionary(value => value.name);
                hasMain = entries.Count != 0;
            }
            internal T Put<T>(T value) where T : Object
            {
                if (entries.TryGetValue(value.name, out var previous))
                {
                    EditorUtility.CopySerialized(value, previous);
                    EditorUtility.SetDirty(previous);
                    Object.DestroyImmediate(value);
                    return (T)previous;
                }
                if (hasMain) AssetDatabase.AddObjectToAsset(value, path);
                else { AssetDatabase.CreateAsset(value, path); hasMain = true; }
                entries.Add(value.name, value);
                return value;
            }
        }

        sealed class Source
        {
            readonly byte[] bytes;
            readonly int data;
            internal readonly JObject Document;
            internal JToken Nodes => Document["nodes"];

            internal Source(string path)
            {
                bytes = File.ReadAllBytes(path);
                using var stream = new MemoryStream(bytes);
                using var reader = new BinaryReader(stream);
                if (reader.ReadUInt32() != GlbMagic || reader.ReadUInt32() != 2 || reader.ReadUInt32() != bytes.Length)
                    throw new InvalidDataException("Expected binary glTF v2");
                int documentLength = reader.ReadInt32();
                if (reader.ReadUInt32() != JsonChunk || documentLength <= 0 || documentLength > bytes.Length - 28)
                    throw new InvalidDataException("Invalid model JSON chunk");
                Document = JObject.Parse(System.Text.Encoding.UTF8.GetString(reader.ReadBytes(documentLength)));
                int binaryLength = reader.ReadInt32();
                if (reader.ReadUInt32() != BinaryChunk || binaryLength != stream.Length - stream.Position)
                    throw new InvalidDataException("Invalid model binary chunk");
                data = (int)stream.Position;
            }

            internal JToken Node(string name) => Nodes.Single(node => (string)node["name"] == name);
            internal byte[] Image(int index)
            {
                var view = Document["bufferViews"][(int)Document["images"][index]["bufferView"]];
                return bytes.AsSpan(data + ((int?)view["byteOffset"] ?? 0), (int)view["byteLength"]).ToArray();
            }
            internal Accessor Buffer(int index, int component, int size)
            {
                var a = Document["accessors"][index];
                if ((int)a["componentType"] != component || a["sparse"] != null)
                    throw new InvalidDataException("Unsupported tomato mesh accessor");
                var view = Document["bufferViews"][(int)a["bufferView"]];
                return new Accessor(bytes,
                    data + ((int?)view["byteOffset"] ?? 0) + ((int?)a["byteOffset"] ?? 0),
                    (int?)view["byteStride"] ?? size, (int)a["count"]);
            }
        }

        readonly struct Accessor
        {
            readonly byte[] bytes;
            readonly int offset, stride;
            internal readonly int Count;
            internal Accessor(byte[] bytes, int offset, int stride, int count)
            { this.bytes = bytes; this.offset = offset; this.stride = stride; Count = count; }
            internal float Float(int item, int axis) => BitConverter.ToSingle(bytes, offset + stride * item + axis * 4);
            internal int Index(int item) => BitConverter.ToUInt16(bytes, offset + stride * item);
            internal Vector3 Vector(int item) => new Vector3(Float(item, 0), Float(item, 1), Float(item, 2));
        }
    }
}

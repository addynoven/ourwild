using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Scenery
{
    /// <summary>One mesh of a model at one level of detail, where it sits in the model, and its materials.</summary>
    public sealed class ModelPart
    {
        public Mesh Mesh;
        public Matrix4x4 Local = Matrix4x4.identity;
        public Material[] Materials;
    }

    /// <summary>A model of the adventure's format (docs/adventure-models.md), or a stand-in made in code.</summary>
    public sealed class Model
    {
        public string Name;
        /// <summary>The imported object; null for a stand-in.</summary>
        public GameObject Source;
        /// <summary>Parts by level of detail, the finest first.</summary>
        public readonly List<List<ModelPart>> Lods = new List<List<ModelPart>>();
        public readonly Dictionary<string, AnimationClip> Actions = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Round all of the finest level.</summary>
        public Bounds Bounds;
        public bool Skinned;
        /// <summary>The Resources folder it was read from; its pictures are looked for there first.</summary>
        public string Folder = "Models";

        public void Add(int lod, ModelPart part)
        {
            while (Lods.Count <= lod) Lods.Add(new List<ModelPart>());
            Lods[lod].Add(part);
        }

        /// <summary>Drop levels that have nothing in them and measure the finest one.</summary>
        public Model Done()
        {
            Lods.RemoveAll(l => l.Count == 0);
            bool first = true;
            if (Lods.Count > 0)
                foreach (ModelPart part in Lods[0])
                {
                    Bounds own = part.Mesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = new Vector3((i & 1) == 0 ? own.min.x : own.max.x, (i & 2) == 0 ? own.min.y : own.max.y, (i & 4) == 0 ? own.min.z : own.max.z);
                        Vector3 p = part.Local.MultiplyPoint3x4(corner);
                        if (first) Bounds = new Bounds(p, Vector3.zero);
                        else Bounds.Encapsulate(p);
                        first = false;
                    }
                }
            return this;
        }

        public long Triangles(int lod)
        {
            long total = 0;
            foreach (ModelPart part in Lods[lod])
                for (int s = 0; s < part.Mesh.subMeshCount; s++) total += part.Mesh.GetIndexCount(s) / 3;
            return total;
        }
    }

    /// <summary>
    /// Models by name from Resources/Models. A missing one is null and one line in the log, never an error:
    /// the scene is made without it.
    /// </summary>
    public static class Models
    {
        private const string Folder = "Models";
        private static readonly Dictionary<(string, bool), Model> got = new Dictionary<(string, bool), Model>();
        private static readonly Dictionary<(string, Texture, bool, int), Material> materials = new Dictionary<(string, Texture, bool, int), Material>();
        private static Material made;

        /// <summary>The names of all models there are.</summary>
        public static List<string> Names()
        {
            var names = new List<string>();
            foreach (GameObject go in Resources.LoadAll<GameObject>(Folder)) names.Add(go.name);
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        public static Model Get(string name)
        {
            var key = (name, FineModels.On);
            if (got.TryGetValue(key, out Model model)) return model;
            string folder = Folder;
            GameObject source = FineModels.On ? Resources.Load<GameObject>(FineModels.Folder + "/" + name) : null;
            if (source != null) folder = FineModels.Folder;
            else source = Resources.Load<GameObject>(Folder + "/" + name);
            if (source == null) Debug.LogWarning($"model missing: {name} (left out)");
            else
            {
                model = Read(name, source, folder);
                if (model.Lods.Count == 0)
                {
                    Debug.LogWarning($"model without a mesh: {name} (left out)");
                    model = null;
                }
            }
            got[key] = model;
            return model;
        }

        private static Model Read(string name, GameObject source, string folder)
        {
            var model = new Model { Name = name, Source = source, Folder = folder };
            foreach (Renderer renderer in source.GetComponentsInChildren<Renderer>(true))
            {
                var skin = renderer as SkinnedMeshRenderer;
                Mesh mesh = skin != null ? skin.sharedMesh : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null) continue;
                model.Skinned |= skin != null;
                if (!mesh.HasVertexAttribute(VertexAttribute.Color)) Debug.LogWarning($"model {name}: {mesh.name} has no vertex colours");
                model.Add(ModelNames.Lod(mesh.name), new ModelPart
                {
                    Mesh = mesh,
                    Local = renderer.transform.localToWorldMatrix,
                    Materials = MaterialsOf(mesh, false, folder)
                });
            }
            foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>(folder + "/" + name))
                if (!clip.name.StartsWith("__preview", StringComparison.Ordinal))
                    model.Actions[ModelNames.Action(clip.name)] = clip;
            return model.Done();
        }

        private static Material[] MaterialsOf(Mesh mesh, bool near, string folder)
        {
            var said = ModelNames.Materials(mesh.name, mesh.subMeshCount);
            var found = new Material[said.Count];
            for (int i = 0; i < found.Length; i++) found[i] = Material(said[i].material, Picture(said[i].material, said[i].picture, ModelNames.Lod(mesh.name), folder), near, Yearly(said[i].material, mesh.name));
            return found;
        }

        /// <summary>How its leaves go through the year (Model.shader, _Tree): 1 they fall, 2 they stay, 3 a flower or fern that few winters leave, 0 none of these.</summary>
        private static int Yearly(string material, string mesh) =>
            mesh.StartsWith("Flower", StringComparison.Ordinal) || mesh.StartsWith("Fern", StringComparison.Ordinal) ? 3
            : material != "Leaf" ? 0 : mesh.StartsWith("Birch", StringComparison.Ordinal) || mesh.StartsWith("Larch", StringComparison.Ordinal) ? 1
            : mesh.StartsWith("Pine", StringComparison.Ordinal) || mesh.StartsWith("Bush", StringComparison.Ordinal) ? 2 : 0;

        /// <summary>The leaf picture the file names; else the parts' own: "...Leaves", and "...Far" for the flat far levels.</summary>
        private static Texture Picture(string material, string name, int lod, string folder)
        {
            if (material != "Leaf") return null;
            if (name != null && Resources.Load<Texture2D>(folder + "/" + name) is Texture2D own) return own;
            if (name != null && Resources.Load<Texture2D>(Folder + "/" + name) is Texture2D named) return named;
            string ending = lod >= 3 ? "Far" : "Leaves";
            // Looked for once: this loads every picture of the folder, all icons too.
            if (others.TryGetValue(folder + ending, out Texture2D known) && known != null) return known;
            Texture2D[] all = Resources.LoadAll<Texture2D>(folder);
            // a finer part without a picture of that kind wears today's
            if (!Array.Exists(all, one => one.name.EndsWith(ending, StringComparison.Ordinal))) all = Resources.LoadAll<Texture2D>(Folder);
            Texture2D found = all.Length > 0 ? all[0] : null;
            foreach (Texture2D one in all)
                if (one.name.EndsWith(ending, StringComparison.Ordinal))
                {
                    found = one;
                    break;
                }
            return others[folder + ending] = found;
        }

        private static readonly Dictionary<string, Texture2D> others = new Dictionary<string, Texture2D>();

        /// <summary>Material <c>Solid</c>, <c>Leaf</c>, <c>Glow</c> or <c>Glass</c>; <paramref name="near"/>: the player's own hands and body.</summary>
        public static Material Material(string name, Texture picture = null, bool near = false, int tree = 0)
        {
            var key = (name, picture, near, tree);
            if (materials.TryGetValue(key, out Material material) && material != null) return material;
            // The asset carries the instancing variants into the build.
            if (made == null) made = Resources.Load<Material>("ModelBase");
            material = made != null ? new Material(made) : new Material(Resources.Load<Shader>("Model"));
            material.enableInstancing = true;
            material.SetFloat("_Kind", name == "Leaf" ? 1 : name == "Glow" ? 2 : name == "Glass" ? 3 : 0);
            if (picture != null) material.SetTexture("_Picture", picture);
            // A far level's picture ("...Far") has its light painted in.
            material.SetFloat("_Unlit", picture != null && picture.name.EndsWith("Far", StringComparison.Ordinal) ? 1 : 0);
            material.SetFloat("_Hand", near ? 1 : 0);
            material.SetFloat("_Tree", tree);
            if (name == "Leaf") material.renderQueue = (int)RenderQueue.AlphaTest;
            if (name == "Glass")
            {
                material.SetFloat("_Src", (float)BlendMode.SrcAlpha);
                material.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_Write", 0);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            materials[key] = material;
            return material;
        }

        /// <summary>
        /// One game object of a model, for the few things that move by their bones. Only the finest level,
        /// or the level asked for; <paramref name="near"/>: drawn over walls, for hands and body.
        /// </summary>
        public static GameObject Spawn(Model model, Transform parent, bool near = false, int lod = 0)
        {
            if (model == null)
            {
                // The file is missing (Get said so in the log): an empty thing, so that whoever asked goes on.
                var none = new GameObject("missing model");
                none.transform.SetParent(parent, false);
                return none;
            }
            GameObject root;
            if (model.Source != null)
            {
                root = UnityEngine.Object.Instantiate(model.Source, parent, false);
                if (root.TryGetComponent(out LODGroup group)) UnityEngine.Object.Destroy(group);
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    var skin = renderer as SkinnedMeshRenderer;
                    Mesh mesh = skin != null ? skin.sharedMesh : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                    if (mesh == null || ModelNames.Lod(mesh.name) != Mathf.Min(lod, model.Lods.Count - 1))
                    {
                        renderer.enabled = false;
                        continue;
                    }
                    renderer.sharedMaterials = MaterialsOf(mesh, near, model.Folder);
                    Plain(renderer);
                    if (skin != null) skin.updateWhenOffscreen = near;
                }
            }
            else
            {
                root = new GameObject(model.Name);
                root.transform.SetParent(parent, false);
                foreach (ModelPart part in model.Lods[Mathf.Min(lod, model.Lods.Count - 1)])
                {
                    var go = Kit.Show(root.transform, part.Mesh.name, part.Mesh, part.Materials[0]);
                    go.transform.localPosition = part.Local.GetColumn(3);
                    var renderer = go.GetComponent<MeshRenderer>();
                    var own = (Material[])part.Materials.Clone();
                    if (near)
                        for (int i = 0; i < own.Length; i++) own[i] = Material(own[i].GetFloat("_Kind") > 1.5f ? "Glow" : "Solid", null, true);
                    renderer.sharedMaterials = own;
                }
            }
            return root;
        }

        private static void Plain(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }
}

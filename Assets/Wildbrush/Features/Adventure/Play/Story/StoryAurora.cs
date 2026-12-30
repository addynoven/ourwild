using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Northern lights: three curtains far off that go with the eye and come in over half a minute.</summary>
    internal sealed class StoryAurora
    {
        private const int Curtains = 3, Pieces = 64;
        private const float Coming = 30f;
        private static readonly int Strength = Shader.PropertyToID("_Strength");

        private readonly GameObject thing;
        private readonly Mesh mesh;
        private readonly Material material;
        private float strength;

        internal StoryAurora(Transform root)
        {
            var shader = Resources.Load<Shader>("StoryAurora");
            if (shader == null) return;
            material = new Material(shader);
            mesh = Curtain();
            thing = new GameObject("Northern lights");
            thing.transform.SetParent(root, false);
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = thing.AddComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = ShadowCastingMode.Off;
            shown.receiveShadows = false;
            thing.SetActive(false);
        }

        internal void Tick(Camera camera, bool on, float step)
        {
            if (thing == null) return;
            strength = Mathf.MoveTowards(strength, on ? 1f : 0f, step / Coming);
            thing.SetActive(strength > 0f);
            if (strength <= 0f) return;
            // The mesh is one unit round: always inside what the camera sees.
            thing.transform.position = camera.transform.position;
            thing.transform.localScale = Vector3.one * (camera.farClipPlane * .7f);
            material.SetFloat(Strength, strength * strength * (3f - 2f * strength));
        }

        internal void Free()
        {
            if (mesh != null) Object.Destroy(mesh);
            if (material != null) Object.Destroy(material);
        }

        private static Mesh Curtain()
        {
            var points = new Vector3[Curtains * (Pieces + 1) * 2];
            var uv = new Vector2[points.Length];
            var indices = new int[Curtains * Pieces * 6];
            int v = 0, t = 0;
            for (int c = 0; c < Curtains; c++)
            for (int i = 0; i <= Pieces; i++, v += 2)
            {
                float along = i / (float)Pieces;
                float turn = (c * 2.2f + along * 2.4f) - 1.2f, out_ = .7f + .08f * c + .06f * Mathf.Sin(along * 9f + c);
                var at = new Vector3(Mathf.Sin(turn) * out_, .22f + .07f * c, Mathf.Cos(turn) * out_);
                points[v] = at;
                points[v + 1] = at + Vector3.up * .34f;
                uv[v] = new Vector2(along + c, 0f);
                uv[v + 1] = new Vector2(along + c, 1f);
                if (i == Pieces) continue;
                indices[t++] = v;
                indices[t++] = v + 1;
                indices[t++] = v + 3;
                indices[t++] = v;
                indices[t++] = v + 3;
                indices[t++] = v + 2;
            }
            var made = new Mesh { name = "Northern lights" };
            made.vertices = points;
            made.uv = uv;
            made.triangles = indices;
            made.bounds = new Bounds(Vector3.zero, Vector3.one * 3f);
            return made;
        }
    }
}

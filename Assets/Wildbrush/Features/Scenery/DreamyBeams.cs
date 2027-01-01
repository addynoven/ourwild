using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Scenery.Paint;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// Sunbeams: a few wide, soft shafts slanting down between the trees from the sun's side. They stand on a grid
    /// in the world, so they stay where they are while one walks, and one mesh draws them all. Nothing is made
    /// until a look first asks for them.
    /// </summary>
    public sealed class DreamyBeams : MonoBehaviour
    {
        /// <summary>The map's seed, so that each map has its beams in places of its own.</summary>
        public static int Seed;

        // A block of four by four cells without its corners: twelve cards.
        private const int Cards = 12;
        // The block's cells, the four round the eye first: who draws fewer draws those and a pair across.
        private static readonly Vector2Int[] Block =
        {
            new Vector2Int(1, 1), new Vector2Int(2, 2), new Vector2Int(2, 1), new Vector2Int(1, 2),
            new Vector2Int(0, 1), new Vector2Int(3, 2), new Vector2Int(2, 0), new Vector2Int(1, 3),
            new Vector2Int(0, 2), new Vector2Int(3, 1), new Vector2Int(1, 0), new Vector2Int(2, 3)
        };
        private const float Cell = 13f;

        private readonly Vector3[] centres = new Vector3[Cards * 4];
        private Camera eye;
        private Material material;
        private Texture2D picture;
        private Mesh mesh;
        private Vector2Int at;
        private int seeded;
        private float shown;

        public static void Attach(Camera camera)
        {
            if (camera.GetComponent<DreamyBeams>() == null) camera.gameObject.AddComponent<DreamyBeams>().eye = camera;
        }

        private void LateUpdate()
        {
            Vector4 weather = Shader.GetGlobalVector("_Weather");
            Vector4 cave = Shader.GetGlobalVector("_CaveTurn");
            float wanted = Weather.Indoors || cave.w > .05f || PcLook.Dreaming ? 0f
                : Atmosphere.Beams * (1f - Mathf.Clamp01(weather.x + weather.z));
            shown = Mathf.MoveTowards(shown, wanted, Time.deltaTime * .5f);
            if (shown < .002f || !OnDemandRendering.willCurrentFrameRender) return;
            if (material == null) Make();
            Place(eye.transform.position);

            Vector4 sun = Shader.GetGlobalVector("_SunWay");
            material.SetVector("_Lean", new Vector3(sun.x * .75f, .66f, sun.y * .75f).normalized);
            Vector4 air = Shader.GetGlobalVector("_LookAir");
            Color tint = Color.Lerp(new Color(air.x, air.y, air.z), Color.white, .25f);
            tint.a = shown;
            material.SetVector("_Tint", tint);
            var how = new RenderParams(material)
            {
                camera = eye, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                worldBounds = new Bounds(eye.transform.position, Vector3.one * 100f)
            };
            Graphics.RenderMesh(how, mesh, 0, Matrix4x4.identity);
        }

        /// <summary>Move the cards only when the eye has gone over into another cell.</summary>
        private void Place(Vector3 from)
        {
            var now = new Vector2Int(Mathf.RoundToInt(from.x / Cell), Mathf.RoundToInt(from.z / Cell));
            if (now == at && seeded == Seed) return;
            at = now;
            seeded = Seed;
            for (int card = 0; card < Cards; card++)
            {
                int x = now.x - 2 + Block[card].x, z = now.y - 2 + Block[card].y;
                var centre = new Vector3((x + .5f + (Chance(x, z, 1) - .5f) * .4f) * Cell, 0f, (z + .5f + (Chance(x, z, 2) - .5f) * .4f) * Cell);
                for (int k = 0; k < 4; k++) centres[card * 4 + k] = centre;
            }
            mesh.vertices = centres;
            Offsets(now);
        }

        private readonly Vector2[] offsets = new Vector2[Cards * 4];
        private readonly Color[] colours = new Color[Cards * 4];

        /// <summary>Each shaft's own width, length and brightness, from its cell.</summary>
        private void Offsets(Vector2Int now)
        {
            for (int card = 0; card < Cards; card++)
            {
                int x = now.x - 2 + Block[card].x, z = now.y - 2 + Block[card].y;
                float half = 1.1f + 1.3f * Chance(x, z, 3), tall = 6f + 3f * Chance(x, z, 4), bright = .55f + .45f * Chance(x, z, 5);
                for (int k = 0; k < 4; k++)
                {
                    offsets[card * 4 + k] = new Vector2(k == 1 || k == 2 ? half : -half, k >= 2 ? tall : -tall);
                    colours[card * 4 + k] = new Color(1f, 1f, 1f, bright);
                }
            }
            mesh.uv2 = offsets;
            mesh.colors = colours;
        }

        private static float Chance(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)x * 1597334673u ^ (uint)z * 3812015801u ^ (uint)(Seed + salt * 7919) * 2654435761u;
                h = (h ^ (h >> 16)) * 1597334673u;
                return (h >> 8) / 16777216f;
            }
        }

        private void Make()
        {
            picture = new Texture2D(256, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            picture.SetPixelData(Painters.Ray().Mips(256, 256, 0)[0], 0);
            picture.Apply(false, true);
            material = new Material(Resources.Load<Shader>("Wisp")) { renderQueue = 3100 };
            material.SetTexture("_Picture", picture);
            material.SetFloat("_Dst", (float)BlendMode.One);
            material.SetFloat("_Slant", 1f);

            var uv = new Vector2[Cards * 4];
            // Every card is a see-through sheet to fill: fewer on a phone and in the browser.
            int drawn = PhoneLook.On ? 6 : Application.platform == RuntimePlatform.WebGLPlayer ? 8 : Cards;
            var indices = new int[drawn * 6];
            for (int card = 0; card < Cards; card++)
            {
                int first = card * 4;
                for (int k = 0; k < 4; k++) uv[first + k] = new Vector2(k == 1 || k == 2 ? 1 : 0, k >= 2 ? 1 : 0);
                if (card >= drawn) continue;
                int n = card * 6;
                indices[n] = first;
                indices[n + 1] = first + 3;
                indices[n + 2] = first + 2;
                indices[n + 3] = first;
                indices[n + 4] = first + 2;
                indices[n + 5] = first + 1;
            }
            mesh = new Mesh { name = "Beams" };
            mesh.MarkDynamic();
            mesh.vertices = centres;
            mesh.uv = uv;
            mesh.triangles = indices;
            seeded = Seed - 1; // place them now
        }

        private void OnDestroy()
        {
            Destroy(material);
            Destroy(mesh);
            Destroy(picture);
        }
    }
}

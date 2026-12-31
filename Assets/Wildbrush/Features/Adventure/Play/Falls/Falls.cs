using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The waterfall of mountain land: over the steepest drop within a walk of the cabin, with mist at its foot
    /// and a rush of water made in code that one hears long before one sees it.
    /// </summary>
    internal sealed class Falls : Part
    {
        private const float Hearing = 260f, Loudest = .5f, Step = 6f, Over = 10f;
        private GameObject thing;
        private Mesh mesh;
        private Material material;
        private AudioClip clip;
        private AudioSource source;
        private AudioLowPassFilter tone;
        private Vector3 foot, top;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("falls", 27, () => new Falls());

        public override void Begin()
        {
            WorldData world = Play.World;
            if (!world.Big || BigMaker.LandOf(world.Seed) != LandKind.Mountains) return;
            Shader shader = Resources.Load<Shader>("Waterfall");
            if (shader == null || !Drop(world.Afar(), out Vector3 lip, out Vector2 down)) return;
            top = lip;
            thing = new GameObject("Waterfall");
            thing.transform.SetParent(Play.Root, false);
            mesh = Shape(world.Afar(), lip, down);
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(shader);
            var renderer = thing.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            clip = Rush();
            source = thing.AddComponent<AudioSource>();
            tone = thing.AddComponent<AudioLowPassFilter>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.volume = 0f;
        }

        public override void Tick(float step)
        {
            if (source == null || Play.Camera == null) return;
            Vector3 to = foot - Play.Walker.Position;
            float far = to.magnitude, near = Mathf.Clamp01(1f - far / Hearing);
            float wanted = Application.isBatchMode ? 0f : Loudest * Mathf.Pow(near, 1.6f);
            source.volume = Mathf.MoveTowards(source.volume, wanted, step * .4f);
            source.panStereo = Vector3.Dot(Play.Camera.transform.right, to.normalized) * .7f * Mathf.Clamp01(far / 12f);
            // From afar only the low of it comes through.
            tone.cutoffFrequency = Mathf.Lerp(900f, 16000f, near * near * near);
            if (source.volume > 0f && !source.isPlaying) source.Play();
            else if (source.volume <= 0f && source.isPlaying) source.Stop();
        }

        /// <summary>Where it falls from and to, if this land has one.</summary>
        internal bool Stands(out Vector3 lip, out Vector3 pool)
        {
            lip = top;
            pool = foot;
            return thing != null;
        }

        public override void End()
        {
            if (thing != null) Object.Destroy(thing);
            Object.Destroy(mesh);
            Object.Destroy(material);
            Object.Destroy(clip);
        }

        /// <summary>The highest drop over ten metres that lies a little way from the cabin, the nearer the better.</summary>
        private static bool Drop(WorldData world, out Vector3 lip, out Vector2 down)
        {
            lip = default;
            down = default;
            float homeX = 0f, homeZ = 0f;
            if (Spots.First(world, PlaceType.Cabin, out MapPlace cabin)) (homeX, homeZ) = (cabin.X, cabin.Z);
            float best = float.MinValue;
            for (float z = homeZ - 420f; z <= homeZ + 420f; z += Step)
            for (float x = homeX - 420f; x <= homeX + 420f; x += Step)
            {
                float from = new Vector2(x - homeX, z - homeZ).magnitude;
                if (from < 70f || from > 420f || new Vector2(x, z).magnitude > world.WalkRadius - 20f) continue;
                float high = world.Height(x, z);
                if (high < WorldData.WaterLevel + 6f) continue;
                for (int turn = 0; turn < 8; turn++)
                {
                    float a = turn * Mathf.PI / 4f;
                    var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float drop = high - world.Height(x + way.x * Over, z + way.y * Over);
                    float score = drop - from * .03f;
                    if (drop < 6f || score <= best) continue;
                    best = score;
                    lip = new Vector3(x, high, z);
                    down = way;
                }
            }
            return best > float.MinValue;
        }

        /// <summary>The sheet hangs as thrown water does and never goes under the rock; the puffs lie at its foot.</summary>
        private Mesh Shape(WorldData world, Vector3 lip, Vector2 down)
        {
            const int along = 24, across = 4, puffs = 14;
            const float back = 3f, forth = 13f;
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            var side = new Vector2(-down.y, down.x);
            float bottom = world.Height(lip.x + down.x * forth, lip.z + down.y * forth), drop = lip.y - bottom, run = 0f;
            Vector3 last = default;
            for (int i = 0; i <= along; i++)
            {
                float d = Mathf.Lerp(-back, forth, i / (float)along), t = Mathf.Clamp01(d / forth);
                float wide = Mathf.Lerp(3.2f, 5.4f, t), thrown = d <= 0f ? world.Height(lip.x + down.x * d, lip.z + down.y * d) : lip.y - drop * t * t;
                Vector3 middle = default;
                for (int j = 0; j <= across; j++)
                {
                    float off = (j / (float)across - .5f) * wide;
                    float x = lip.x + down.x * d + side.x * off, z = lip.z + down.y * d + side.y * off;
                    var at = new Vector3(x, Mathf.Max(world.Height(x, z) + .35f, thrown), z);
                    if (j == across / 2) middle = at;
                    points.Add(at);
                }
                if (i > 0) run += Vector3.Distance(middle, last);
                last = middle;
                for (int j = 0; j <= across; j++)
                {
                    uvs.Add(new Vector2(j / (float)across, run));
                    colours.Add(new Color(0f, 0f, 0f, 0f));
                }
                if (i == 0) continue;
                for (int j = 0; j < across; j++)
                {
                    int a = (i - 1) * (across + 1) + j, b = a + across + 1;
                    triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
            foot = new Vector3(last.x, Mathf.Max(last.y, WorldData.WaterLevel), last.z);
            var random = new System.Random(world.Seed);
            for (int n = 0; n < puffs; n++)
            {
                float off = ((float)random.NextDouble() - .5f) * 5.5f, out_ = ((float)random.NextDouble() - .3f) * 3.5f;
                var centre = foot + new Vector3(side.x * off + down.x * out_, .3f, side.y * off + down.y * out_);
                var colour = new Color(0f, n / (float)puffs, Mathf.Lerp(.15f, .3f, (float)random.NextDouble()), 1f);
                int first = points.Count;
                foreach (Vector2 corner in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(1, 1) })
                {
                    points.Add(centre);
                    uvs.Add(corner);
                    colours.Add(colour);
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            }
            var made = new Mesh { name = "waterfall" };
            made.SetVertices(points);
            made.SetUVs(0, uvs);
            made.SetColors(colours);
            made.SetTriangles(triangles, 0);
            made.RecalculateBounds();
            // The puffs are widened in the shader, so the box is widened here.
            Bounds box = made.bounds;
            box.Expand(10f);
            made.bounds = box;
            return made;
        }

        /// <summary>Four seconds of falling water that loop: a low roar under a hiss.</summary>
        private static AudioClip Rush()
        {
            const int rate = 22050, length = rate * 4, seam = rate / 2;
            var noise = new float[length + seam];
            var random = new System.Random(11);
            float low = 0f, mid = 0f;
            for (int i = 0; i < noise.Length; i++)
            {
                float white = (float)random.NextDouble() * 2f - 1f;
                low += (white - low) * .035f;
                mid += (white - mid) * .35f;
                noise[i] = low * 2.4f + (mid - low) * .45f;
            }
            var data = new float[length];
            for (int i = 0; i < length; i++)
            {
                // The end runs over into the beginning, so there is no click where it comes round.
                float share = Mathf.Clamp01(i / (float)seam);
                float value = i < seam ? noise[i] * Mathf.Sqrt(share) + noise[length + i] * Mathf.Sqrt(1f - share) : noise[i];
                data[i] = Mathf.Clamp(value, -1f, 1f);
            }
            AudioClip made = AudioClip.Create("waterfall", length, 1, rate, false);
            made.SetData(data, 0);
            return made;
        }
    }
}

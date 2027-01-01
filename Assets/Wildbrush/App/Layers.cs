#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// Started only by <c>-layers folder -only place [-seed n]</c> (tools/layers.sh runs the places one by one): brings
    /// a scene to its moment, stops time, and takes the same view with the near plane at one distance after another,
    /// with the distance of every pixel. From these it writes layers that move apart, and <c>layers.json</c>.
    /// Then the game quits. No words, no interface; silent.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    internal sealed partial class Layers : MonoBehaviour
    {
        /// <summary>Real seconds to reach the moment.</summary>
        private const float Longest = 900f;

        [Serializable]
        private sealed class Layer
        {
            public string file, picture, distances;
            /// <summary>Metres along the view; 1000000 is the sky.</summary>
            public float from, to, near;
        }

        [Serializable]
        private sealed class View
        {
            public string name;
            public int width, height, innerX, innerY, innerWidth, innerHeight;
            public float margin = LayerRules.Margin;
            /// <summary>Degrees top to bottom of the whole picture and of the part asked for; how far the middle is moved
            /// to the right, as a tangent.</summary>
            public float fov, innerFov, shift, far;
            public Vector3 position, rotation;
            public float[] cuts;
            /// <summary>Stacked layers against the full picture, in steps of 255.</summary>
            public int diffMax;
            public float diffMean;
            /// <summary>The full picture against one taken again at the end: 0 when all stood still.</summary>
            public float moved;
            /// <summary>Where a cut picture shows what the full one shows, how far apart they are, the mean.</summary>
            public float seam;
            /// <summary>Pixels of ground where the scroll opens a hole, and their share of the ground.</summary>
            public int holes;
            public float holeShare;
            public List<Layer> layers = new List<Layer>(); // back to front
        }

        [Serializable]
        private sealed class Place
        {
            public string place, why = "";
            public bool ok;
            public int seed;
            public float moment;
            public List<View> views = new List<View>();
            public List<string> errors = new List<string>();
        }

        [Serializable]
        private sealed class Report
        {
            public string order = "layers are listed back to front; files lie under the folder of this file";
            public List<Place> places = new List<Place>();
        }

        private readonly Place place = new Place();
        private StudioScreen studio;
        private Kit kit;
        private Camera view;
        private string folder, work;
        private bool capturing, over;
        private float began;
        private Vector3 eye;
        private Quaternion look;
        private View framed;

        public static void Begin(StudioScreen studio, Kit kit, Camera camera, string folder, string only, string number)
        {
            var layers = studio.gameObject.AddComponent<Layers>();
            layers.studio = studio;
            layers.kit = kit;
            layers.view = camera;
            layers.folder = folder;
            layers.began = Time.realtimeSinceStartup;
            Directory.CreateDirectory(folder);
            Application.logMessageReceived += layers.Log;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
            Scripted.TakeOver();
            studio.Quiet = true;
            layers.Run(only, number);
        }

        private void Run(string only, string number)
        {
            place.place = only ?? "";
            if (!Places.TryGetValue(place.place, out Spec spec))
            {
                Fail($"-only names one place a run (tools/layers.sh takes all): {string.Join(", ", Places.Keys)}");
                return;
            }
            if (!int.TryParse(number, out int seed)) seed = spec.Seed;
            place.seed = seed;
            place.moment = spec.Moment;
            // Written at once, so that a run that dies leaves a reason.
            place.why = "the run did not finish";
            Save();
            place.why = "";
            work = Path.Combine(folder, "work", place.place);
            Directory.CreateDirectory(work);
            try { spec.Stage(this, spec, seed); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail(e.Message);
            }
        }

        private void Update()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
            if (!over && !capturing && Time.realtimeSinceStartup - began > Longest) Fail("the moment was never reached");
        }

        private void LateUpdate()
        {
            // After the game and the director have placed the camera.
            if (framed == null) return;
            view.transform.SetPositionAndRotation(eye, look);
            view.fieldOfView = framed.fov;
        }

        private void Fail(string why)
        {
            if (over) return;
            place.why = why;
            End();
        }

        private void End()
        {
            over = true;
            Save();
            Time.timeScale = 1f;
            Application.Quit();
        }

        private void Log(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (place.errors.Count < 30) place.errors.Add(message.Split('\n')[0]);
        }

        private void Save()
        {
            string file = Path.Combine(folder, "layers.json");
            try
            {
                Report report = File.Exists(file) ? JsonUtility.FromJson<Report>(File.ReadAllText(file)) : null;
                report = report ?? new Report();
                report.places.RemoveAll(p => p.place == place.place);
                report.places.Add(place);
                File.WriteAllText(file, JsonUtility.ToJson(report, true));
            }
            catch (Exception e) { Debug.LogWarning("layers: layers.json not written: " + e.Message); }
        }

        private void OnDestroy() => Application.logMessageReceived -= Log;

        // ---- the pictures ----

        /// <summary>The moment has come: stop everything and take the layers.</summary>
        private IEnumerator Take(Spec spec)
        {
            if (capturing || over) yield break;
            capturing = true;
            Time.timeScale = 0f;
            // The day's player would walk on, by the real clock, under the pictures.
            if (day != null) AutoRun.Halt(studio);
            // By hand, so that a fault in here is written down and ends the run.
            IEnumerator all = All(spec);
            while (true)
            {
                object step;
                try
                {
                    if (!all.MoveNext()) break;
                    step = all.Current;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Fail(e.Message);
                    yield break;
                }
                yield return step;
            }
            if (over) yield break;
            place.ok = place.views.Count == 2;
            foreach (View one in place.views)
                if (one.holeShare > LayerRules.MostHoles)
                {
                    place.ok = false;
                    place.why = $"{one.name}: the scroll opens holes in the ground ({one.holeShare:P2})";
                }
            End();
        }

        private IEnumerator All(Spec spec)
        {
            for (int i = 0; i < 3; i++) yield return null;
            // After every LateUpdate, where the director has had its say.
            yield return new WaitForEndOfFrame();
            eye = view.transform.position;
            look = view.transform.rotation;
            float fov = view.fieldOfView, near = view.nearClipPlane, far = view.farClipPlane;
            bool msaa = view.allowMSAA;
            // Double size and scaled down does the smoothing; the distances must not be a mix of two.
            view.allowMSAA = false;
            LayerDepth depth = LayerDepth.Attach(view);
            for (int shape = 0; shape < 2 && !over; shape++)
                yield return Shape(spec, shape == 1, fov, near, far, depth);
            depth.Size(0, 0);
            view.targetTexture = null;
            view.allowMSAA = msaa;
            view.nearClipPlane = near;
            view.fieldOfView = fov;
            view.ResetProjectionMatrix();
            view.ResetAspect();
            framed = null;
        }

        private IEnumerator Shape(Spec spec, bool upright, float fov, float near, float far, LayerDepth depth)
        {
            var shape = new View
            {
                name = upright ? "upright" : "wide",
                innerWidth = upright ? 1080 : 2560, innerHeight = upright ? 1920 : 1440,
                far = far, position = eye, rotation = look.eulerAngles
            };
            shape.innerX = Mathf.RoundToInt(shape.innerWidth * LayerRules.Margin);
            shape.innerY = Mathf.RoundToInt(shape.innerHeight * LayerRules.Margin);
            shape.width = shape.innerWidth + shape.innerX * 2;
            shape.height = shape.innerHeight + shape.innerY * 2;
            float wide = Mathf.Tan(fov * Mathf.Deg2Rad / 2f);
            // Upright is the same view from the same spot, cut out where the main thing is.
            float inner = upright ? wide * spec.Tall : wide;
            shape.shift = upright ? spec.Shift * 2f * wide * 16f / 9f : 0f;
            float tall = inner * (1f + 2f * LayerRules.Margin);
            shape.innerFov = Mathf.Atan(inner) * 2f * Mathf.Rad2Deg;
            shape.fov = Mathf.Atan(tall) * 2f * Mathf.Rad2Deg;
            framed = shape;

            int w = shape.width * 2, h = shape.height * 2;
            var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            view.targetTexture = target;
            depth.Size(w, h);
            var colour = new Texture2D(w, h, TextureFormat.RGB24, false);
            var metres = new Texture2D(w, h, TextureFormat.RFloat, false, true);
            string where = Path.Combine(folder, place.place, shape.name);
            Directory.CreateDirectory(where);
            string relative = place.place + "/" + shape.name + "/";

            Color32[] picture = null;
            float[] distance = null;
            IEnumerator Shoot(float from)
            {
                Lens(shape, tall, from, far);
                int taken = depth.Taken;
                for (int i = 0; i < 4; i++) yield return null;
                yield return new WaitForEndOfFrame();
                if (depth.Taken == taken) throw new InvalidOperationException("no distances were written");
                RenderTexture.active = target;
                colour.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                colour.Apply();
                RenderTexture.active = depth.Target;
                metres.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                metres.Apply();
                RenderTexture.active = null;
                picture = colour.GetPixels32();
                distance = metres.GetRawTextureData<float>().ToArray();
            }

            // The land and the levels of detail settle to the new lens.
            Lens(shape, tall, near, far);
            for (int i = 0; i < 20; i++) yield return null;
            yield return Shoot(near);
            Color32[] full = picture;
            float[] fullDistance = distance;
            Color32[] small = LayerRules.Half(full, w, h);
            Png(Path.Combine(where, "full.png"), small, shape.width, shape.height, false);
            Exr(Path.Combine(where, "full-distance.exr"), fullDistance, w, h);

            var ground = new Ground(studio, eye);
            var sight = new Sight(eye, look, shape.shift, tall * shape.width / shape.height, tall, w, h);
            float[] cuts = upright ? spec.UprightCuts ?? spec.Cuts : spec.Cuts;
            if (cuts == null) cuts = LayerRules.CutsByThings(Stands(ground, sight, fullDistance), Trunks(sight));
            // Nothing much stands here: by the gaps in all that is seen.
            if (cuts.Length == 0) cuts = LayerRules.Cuts(fullDistance);
            if (cuts.Length == 0) throw new InvalidOperationException("nothing but sky, or all at one distance: no cuts");
            shape.cuts = cuts;

            // The sky, then the bands from the farthest to the nearest.
            var stacked = new Color32[shape.width * shape.height];
            var made_ = new List<Color32[]>();
            var froms = new List<float>();
            double seam = 0;
            long seen = 0;
            for (int band = cuts.Length + 1; band >= 0; band--)
            {
                bool sky = band == cuts.Length + 1;
                float from = sky ? LayerRules.Sky : band == 0 ? 0f : cuts[band - 1];
                float to = sky || band == cuts.Length ? LayerRules.Sky : cuts[band];
                float plane = sky ? far * .999f : band == 0 ? near : Mathf.Max(near, from * LayerRules.Overlap);
                int number = shape.layers.Count + 1;
                var layer = new Layer
                {
                    file = $"{relative}layer-{number}.png",
                    picture = band == 0 ? relative + "full.png" : $"{relative}picture-{number}.png",
                    distances = band == 0 ? relative + "full-distance.exr" : $"{relative}distance-{number}.exr",
                    from = from, to = to, near = plane
                };
                if (band == 0)
                {
                    picture = full;
                    distance = fullDistance;
                }
                else
                {
                    // Cut where the band begins: what lies behind the nearer things.
                    float exact = sky ? plane : from;
                    yield return Shoot(exact);
                    Color32[] behind = picture;
                    float[] behindDistance = distance;
                    if (!sky)
                    {
                        for (int i = 0; i < behind.Length; i += 5)
                        {
                            if (fullDistance[i] < from || fullDistance[i] >= LayerRules.Sky * .5f) continue;
                            seam += Math.Abs(behind[i].r - full[i].r) + Math.Abs(behind[i].g - full[i].g) + Math.Abs(behind[i].b - full[i].b);
                            seen++;
                        }
                        // And cut nearer: the ground that goes on under the nearer layer.
                        yield return Shoot(plane);
                        GoOn(ground, sight, fullDistance, from, behind, behindDistance, picture, distance);
                        picture = behind;
                        distance = behindDistance;
                    }
                    Png(Path.Combine(folder, layer.picture), LayerRules.Half(picture, w, h), shape.width, shape.height, false);
                    Exr(Path.Combine(folder, layer.distances), distance, w, h);
                }
                Color32[] made = LayerRules.Layer(full, fullDistance, picture, distance, w, h, from, to, sky);
                Png(Path.Combine(folder, layer.file), made, shape.width, shape.height, true);
                if (sky) Array.Copy(made, stacked, made.Length);
                else LayerRules.Over(stacked, made);
                made_.Add(made);
                froms.Add(sky ? LayerRules.Sky : from);
                shape.layers.Add(layer);
                yield return null;
            }
            LayerRules.Differ(stacked, small, out shape.diffMax, out shape.diffMean);
            shape.seam = seen == 0 ? 0f : (float)(seam / (3.0 * seen));
            float[] smallDistance = LayerRules.Half(fullDistance, w, h);
            bool[] level = Level(ground, sight, smallDistance, shape.width, shape.height);
            shape.holes = LayerRules.Holes(made_, froms, smallDistance, level, shape.width, shape.height, out int looked);
            shape.holeShare = looked == 0 ? 0f : shape.holes / (float)looked;
            yield return Shoot(near);
            LayerRules.Differ(LayerRules.Half(picture, w, h), small, out _, out shape.moved);
            Png(Path.Combine(where, "stacked.png"), stacked, shape.width, shape.height, false);

            place.views.Add(shape);
            Save();
            view.targetTexture = null;
            target.Release();
            Destroy(target);
            Destroy(colour);
            Destroy(metres);
        }

        /// <summary>The lens of this picture, with only its near plane where it is asked.</summary>
        private void Lens(View shape, float tall, float near, float far)
        {
            float across = tall * shape.width / shape.height;
            view.nearClipPlane = near;
            view.farClipPlane = far;
            view.fieldOfView = shape.fov;
            view.aspect = (float)shape.width / shape.height;
            view.projectionMatrix = Matrix4x4.Frustum((shape.shift - across) * near, (shape.shift + across) * near, -tall * near, tall * near, near, far);
        }

        private static void Png(string path, Color32[] pixels, int width, int height, bool clear)
        {
            var image = new Texture2D(width, height, clear ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            image.SetPixels32(pixels);
            File.WriteAllBytes(path, image.EncodeToPNG());
            Destroy(image);
        }

        /// <summary>Float metres at the size of the pictures.</summary>
        private static void Exr(string path, float[] distance, int width, int height)
        {
            var image = new Texture2D(width / 2, height / 2, TextureFormat.RFloat, false, true);
            image.SetPixelData(LayerRules.Half(distance, width, height), 0);
            File.WriteAllBytes(path, image.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat | Texture2D.EXRFlags.CompressZIP));
            Destroy(image);
        }
    }
}
#endif

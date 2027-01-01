#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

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
            /// <summary>Degrees top to bottom of the whole picture and of the part asked for; degrees the eye is turned
            /// to the right.</summary>
            public float fov, innerFov, turn, far;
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
            /// <summary>Of what is near, the share that is burnt out.</summary>
            public float burnt;
            /// <summary>Share of the picture that shows what it is of, -1 when it is of the whole view; and the
            /// share that stands right before the eye.</summary>
            public float subject = -1f, near;
            public List<Layer> layers = new List<Layer>(); // back to front
        }

        [Serializable]
        private sealed class Place
        {
            public string place, why = "";
            /// <summary>The side of the wide picture left quiet for words, "left" or "right"; empty when the
            /// picture has no one main thing.</summary>
            public string quiet = "";
            /// <summary>Of the main thing drawn alone, the share that the picture shows; -1 when not counted.</summary>
            public float seen = -1f;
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

        private Place place = new Place();
        private StudioScreen studio;
        private Kit kit;
        private Camera view;
        private string folder, work;
        private bool capturing, over;
        private float began;
        private Vector3 eye;
        private Quaternion look, aimed;
        private View framed;
        private Spec own;
        private float? turned, uprightFov;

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
            if (Said("-jobs") != null)
            {
                StartCoroutine(Jobs(Said("-jobs")));
                return;
            }
            place.place = only ?? "";
            if (!Places.TryGetValue(place.place, out Spec spec))
            {
                Fail($"-only names one place a run (tools/layers.sh takes all): {string.Join(", ", Places.Keys)}");
                return;
            }
            if (!int.TryParse(number, out int seed)) seed = spec.Seed;
            place.seed = seed;
            try { Switches(spec); }
            catch (Exception e)
            {
                Fail(e.Message);
                return;
            }
            own = spec;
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

        private static string Said(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        /// <summary>The switches for tuning without a build, over what the place has.</summary>
        private void Switches(Spec spec)
        {
            float? Number(string name)
            {
                string said = Said(name);
                if (said == null) return null;
                if (float.TryParse(said, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) return value;
                throw new ArgumentException($"{name} takes a number, not {said}");
            }
            spec.Hour = Number("-hour") ?? spec.Hour;
            spec.Moment = Number("-moment") ?? spec.Moment;
            turned = Number("-turn");
            uprightFov = Number("-fov");
            string weather = Said("-weather");
            if (weather != null)
            {
                if (Array.IndexOf(new[] { "mist", "rain", "wind", "after", "clear" }, weather) < 0)
                    throw new ArgumentException("-weather is mist, rain, wind, after or clear, not " + weather);
                spec.Weather = weather;
            }
            string cuts = Said("-cuts");
            if (cuts != null)
            {
                string[] each = cuts.Split(',');
                spec.Cuts = new float[each.Length];
                for (int i = 0; i < each.Length; i++)
                    if (!float.TryParse(each[i], NumberStyles.Float, CultureInfo.InvariantCulture, out spec.Cuts[i])
                        || spec.Cuts[i] <= (i == 0 ? 0f : spec.Cuts[i - 1]))
                        throw new ArgumentException("-cuts takes rising metres with commas, not " + cuts);
                spec.UprightCuts = null;
            }
        }

        private void Update()
        {
            // The place's own sky, or the asked one, over whatever the scene sets.
            if (own != null && !over)
            {
                if (own.Hour.HasValue)
                {
                    studio.World.Hour = own.Hour.Value;
                    studio.World.Stopped = true;
                }
                if (own.Weather != null) WeatherPart.Forced = own.Weather;
            }
            AudioListener.volume = 0f;
            AudioListener.pause = true;
            stage?.Tick();
            if (!over && !capturing && Time.realtimeSinceStartup - began > (job == null ? Longest : LongestJob)) Fail("the moment was never reached");
        }

        private void LateUpdate()
        {
            // After the game and the director have placed the camera.
            // A world without an adventure has no weather of its own: only the mist is laid over it.
            if (own != null && own.Weather != null && studio.Walker != null && day == null && friends == null && job == null)
                Atmosphere.Thick(own.Weather == "mist" ? 1f : 0f);
            if (framed == null)
            {
                // A staged scene has its own eye, which the walker's is not.
                if (stage != null && !over)
                {
                    view.transform.SetPositionAndRotation(stage.Eye, Quaternion.LookRotation(stage.At - stage.Eye));
                    view.fieldOfView = stage.Fov;
                }
                return;
            }
            view.transform.SetPositionAndRotation(eye, aimed);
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
            // With a list of jobs the next one follows.
            if (job == null) Application.Quit();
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
                if (one.burnt > LayerRules.MostBurnt)
                {
                    place.ok = false;
                    place.why = $"{one.name}: burnt out, {one.burnt:P1} of what is near is flat near-white or yellow";
                }
            foreach (View one in place.views)
                if (one.holeShare > LayerRules.MostHoles * (job == null ? 1f : 2f))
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
            if (job != null) look = Aside(fov);
            // Double size and scaled down does the smoothing; the distances must not be a mix of two.
            view.allowMSAA = false;
            LayerDepth depth = Depth();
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
                far = far, position = eye
            };
            shape.innerX = Mathf.RoundToInt(shape.innerWidth * LayerRules.Margin);
            shape.innerY = Mathf.RoundToInt(shape.innerHeight * LayerRules.Margin);
            shape.width = shape.innerWidth + shape.innerX * 2;
            shape.height = shape.innerHeight + shape.innerY * 2;
            float wide = Mathf.Tan(fov * Mathf.Deg2Rad / 2f);
            // Upright is the same view from the same spot, cut out where the main thing is.
            float inner = wide, turn = 0f;
            if (upright)
            {
                inner = wide * spec.Tall;
                turn = spec.Turn;
                Hold(spec, ref turn, ref inner);
                turn = turned ?? turn;
                if (uprightFov.HasValue) inner = Mathf.Tan(uprightFov.Value * Mathf.Deg2Rad / 2f);
            }
            aimed = Quaternion.AngleAxis(turn, Vector3.up) * look;
            shape.turn = turn;
            shape.rotation = aimed.eulerAngles;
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
            shape.burnt = LayerRules.Burnt(small, LayerRules.Half(fullDistance, w, h), shape.width, shape.height);
            Exr(Path.Combine(where, "full-distance.exr"), fullDistance, w, h);

            var ground = new Ground(studio, eye);
            var sight = new Sight(eye, aimed, tall * shape.width / shape.height, tall, w, h);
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
            // A staged scene counts only what stands out: a patch, not the specks between blades of grass.
            shape.holes = LayerRules.Holes(made_, froms, small, smallDistance, level, shape.width, shape.height, out int looked, job == null ? 0 : 13);
            shape.holeShare = looked == 0 ? 0f : shape.holes / (float)looked;
            Seen(shape, ground, sight.Sized(shape.width, shape.height), smallDistance);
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

        /// <summary>
        /// Turn the upright view to the middle of what it must hold, and widen it until all of that is in: the friends
        /// from feet to head, each with room to both sides, and the lighthouse where asked.
        /// </summary>
        private void Hold(Spec spec, ref float turn, ref float inner)
        {
            var points = new List<Vector3>();
            Vector3 side = look * Vector3.right;
            var feet = new List<Vector3>();
            if (friends != null && spec.Holds > 0f) friends.Stood(feet);
            if (stage != null && stage.SubjectSize > 0f)
                foreach (float to in new[] { -stage.SubjectSize, stage.SubjectSize })
                    points.Add(stage.Subject + side * to);
            else if (feet.Count == 0) return;
            foreach (Vector3 at in feet)
            foreach (float to in new[] { -spec.Holds, spec.Holds })
            {
                points.Add(at + side * to);
                points.Add(at + side * to + Vector3.up * 1.9f);
            }
            if (spec.Tower)
                foreach (Thing thing in studio.World.Things)
                    if (thing.Kind == ThingKind.Lighthouse)
                    {
                        var foot = new Vector3(thing.X, studio.World.Height(thing.X, thing.Z) + 4f, thing.Z);
                        points.Add(foot - side * 3f);
                        points.Add(foot + side * 3f);
                    }
            // Sideways angles from the way the wide picture looks.
            Quaternion back = Quaternion.Inverse(look);
            float left = float.MaxValue, right = float.MinValue;
            foreach (Vector3 point in points)
            {
                Vector3 v = back * (point - eye);
                float angle = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                left = Mathf.Min(left, angle);
                right = Mathf.Max(right, angle);
            }
            turn = (left + right) * .5f;
            Quaternion onto = Quaternion.Inverse(Quaternion.AngleAxis(turn, Vector3.up) * look);
            float need = inner;
            foreach (Vector3 point in points)
            {
                Vector3 v = onto * (point - eye);
                if (v.z < .5f) continue;
                // A tenth of room round them; upright is 9 wide to 16 high.
                need = Mathf.Max(need, Mathf.Abs(v.x / v.z) * 1.1f * 16f / 9f, Mathf.Abs(v.y / v.z) * 1.1f);
            }
            // Wider than this bends the picture out of shape.
            inner = Mathf.Min(need, Mathf.Tan(45f * Mathf.Deg2Rad));
            // A staged main thing stands a little off the middle, on the same side as in the wide picture.
            if (place.quiet.Length > 0)
                turn -= (place.quiet == "left" ? 1f : -1f) * Mathf.Atan(inner * 9f / 16f * .22f) * Mathf.Rad2Deg;
        }

        /// <summary>The lens of this picture, with only its near plane where it is asked.</summary>
        private void Lens(View shape, float tall, float near, float far)
        {
            float across = tall * shape.width / shape.height;
            view.nearClipPlane = near;
            view.farClipPlane = far;
            view.fieldOfView = shape.fov;
            view.aspect = (float)shape.width / shape.height;
            view.projectionMatrix = Matrix4x4.Frustum(-across * near, across * near, -tall * near, tall * near, near, far);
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

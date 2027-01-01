using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// Where the grass round the eye lies down and which way: a picture of 40 m of ground, drawn by one pass a frame
    /// (no second camera). Whatever treads on grass says so with <see cref="Press"/> or <see cref="Follow"/>.
    /// Read by Resources/GrassMotion.hlsl, which also moves the grass in the wind. Off, nothing is made and
    /// nothing is drawn differently.
    /// </summary>
    public static class GrassTrail
    {
        private const int Most = 64;
        private static bool on;
        private static Driver driver;
        private static readonly Vector4[] lines = new Vector4[Most], kinds = new Vector4[Most];
        private static int count;
        private static readonly Dictionary<int, Vector3> last = new Dictionary<int, Vector3>();

        /// <summary>The height of the ground at x, z, so that grass pressed on a slope lies along it.</summary>
        public static Func<float, float, float> Ground;

        /// <summary>The switch of the whole of it: living wind and the trail. For a computer at "auto" and "fine".</summary>
        public static bool On
        {
            get => on;
            set
            {
                if (on == value) return;
                on = value;
                count = 0;
                last.Clear();
                Shader.SetGlobalFloat("_GrassMotion", value ? 1f : 0f);
                if (value)
                {
                    var holder = new GameObject("Grass trail") { hideFlags = HideFlags.HideAndDontSave };
                    UnityEngine.Object.DontDestroyOnLoad(holder);
                    driver = holder.AddComponent<Driver>();
                }
                else if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            }
        }

        /// <summary>
        /// Something stands at <paramref name="at"/> and came by <paramref name="way"/> since the last frame. The grass
        /// within <paramref name="width"/> metres goes down by <paramref name="depth"/> (1 flat), along the way and aside.
        /// </summary>
        public static void Press(Vector3 at, Vector3 way, float width, float depth)
        {
            if (!on || count >= Most) return;
            float gx = 0f, gz = 0f;
            if (Ground != null)
            {
                gx = (Ground(at.x + .4f, at.z) - Ground(at.x - .4f, at.z)) / .8f;
                gz = (Ground(at.x, at.z + .4f) - Ground(at.x, at.z - .4f)) / .8f;
            }
            lines[count] = new Vector4(at.x - way.x, at.z - way.z, at.x, at.z);
            kinds[count] = new Vector4(width, depth, Mathf.Clamp(gx, -2f, 2f), Mathf.Clamp(gz, -2f, 2f));
            count++;
        }

        /// <summary><see cref="Press"/> for one who comes again every frame under the same number: the way is remembered.</summary>
        public static void Follow(int who, Vector3 at, float width, float depth)
        {
            if (!on) return;
            Vector3 way = last.TryGetValue(who, out Vector3 was) ? at - was : Vector3.zero;
            // Set down somewhere else: no stripe across the land.
            if (way.sqrMagnitude > 4f) way = Vector3.zero;
            last[who] = at;
            Press(at, way, width, depth);
        }

        private sealed class Driver : MonoBehaviour
        {
            private RenderTexture front, back;
            private Material paint;
            private int cornerX, cornerZ;
            private bool begun;

            private void LateUpdate()
            {
                Camera eye = Camera.main;
                if (eye == null || !Made()) { count = 0; return; }
                int x = GrassTrailRules.Corner(eye.transform.position.x), z = GrassTrailRules.Corner(eye.transform.position.z);
                int shiftX = begun ? x - cornerX : GrassTrailRules.Side, shiftZ = begun ? z - cornerZ : 0;
                float dt = Mathf.Min(Time.deltaTime, .1f);
                // A pause with the eye at rest: the picture is left as it is.
                if (begun && dt <= 0f && shiftX == 0 && shiftZ == 0) { count = 0; return; }
                // Only what touches the window is drawn.
                int kept = 0;
                float x0 = x * GrassTrailRules.Pixel, z0 = z * GrassTrailRules.Pixel;
                for (int i = 0; i < count && dt > 0f; i++)
                {
                    float px = lines[i].z - x0, pz = lines[i].w - z0;
                    if (px < -2f || pz < -2f || px > GrassTrailRules.Across + 2f || pz > GrassTrailRules.Across + 2f) continue;
                    lines[kept] = lines[i];
                    kinds[kept] = kinds[i];
                    kept++;
                }
                paint.SetVectorArray("_Lines", lines);
                paint.SetVectorArray("_Kinds", kinds);
                paint.SetInt("_Stamps", kept);
                paint.SetVector("_Step", new Vector4(shiftX, shiftZ, dt, 0f));
                paint.SetVector("_Where", new Vector4(x0, z0, GrassTrailRules.Pixel, GrassTrailRules.Side));
                paint.SetVector("_Times", new Vector4(GrassTrailRules.Hold, GrassTrailRules.Rise, 0f, 0f));
                RenderTexture before = RenderTexture.active;
                Graphics.Blit(front, back, paint);
                RenderTexture.active = before;
                (front, back) = (back, front);
                (cornerX, cornerZ, begun, count) = (x, z, true, 0);
                Shader.SetGlobalTexture("_TrailMap", front);
                Shader.SetGlobalVector("_TrailRect", new Vector4(x0, z0, 1f / GrassTrailRules.Across, 1f));
            }

            private bool Made()
            {
                if (paint == null)
                {
                    Shader shader = Resources.Load<Shader>("GrassTrail");
                    if (shader == null) return false;
                    paint = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                }
                if (front != null && front.IsCreated()) return true;
                front = Picture();
                back = Picture();
                begun = false;
                return true;
            }

            private static RenderTexture Picture()
            {
                var map = new RenderTexture(GrassTrailRules.Side, GrassTrailRules.Side, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "Grass trail", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
                };
                map.Create();
                return map;
            }

            private void OnDestroy()
            {
                Shader.SetGlobalVector("_TrailRect", Vector4.zero);
                if (front != null) front.Release();
                if (back != null) back.Release();
                if (paint != null) Destroy(paint);
            }
        }
    }
}

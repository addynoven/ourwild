using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Object = UnityEngine.Object;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// A few dark fish under the surface round the float, slow and in no hurry. One of them, the guest, comes to
    /// look at the bait, and is the one that fights. The water is an opaque sheet, so they are drawn by the sea
    /// fish's shader, which knows how to show what is under it.
    /// </summary>
    internal sealed class FishBelow
    {
        private const int Fish = 6;
        private const float Shown = .72f;

        private struct Swimmer
        {
            public Vector3 At;
            public float Heading, Length, Round, Speed, Phase, Beat, Shown, Turn;
        }

        private readonly AdventurePlay play;
        private readonly Waters waters;
        private readonly Material material;
        private readonly Mesh mesh;
        private readonly MeshRenderer shown;
        private readonly Swimmer[] fish = new Swimmer[Fish];
        private readonly List<Vector4> place = new List<Vector4>(), body = new List<Vector4>(), look = new List<Vector4>();
        private readonly int verts;
        private Vector3 middle;
        private float time, startled, wetAt;
        private readonly bool[] wet = new bool[Fish];

        /// <summary>0 the guest swims with the others, 1 it is at the bait.</summary>
        public float Interest;

        public FishBelow(AdventurePlay play, Waters waters)
        {
            this.play = play;
            this.waters = waters;
            List<Vector3> strip = SeaCreatures.FishStripVertices();
            verts = strip.Count;
            var points = new List<Vector3>(verts * Fish);
            for (int i = 0; i < Fish; i++) points.AddRange(strip);
            for (int i = 0; i < points.Count; i++)
            {
                place.Add(default);
                body.Add(default);
                look.Add(default);
            }
            mesh = new Mesh { name = "Fish below" };
            mesh.MarkDynamic();
            mesh.SetVertices(points);
            mesh.SetIndices(SeaCreatures.FishIndices(Fish), MeshTopology.Triangles, 0);
            material = new Material(Shader.Find("Wildbrush/Fish"));
            shown = Kit.Show(play.Root, "Fish below", mesh, material).GetComponent<MeshRenderer>();
            shown.enabled = false;
        }

        /// <summary>The line is out: they are about, at this place. <paramref name="guest"/>: metres of the one that will bite.</summary>
        public void Gather(Vector3 at, float guest)
        {
            middle = at;
            startled = 1f;
            Interest = 0f;
            for (int i = 0; i < Fish; i++)
            {
                ref Swimmer one = ref fish[i];
                one.Length = i == 0 ? guest : .1f + .28f * (float)play.Random.NextDouble();
                one.Round = 1.6f + 5f * (float)play.Random.NextDouble();
                one.Speed = (.16f + .2f * (float)play.Random.NextDouble()) * (play.Random.Next(2) == 0 ? -1f : 1f);
                one.Phase = 6.28f * (float)play.Random.NextDouble();
                one.Shown = 0f;
                one.At = Way(one, i);
            }
            wetAt = 0f;
        }

        private Vector3 Way(in Swimmer one, int which)
        {
            float a = one.Phase + time * one.Speed / Mathf.Max(1f, one.Round * .5f);
            float r = one.Round * (1f + .28f * Mathf.Sin(time * .13f + which * 2.1f)) + startled * 1.6f;
            return new Vector3(middle.x + Mathf.Sin(a) * r, middle.y - .22f - .05f * which - .07f * Mathf.Sin(time * .31f + which), middle.z + Mathf.Cos(a) * r * .8f);
        }

        /// <param name="about">Are they to be seen at all?</param>
        /// <param name="hooked">Where the guest is dragged, while it fights.</param>
        public void Tick(float step, bool about, Vector3? hooked, float effort)
        {
            bool any = about;
            foreach (Swimmer one in fish) any |= one.Shown > .01f;
            if (shown.enabled != any) shown.enabled = any;
            if (!any) return;
            time += step;
            startled = Mathf.MoveTowards(startled, 0f, step * .22f);
            bool look5 = (wetAt -= step) <= 0f;
            if (look5) wetAt = .2f;
            for (int i = 0; i < Fish; i++)
            {
                ref Swimmer one = ref fish[i];
                Vector3 to = Way(one, i);
                bool fights = i == 0 && hooked.HasValue;
                if (fights) to = hooked.Value;
                else if (i == 0 && Interest > 0f)
                {
                    float near = Mathf.SmoothStep(0f, 1f, Interest);
                    Vector3 beside = middle + new Vector3(Mathf.Sin(time * .7f), 0f, Mathf.Cos(time * .7f)) * (.25f + one.Length * .4f);
                    to = Vector3.Lerp(to, new Vector3(beside.x, middle.y - .2f, beside.z), near);
                }
                Vector3 before = one.At;
                one.At = Vector3.Lerp(one.At, to, 1f - Mathf.Exp(-(fights ? 9f : 2.2f) * step));
                Vector3 moved = one.At - before;
                float speed = step > 0f ? new Vector2(moved.x, moved.z).magnitude / step : 0f, turned = 0f;
                if (speed > .03f)
                {
                    float wanted = Mathf.Atan2(moved.z, moved.x);
                    float off = Mathf.DeltaAngle(one.Heading * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    turned = off * (1f - Mathf.Exp(-(fights ? 7f : 2.5f) * step));
                    one.Heading += turned;
                }
                one.Turn = Mathf.Lerp(one.Turn, step > 0f ? Mathf.Clamp(turned / step * .5f, -1.5f, 1.5f) : 0f, 1f - Mathf.Exp(-4f * step));
                one.Beat += step * (3f + 7f * speed + (fights ? 14f * effort : 0f));
                if (look5) wet[i] = waters.At(one.At.x, one.At.z, out _);
                one.Shown = Mathf.MoveTowards(one.Shown, about && wet[i] ? Shown : 0f, step * .55f);
                float swing = fights ? .1f + .08f * effort : .07f;
                var at = new Vector4(one.At.x, one.At.y, one.At.z, one.Heading);
                var how = new Vector4(one.Length, one.Beat, swing, one.Turn);
                var seen = new Vector4(i * .37f, one.Shown, .4f, 0f);
                for (int v = i * verts; v < (i + 1) * verts; v++)
                {
                    place[v] = at;
                    body[v] = how;
                    look[v] = seen;
                }
            }
            mesh.SetUVs(0, place);
            mesh.SetUVs(1, body);
            mesh.SetUVs(2, look);
            mesh.bounds = new Bounds(middle, Vector3.one * 80f);
        }

        /// <summary>Something fell in, or the guest is gone: they keep away for a while.</summary>
        public void Startle() => startled = Mathf.Max(startled, .8f);
        /// <summary>The guest is out of the water now.</summary>
        public void Take() => fish[0].Shown = 0f;

        public void End()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}

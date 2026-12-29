using UnityEngine;
using WorldCreator.Scenery;
using WorldCreator.Town;

namespace WorldCreator.Explore
{
    /// <summary>A small walker: red coat, teal hat, yellow scarf that opens into wings when gliding.</summary>
    internal sealed class Figure
    {
        public readonly Transform Root;
        private readonly Transform body, leftLeg, rightLeg, wings;
        private float stride, open;

        public Figure(Transform parent)
        {
            Material material = PrimMesh.NewMaterial();
            Transform Piece(string name, Transform under, Vector3 at, params Prim[] prims)
            {
                var go = new GameObject(name);
                go.transform.SetParent(under, false);
                go.transform.localPosition = at;
                go.AddComponent<MeshFilter>().sharedMesh = PrimMesh.Make(prims);
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                return go.transform;
            }

            Root = new GameObject("Figure").transform;
            Root.SetParent(parent, false);
            body = Piece("Body", Root, Vector3.zero,
                new Prim(Shape.Cone, 0, 0.31f, 0, 0.28f, 0.34f, 0.24f, 0xc4442f),
                new Prim(Shape.Ball, 0, 0.47f, 0, 0.17f, 0.17f, 0.17f, 0xf2c9a0),
                new Prim(Shape.Cone, 0, 0.58f, 0, 0.22f, 0.13f, 0.22f, 0x2e6f75),
                new Prim(Shape.Box, 0, 0.39f, 0, 0.16f, 0.05f, 0.14f, 0xe39a2d),
                new Prim(Shape.Box, 0, 0.29f, -0.11f, 0.12f, 0.15f, 0.07f, 0x6e4331));
            leftLeg = Piece("Left leg", Root, new Vector3(-0.055f, 0.17f, 0),
                new Prim(Shape.Box, 0, -0.085f, 0, 0.065f, 0.17f, 0.075f, 0x3d3550));
            rightLeg = Piece("Right leg", Root, new Vector3(0.055f, 0.17f, 0),
                new Prim(Shape.Box, 0, -0.085f, 0, 0.065f, 0.17f, 0.075f, 0x3d3550));
            wings = Piece("Wings", Root, new Vector3(0, 0.4f, -0.05f),
                new Prim(Shape.Box, -0.24f, 0, -0.05f, 0.36f, 0.015f, 0.2f, 0xe39a2d, -0.25f),
                new Prim(Shape.Box, 0.24f, 0, -0.05f, 0.36f, 0.015f, 0.2f, 0xe39a2d, 0.25f));
            wings.localScale = Vector3.zero;
        }

        public void Animate(float walked, bool grounded, bool gliding, float dt)
        {
            stride += walked * 11f;
            float swing = grounded && walked > 0.001f ? Mathf.Sin(stride) * 38f : grounded ? 0f : 22f;
            leftLeg.localRotation = Quaternion.Euler(swing, 0, 0);
            rightLeg.localRotation = Quaternion.Euler(-swing, 0, 0);
            body.localPosition = new Vector3(0, grounded && walked > 0.001f ? Mathf.Abs(Mathf.Cos(stride)) * 0.02f : 0, 0);
            open = Mathf.MoveTowards(open, gliding ? 1f : 0f, dt * 5f);
            wings.localScale = Vector3.one * open;
            Root.localRotation = Quaternion.Euler(gliding ? 24f * open : 0f, 0, 0);
        }
    }
}

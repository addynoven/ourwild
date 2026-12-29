using System.Collections.Generic;

namespace WorldCreator.Core
{
    public readonly struct Point3
    {
        public readonly float X, Y, Z;

        public Point3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float this[int axis] => axis == 0 ? X : axis == 1 ? Y : Z;

        public Point3 With(int axis, float value) =>
            new Point3(axis == 0 ? value : X, axis == 1 ? value : Y, axis == 2 ? value : Z);
    }

    public enum StrokeMode
    {
        Draw,
        Erase
    }

    /// <summary>A polyline drawn on a plane perpendicular to <see cref="Axis"/> (0 = x, 1 = y, 2 = z).</summary>
    public sealed class Stroke
    {
        public readonly StrokeMode Mode;
        public readonly int Axis;
        public readonly float Radius;
        public readonly List<Point3> Points = new List<Point3>();

        public Stroke(StrokeMode mode, int axis, float radius, params Point3[] points)
        {
            Mode = mode;
            Axis = axis;
            Radius = radius;
            Points.AddRange(points);
        }
    }
}

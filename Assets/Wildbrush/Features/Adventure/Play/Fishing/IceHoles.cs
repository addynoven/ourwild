using System.Collections.Generic;
using System.IO;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A hole cut in the ice; <see cref="Until"/> is the hour of <see cref="AdventureState.Clock"/> it closes.</summary>
    public struct IceHole
    {
        public float X, Z;
        public double Until;
    }

    /// <summary>The holes of a winter. Rules only: no scene, no engine.</summary>
    public sealed class IceHoles
    {
        /// <summary>Holes nearer to each other than this are one.</summary>
        private const float Same = 1f;
        private const int Most = 64;

        public readonly List<IceHole> All = new List<IceHole>();

        /// <summary>Open till the next morning (the day turns at <see cref="Dawn"/>).</summary>
        public static double NextMorning(int day, double dawn) => (day + 1) * 24.0 + dawn;

        public bool Add(IceHole hole)
        {
            if (float.IsNaN(hole.X + hole.Z) || double.IsNaN(hole.Until) || Near(hole.X, hole.Z, Same, out _)) return false;
            if (All.Count >= Most) All.RemoveAt(0);
            All.Add(hole);
            return true;
        }

        public bool Near(float x, float z, float within, out IceHole hole)
        {
            float best = within * within;
            bool found = false;
            hole = default;
            foreach (IceHole one in All)
            {
                float far = (one.X - x) * (one.X - x) + (one.Z - z) * (one.Z - z);
                if (far > best) continue;
                best = far;
                hole = one;
                found = true;
            }
            return found;
        }

        /// <summary>Those whose morning has come are frozen over again.</summary>
        public void Freeze(double clock)
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (clock >= All[i].Until)
                    All.RemoveAt(i);
        }

        public void Write(BinaryWriter to)
        {
            to.Write((byte)All.Count);
            foreach (IceHole hole in All)
            {
                to.Write(hole.X);
                to.Write(hole.Z);
                to.Write(hole.Until);
            }
        }

        public void Read(BinaryReader from)
        {
            All.Clear();
            for (int i = from.ReadByte(); i > 0; i--) Add(new IceHole { X = from.ReadSingle(), Z = from.ReadSingle(), Until = from.ReadDouble() });
        }
    }
}

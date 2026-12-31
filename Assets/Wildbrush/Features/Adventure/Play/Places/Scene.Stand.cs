using System;
using System.Collections.Generic;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Is this point inside something hard?</summary>
    public delegate bool Hard(float x, float y, float z);

    /// <summary>
    /// Where to stand for a picture: the eye and the first metres in front of it in the open air. No engine, so
    /// that it can be tried outside Unity.
    /// </summary>
    public static class Standpoint
    {
        /// <summary>So many metres before the eye nothing hard may be, and this much to either side.</summary>
        public const float Ahead = 3f, Aside = .3f;

        /// <summary>Are the eye and the way before it free? <paramref name="yaw"/> in degrees, 0 is +z.</summary>
        public static bool Clear(float x, float eye, float z, float yaw, Hard hard)
        {
            double a = yaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(a), cos = (float)Math.Cos(a);
            for (float far = 0f; far <= Ahead + .01f; far += .25f)
                for (int side = -1; side <= 1; side++)
                    if (hard(x + sin * far + cos * Aside * side, eye, z + cos * far - sin * Aside * side))
                        return false;
            return true;
        }

        /// <summary>Inside the land, a cliff, a fallen block or a placed rock.</summary>
        public static bool InLand(WorldData world, CliffWalls walls, float x, float y, float z, float room)
        {
            if (world.Height(x, z) > y - .15f) return true;
            float px = x, pz = z;
            walls.Push(ref px, ref pz, y, room);
            return px != x || pz != z;
        }

        /// <summary>What stands at the places of the map and cannot be walked through.</summary>
        public static List<Scene> Scenes(WorldData world)
        {
            var scenes = new List<Scene>();
            for (int i = 0; i < world.Spots.Count; i++)
                if (Scene.Has(world.Spots[i].Type))
                    scenes.Add(new Scene(world.Seed, world.Spots[i], i));
            return scenes;
        }

        public static bool InScene(WorldData world, List<Scene> scenes, float x, float y, float z, float room)
        {
            foreach (Scene scene in scenes)
            {
                float far = scene.Place.Radius + 12f, fx = x - scene.Place.X, fz = z - scene.Place.Z;
                if (fx * fx + fz * fz > far * far) continue;
                foreach (SceneSolid solid in scene.Solids)
                {
                    Scene.Out(scene.Place, solid.X, solid.Z, out float cx, out float cz);
                    if (y > world.Height(cx, cz) + solid.High) continue;
                    float dx = x - cx, dz = z - cz;
                    if (solid.Round > 0f)
                    {
                        float keep = solid.Round + room;
                        if (dx * dx + dz * dz < keep * keep) return true;
                        continue;
                    }
                    double turn = (scene.Place.Yaw + solid.Yaw) * Math.PI / 180.0;
                    float sin = (float)Math.Sin(turn), cos = (float)Math.Cos(turn);
                    if (Math.Abs(dx * cos - dz * sin) < solid.HalfX + room && Math.Abs(dx * sin + dz * cos) < solid.HalfZ + room) return true;
                }
            }
            return false;
        }
    }
}

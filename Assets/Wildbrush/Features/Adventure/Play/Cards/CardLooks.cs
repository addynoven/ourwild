using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What cards look like, on foot and on the maker's page.</summary>
    internal static class CardLooks
    {
        private static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        private static Mesh puff;

        public static Texture2D Icon(string item)
        {
            if (!icons.TryGetValue(item, out Texture2D icon))
                icons[item] = icon = Resources.Load<Texture2D>("Models/" + Items.Of(item).Icon);
            return icon;
        }

        /// <summary>A model inside a holder of its own, to be placed and turned: the file keeps its own turn and size.</summary>
        public static GameObject Held(Model model, Transform parent)
        {
            if (model == null) return null;
            var holder = new GameObject(model.Name);
            holder.transform.SetParent(parent, false);
            Models.Spawn(model, holder.transform);
            return holder;
        }

        public static GameObject Thing(CardThing thing, Transform parent)
        {
            GameObject made = thing == null ? null : Held(Models.Get(thing.Model), parent);
            if (made == null) return null;
            made.transform.localScale = Vector3.one * thing.Scale;
            if (thing.ShiftY != 0f || thing.ShiftZ != 0f) made.transform.GetChild(0).localPosition += new Vector3(0f, thing.ShiftY, thing.ShiftZ);
            return made;
        }

        /// <summary>The coming thing, faint: all of it drawn as glass, so that mostly its edges show.</summary>
        public static GameObject Ghost(CardThing thing, Transform parent)
        {
            GameObject made = Thing(thing, parent);
            if (made == null) return null;
            Material glass = Models.Material("Glass");
            foreach (Renderer renderer in made.GetComponentsInChildren<Renderer>(true))
            {
                var all = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < all.Length; i++) all[i] = glass;
                renderer.sharedMaterials = all;
            }
            return made;
        }

        /// <summary>Where a step stands: on the ground; a bridge or pier level with its ends, never under water.</summary>
        public static Vector3 Stand(WorldData world, CardThing thing, float x, float z, float yaw)
        {
            float y = world.Height(x, z);
            if (thing != null && thing.Floats) y = Mathf.Max(y, WorldData.WaterLevel);
            if (thing != null && thing.DeckAlong > 0f)
            {
                float dx = Mathf.Sin(yaw * Mathf.Deg2Rad) * thing.DeckAlong, dz = Mathf.Cos(yaw * Mathf.Deg2Rad) * thing.DeckAlong;
                y = Mathf.Max(Mathf.Max(world.Height(x + dx, z + dz), world.Height(x - dx, z - dz)), Mathf.Max(y, WorldData.WaterLevel));
            }
            return new Vector3(x, y, z);
        }

        /// <summary>What one walks round or over, or null. A model with a plan of its own uses that.</summary>
        public static PlanBuilding Solid(CardThing thing, Vector3 at, float yaw)
        {
            if (thing == null) return null;
            Plan plan = Plan.Load("Plan" + thing.Model);
            if (plan == null)
            {
                if (thing.DeckAlong <= 0f && thing.Across <= 0f) return null;
                plan = new Plan();
                if (thing.DeckAlong > 0f)
                {
                    float w = thing.DeckAcross, l = thing.DeckAlong, h = thing.DeckHigh, ramp = .7f;
                    plan.Floors.Add(new PlanPiece { Name = "path_near", X0 = -w, X1 = w, Z0 = -l, Z1 = -l + ramp, Y1 = h / 2f });
                    plan.Floors.Add(new PlanPiece { Name = "path", X0 = -w, X1 = w, Z0 = -l + ramp, Z1 = l - ramp, Y1 = h });
                    plan.Floors.Add(new PlanPiece { Name = "path_far", X0 = -w, X1 = w, Z0 = l - ramp, Z1 = l, Y1 = h / 2f });
                }
                else plan.Furniture.Add(new PlanPiece { Name = "it", X0 = -thing.Across, X1 = thing.Across, Z0 = -thing.Along, Z1 = thing.Along, Y0 = -.5f, Y1 = 1.5f });
            }
            var solid = new PlanBuilding(at, yaw);
            solid.Set("it", plan);
            return solid;
        }

        /// <summary>One small soft cloud of dust, drawn as glass.</summary>
        public static GameObject Puff(Transform parent)
        {
            if (puff == null)
            {
                puff = new Mesh { name = "puff" };
                puff.vertices = new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
                puff.normals = puff.vertices;
                var dust = new Color(.55f, .42f, .28f, 0f);
                puff.colors = new[] { dust, dust, dust, dust, dust, dust };
                puff.triangles = new[] { 0, 4, 3, 0, 3, 5, 0, 5, 2, 0, 2, 4, 1, 3, 4, 1, 5, 3, 1, 2, 5, 1, 4, 2 };
                puff.RecalculateBounds();
            }
            return Kit.Show(parent, "dust", puff, Models.Material("Glass"));
        }
    }
}

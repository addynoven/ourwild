using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The places of the map: ruins, camps, the tower, quarries, clearings, dens. What stands there says
    /// <see cref="Scene"/>, what was left there <see cref="Treasures"/>; this puts it into the world as the
    /// walker comes near, and does what E does there.
    /// </summary>
    public sealed partial class Places : Part
    {
        private const byte Version = 1;
        /// <summary>Made this far before its first piece can be seen, forgotten this far behind.</summary>
        private const float Ahead = 30f, Behind = 90f;
        private const float LookEvery = .2f, SolidsWithin = 14f;

        private sealed class Site
        {
            public Scene Scene;
            public MapPlace Place;
            public int Index;
            /// <summary>The middle of the place, on the land.</summary>
            public Vector3 At;
            public float Reach, Far = float.PositiveInfinity;
            /// <summary>Null while nobody is near. Pieces up to <see cref="Next"/> stand.</summary>
            public Instances Still;
            public int Next;
            public bool MainStands;
            public PlaceBuilding Building;
            public List<Plant> Trees;
            public readonly List<WorldSolid> Solids = new List<WorldSolid>();
            public readonly List<WorldSeat> Seats = new List<WorldSeat>();
            public readonly List<Lying> Finds = new List<Lying>();
        }

        private readonly List<Site> sites = new List<Site>();
        private readonly PlaceSolids solids = new PlaceSolids();
        private readonly HashSet<int> found = new HashSet<int>();
        private readonly HashSet<string> taken = new HashSet<string>(StringComparer.Ordinal);
        private float lookIn, now;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join()
        {
            Parts.Add("places", 26, () => new Places());
            AdventureMaker.Make = Lighthouses(AdventureMaker.Make);
        }

        /// <summary>
        /// A lighthouse is a thing of the world with rooms of its own; the map maker only names its place. It is put
        /// down with the land, not later: the walker's buildings are counted anew when a thing is added.
        /// </summary>
        public static AdventureMaker.Maker Lighthouses(AdventureMaker.Maker make)
        {
            IEnumerable<float> Made(int seed, int players, WorldData into)
            {
                foreach (float step in make(seed, players, into)) yield return step;
                foreach (MapPlace place in Spots.Of(into, PlaceType.Lighthouse))
                    if (!into.Things.Exists(t => t.Kind == ThingKind.Lighthouse && Math.Abs(t.X - place.X) + Math.Abs(t.Z - place.Z) < 12f))
                        into.Things.Add(new Thing { Kind = ThingKind.Lighthouse, X = place.X, Z = place.Z, Yaw = place.Yaw, Seed = seed & 0xffff });
            }
            return Made;
        }

        public override void Begin()
        {
            WorldData world = Play.World, far = world.Afar();
            for (int i = 0; i < world.Spots.Count; i++)
            {
                MapPlace place = world.Spots[i];
                if (!Scene.Has(place.Type)) continue;
                var scene = new Scene(world.Seed, place, i);
                float reach = 0f;
                foreach (Piece piece in scene.Pieces) reach = Mathf.Max(reach, piece.Reach);
                sites.Add(new Site { Scene = scene, Place = place, Index = i, At = new Vector3(place.X, far.Height(place.X, place.Z), place.Z), Reach = reach });
            }
            foreach (Treasure one in Treasures.Spread(world.Seed, world.Spots))
                if (!taken.Contains(one.Id))
                    sites.Find(s => s.Index == one.Place).Finds.Add(new Lying { What = one });
            Play.Walker.Add(solids);
            BeginTower();
            StandWhereOneLeft();
        }

        /// <summary>Whoever left on a ruin, the tower or a bridge finds it standing: that place is built at once, not piece by piece.</summary>
        private void StandWhereOneLeft()
        {
            if (!Play.World.Left.HasValue) return;
            Departure left = Play.World.Left.Value;
            foreach (Site site in sites)
            {
                if (site.Scene.Plan == null || Flat(site.At, new Vector3(left.X, 0f, left.Z)) > site.Place.Radius + 10f) continue;
                site.Still = new Instances();
                while (site.Next <= site.Scene.Pieces.Count) Build(site);
            }
        }

        public override void Tick(float step)
        {
            now += step;
            lookIn -= step;
            if (lookIn <= 0f)
            {
                lookIn = LookEvery;
                Look();
            }
            foreach (Site site in sites)
                if (site.Still != null)
                {
                    Build(site);
                    if (site.Far < site.Reach) site.Still.Draw(Play.Camera);
                }
            TickFinds(step);
            TickTower(step);
        }

        /// <summary>Five times a second: which places are near, what is in the way, and was one found?</summary>
        private void Look()
        {
            Vector3 feet = Play.Walker.Position;
            solids.Near.Clear();
            solids.Seats.Clear();
            foreach (Site site in sites)
            {
                site.Far = Flat(site.At, feet);
                if (site.Far < site.Reach + Ahead) site.Still ??= new Instances();
                else if (site.Far > site.Reach + Behind && site.Still != null) Forget(site);
                if (site.Far > site.Place.Radius + 40f) continue;
                foreach (WorldSolid one in site.Solids)
                    if (Flat(one.At, feet) < SolidsWithin + Mathf.Max(one.HalfX, one.HalfZ))
                        solids.Near.Add(one);
                solids.Seats.AddRange(site.Seats);
                if (site.Far < Mathf.Max(8f, site.Place.Radius) && Mathf.Abs(feet.y - site.At.y) < 45f && found.Add(site.Index)) Found(site);
            }
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        private void Found(Site site)
        {
            Play.State.Note(PlaceTitles.Page(site.Index));
            Play.Tell("found", site.Place.Type.ToString(), 1f, site.At);
            Play.Say(PlaceTitles.Line(Play.World, site.Index), 4.5f);
            Play.Studio.KeepSoon();
        }

        private static void Forget(Site site)
        {
            site.Still = null;
            site.Next = 0;
            site.MainStands = false;
            site.Trees = null;
            site.Solids.Clear();
            site.Seats.Clear();
            // The bear may have carried the walker home from right beside a find.
            foreach (Lying one in site.Finds)
            {
                if (one.Shown != null) UnityEngine.Object.Destroy(one.Shown);
                one.Shown = null;
            }
        }

        private Vector3 Out(Site site, float x, float y, float z, bool level)
        {
            Scene.Out(site.Place, x, z, out float wx, out float wz);
            return new Vector3(wx, (level ? site.At.y : Play.World.Height(wx, wz)) + y, wz);
        }

        /// <summary>One piece more. The first load of a model takes a moment: never two in one frame.</summary>
        private void Build(Site site)
        {
            Scene scene = site.Scene;
            if (site.Next > scene.Pieces.Count) return;
            if (site.Next == scene.Pieces.Count)
            {
                site.Next++;
                Settle(site);
                return;
            }
            int index = site.Next++;
            Piece piece = scene.Pieces[index];
            Model model = Models.Get(piece.Model);
            if (model == null) return;
            Vector3 at = Out(site, piece.X, piece.Y, piece.Z, piece.Level);
            if (!piece.Level && (at.y - piece.Y < WorldData.WaterLevel + .05f || InTree(site, at, .5f))) return;
            site.MainStands |= index == 0;
            site.Still.Add(model, at, site.Place.Yaw + piece.Yaw, piece.Scale, piece.Reach);
            foreach (SceneSolid solid in scene.Solids)
                if (solid.Piece == index)
                    site.Solids.Add(World(site, solid, at.y - piece.Y));
            foreach (SceneSeat seat in scene.Seats)
                if (seat.Piece == index)
                    site.Seats.Add(World(site, seat, false));
        }

        /// <summary>All pieces stand: what belongs to the main model, and its plan.</summary>
        private void Settle(Site site)
        {
            if (!site.MainStands) return;
            foreach (SceneSolid solid in site.Scene.Solids)
                if (solid.Piece < 0)
                    site.Solids.Add(World(site, solid, site.At.y));
            foreach (SceneSeat seat in site.Scene.Seats)
                if (seat.Piece < 0)
                    site.Seats.Add(World(site, seat, true));
            // A building stays with the walker for good; away from it, it costs nothing.
            if (site.Building != null || site.Scene.Plan == null) return;
            Plan plan = Plan.Load(site.Scene.Plan);
            if (plan != null) Play.Walker.Add(site.Building = new PlaceBuilding(plan, site.At, site.Place.Yaw));
        }

        private static WorldSolid World(Site site, in SceneSolid one, float ground)
        {
            Scene.Out(site.Place, one.X, one.Z, out float x, out float z);
            return new WorldSolid { At = new Vector3(x, ground, z), Yaw = site.Place.Yaw + one.Yaw, Round = one.Round, HalfX = one.HalfX, HalfZ = one.HalfZ, High = one.High };
        }

        private WorldSeat World(Site site, in SceneSeat one, bool level) =>
            new WorldSeat { At = Out(site, one.X, one.Y, one.Z, level), Yaw = Mathf.Repeat(site.Place.Yaw + one.Yaw, 360f), Bed = one.Bed };

        /// <summary>Berry patches and mushroom woods keep their trees: nothing is put into a trunk.</summary>
        private bool InTree(Site site, Vector3 at, float keep)
        {
            if (site.Trees == null)
            {
                float round = site.Place.Radius + 3f;
                site.Trees = new List<Plant>();
                Scatter.Trees(Play.World, site.At.x - round, site.At.z - round, round * 2f, site.Trees);
            }
            foreach (Plant tree in site.Trees)
            {
                float x = tree.X - at.x, z = tree.Z - at.z;
                if (x * x + z * z < keep * keep) return true;
            }
            return false;
        }

        // ---- E ----

        public override bool Offers(out Offer offer)
        {
            offer = new Offer { Far = float.PositiveInfinity };
            if (Play.Walker.Seated) return false;
            foreach (Site site in sites)
            {
                if (site.Far > site.Place.Radius + 10f) continue;
                OfferFind(site, ref offer);
                OfferTower(site, ref offer);
                foreach (WorldSeat bed in site.Seats)
                {
                    if (!bed.Bed) continue;
                    float far = Play.Aim(bed.At, 2.2f) + .3f;
                    if (far >= offer.Far) continue;
                    offer = OfferOf(bed, far);
                }
            }
            return offer.Do != null;
        }

        private Offer OfferOf(WorldSeat tent, float far) => new Offer { At = tent.At, Words = "lie down in the tent", Far = far, Do = () => Lie(tent) };

        /// <summary>Into the tent; E then sleeps until morning, as in any bed.</summary>
        private void Lie(WorldSeat tent)
        {
            Play.Walker.SitAt(tent.At, tent.Yaw, -2f, true);
            Play.Say(Play.Night ? "Canvas, pine needles, and the night outside" : "It smells of canvas and summer", 3f);
        }

        // ---- the save: what was found and taken ----

        public override void Write(BinaryWriter to)
        {
            to.Write(Version);
            to.Write(found.Count);
            foreach (int one in found) to.Write(one);
            to.Write(taken.Count);
            foreach (string one in taken) to.Write(one);
        }

        public override void Read(BinaryReader from)
        {
            if (from.ReadByte() != Version) return;
            for (int i = from.ReadInt32(); i > 0; i--) found.Add(from.ReadInt32());
            for (int i = from.ReadInt32(); i > 0; i--) taken.Add(from.ReadString());
        }

        public override void End()
        {
            if (star != null) UnityEngine.Object.Destroy(star);
        }
    }
}

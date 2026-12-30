using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// <c>-proof</c>: the adventure's one spot of 100 m, built in code from a fixed seed, where all the new
    /// models come together and are walked among. <c>-shots folder</c> takes ten fixed pictures of it,
    /// <c>-standins</c> puts plain shapes where models are missing, <c>-time hour</c> sets the hour and
    /// <c>-plan file</c> gives the cabin's plan.json.
    /// Keys: 1 empty hands, 2 rod, 3 lantern, 4 axe, 5 mug, E pick up, warm the hands or sit.
    /// </summary>
    internal sealed partial class ProofSpot : MonoBehaviour
    {
        private const float DefaultHour = 18f;

        private Camera view;
        private Kit kit;
        private SpotPlan plan;
        private CabinShape shape;
        private Explorer walker;
        private WalkerBody body;
        private readonly Instances plants = new Instances();
        private bool standIns;
        private float hour = DefaultHour;

        private Transform deerRoot, deerHead;
        private ActionMixer deerActions;
        private int deerState, deerSpot;
        private float deerTime;

        private readonly Vector4[] spots = new Vector4[8], colours = new Vector4[8];
        private Mesh mist, glows;
        private MeshRenderer mistShown, glowShown;
        private static readonly Vector3 CabinAt = new Vector3(SpotPlan.Cabin.x, SpotPlan.Height(SpotPlan.Cabin.x, SpotPlan.Cabin.y) - .05f, SpotPlan.Cabin.y);
        // The plan's z looks to the lake, which here is south: the cabin is turned half round.
        private static readonly Quaternion CabinTurn = Quaternion.Euler(0, 180f, 0);
        private static Vector3 OfCabin(float x, float y, float z) => CabinAt + CabinTurn * new Vector3(x, y, z);

        public static void Open(Kit kit, Camera camera, string folder, bool standIns, string hour, string planFile)
        {
            var spot = new GameObject("Proof spot").AddComponent<ProofSpot>();
            spot.kit = kit;
            spot.view = camera;
            spot.standIns = standIns;
            if (hour != null && float.TryParse(hour, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float at))
                spot.hour = DayClock.Wrap(at);
            spot.Build(planFile);
            if (folder != null) spot.StartCoroutine(stage != null ? spot.Stage(folder) : spot.Pictures(folder));
        }

        private void Build(string planFile)
        {
            plan = SpotPlan.Make();
            var packed = Resources.Load<TextAsset>("Models/CabinPlan");
            string json = planFile != null && File.Exists(planFile) ? File.ReadAllText(planFile) : packed != null ? packed.text : null;
            shape = CabinShape.Read(json);

            view.nearClipPlane = .08f;
            view.fieldOfView = 62f;
            Land();
            Place();
            Deer();
            Air();
            Walker();
            Body();
            Light(hour, 1f);
        }

        private void Land()
        {
            const int n = 220;
            const float half = 80f, step = 2f * half / n;
            var points = new Vector3[(n + 1) * (n + 1)];
            var crest = new Vector2[points.Length];
            for (int z = 0, i = 0; z <= n; z++)
            for (int x = 0; x <= n; x++, i++)
            {
                float wx = -half + x * step, wz = -half + z * step;
                points[i] = new Vector3(wx, SpotPlan.Height(wx, wz), wz);
            }
            var indices = new int[n * n * 6];
            for (int z = 0, i = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int a = z * (n + 1) + x, b = a + n + 1;
                indices[i++] = a;
                indices[i++] = b;
                indices[i++] = a + 1;
                indices[i++] = a + 1;
                indices[i++] = b;
                indices[i++] = b + 1;
            }
            var ground = new Mesh { name = "Spot ground", indexFormat = IndexFormat.UInt32 };
            ground.vertices = points;
            ground.uv = crest;
            ground.triangles = indices;
            ground.RecalculateNormals();
            ground.RecalculateBounds();
            Kit.Show(transform, "Ground", ground, kit.Ground);
            Kit.Show(transform, "Lake", Meshes.Sheet(-half, -half, half, -4f, SpotPlan.Water), kit.Water);

            const int size = 256;
            var shade = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            shade.SetPixels32(plan.Shade(size));
            shade.Apply(false, true);
            Shader.SetGlobalTexture("_ShadeMap", shade);
            Shader.SetGlobalVector("_ShadeRect", new Vector4(-SpotPlan.Half, -SpotPlan.Half, 1f / (2f * SpotPlan.Half), 0));
            Shader.SetGlobalFloat("_HasSea", 0f);
            Shader.SetGlobalFloat("_HasCliff", 0f);
            Shader.SetGlobalFloat("_SunPatch", 0f);
        }

        /// <summary>The models of a kind: those of the folder whose names hold one of these words.</summary>
        private List<Model> Of(List<string> names, string standIn, float reach, params string[] words)
        {
            var found = new List<Model>();
            foreach (string name in names)
            {
                string low = name.ToLowerInvariant();
                if (low.StartsWith("player")) continue;
                foreach (string word in words)
                    if (low.Contains(word))
                    {
                        Model model = Models.Get(name);
                        if (model != null) found.Add(model);
                        break;
                    }
            }
            if (found.Count == 0)
            {
                Debug.LogWarning($"model missing: {standIn} ({(standIns ? "stand-in shown" : "left out")})");
                if (standIns) found.Add(StandIns.Make(standIn));
            }
            return found;
        }

        private static float Reach(SpotKind kind) => kind == SpotKind.Grass || kind == SpotKind.Tuft || kind == SpotKind.Flower ? 38f : kind == SpotKind.Mushroom ? 25f : kind == SpotKind.Reed ? 70f : kind == SpotKind.Bush ? 80f : kind == SpotKind.Rock ? 110f : kind == SpotKind.Log ? 90f : 500f;

        private void Place()
        {
            List<string> names = Models.Names();
            // A fallen pine or a stump is a log, not a standing tree.
            var standing = names.FindAll(n => !n.Contains("Fallen") && !n.Contains("Stump"));
            var kinds = new Dictionary<SpotKind, List<Model>>
            {
                { SpotKind.Pine, Of(standing, "pine", 500f, "pine", "larch", "birch", "spruce", "tree") },
                { SpotKind.Grass, Of(names.FindAll(n => !n.Contains("Short")), "grass", 38f, "grass") },
                { SpotKind.Tuft, Of(names.Exists(n => n.Contains("GrassShort")) ? names.FindAll(n => n.Contains("Short")) : names, "grass", 38f, "grass") },
                { SpotKind.Reed, Of(names, "grass", 70f, "reed") },
                { SpotKind.Flower, Of(names, "bush", 38f, "flower") },
                { SpotKind.Mushroom, Of(names, "rock", 25f, "mushroom") },
                // By the fire something short to sit on, not a whole fallen pine.
                { SpotKind.Seat, Of(names, "log", 90f, "loglying", "stump") },
                { SpotKind.Bush, Of(names, "bush", 80f, "bush", "fern", "shrub") },
                { SpotKind.Rock, Of(names, "rock", 110f, "rock", "boulder", "stone") },
                { SpotKind.Log, Of(names, "log", 90f, "fallen", "stump", "log") },
                { SpotKind.Tent, Of(names, "tent", 500f, "tent") },
                { SpotKind.Campfire, Of(names, "campfire", 500f, "campfire", "fire") }
            };
            foreach (SpotThing thing in plan.Things)
            {
                if (stage != null && OnStage(thing)) continue;
                List<Model> models = kinds[thing.Kind];
                if (models.Count > 0) plants.Add(models[thing.Look % models.Count], thing.At, thing.Yaw, thing.Scale, Reach(thing.Kind));
            }

            Cabin(names);
        }

        /// <summary>Shell, deck and room share the origin; door, beds and stools stand where the plan says.</summary>
        private void Cabin(List<string> names)
        {
            bool Show(string name, float x, float y, float z, float yaw)
            {
                Model model = names.Contains(name) ? Models.Get(name) : null;
                if (model == null) return false;
                GameObject shown = Models.Spawn(model, transform);
                shown.transform.SetPositionAndRotation(OfCabin(x, y, z), Quaternion.Euler(0, 180f + yaw, 0) * shown.transform.rotation);
                house.Add(shown);
                return true;
            }
            bool shell = false;
            foreach (string name in new[] { "CabinShell", "CabinDeck", "CabinRoom", "Cabin" })
                if (Show(name, 0f, 0f, 0f, 0f)) shell = true;
                else if (name != "Cabin") Debug.LogWarning($"model missing: {name} (left out)");
            if (!shell)
            {
                Debug.LogWarning($"model missing: cabin ({(standIns ? "stand-in shown" : "left out")})");
                if (standIns) Models.Spawn(StandIns.Cabin(shape), transform).transform.SetPositionAndRotation(CabinAt, CabinTurn);
                return;
            }
            // The door stands open.
            Show("CabinDoor", shape.door.x, shape.door.y, shape.door.z, shape.door.openYawDegrees);
            string[] beds = { "CabinBed", "CabinNookReading", "CabinNookPlants", "CabinNookStore" };
            for (int i = 0; i < shape.places.Length && i < beds.Length; i++)
                Show(beds[i], shape.places[i].x, shape.places[i].y, shape.places[i].z, shape.places[i].yaw);
            foreach (PlanSpot stool in shape.stools) Show("CabinStool", stool.x, stool.y, stool.z, stool.yaw);
        }

        private void Deer()
        {
            var names = Models.Names().FindAll(n => n.Contains("Deer") || n.Contains("Stag"));
            Model model = names.Count > 0 ? Models.Get(names[0]) : null;
            if (model == null) Debug.LogWarning($"model missing: deer ({(standIns ? "stand-in shown" : "left out")})");
            if (model == null && !standIns) return;
            deerRoot = new GameObject("Deer").transform;
            deerRoot.SetParent(transform, false);
            if (model != null)
            {
                GameObject shown = Models.Spawn(model, deerRoot);
                deerActions = new ActionMixer(shown, model.Actions);
            }
            else
            {
                Models.Spawn(StandIns.Make("deer"), deerRoot);
                deerHead = Models.Spawn(StandIns.Make("deerhead"), deerRoot).transform;
                deerHead.localPosition = new Vector3(0, 1.05f, .5f);
            }
            deerRoot.position = Ground(SpotPlan.Clearing);
            deerRoot.rotation = Quaternion.Euler(0, 250f, 0);
        }

        private static Vector3 Ground(Vector2 at) => new Vector3(at.x, SpotPlan.Height(at.x, at.y), at.y);

        /// <summary>Grazes, looks up, walks to the next place in the clearing.</summary>
        private void DeerStep(float dt)
        {
            if (deerRoot == null) return;
            deerTime += dt;
            Vector2[] places = { new Vector2(16f, 14f), new Vector2(20f, 17f), new Vector2(18f, 9f), new Vector2(12f, 15f) };
            Vector3 goal = Ground(places[deerSpot % places.Length]);
            if (deerState == 0 && deerTime > 7f || deerState == 1 && deerTime > 3f)
            {
                deerState++;
                deerTime = 0f;
                if (deerState == 2) goal = Ground(places[++deerSpot % places.Length]);
            }
            if (deerState == 2)
            {
                var to = new Vector2(goal.x - deerRoot.position.x, goal.z - deerRoot.position.z);
                if (to.magnitude < .2f)
                {
                    deerState = 0;
                    deerTime = 0f;
                }
                else
                {
                    deerRoot.rotation = Quaternion.RotateTowards(deerRoot.rotation, Quaternion.LookRotation(new Vector3(to.x, 0, to.y)), 90f * dt);
                    Vector3 next = deerRoot.position + deerRoot.forward * (1.1f * dt);
                    next.y = SpotPlan.Height(next.x, next.z);
                    deerRoot.position = next;
                }
            }
            if (deerHead != null)
                deerHead.localRotation = Quaternion.RotateTowards(deerHead.localRotation,
                    Quaternion.Euler(deerState == 0 ? 125f : 0f, 0, 0), 140f * dt);
            if (deerActions == null) return;
            int graze = deerActions.Find("graze", "eat", "idle"), look = deerActions.Find("look", "alert", "idle"), walk = deerActions.Find("walk", "idle");
            float blend = Mathf.Clamp01(deerTime * 2.5f);
            int from = deerState == 0 ? walk : deerState == 1 ? graze : look, now = deerState == 0 ? graze : deerState == 1 ? look : walk;
            deerActions.Set((from, 1f - blend), (now, blend));
        }

        /// <summary>Mist lying between the rows of trees, in layers, and the glow of the fire and the windows.</summary>
        private void Air()
        {
            var sheets = new List<Wisp>();
            var random = new System.Random(3);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            // Four layers, each thicker than the one before it, the trees of one dark against the next.
            float[] layers = { 11f, 21f, 32f, 45f };
            for (int i = 0; i < layers.Length; i++)
                for (float x = -55f; x <= 55f; x += 5.5f)
                {
                    float z = layers[i] + Next(-1.5f, 1.5f);
                    if (Vector2.Distance(new Vector2(x, z), SpotPlan.Clearing) < 8f) continue;
                    sheets.Add(new Wisp
                    {
                        X = x, Y = SpotPlan.Height(x, z) + 1.1f, Z = z, Width = Next(11f, 16f), Height = Next(3f, 4.6f),
                        R = 1f, G = 1f, B = 1f, A = .22f + .07f * i
                    });
                }
            for (float x = -40f; x <= 40f; x += 9f)
                sheets.Add(new Wisp { X = x, Y = SpotPlan.Water + .5f, Z = -30f + Next(-4f, 4f), Width = 18f, Height = 1.8f, R = 1f, G = 1f, B = 1f, A = .2f });
            mist = Meshes.Wisps(sheets);
            mistShown = Kit.Show(transform, "Mist", mist, kit.Mist).GetComponent<MeshRenderer>();

            var lights = new List<Wisp>();
            void Glow(Vector3 at, float size, float strength) =>
                lights.Add(new Wisp { X = at.x, Y = at.y, Z = at.z, Width = size, Height = size, R = 1f, G = .55f, B = .22f, A = strength });
            Vector3 fire = Ground(SpotPlan.Fire);
            Glow(fire + Vector3.up * .5f, 1.6f, .55f);
            Glow(fire + Vector3.up * .25f, 4.5f, .2f);
            foreach (PlanSpot lamp in shape.lamps) Glow(OfCabin(lamp.x, lamp.y, lamp.z), 1.1f, .35f);
            glows = Meshes.Wisps(lights);
            glowShown = Kit.Show(transform, "Glow", glows, kit.Glow).GetComponent<MeshRenderer>();
        }

        private void Walker()
        {
            var empty = new WorldData(7);
            walker = new Explorer(empty, new Vector3(0, 0, 6f), 180f)
            {
                Land = SpotPlan.Height,
                Solids = plan.PushOut
            };
            walker.Add(new CabinSpot(shape, CabinAt));
            var start = new Vector2(-3f, 6f);
            walker.Put(Ground(start), 150f, -2f, false);
        }

        private void Body()
        {
            body = new GameObject("Body").AddComponent<WalkerBody>();
            body.transform.SetParent(transform, false);
            Model Get(string name, string standIn)
            {
                if (Models.Names().Contains(name)) return Models.Get(name);
                Debug.LogWarning($"model missing: {name} ({(standIns ? "stand-in shown" : "left out")})");
                return standIns ? StandIns.Make(standIn) : null;
            }
            Model arms = Get("PlayerArms", "arms"), own = Get("PlayerBody", "body");
            body.Make(arms == null ? null : Models.Spawn(arms, body.transform, true), arms?.Actions,
                own == null ? null : Models.Spawn(own, body.transform), own?.Actions);
            List<string> names = Models.Names();
            for (int i = 1; i < WalkerBody.Names.Length; i++)
            {
                string word = WalkerBody.Names[i];
                string name = names.Find(n => n.EndsWith(word, StringComparison.OrdinalIgnoreCase));
                Model item = name != null ? Models.Get(name) : null;
                if (item == null) Debug.LogWarning($"model missing: {word} ({(standIns ? "stand-in shown" : "left out")})");
                if (item == null && standIns) item = StandIns.Make(word);
                if (item != null) body.Item(i, Models.Spawn(item, body.transform, true), item.Bounds);
            }
        }

        /// <summary>The hour's light, the mist thicker in the morning, and what the fire and windows light.</summary>
        private void Light(float at, float flicker)
        {
            // Fog, colours, the dark front and the painted filter of the hour are the look on foot
            // (Scenery/Look.cs, look.json beside the game): the same here as in every world.
            Atmosphere.Day(at);
            Atmosphere.Fog(0f);
            Shader.SetGlobalFloat("_Season", 0f);
            // In the room the glass is clear; from outside the windows glow.
            Weather.Indoors = walker != null && walker.Indoors;

            float dark = Mathf.Lerp(.55f, 1f, Atmosphere.Night);
            int n = 0;
            // fire: how much of a fire it is, which glows in the fog.
            void Lamp(Vector3 where, float reach, Color colour, float strength, float fire = .15f)
            {
                if (n >= spots.Length) return;
                spots[n] = new Vector4(where.x, where.y, where.z, reach);
                colours[n] = colour * strength;
                colours[n++].w = fire;
            }
            var warm = new Color(1f, .52f, .2f);
            Lamp(Ground(SpotPlan.Fire) + Vector3.up * .7f, Mathf.Max(9f, Atmosphere.Look.Get("fire.reach")), warm, Atmosphere.Look.Get("lamps.fire") * dark * flicker, 1f);
            // Six of the cabin's lamps; the last place is the lantern's.
            float lampLight = Mathf.Lerp(Atmosphere.Look.Get("lamps.day"), Atmosphere.Look.Get("lamps.lamp"), Atmosphere.Dusk);
            float lampReach = Atmosphere.Look.Get("lamps.reach");
            StageRoom();
            if (stageLamps != null)
                foreach (Vector3 lamp in stageLamps) Lamp(lamp, lampReach, warm, lampLight);
            else for (int i = 0; i < shape.lamps.Length && i < 6; i++)
                Lamp(OfCabin(shape.lamps[i].x, shape.lamps[i].y, shape.lamps[i].z), lampReach, warm, lampLight);
            if (body != null && body.Held == 2 && walker != null)
                Lamp(walker.Eye + Quaternion.Euler(0, walker.Yaw, 0) * new Vector3(.25f, -.35f, .55f), 7f, warm, 1.3f * dark, .4f);
            Shader.SetGlobalVectorArray("_SpotLights", spots);
            Shader.SetGlobalVectorArray("_SpotColours", colours);
            Shader.SetGlobalFloat("_SpotCount", n);
        }

        private readonly Vector4[] roomAt = new Vector4[4], roomSize = new Vector4[4];
        private Wildbrush.Adventure.Play.Plan[] stagePlans;

        /// <summary>
        /// The room on the stage with its lamps on, for the shaders, as Play.Lamps.Room gives it in the game:
        /// the box over the roofed floors of the plan whose lamps these are.
        /// </summary>
        private void StageRoom()
        {
            int n = 0;
            if (stageLamps != null && stageLamps.Length > 0)
            {
                if (stagePlans == null)
                {
                    stagePlans = new Wildbrush.Adventure.Play.Plan[Rooms.Length];
                    for (int i = 0; i < Rooms.Length; i++) stagePlans[i] = Wildbrush.Adventure.Play.Plan.Load("Plan" + Rooms[i]);
                }
                foreach (Wildbrush.Adventure.Play.Plan one in stagePlans)
                {
                    if (one == null || n > 0) continue;
                    bool mine = false;
                    foreach (Wildbrush.Adventure.Play.PlanPlace lamp in one.Lamps)
                        if ((OfCabin(lamp.At.x, lamp.At.y, lamp.At.z) - stageLamps[0]).sqrMagnitude < .01f) mine = true;
                    if (!mine || !Wildbrush.Adventure.Play.Lamps.Box(one, out Vector3 centre, out Vector3 size)) continue;
                    Vector3 at = OfCabin(centre.x, centre.y, centre.z);
                    roomAt[n] = new Vector4(at.x, at.y, at.z, 1f);
                    roomSize[n++] = new Vector4(size.x * .5f, size.y * .5f, size.z * .5f, Mathf.PI);
                }
            }
            Shader.SetGlobalVectorArray("_Rooms", roomAt);
            Shader.SetGlobalVectorArray("_RoomSizes", roomSize);
            Shader.SetGlobalFloat("_RoomCount", n);
        }

        private bool scripted;

        private void Update()
        {
            float dt = Time.deltaTime;
            DeerStep(dt);
            if (scripted) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            if (keys != null)
            {
                if (keys.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
                var digits = new[] { keys.digit1Key, keys.digit2Key, keys.digit3Key, keys.digit4Key, keys.digit5Key };
                for (int i = 0; i < digits.Length; i++)
                    if (digits[i].wasPressedThisFrame) body.Hold(i);
                if (keys.eKey.wasPressedThisFrame)
                {
                    if (walker.BuildingHint != null) walker.Act();
                    else body.Reach((walker.Position - Ground(SpotPlan.Fire)).magnitude < 2.6f);
                }
            }
            walker.Tick(keys, Cursor.lockState == CursorLockMode.Locked ? mouse : null, dt);
        }

        private Vector3? eyeAt;

        private void LateUpdate()
        {
            // A fire flickers softly: slow, and never by much.
            float flicker = 1f + Mathf.Sin(Time.time * 6.1f) * .045f + Mathf.Sin(Time.time * 13.7f) * .025f;
            Light(hour, flicker);
            view.transform.SetPositionAndRotation(eyeAt ?? walker.Eye, lookAt ?? Quaternion.Euler(walker.Pitch, walker.Yaw, 0));
            if (stage == null) body.Follow(walker, view.transform, Time.deltaTime);
            plants.Draw(view);
        }

        private void OnDestroy() => deerActions?.Dispose();

        private struct View
        {
            public string Name;
            public float Hour, Yaw, Pitch;
            public Vector2 Feet;
            public float? Height;
            public int Held;
            public Vector3? Eye;
        }

        private IEnumerable<View> Views()
        {
            float inside = CabinAt.y + .6f;
            Vector3 door = OfCabin(3.3f, .6f, 1.95f), sofa = OfCabin(-1.2f, 1.75f, .05f);
            float Toward(Vector2 from, Vector2 to) => Mathf.Atan2(to.x - from.x, to.y - from.y) * Mathf.Rad2Deg;
            var lake = new Vector2(-3f, -19f);
            yield return new View { Name = "01-lake-to-cabin", Hour = 18f, Feet = lake, Height = SpotPlan.Water, Yaw = Toward(lake, SpotPlan.Cabin), Pitch = -1f };
            yield return new View { Name = "02-forest-path", Hour = 18f, Feet = new Vector2(10.5f, 3f), Yaw = 4f, Pitch = -3f };
            var meadow = new Vector2(8f, 7f);
            yield return new View { Name = "03-clearing-deer", Hour = 17.5f, Feet = meadow, Yaw = Toward(meadow, SpotPlan.Clearing), Pitch = 3f };
            var camp = new Vector2(-5f, -5f);
            yield return new View { Name = "04-campfire-night", Hour = 23f, Feet = camp, Yaw = Toward(camp, SpotPlan.Fire), Pitch = 12f };
            yield return new View { Name = "05-body", Hour = 18f, Feet = new Vector2(-3f, 6f), Yaw = 200f, Pitch = 68f };
            yield return new View { Name = "06-rod", Hour = 18f, Feet = new Vector2(-4f, -6.5f), Yaw = 185f, Pitch = 2f, Held = 1 };
            yield return new View { Name = "07-cabin-door", Hour = 19f, Feet = new Vector2(door.x, door.z), Height = inside, Yaw = 72f, Pitch = 10f };
            yield return new View { Name = "08-sofa-window", Hour = 18.5f, Feet = new Vector2(sofa.x, sofa.z), Height = inside, Eye = sofa, Yaw = 180f, Pitch = 3f, Held = 4 };
            yield return new View { Name = "09-near-grass", Hour = 18f, Feet = new Vector2(14f, 9f), Yaw = 30f, Pitch = 26f };
            var morning = new Vector2(-18f, -15f);
            yield return new View { Name = "10-morning-fog", Hour = 6.6f, Feet = morning, Height = SpotPlan.Water, Yaw = 45f, Pitch = -2f };
        }

        private IEnumerator Pictures(string folder)
        {
            const int rate = 30; // no more than needed: the PC is a live server and runs hot
            Directory.CreateDirectory(folder);
            scripted = true;
            AudioListener.volume = 0f;
            AudioListener.pause = true;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = rate;
#if !UNITY_WEBGL || UNITY_EDITOR
            Scripted.TakeOver();
#endif
            foreach (View one in Views())
            {
                hour = one.Hour;
                Vector3 feet = Ground(one.Feet);
                if (one.Height.HasValue) feet.y = one.Height.Value;
                walker.Put(feet, one.Yaw, one.Pitch, false);
                eyeAt = one.Eye;
                body.Hold(one.Held);
                for (int i = 0; i < rate; i++) yield return null;

                // Frame times with the frame rate let go, over a short burst.
                Application.targetFrameRate = -1;
                yield return null;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                double sum = 0, worst = 0, last = 0;
                const int frames = 40;
                for (int i = 0; i < frames; i++)
                {
                    yield return null;
                    double now = clock.Elapsed.TotalMilliseconds;
                    sum += now - last;
                    worst = Math.Max(worst, now - last);
                    last = now;
                }
                Application.targetFrameRate = rate;
                Debug.Log($"proof {one.Name}: frame {sum / frames:F1} ms average, {worst:F1} ms worst, {plants.Drawn} of {plants.Count} plants drawn");

                yield return new WaitForEndOfFrame();
                Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, one.Name + ".png"), shot.EncodeToPNG());
                Destroy(shot);
            }
            Application.Quit();
        }

        /// <summary>The cabin's walls, floor and deck for the walker, and the sofa to sit on.</summary>
        private sealed class CabinSpot : Building
        {
            private readonly CabinShape shape;
            private readonly Vector3 at;

            public CabinSpot(CabinShape shape, Vector3 at)
            {
                this.shape = shape;
                this.at = at;
            }

            public override float Yaw => 0f;
            /// <summary>The plan's own place of a world point: the half turn undone.</summary>
            private Vector3 Local(Vector3 world) => new Vector3(at.x - world.x, world.y - at.y, at.z - world.z);

            public override bool Indoors(Vector3 feet)
            {
                Vector3 p = Local(feet);
                return shape.Indoors(p.x, p.z) && p.y < 5f;
            }

            public override float Support(float x, float z, float height)
            {
                Vector3 p = Local(new Vector3(x, height, z));
                return at.y + shape.Support(p.x, p.z, p.y);
            }

            public override bool Blocked(Vector3 feet, float girth, bool leaving)
            {
                Vector3 p = Local(feet);
                return shape.Blocked(p.x, p.z, p.y, girth);
            }

            public override float CeilingAt(Vector3 feet)
            {
                Vector3 p = Local(feet);
                return at.y + shape.Ceiling(p.x, p.z, p.y);
            }

            public override bool Covers(Vector3 world)
            {
                Vector3 p = Local(world);
                return shape.Indoors(p.x, p.z);
            }

            public override bool Deed(Explorer walker, Vector3 ahead, out string hint, out Action press)
            {
                hint = null;
                press = null;
                foreach (PlanSpot s in shape.sit)
                {
                    Vector3 p = Local(walker.Position);
                    if (Mathf.Abs(s.y - .45f - p.y) > .4f || new Vector2(s.x - p.x, s.z - p.z).magnitude > 1.1f) continue;
                    // The plan gives the seat; the eye is that far again above it.
                    Vector3 eye = OfCabin(s.x, s.y + .7f, s.z);
                    Offer = OfCabin(s.x, s.y, s.z);
                    hint = "E sit";
                    float yaw = s.yaw + 180f;
                    press = () => walker.SitAt(eye, yaw, 5f, false);
                    return true;
                }
                return false;
            }
        }
    }
}

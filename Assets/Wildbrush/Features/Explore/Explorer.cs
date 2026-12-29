using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    /// <summary>
    /// First person in the painted world. No physics: the ground is the world's own height, and only
    /// trunks and cabin walls are in the way.
    /// </summary>
    public sealed class Explorer
    {
        public const float EyeHeight = 1.65f;
        private const float BodyRadius = .3f, Crouch = .14f, Wade = .35f, Ceiling = 70f, CabinTall = 5.8f;

        private readonly WorldData world;
        private readonly List<Plant> trunks = new List<Plant>();
        private Vector2Int trunkCell = new Vector2Int(int.MinValue, 0);
        private Pilot pilot;
        private Vector3 feet, flight;
        private float speedY, crouching, bob, stride, dip;
        private bool grounded = true;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public Vector3 Position => feet;
        public bool Grounded => grounded;
        public bool Flying => pilot.Flying;
        public Vector3 Eye { get; private set; }

        public Explorer(WorldData world, Vector3 spot, float yaw)
        {
            this.world = world;
            feet = Standing(spot);
            Yaw = yaw;
            Pitch = -2f;
            Eye = feet + Vector3.up * EyeHeight;
        }

        /// <summary>Where someone put down at this point stands: inside the world, not in a wall or trunk.</summary>
        private Vector3 Standing(Vector3 at)
        {
            var flat = Vector2.ClampMagnitude(new Vector2(at.x, at.z), WorldData.WalkRadius - 4f);
            Vector3 spot = Blocked(new Vector3(flat.x, world.Height(flat.x, flat.y), flat.y));
            spot.y = world.Height(spot.x, spot.z);
            return spot;
        }

        public void Tick(Keyboard keys, Mouse mouse, float dt)
        {
            dt = Mathf.Min(dt, 1f / 30f);
            if (mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue();
                Yaw += look.x * .12f;
                Pitch = Mathf.Clamp(Pitch - look.y * .10f, -80f, 80f);
            }
            var stick = Vector2.zero;
            bool space = false, pressed = false, shift = false, sink = false, fly = false;
            if (keys != null)
            {
                stick = new Vector2(
                    Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed),
                    Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed));
                space = keys.spaceKey.isPressed;
                pressed = keys.spaceKey.wasPressedThisFrame;
                shift = keys.shiftKey.isPressed;
                sink = keys.cKey.isPressed || keys.leftCtrlKey.isPressed;
                fly = keys.fKey.wasPressedThisFrame;
            }

            bool wasFlying = pilot.Flying;
            Jump jump = Motion.Step(ref pilot, grounded, space, pressed, shift, fly, dt);
            Vector3 move = Quaternion.Euler(0, Yaw, 0) * new Vector3(stick.x, 0, stick.y).normalized;
            float deep = Mathf.InverseLerp(WorldData.WaterLevel, WorldData.WaterLevel - Wade, world.Height(feet.x, feet.z));
            Vector3 velocity;
            if (pilot.Flying)
            {
                if (!wasFlying)
                {
                    flight = move * Motion.WalkSpeed + Vector3.up * (grounded ? Motion.TakeOff : speedY);
                    crouching = 0f;
                }
                flight = Motion.Fly(flight, stick, Yaw, Pitch, space && pilot.SpaceReady, sink, shift, dt);
                flight = Motion.Limit(flight, feet, new Vector3(0, 0, 0), WorldData.WalkRadius, -20f, Ceiling);
                velocity = flight;
            }
            else
            {
                if (wasFlying) speedY = grounded ? 0f : flight.y;
                if (jump == Jump.Super && crouching <= 0f) crouching = Crouch;
                else if (jump == Jump.Normal && crouching <= 0f) speedY = Motion.JumpSpeed;
                else if (crouching > 0f && (crouching -= dt) <= 0f)
                {
                    speedY = Motion.SuperJumpSpeed;
                    pilot.Jumped = true;
                }
                else speedY = Motion.Vertical(speedY, grounded, dt);
                float pace = (shift ? Motion.RunSpeed : Motion.WalkSpeed) * (grounded ? Mathf.Lerp(1f, .5f, deep) : 1f);
                Vector3 along = Motion.Limit(move * pace, feet, Vector3.zero, WorldData.WalkRadius, -100f, 1000f);
                velocity = new Vector3(along.x, speedY, along.z);
            }

            Vector3 next = Blocked(feet + velocity * dt);
            float ground = world.Height(next.x, next.z);
            bool wasGrounded = grounded;
            if (next.y <= ground + 1e-3f)
            {
                next.y = ground;
                grounded = true;
                if (pilot.Flying) flight.y = Mathf.Max(flight.y, 0f);
            }
            // Walking downhill stays on the ground instead of skipping off it.
            else if (wasGrounded && !pilot.Flying && speedY <= 0f && next.y - ground < .35f)
            {
                next.y = ground;
                grounded = true;
            }
            else grounded = false;
            float walked = new Vector2(next.x - feet.x, next.z - feet.z).magnitude;
            feet = next;

            bob += dt;
            if (grounded) stride += walked * 3.4f;
            float step = grounded && walked > .001f ? Mathf.Abs(Mathf.Sin(stride)) * .045f : 0f;
            float hover = pilot.Flying ? Mathf.Sin(bob * 2.2f) * .06f : 0f;
            dip = Mathf.MoveTowards(dip, crouching > 0f ? .35f : 0f, dt * 3f);
            Eye = feet + Vector3.up * (EyeHeight + step + hover - dip);
        }

        private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);

        /// <summary>Push a body out of any trunk or cabin it would be inside.</summary>
        private Vector3 Blocked(Vector3 p)
        {
            var cell = new Vector2Int(Mathf.FloorToInt(p.x / 8f), Mathf.FloorToInt(p.z / 8f));
            if (cell != trunkCell)
            {
                trunkCell = cell;
                trunks.Clear();
                Scatter.Trees(world, (cell.x - 1) * 8f, (cell.y - 1) * 8f, 24f, trunks);
            }
            foreach (Plant tree in trunks)
            {
                if (p.y > tree.Y + tree.Height) continue;
                var away = new Vector2(p.x - tree.X, p.z - tree.Z);
                float keep = BodyRadius + .1f + tree.Height * .012f, distance = away.magnitude;
                if (distance >= keep) continue;
                away = distance > .001f ? away / distance : Vector2.right;
                p.x = tree.X + away.x * keep;
                p.z = tree.Z + away.y * keep;
            }
            foreach (Cabin cabin in world.Cabins)
            {
                if (p.y > world.Height(cabin.X, cabin.Z) + CabinTall) continue;
                Quaternion turn = Quaternion.Euler(0, cabin.Yaw, 0);
                var centre = new Vector3(cabin.X, p.y, cabin.Z);
                Vector3 local = Quaternion.Inverse(turn) * (p - centre);
                const float halfX = 3.2f + BodyRadius, halfZ = 2.3f + BodyRadius;
                float inX = halfX - Mathf.Abs(local.x), inZ = halfZ - Mathf.Abs(local.z);
                if (inX <= 0f || inZ <= 0f) continue;
                if (inX < inZ) local.x = Mathf.Sign(local.x) * halfX;
                else local.z = Mathf.Sign(local.z) * halfZ;
                p = centre + turn * local;
            }
            return p;
        }
    }
}

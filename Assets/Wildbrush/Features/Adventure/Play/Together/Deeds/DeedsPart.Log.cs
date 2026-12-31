using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // A long log over a stream. Two carry it in one go; one alone takes it over in two halves.
    public sealed partial class DeedsPart
    {
        private const string Bridge = "deed.log.";
        private const float Length = 9f;

        /// <summary>The laid log, as the walker stands on it.</summary>
        private sealed class Footbridge : Building
        {
            public Vector3 A, B;

            public override float Yaw => Mathf.Atan2(B.x - A.x, B.z - A.z) * Mathf.Rad2Deg;
            public override bool Indoors(Vector3 feet) => false;

            public override float Support(float x, float z, float height)
            {
                Vector2 along = new Vector2(B.x - A.x, B.z - A.z), to = new Vector2(x - A.x, z - A.z);
                float t = Mathf.Clamp01(Vector2.Dot(to, along) / Mathf.Max(.01f, along.sqrMagnitude));
                if ((to - along * t).sqrMagnitude > .55f * .55f) return float.NegativeInfinity;
                float deck = Mathf.Lerp(A.y, B.y, t) + .25f;
                return height > deck - 1f ? deck : float.NegativeInfinity;
            }
        }

        private Vector3 logHome;
        private bool hasLog, bridged;
        private Transform logShown, halfShown;

        private int Halves => (int)Play.State.Number(Bridge + "halves");

        private void BeginLog()
        {
            logShown = Shape("LongLog", .24f, 0x5a3c24);
            halfShown = Shape("HalfLog", .24f, 0x5a3c24);
            if (!Spots.First(Play.World, PlaceType.Cabin, out MapPlace cabin)) return;
            // The same spot in every game: from the map alone.
            var dice = new System.Random(Play.World.Seed * 29 + 11);
            for (int i = 0; i < 40 && !hasLog; i++)
            {
                float a = (float)dice.NextDouble() * 6.283f, far = 28f + (float)dice.NextDouble() * 30f;
                float x = cabin.X + Mathf.Sin(a) * far, z = cabin.Z + Mathf.Cos(a) * far;
                if (Play.World.Height(x, z) < WorldData.WaterLevel + .3f || Mathf.Abs(Play.World.Height(x + 3f, z) - Play.World.Height(x - 3f, z)) > 1f) continue;
                logHome = Ground(x, z);
                hasLog = true;
            }
        }

        private Vector3 Laid(string end) => Ground((float)Play.State.Number(Bridge + end + "x"), (float)Play.State.Number(Bridge + end + "z"));

        /// <summary>From one bank over water to the other, straight ahead.</summary>
        private bool Crossing(out Vector3 far)
        {
            float yaw = Play.Walker.Yaw * Mathf.Deg2Rad;
            var ahead = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            bool wet = false;
            for (float d = 1f; d <= Length; d += .5f)
            {
                Vector3 at = Ground(Feet.x + ahead.x * d, Feet.z + ahead.z * d);
                if (at.y < WorldData.WaterLevel - .1f) wet = true;
                else if (wet && at.y > WorldData.WaterLevel + .1f)
                {
                    far = Ground(at.x + ahead.x * .5f, at.z + ahead.z * .5f);
                    return Feet.y > WorldData.WaterLevel;
                }
            }
            far = default;
            return false;
        }

        private bool AtCrossing(out Vector3 far)
        {
            if (!Crossing(out far)) return false;
            // The second half goes beside the first.
            return Halves == 0 || Vector3.Distance(Feet, Laid("a")) < 3.5f || Vector3.Distance(Feet, Laid("b")) < 3.5f;
        }

        private bool OfferLog()
        {
            if (!hasLog || Halves >= 2 || !OnFoot || Vector3.Distance(Feet, logHome) > 3.5f) return false;
            int hands = Holders(SharedDeed.Log);
            Offer(hands > 0 ? "take the other end" : "lift the long log", () =>
            {
                Hold(SharedDeed.Log);
                Play.Say(Holders(SharedDeed.Log) > 1 ? "Carry it to a stream together" : "Alone you take half: two trips", 3f);
            });
            return true;
        }

        private string LogWords() => AtCrossing(out _) ? "lay it across" : "put the log back";

        private void LayOrDrop()
        {
            if (!AtCrossing(out Vector3 far))
            {
                LetGo();
                return;
            }
            int hands = Holders(SharedDeed.Log);
            if (Halves == 0)
            {
                Play.State.Numbers[Bridge + "ax"] = Feet.x;
                Play.State.Numbers[Bridge + "az"] = Feet.z;
                Play.State.Numbers[Bridge + "bx"] = far.x;
                Play.State.Numbers[Bridge + "bz"] = far.z;
            }
            Play.State.Numbers[Bridge + "halves"] = Mathf.Min(2, Halves + Mathf.Min(2, hands));
            Play.Say(Halves >= 2 ? "A bridge" : "Half of it lies there. Fetch the other half", 3f);
            LetGo();
        }

        private void Logs()
        {
            int halves = Halves;
            if (halves >= 2 && mine.Doing == SharedDeed.Log) LetGo();
            if (halves >= 2 && !bridged)
            {
                bridged = true;
                Play.Walker.Add(new Footbridge { A = Laid("a"), B = Laid("b") });
            }
            int hands = halves < 2 ? Holders(SharedDeed.Log) : 0;
            Vector3 up = Vector3.up * .25f;
            if (halves >= 2) Stretch(logShown, true, Laid("a") + up, Laid("b") + up);
            else if (hands >= 2) Stretch(logShown, true, holders[0].at + Vector3.up * .95f, holders[1].at + Vector3.up * .95f);
            else if (hands == 1)
            {
                Vector3 side = Quaternion.Euler(0f, holders[0].yaw, 0f) * Vector3.right * .35f, along = Quaternion.Euler(0f, holders[0].yaw, 0f) * Vector3.forward * 1.6f;
                Stretch(logShown, true, holders[0].at + side + along + Vector3.up * .9f, holders[0].at + side - along + Vector3.up * .5f);
            }
            else Stretch(logShown, hasLog, logHome + up + Vector3.left * (halves == 1 ? 2f : 4f), logHome + up + Vector3.right * (halves == 1 ? 2f : 4f));
            // The half already laid reaches from the near bank to the middle.
            Stretch(halfShown, halves == 1, Laid("a") + up, Vector3.Lerp(Laid("a"), Laid("b"), .5f) + up);
        }
    }
}

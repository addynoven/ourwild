using UnityEngine;
using Wildbrush.World;
using Wildbrush.Explore;
using Wildbrush.Scenery;

namespace Wildbrush.Studio
{
    /// <summary>What sharing needs of the screen: a visit, the view to share, and a clean picture.</summary>
    public sealed partial class StudioScreen
    {
        /// <summary>Someone else's world: one walks and flies in it, and nothing is painted or saved.</summary>
        public bool Visiting { get; private set; }
        /// <summary>No more saving: the files on disk are about to be taken from under this world.</summary>
        public bool Frozen { get; set; }
        /// <summary>True while a photo is taken: nothing that helps the painter is in it.</summary>
        public bool Shutter { get; set; }

        private WorldData visit;

        /// <summary>The app: walk in someone else's world without restarting. Theirs is never saved.</summary>
        public void BeginVisit(WorldData theirs)
        {
            if (!May(Power.ReplaceWorld)) return;
            if (!Visiting) PageHidden(); // the player's own is kept first
            ShutPage();
            Visiting = false;
            Swap(theirs);
            Visiting = true;
            StepIn();
        }

        /// <summary>Back to the player's own world, as it was saved.</summary>
        public void EndVisit()
        {
            Visiting = false;
            Frozen = false;
            ShutPage();
            Swap(LoadOrNew());
        }

        /// <summary>Where the painter's camera was before the title's worlds took its place.</summary>
        private (float yaw, float pitch, float distance, Vector3 target)? above;

        /// <summary>
        /// A world to look at behind the title, which goes on standing. It is nobody's and is never saved: like a visit,
        /// but nobody glides down. From above round <paramref name="at"/>, or (no distance) on foot there.
        /// </summary>
        public void BeginView(WorldData shown, Vector3 at, float yaw, float pitch, float distance)
        {
            if (Adventure != null) return;
            if (!Visiting) PageHidden(); // the player's own is kept first
            above ??= (Orbit.Yaw, Orbit.Pitch, Orbit.Distance, Orbit.Target);
            Visiting = false;
            Swap(shown);
            Visiting = true;
            travel = -1f;
            climbing = false;
            bool low = distance <= 0f;
            Orbit.Place(yaw, low ? 35f : pitch, low ? 70f : distance, at);
            Frame();
            if (!low) return;
            Walker = new Explorer(World, at, yaw, life);
            if (!PhoneLook.On) Walker.Boulders = new Boulders(World).Round;
            View.Light(at);
        }

        /// <summary>The page before it goes, and the player's own world is there again, seen from where they saw it last.</summary>
        public void EndView()
        {
            ShutPage();
            if (!Visiting || Adventure != null) return;
            Visiting = false;
            Walker = null;
            Swap(LoadOrNew());
            if (above.HasValue) Orbit.Place(above.Value.yaw, above.Value.pitch, above.Value.distance, above.Value.target);
            above = null;
            Frame();
        }

        /// <summary>Turn the camera of a world that is only looked at.</summary>
        public void Look(float yaw)
        {
            if (Walker == null)
            {
                Orbit.Place(yaw, Orbit.Pitch, Orbit.Distance, Orbit.Target);
                Frame();
                return;
            }
            Walker.Put(Walker.Position, yaw, Walker.Pitch, true);
            view.transform.SetPositionAndRotation(Walker.Eye, Quaternion.Euler(Walker.Pitch, yaw, 0f));
        }

        private void Swap(WorldData next)
        {
            // One does not undo into another world, so no copy is kept for it.
            Put(next, Gently, false);
            brush = new Painting(World);
            saveAt = -1f;
            ShowSeason();
        }

        /// <summary>The visited world is now the player's own.</summary>
        public void KeepVisit()
        {
            if (!Visiting || !May(Power.KeepWorld)) return;
            Keeping.Adopt(Seen(), savePath);
            Visiting = false;
        }

        /// <summary>The world kept aside and the present one change places.</summary>
        public void BringOldBack()
        {
            if (Visiting || !May(Power.ReplaceWorld)) return;
            PageHidden();
            if (Keeping.BringBack(savePath)) Swap(LoadOrNew());
        }

        public bool HasOldWorld => System.IO.File.Exists(Keeping.Aside(savePath));
        public bool HasOwnWorld => Keeping.HasOwn(savePath);

        /// <summary>A world file the player chose takes the own one's place; that one is kept aside.</summary>
        public bool OpenFile(string path)
        {
            if (Visiting || !May(Power.ReplaceWorld) || WorldFile.Check(path) != WorldFile.Verdict.Ok) return false;
            PageHidden();
            Keeping.Adopt(WorldStore.Load(path), savePath);
            Swap(LoadOrNew());
            return true;
        }

        /// <summary>A copy of the world that opens where the player is now, looking the same way.</summary>
        public WorldData Seen()
        {
            WorldData copy = World.Clone();
            if (Walker != null && !climbing) copy.Left = Walker.Leaving;
            else
            {
                Orbit.Pose(out Vector3 eye, out Quaternion look);
                Vector3 angles = look.eulerAngles, at = Orbit.Target;
                copy.Left = Keeping.FromAbove(World, eye.x, eye.y, eye.z, angles.y, angles.x, at.x, at.y, at.z, Explorer.EyeHeight, 65f);
            }
            return copy;
        }
    }
}

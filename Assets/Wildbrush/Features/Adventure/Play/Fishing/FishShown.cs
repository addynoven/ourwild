using System;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Object = UnityEngine.Object;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The one fish seen whole: when it jumps, when it comes up, and in the hand.</summary>
    internal sealed class FishShown
    {
        private readonly Transform root;
        /// <summary>Moved and scaled in place of the model itself, whose own turn and size belong to its file.</summary>
        private GameObject body;
        private ActionMixer actions;
        private string made;
        private int fight, held, playing = -1;
        private float at;

        /// <summary>Metres from snout to tail.</summary>
        public float Length { get; private set; }
        /// <summary>Where it was last put; also while its model is missing, for the line that holds it.</summary>
        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; } = Quaternion.identity;

        public FishShown(Transform root) => this.root = root;

        /// <summary>Make ready a fish of this weight, still unseen.</summary>
        public void Ready(FishKind kind, double kg)
        {
            Model model = Models.Get(Items.Of(kind.Id).Model);
            float size = (float)Math.Pow(kg / kind.Usual, 1 / 3.0);
            Length = Mathf.Max(.05f, model != null ? model.Bounds.size.z : .3f) * size;
            if (made != kind.Id)
            {
                Drop();
                if (model == null) return;
                body = new GameObject("Fish");
                body.transform.SetParent(root, false);
                actions = new ActionMixer(Models.Spawn(model, body.transform), model.Actions);
                fight = actions.Find("Fight", "Swim");
                held = actions.Find("Held", "Swim");
                made = kind.Id;
            }
            body.transform.localScale = Vector3.one * size;
            Show(false);
        }

        public void Show(bool on)
        {
            if (body != null && body.activeSelf != on) body.SetActive(on);
        }

        public void Pose(Vector3 position, Quaternion turn, bool inHand, float step)
        {
            Position = position;
            Rotation = turn;
            if (body == null) return;
            body.transform.SetPositionAndRotation(position, turn);
            int wanted = inHand ? held : fight;
            if (playing != wanted)
            {
                playing = wanted;
                at = 0f;
                actions.Set((wanted, 1f));
            }
            at += step;
            float length = actions.Length(wanted);
            if (length > 0f) actions.At(wanted, at % length);
        }

        private void Drop()
        {
            actions?.Dispose();
            actions = null;
            if (body != null) Object.Destroy(body);
            body = null;
            made = null;
            playing = -1;
        }

        public void End() => Drop();
    }
}

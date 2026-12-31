using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    public sealed partial class Craft
    {
        private sealed class JobView
        {
            public Station Station;
            public Transform Root;
            public GameObject Thing;
            public Puffs Vapour;
            public float Grown;
            public bool Done;
            public string Take;
        }

        private static readonly Station[] Stations = (Station[])Enum.GetValues(typeof(Station));
        private readonly List<JobView> views = new List<JobView>();
        private readonly Dictionary<Station, Action> takes = new Dictionary<Station, Action>();
        private GameObject dish;
        private float dishTime;

        private void BeginJobs()
        {
            foreach (Station station in Stations)
            {
                Station at = station;
                takes[at] = () => Take(at);
                if (data.Jobs.TryGetValue(at, out Job job)) Look(at, job);
            }
        }

        private void Make(string id)
        {
            Recipe recipe = Book.Recipe(id);
            if (recipe == null) return;
            if (!Place(recipe, out Station station, out Vector3 at))
            {
                Refuse(recipe.At == Station.Campfire ? "This needs a burning fire" : recipe.At == Station.Stove ? "This needs the stove" :
                    recipe.At == Station.Workbench ? "This needs the workbench" : "This needs the desk");
                return;
            }
            if (data.Jobs.TryGetValue(station, out Job other))
            {
                Refuse(other.Waiting > 0 ? "First take what is ready here" : "One thing at a time here");
                return;
            }
            if (!Play.State.CanMake(Play.Me, recipe, station) || !Play.State.Pay(Play.Me, recipe.Needs, false))
            {
                Refuse("Something is still missing");
                return;
            }
            var job = new Job { Recipe = id, Left = Job.Takes(recipe, Play.Kind("hands")), X = at.x, Y = at.y, Z = at.z };
            data.Jobs[station] = job;
            Play.Get<IHands>()?.Do("pickup", at);
            Look(station, job);
        }

        /// <summary>Not now, and why. The page that asked hears it and says it; nothing was paid.</summary>
        private void Refuse(string words)
        {
            if (!Play.Studio.PageOpen) Play.Say(words);
            Play.Tell("refused", words);
        }

        /// <summary>The nearest place here that can make this, and where on it the thing sits.</summary>
        private bool Place(Recipe recipe, out Station station, out Vector3 at)
        {
            Vector3 from = Play.Walker.Position;
            Vector3 ahead = Quaternion.Euler(0f, Play.Walker.Yaw, 0f) * Vector3.forward;
            station = Station.Hands;
            at = from + ahead * .8f;
            if (recipe.At == Station.Hands) return true;
            float near = float.MaxValue;
            foreach (Campfire one in fires)
            {
                float far = (one.At - from).sqrMagnitude;
                if (!one.Fire.Burning || far > 20f || far >= near || !Book.Works(recipe, Station.Campfire)) continue;
                near = far;
                station = Station.Campfire;
                at = one.At + Vector3.up * .53f;
            }
            IReadOnlyList<StationAt> all = Play.Get<ICabin>()?.Stations;
            for (int i = 0; all != null && i < all.Count; i++)
            {
                StationAt one = all[i];
                Station kind = one.Kind == "cook" ? Station.Stove : one.Kind == "craft" ? Station.Workbench : one.Kind == "read" ? Station.Desk : Station.Hands;
                float far = (one.At - from).sqrMagnitude;
                if (kind == Station.Hands || far > 12f || far >= near || !Book.Works(recipe, kind)) continue;
                near = far;
                station = kind;
                at = one.At + Quaternion.Euler(0f, one.Yaw, 0f) * Vector3.forward * .65f + Vector3.up * (kind == Station.Desk ? .8f : .92f);
            }
            return near < float.MaxValue;
        }

        /// <summary>Something to see while it is made: a pot over the fire or on the stove, else the thing itself.</summary>
        private void Look(Station station, Job job)
        {
            Recipe recipe = Book.Recipe(job.Recipe);
            if (recipe == null) return;
            var at = new Vector3(job.X, job.Y, job.Z);
            var view = new JobView { Station = station, Root = new GameObject("Making").transform, Take = "take the " + recipe.Name.ToLowerInvariant() };
            view.Root.SetParent(root, false);
            view.Root.position = at;
            bool pot = station == Station.Campfire || station == Station.Stove;
            if (station == Station.Campfire) shapes.Rack(view.Root).transform.localPosition = Vector3.down * .53f;
            if (pot)
            {
                view.Thing = shapes.Pot(view.Root);
                view.Vapour = NewPuffs(view.Root, vapour, 7, new Color(.93f, .91f, .90f, .5f), .28f, .08f, .08f, .3f, 2.4f);
                view.Vapour.At(at + Vector3.up * .2f);
            }
            else
            {
                view.Thing = Show(Items.Of(recipe.Gives ?? recipe.Needs[0].Item).Model, view.Root, at, Play.Walker.Yaw + 25f);
                Color dust = station == Station.Desk ? new Color(.35f, .33f, .5f, .7f) : new Color(.86f, .68f, .44f, .8f);
                view.Vapour = NewPuffs(view.Root, vapour, 6, dust, .18f, .16f, .025f, .02f, 1.1f);
                view.Vapour.At(at + Vector3.up * .08f);
            }
            view.Root.localScale = Vector3.one * .01f;
            views.Add(view);
        }

        private void TickJobs(float step)
        {
            foreach (Station station in Stations)
            {
                if (!data.Jobs.TryGetValue(station, out Job job)) continue;
                job.Left = Mathf.Max(0f, job.Left - step);
                if (job.Ready && job.Waiting == 0) Finish(station, job);
            }
            for (int i = views.Count - 1; i >= 0; i--)
            {
                JobView view = views[i];
                view.Grown = Mathf.MoveTowards(view.Grown, view.Done ? 0f : 1f, step * 2f);
                view.Root.localScale = Vector3.one * Mathf.Max(.01f, Mathf.SmoothStep(0f, 1f, view.Grown));
                bool cooking = !view.Done && data.Jobs.TryGetValue(view.Station, out Job job) && !job.Ready;
                view.Vapour.Tick(step, cooking ? 1f : !view.Done && (view.Station == Station.Campfire || view.Station == Station.Stove) ? .35f : 0f);
                if (!view.Done || view.Grown > 0f) continue;
                puffs.Remove(view.Vapour);
                view.Vapour.Discard();
                UnityEngine.Object.Destroy(view.Root.gameObject);
                views.RemoveAt(i);
            }
        }

        private void Finish(Station station, Job job)
        {
            Recipe recipe = Book.Recipe(job.Recipe);
            if (recipe == null)
            {
                Clear(station);
                return;
            }
            var at = new Vector3(job.X, job.Y, job.Z);
            Play.State.Made(recipe);
            Play.Tell(recipe.At == Station.Campfire || recipe.At == Station.Stove ? "cooked" : "crafted", recipe.Id, recipe.Count, at);
            if (recipe.Gives == null)
            {
                Play.Say(recipe.Name + ", done");
                Clear(station);
                return;
            }
            int got = Play.Gain(recipe.Gives, recipe.Count, at);
            job.Waiting = recipe.Count - got;
            if (job.Waiting > 0) return;
            Play.Say(recipe.Name + ", ready");
            Clear(station);
        }

        private void Clear(Station station)
        {
            data.Jobs.Remove(station);
            foreach (JobView view in views)
                if (view.Station == station)
                    view.Done = true;
        }

        private void OfferJobs()
        {
            foreach (JobView view in views)
            {
                if (view.Done || !data.Jobs.TryGetValue(view.Station, out Job job) || job.Waiting <= 0) continue;
                Consider(view.Root.position + Vector3.up * .1f, view.Take, takes[view.Station]);
            }
        }

        private void Take(Station station)
        {
            if (!data.Jobs.TryGetValue(station, out Job job)) return;
            Recipe recipe = Book.Recipe(job.Recipe);
            var at = new Vector3(job.X, job.Y, job.Z);
            Deed("pickup", at, () =>
            {
                if (job.Waiting <= 0 || recipe == null) return;
                job.Waiting -= Play.Gain(recipe.Gives, job.Waiting, at);
                if (job.Waiting <= 0) Clear(station);
            });
        }

        private void Eat(string meal)
        {
            Kindness kindness = Play.State.Eat(Play.Me, meal, Play.Hour);
            if (kindness == null) return;
            Play.State.Numbers["kind_" + meal] = Play.State.Day;
            Play.Say(kindness.Words, 3.5f);
            IHands hands = Play.Get<IHands>();
            bool tea = meal == "herb_tea";
            // The hands know how to drink from a mug; anything else is held up here for a moment.
            if (tea && hands != null && hands.Do("drink", Play.Walker.Eye)) return;
            EndMeal();
            Transform eye = Play.Camera.transform;
            dish = Show(tea ? "Mug" : Items.Of(meal).Model, eye, eye.position, 0f, true) ?? Show("Mug", eye, eye.position, 0f, true);
            dishTime = 0f;
            if (dish != null) dish.transform.localPosition = new Vector3(.1f, -.55f, .5f);
        }

        private void TickMeal(float step)
        {
            if (dish == null) return;
            dishTime += step;
            float up = Mathf.SmoothStep(0f, 1f, dishTime / .6f) * (1f - Mathf.SmoothStep(0f, 1f, (dishTime - 2f) / .6f));
            dish.transform.localPosition = new Vector3(.1f, -.55f + .33f * up, .5f);
            if (dishTime >= 2.6f) EndMeal();
        }

        private void EndMeal()
        {
            if (dish != null) UnityEngine.Object.Destroy(dish);
            dish = null;
        }
    }
}

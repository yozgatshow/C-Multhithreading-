using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>
    /// A chapter of the story, written as an iterator that waits for the player. The helpers here are its vocabulary.
    /// Every start makes a new object, so a mission can keep its state in plain fields.
    /// </summary>
    public abstract class Mission
    {
        protected readonly Game game;

        /// <summary>Everybody the mission brought along; they leave some time after it ends.</summary>
        public readonly List<Human> Cast = new List<Human>();
        public Car SpecialCar { get; protected set; }
        readonly List<GameObject> items = new List<GameObject>();

        public abstract string Title { get; }
        public abstract MoodKind Mood { get; }
        public abstract int Reward { get; }
        public abstract IEnumerator Run();

        protected Mission(Game game)
        {
            this.game = game;
        }

        protected Hud Hud => game.Hud;
        protected Human Ziya => game.Player.Human;
        protected Places Places => game.City.Places;
        protected bool Touch => game.Input.Touch;

        protected static Vector3 Offset(Vector3 p, float east, float north) => new Vector3(p.x + east, p.y, p.z + north);

        /* ---------- waiting ---------- */

        protected void Fail(string reason) => game.Missions.Abort(reason);

        /// <summary>Checks once per game step. A condition may call <see cref="Fail"/>; then the script never continues.</summary>
        protected IEnumerator Until(Func<bool> condition)
        {
            while (!condition() || game.Missions.Aborting) yield return null;
        }

        protected IEnumerator Wait(float seconds)
        {
            float end = game.Clock + seconds;
            while (game.Clock < end) yield return null;
        }

        /* ---------- telling ---------- */

        /// <summary>A full-screen page with a picture. The world stands still until the button is pressed.</summary>
        protected IEnumerator Page(string picture, string title, string text, string button)
        {
            game.Screens.ShowStory(picture, title, text, button);
            game.SetMode(GameMode.Story);
            game.Audio.Music(MusicTrack.Club);
            while (!game.Screens.StoryDone) yield return Routine.NextFrame;
            game.SetMode(GameMode.Play);
            game.Audio.Music(MusicTrack.None);
            if (picture != "pusu" && Ziya.Car == null && !game.Missions.Tense) game.Camera.CloseUpTime = 3.6f;
        }

        /* ---------- tasks ---------- */

        /// <summary>Marks a place and waits until the player is there.</summary>
        protected IEnumerator GoTo(Vector3 place, string objective, float radius = 4.5f, bool onFoot = false)
        {
            Hud.SetObjective(objective);
            var blip = game.Blips.Add(place);
            game.Missions.Route = blip;
            try
            {
                yield return Until(() => MathX.DistXZ(PlayerSpot, place) < radius && (!onFoot || Ziya.Car == null));
            }
            finally
            {
                game.Blips.Remove(blip);
                game.Missions.Route = null;
            }
        }

        protected Vector3 PlayerSpot => Ziya.Car != null ? Ziya.Car.Position : Ziya.Pos;

        /// <summary>Waits until everybody on the list is down.</summary>
        protected IEnumerator Defeat(List<Human> foes, string objective)
        {
            var marks = new List<Blip>();
            foreach (var foe in foes) marks.Add(game.Blips.Add(foe, Blips.Amber));
            game.Missions.SetTense(true);
            int shown = -1;
            try
            {
                yield return Until(() =>
                {
                    int left = 0;
                    for (int i = 0; i < foes.Count; i++)
                    {
                        marks[i].Hidden = foes[i].Dead;
                        if (!foes[i].Dead) left++;
                    }
                    if (left != shown) Hud.SetObjective(objective + " (" + left + ")");
                    shown = left;
                    return left == 0;
                });
            }
            finally
            {
                foreach (var mark in marks) game.Blips.Remove(mark);
                game.Missions.SetTense(false);
            }
        }

        protected IEnumerator LosePolice(string objective)
        {
            Hud.SetObjective(objective);
            yield return Until(() => game.Police.Heat < 1f);
        }

        /* ---------- cast ---------- */

        /// <summary>A story figure that stands still and turns to the player.</summary>
        protected Human Bystander(string type, float x, float z, float yaw, bool scared = false)
        {
            var h = game.People.Spawn(HumanKind.Npc, type, x, z, yaw);
            h.Keep = true;
            if (scared)
            {
                h.Pose = HumanPoseKind.Scared;
                h.Safe = true;
            }
            Cast.Add(h);
            return h;
        }

        protected Human Gangster(float x, float z, GunKind gun)
        {
            var h = game.People.SpawnGangster(x, z, MathX.Pi, gun);
            Cast.Add(h);
            return h;
        }

        /// <summary>Kuzguns that already know the player is there; the plan holds offsets to the east and north.</summary>
        protected List<Human> Ambush(Vector3 center, GunKind even, GunKind odd, params (float east, float north)[] plan)
        {
            var group = new List<Human>();
            for (int i = 0; i < plan.Length; i++)
            {
                var h = Gangster(center.x + plan[i].east, center.z + plan[i].north, i % 2 == 1 ? odd : even);
                h.Alert = true;
                group.Add(h);
            }
            return group;
        }

        protected List<Human> Allies(int count, float x, float z)
        {
            var group = new List<Human>();
            for (int i = 0; i < count; i++)
            {
                var h = game.People.Spawn(HumanKind.Ally, HumanTypes.Goon, x + (i - count * .5f) * 1.2f, z - 1.6f, Ziya.Yaw, i % 2 == 1 ? GunKind.Revolver : GunKind.Tommy);
                h.Hp = 260f;
                h.FormationAngle = (i - (count - 1) * .5f) * .8f;
                h.Keep = true;
                group.Add(h);
                Cast.Add(h);
            }
            return group;
        }

        protected void Dismiss(List<Human> group)
        {
            foreach (var h in group)
                if (!h.Removed) game.People.Remove(h);
        }

        /// <summary>The bag to collect.</summary>
        protected GameObject PlaceBag(float x, float z)
        {
            var bag = new GameObject("Kese");
            bag.transform.SetParent(game.City.Root, false);
            bag.transform.position = new Vector3(x, CityLayout.Ground(x, z) + .25f, z);
            foreach (var part in ResourceBank.Parts("Props/MoneyBag"))
            {
                var piece = new GameObject(part.Name);
                piece.transform.SetParent(bag.transform, false);
                piece.transform.localPosition = part.Matrix.GetColumn(3);
                piece.transform.localRotation = part.Matrix.rotation;
                piece.transform.localScale = part.Matrix.lossyScale;
                piece.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                piece.AddComponent<MeshRenderer>().sharedMaterial = ResourceBank.Material("Prop");
            }
            items.Add(bag);
            return bag;
        }

        protected void Collect(GameObject bag)
        {
            items.Remove(bag);
            UnityEngine.Object.Destroy(bag);
        }

        /* ---------- end ---------- */

        /// <summary>Right after the end, whatever the outcome.</summary>
        public void ClearItems()
        {
            foreach (var item in items) UnityEngine.Object.Destroy(item);
            items.Clear();
        }

        /// <summary>A little later, when the player has moved on.</summary>
        public void ClearCast()
        {
            Dismiss(Cast);
            Cast.Clear();
            if (SpecialCar != null && SpecialCar != Ziya.Car) game.Fleet.Remove(SpecialCar);
        }
    }
}

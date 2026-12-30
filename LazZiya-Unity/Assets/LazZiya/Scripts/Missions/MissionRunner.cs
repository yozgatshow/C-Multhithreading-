using System;
using System.Collections;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Starts, aborts and closes the five missions and keeps the state they share with the rest of the game.</summary>
    public sealed class MissionRunner
    {
        public const int Count = 5;

        readonly Game game;
        readonly Routine routine = new Routine();
        Mission current;
        string failure;

        /// <summary>Number of finished missions; the next one starts at the club door.</summary>
        public int Completed;
        public bool Busy => current != null;
        public bool Aborting => failure != null;
        /// <summary>Fight or chase: other music, no close-ups.</summary>
        public bool Tense { get; private set; }
        /// <summary>The car the aiming help may lock on.</summary>
        public Car Quarry;
        /// <summary>Shown as the destination on the big map.</summary>
        public Blip Route;

        public MissionRunner(Game game)
        {
            this.game = game;
        }

        Mission Create(int index)
        {
            switch (index)
            {
                case 0: return new VeresiyeDefteri(game);
                case 1: return new DepodaPusu(game);
                case 2: return new KacakYuk(game);
                case 3: return new Muhasebeci(game);
                default: return new KuzgununYuvasi(game);
            }
        }

        public string TitleOf(int index) => Create(index).Title;

        public void Begin(int index)
        {
            if (Busy) return;
            index = Mathf.Clamp(index, 0, Count - 1);
            current = Create(index);
            failure = null;
            game.Hud.SetObjective(null);
            game.Police.Heat = 0f;
            game.Shops.RefreshBlips();
            routine.Start(Play(current, index));
        }

        IEnumerator Play(Mission mission, int index)
        {
            yield return game.Hud.Fade(() =>
            {
                game.SetMood(mission.Mood);
                game.Player.PrepareForMission();
                game.Hud.Note(mission.Title, 3.5f);
            });
            yield return mission.Run();
            Completed = Mathf.Max(Completed, index + 1);
        }

        /// <summary>Ends the running mission with a reason; harmless when none is running.</summary>
        public void Abort(string reason)
        {
            if (Busy && failure == null) failure = reason;
        }

        /// <summary>Lets the script continue; called after every game step and once per frame.</summary>
        public void Advance(bool gameStep)
        {
            if (!Busy) return;
            if (failure == null)
            {
                try
                {
                    routine.Advance(gameStep);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    failure = "Görev yarıda kaldı";
                }
            }
            if (failure != null) Finish(false);
            else if (!routine.Active) Finish(true);
        }

        void Finish(bool won)
        {
            var mission = current;
            string reason = failure;
            routine.Stop();
            mission.ClearItems();
            game.Blips.Clear();
            game.Hud.SetTimer(-1f);
            SetTense(false);
            Quarry = null;
            Route = null;
            game.Hud.SetObjective(null);
            current = null;
            failure = null;
            game.Shops.RefreshBlips();
            game.Timers.Later(won ? 9f : .4f, mission.ClearCast);
            if (won)
            {
                game.Pay(mission.Reward);
                game.Audio.Win();
                game.Hud.Banner("Görev tamam", mission.Title + "  +$" + Money.Format(mission.Reward));
                game.Save();
            }
            else if (!game.Player.Human.Dead)
            {
                game.Audio.Fail();
                game.Hud.Banner("Görev başarısız", reason);
            }
        }

        public void SetTense(bool tense)
        {
            Tense = tense;
            game.Audio.Music(tense ? MusicTrack.Tension : game.Player.Human.Car != null ? MusicTrack.Radio : MusicTrack.None);
        }

        public void Dispose() => routine.Stop();
    }
}

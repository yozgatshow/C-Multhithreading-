using System;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Something the player can do right here.</summary>
    public sealed class Offer
    {
        public string Prompt;   // sentence at the bottom of the screen
        public string Button;   // label of the round touch button
        public Action Run;
    }

    /// <summary>The club door, the gunsmith, the restaurant and the garage.</summary>
    public sealed class Shops
    {
        readonly Game game;
        readonly Offer repair, ammo, meal, mission;
        readonly Blip[] marks = new Blip[4];
        int missionShown = -1;

        /// <summary>What can be used at the moment, or null.</summary>
        public Offer Current { get; private set; }
        public bool CarInReach { get; private set; }

        public Shops(Game game)
        {
            this.game = game;
            repair = new Offer { Prompt = "Arabayı tamir ettir ve boyat $100", Button = "Tamir", Run = Repair };
            ammo = new Offer { Prompt = "Mermi al $80", Button = "Al", Run = BuyAmmo };
            meal = new Offer { Prompt = "Yemek ye $20", Button = "Ye", Run = Eat };
            mission = new Offer { Button = "Başla", Run = StartMission };
        }

        Places Places => game.City.Places;

        public void Update()
        {
            var player = game.Player.Human;
            Current = null;
            CarInReach = false;
            if (player.Dead) return;
            if (player.Car != null)
            {
                var garage = Places.Garage.Pos;
                if (!game.Missions.Busy && MathX.DistXZ(garage, player.Car.X, player.Car.Z + 3.5f) < 6.5f && Mathf.Abs(player.Car.ForwardSpeed) < 3f) Current = repair;
            }
            else
            {
                if (!game.Missions.Busy && MathX.DistXZ(player.Pos, Places.Club.Pos) < 3f) Current = MissionOffer();
                if (MathX.DistXZ(player.Pos, Places.Gunsmith.Pos) < 2.6f) Current = ammo;
                if (MathX.DistXZ(player.Pos, Places.Restaurant.Pos) < 2.6f && player.Hp < 99f) Current = meal;
            }
            CarInReach = player.Car == null && game.Player.CarInReach() != null;
        }

        /// <summary>Text for the bottom of the screen, or null.</summary>
        public string Prompt => Current != null ? Current.Prompt : CarInReach ? "Arabaya bin" : null;

        Offer MissionOffer()
        {
            int next = game.Missions.Completed;
            if (next == missionShown) return mission;
            missionShown = next;
            mission.Prompt = next < MissionRunner.Count ? "Göreve başla: " + game.Missions.TitleOf(next) : "Son görevi tekrar oyna";
            return mission;
        }

        void StartMission() => game.Missions.Begin(game.Missions.Completed);

        bool Pay(int price)
        {
            if (game.Money < price)
            {
                game.Hud.Note("Paran yetmiyor");
                return false;
            }
            game.Pay(-price);
            return true;
        }

        void Repair()
        {
            if (!Pay(100)) return;
            var car = game.Player.Human.Car;
            car.Hp = car.Options.Hp;
            game.Police.Heat = 0f;
            game.Audio.Reload();
            game.Hud.Note("Araba yenilendi, polis izini kaybetti");
        }

        void BuyAmmo()
        {
            if (!Pay(80)) return;
            game.Player.Arsenal.Buy();
            game.Audio.Reload();
            game.Hud.Note("Mermi tamam");
        }

        void Eat()
        {
            if (!Pay(20)) return;
            game.Player.Human.Hp = 100f;
            game.Hud.Note("Afiyet olsun");
        }

        /// <summary>Marks the shops, and the club door while no mission is running.</summary>
        public void RefreshBlips()
        {
            for (int i = 0; i < marks.Length; i++)
            {
                game.Blips.Remove(marks[i]);
                marks[i] = null;
            }
            if (!game.Missions.Busy) marks[0] = game.Blips.Add(Places.Club.Pos);
            marks[1] = game.Blips.Add(Places.Gunsmith.Pos, Blips.Steel);
            marks[2] = game.Blips.Add(Places.Restaurant.Pos, Blips.Green);
            marks[3] = game.Blips.Add(Places.Garage.Pos, Blips.Brass);
        }
    }
}

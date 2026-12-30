using UnityEngine;

namespace LazZiya
{
    /// <summary>Keyboard shortcuts, for the editor and for phones with a keyboard.</summary>
    public sealed class KeyCommands
    {
        const float WheelPause = .15f;

        readonly Game game;
        float nextWheel;

        public KeyCommands(Game game)
        {
            this.game = game;
        }

        public void Update()
        {
            switch (game.Mode)
            {
                case GameMode.Play:
                    WhilePlaying();
                    break;
                case GameMode.Paused:
                    if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)) game.Resume();
                    break;
                case GameMode.Map:
                    if (Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.Escape)) game.CloseMap();
                    break;
            }
        }

        void WhilePlaying()
        {
            var player = game.Player;
            if (Input.GetKeyDown(KeyCode.E)) player.UseOrDrive();
            if (Input.GetKeyDown(KeyCode.F)) player.ToggleCar();
            if (Input.GetKeyDown(KeyCode.R)) player.Reload();
            if (Input.GetKeyDown(KeyCode.Q)) player.SwapGun();
            if (Input.GetKeyDown(KeyCode.Alpha1)) player.SelectGun(GunKind.Tommy);
            if (Input.GetKeyDown(KeyCode.Alpha2)) player.SelectGun(GunKind.Revolver);
            if (Input.GetKeyDown(KeyCode.Alpha3)) player.SelectGun(GunKind.None);
            if (Input.GetKeyDown(KeyCode.H)) player.Horn();
            if (Input.GetKeyDown(KeyCode.T)) player.Human.FlipHat();
            if (Input.GetKeyDown(KeyCode.V)) game.Camera.CloseUpTime = game.Camera.CloseUpTime > 0f ? 0f : 8f;
            if (Input.mouseScrollDelta.y != 0f && Time.unscaledTime > nextWheel)
            {
                nextWheel = Time.unscaledTime + WheelPause;
                player.SwapGun();
            }
            if (Input.GetKeyDown(KeyCode.M)) game.OpenMap();
            if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape) || game.Input.CursorLost()) game.Pause();
        }
    }
}

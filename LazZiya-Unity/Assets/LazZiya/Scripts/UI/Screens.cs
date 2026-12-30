using UnityEngine;
using UnityEngine.EventSystems;

namespace LazZiya
{
    /// <summary>The pages in front of the game. One of them, or none, is visible, depending on the mode.</summary>
    public sealed class Screens
    {
        readonly Game game;
        readonly Canvas canvas;
        readonly Transform parent;
        readonly StoryPage story;
        PausePage pause;
        MapPage map;
        UiMetrics metrics;

        public readonly TitlePage Title;
        public bool StoryDone => story.Done;

        public Screens(Game game, Transform root)
        {
            this.game = game;
            canvas = Ui.Canvas("Sayfalar", root, 5, true);
            parent = canvas.transform;
            Title = new TitlePage(game, parent);
            story = new StoryPage(game, parent);
            if (EventSystem.current != null) return;
            var events = new GameObject("Olaylar");
            events.transform.SetParent(root, false);
            events.AddComponent<EventSystem>().sendNavigationEvents = false;
            events.AddComponent<StandaloneInputModule>();
        }

        /// <summary>The pages that show the city and the player come after loading.</summary>
        public void AddGamePages(Texture mapTexture)
        {
            pause = new PausePage(game, parent);
            map = new MapPage(game, parent, mapTexture);
            pause.SetMetrics(metrics);
            map.SetMetrics(metrics);
        }

        public void Layout(in UiMetrics m)
        {
            metrics = m;
            canvas.scaleFactor = m.Scale;
            Title.SetMetrics(m);
            story.SetMetrics(m);
            pause?.SetMetrics(m);
            map?.SetMetrics(m);
        }

        public void ShowStory(string image, string title, string text, string button) => story.Set(image, title, text, button);

        public void Show(GameMode mode)
        {
            Title.Show(mode == GameMode.Loading || mode == GameMode.Title);
            story.Show(mode == GameMode.Story);
            pause?.Show(mode == GameMode.Paused);
            map?.Show(mode == GameMode.Map);
        }
    }
}

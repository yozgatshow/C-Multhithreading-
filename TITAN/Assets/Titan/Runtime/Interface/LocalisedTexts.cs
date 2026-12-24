using System;
using System.Collections.Generic;
using Titan.Presentation;
using UnityEngine.UIElements;

namespace Titan.Runtime
{
    /// <summary>Finds the texts of the layout that name an entry of <see cref="UiText"/>, such as "#Play", and translates them.</summary>
    internal sealed class LocalisedTexts
    {
        private const char Marker = '#';

        private readonly List<(TextElement Element, UiText Text)> _entries = new List<(TextElement, UiText)>();

        public LocalisedTexts(VisualElement root)
        {
            root.Query<TextElement>().ForEach(element =>
            {
                if (element.text.Length > 0 && element.text[0] == Marker)
                {
                    _entries.Add((element, (UiText)Enum.Parse(typeof(UiText), element.text.Substring(1))));
                }
            });
        }

        public Language Language { get; private set; }

        /// <summary>Text that makes a label follow the language, if it is set before this class looks at the layout.</summary>
        public static string NameOf(UiText text) => Marker + text.ToString();

        public string this[UiText text] => Translations.Of(text, Language);

        public void Show(Language language)
        {
            Language = language;
            foreach ((TextElement element, UiText text) in _entries)
            {
                element.text = this[text];
            }
        }
    }
}

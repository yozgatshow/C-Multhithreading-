using System;
using System.Collections.Generic;
using System.Numerics;

namespace Titan.Geometry
{
    /// <summary>
    /// Single-line lettering as cut by an engraving machine. Capital letters are 1 high; every glyph is a set of polylines on a
    /// grid of 5 columns (0–4) and 7 rows (0–6).
    /// </summary>
    public static class StrokeFont
    {
        private const float GlyphWidth = 0.6f;
        private const float Spacing = 0.25f;

        private static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            // Points are column-row pairs; a space lifts the tool.
            ['0'] = "010516364541301001", ['1'] = "152620 1030", ['2'] = "05163645440040",
            ['3'] = "05163645443323 334241301001", ['4'] = "30360242", ['5'] = "460603334241301001",
            ['6'] = "4536160501103041423303", ['7'] = "064610", ['8'] = "13040516364544331302011030414233",
            ['9'] = "0110304145361605041343", ['-'] = "0343", ['+'] = "0343 2125", ['.'] = "2021", ['/'] = "0046",
            ['°'] = "0406262404", ['·'] = "2324", ['A'] = "002640 1232", ['B'] = "00063645443303 3342413000",
            ['C'] = "4536160501103041", ['D'] = "00062644422000", ['E'] = "46060040 0333", ['F'] = "460600 0333",
            ['G'] = "45361605011030414323", ['H'] = "0006 4046 0343", ['I'] = "2026 1636 1030", ['J'] = "4641301001",
            ['K'] = "0006 4602 1340", ['L'] = "060040", ['M'] = "0006234640", ['N'] = "00064046",
            ['O'] = "010516364541301001", ['P'] = "00063645443303", ['Q'] = "010516364541301001 2240",
            ['R'] = "00063645443303 2340", ['S'] = "453616050413334241301001", ['T'] = "0646 2620", ['U'] = "060110304146",
            ['V'] = "062046", ['W'] = "0610233046", ['X'] = "0046 0640", ['Y'] = "0623 462320", ['Z'] = "06460040",
            ['g'] = "441403021141 444010", ['k'] = "0006 4402 2340", ['m'] = "0004 03142320 23344340", [' '] = "",
        };

        public readonly struct Stroke
        {
            public Stroke(Vector2 from, Vector2 to)
            {
                From = from;
                To = to;
            }

            public Vector2 From { get; }

            public Vector2 To { get; }
        }

        /// <summary>Width of a line of text for a letter height of 1.</summary>
        public static float Width(string text) => text.Length == 0 ? 0.0f : text.Length * (GlyphWidth + Spacing) - Spacing;

        public static IEnumerable<Stroke> Layout(string text)
        {
            float x = 0.0f;
            foreach (char character in text)
            {
                if (!Glyphs.TryGetValue(character, out string glyph))
                {
                    throw new ArgumentException($"The font has no glyph for '{character}'.", nameof(text));
                }

                foreach (string line in glyph.Split(' '))
                {
                    for (int i = 0; i + 3 < line.Length; i += 2)
                    {
                        yield return new Stroke(Point(line, i, x), Point(line, i + 2, x));
                    }
                }

                x += GlyphWidth + Spacing;
            }
        }

        private static Vector2 Point(string line, int index, float x) =>
            new Vector2(x + (line[index] - '0') * (GlyphWidth / 4.0f), (line[index + 1] - '0') / 6.0f);
    }
}

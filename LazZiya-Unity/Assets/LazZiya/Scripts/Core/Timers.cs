using System;
using System.Collections.Generic;

namespace LazZiya
{
    /// <summary>Delayed calls in real time; they keep counting in menus.</summary>
    public sealed class Timers
    {
        struct Entry
        {
            public float Left;
            public Action Action;
        }

        readonly List<Entry> entries = new List<Entry>();

        public void Later(float seconds, Action action) => entries.Add(new Entry { Left = seconds, Action = action });

        public void Tick(float dt)
        {
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                e.Left -= dt;
                if (e.Left > 0f)
                {
                    entries[i] = e;
                    continue;
                }
                entries.RemoveAt(i);
                e.Action();
            }
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;

namespace LazZiya
{
    /// <summary>
    /// Runs a script written as nested iterators. Unlike Unity's coroutines it can be stopped cleanly:
    /// the open iterators are disposed from the inside out, so their finally blocks run.
    ///
    ///   yield return null               continue at the next game step (menus and pauses hold it)
    ///   yield return Routine.NextFrame  continue at the next frame, whatever the game is doing
    ///   yield return Other()            run the other iterator to its end first
    /// </summary>
    public sealed class Routine
    {
        public static readonly object NextFrame = new object();

        readonly Stack<IEnumerator> open = new Stack<IEnumerator>();
        bool waitsForFrame;

        public bool Active => open.Count > 0;

        public void Start(IEnumerator body)
        {
            Stop();
            open.Push(body);
            waitsForFrame = true;
        }

        /// <summary>Continues until the script waits again. Must not be called from inside the script.</summary>
        public void Advance(bool gameStep)
        {
            if (open.Count == 0 || !gameStep && !waitsForFrame) return;
            while (open.Count > 0)
            {
                var top = open.Peek();
                if (!top.MoveNext())
                {
                    if (open.Count > 0 && open.Peek() == top) open.Pop();
                    (top as IDisposable)?.Dispose();
                    continue;
                }
                if (top.Current is IEnumerator inner)
                {
                    open.Push(inner);
                    continue;
                }
                waitsForFrame = ReferenceEquals(top.Current, NextFrame);
                return;
            }
        }

        public void Stop()
        {
            while (open.Count > 0) (open.Pop() as IDisposable)?.Dispose();
        }
    }
}

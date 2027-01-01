using System.Collections;
using System.Collections.Generic;

/// A small play: steps that wait for each other, written one below the other. "yield return null" is one picture, "yield return Other()" plays another
/// list of steps first, "yield return Acts.Waits" waits for something that is not in its hands.
public class Acts
{
    /// Also who is in a hurry waits here.
    public static readonly object Waits = new object();

    const float Long = 60f;
    readonly Stack<IEnumerator> open = new Stack<IEnumerator>(6);

    /// Seconds of this picture. In a hurry so many that every step is over at once.
    public float Dt { get; private set; }
    /// All steps up to the next wait happen in one picture.
    public bool Hurry { get; private set; }
    public bool Runs => open.Count > 0;

    public void Begin(IEnumerator play) { Stop(); open.Push(play); }
    public void Stop() { open.Clear(); Hurry = false; }
    public void Skip() { if (Runs) Hurry = true; }

    /// One picture. false = it is over.
    public bool Step(float dt)
    {
        for (int i = 0; i < 2000 && open.Count > 0; i++)                         // a step that never ends must not stop the game
        {
            Dt = Hurry ? Long : dt;
            var now = open.Peek();
            bool more = now.MoveNext();
            if (open.Count == 0) return false;                                  // it stopped the play itself
            if (!more) { open.Pop(); continue; }
            if (now.Current is IEnumerator inner) { open.Push(inner); continue; }
            if (now.Current == Waits) Hurry = false;
            if (!Hurry) return true;
        }
        Hurry = false;
        return open.Count > 0;
    }
}

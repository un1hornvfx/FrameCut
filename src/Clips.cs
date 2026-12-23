using System.Globalization;

namespace FrameCut;

public readonly record struct Clip(double Start, double End)
{
    public double Length => End - Start;
    public bool Contains(double t) => t >= Start && t < End;
}

public sealed class EditList
{
    readonly Stack<Clip[]> past = new(), future = new();
    public Clip[] Items { get; private set; } = [];
    public double Total => Items.Sum(c => c.Length);
    public bool CanUndo => past.Count > 0;
    public bool CanRedo => future.Count > 0;

    // Union overlapping ranges so no source frame appears twice.
    public int Add(Clip clip, int replace = -1)
    {
        if (clip.Start < 0 || !(clip.End > clip.Start)) return -1;
        var next = new List<Clip>();
        foreach (var c in Items.Where((_, i) => i != replace).Append(clip).OrderBy(c => c.Start))
            if (next.Count != 0 && next[^1].End > c.Start + .000001)
                next[^1] = new Clip(next[^1].Start, Math.Max(next[^1].End, c.End));
            else next.Add(c);
        Commit(next.ToArray());
        return Array.FindIndex(Items, c => c.Contains(clip.Start));
    }
    void Commit(Clip[] next)
    {
        if (next.SequenceEqual(Items)) return;
        past.Push(Items);
        Items = next;
        future.Clear();
    }
    public void Remove(int index) => Commit(Items.Where((_, i) => i != index).ToArray());
    public void Undo() { if (CanUndo) { future.Push(Items); Items = past.Pop(); } }
    public void Redo() { if (CanRedo) { past.Push(Items); Items = future.Pop(); } }

    public (double source, int index) FromPreview(double t)
    {
        for (int i = 0; i < Items.Length; i++)
        {
            if (t < Items[i].Length) return (Items[i].Start + t, i);
            t -= Items[i].Length;
        }
        return (Items[^1].End, Items.Length - 1);
    }
}

public static class Stamp
{
    public static string Text(double sec, bool ms = true)
    {
        var t = TimeSpan.FromMilliseconds(Math.Round(Math.Max(sec, 0) * 1000));
        var h = (int)t.TotalHours;
        return (h == 0 ? "" : $"{h:00}:") + $"{t.Minutes:00}:{t.Seconds:00}" + (ms ? $".{t.Milliseconds:000}" : "");
    }
    public static string Number(double sec) => sec.ToString("0.000000", CultureInfo.InvariantCulture);
}

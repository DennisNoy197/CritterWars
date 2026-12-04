using System.Collections;
using System.Numerics;

namespace CritterWars.World;

// Positions are fixed for the lifetime of a source. Harvesting only changes its quantity.
public sealed class SourceIndex : IReadOnlyList<Source>
{
    private readonly List<Source> sources = [];
    private readonly Dictionary<(int X, int Y), List<Source>> buckets = [];
    private static int Sector(double coordinate) => (int)Math.Floor(coordinate / 8);
    public long Revision { get; private set; }
    private void Changed() => Revision++;
    public int Count => sources.Count;
    public Source this[int index] => sources[index];
    public IEnumerator<Source> GetEnumerator() => sources.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public void Add(Source source)
    {
        var key = (Sector(source.Position.X), Sector(source.Position.Y));
        if (!buckets.TryGetValue(key, out var bucket)) buckets[key] = bucket = [];
        bucket.Add(source);
        sources.Add(source);
        source.AvailabilityChanged += Changed;
        Changed();
    }
    public void Clear()
    {
        foreach (var source in sources) source.AvailabilityChanged -= Changed;
        sources.Clear();
        buckets.Clear();
        Changed();
    }
    public IEnumerable<Source> Near(Vector2 position, double radius)
    {
        if (radius > 64) return sources;
        return InBuckets(position, radius);
    }
    private IEnumerable<Source> InBuckets(Vector2 position, double radius)
    {
        for (int y = Sector(position.Y - radius); y <= Sector(position.Y + radius); y++)
            for (int x = Sector(position.X - radius); x <= Sector(position.X + radius); x++)
                if (buckets.TryGetValue((x, y), out var bucket))
                    foreach (var source in bucket) yield return source;
    }
}

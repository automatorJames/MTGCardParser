namespace MTGEngine.Core;

/// <summary>
/// The game's seeded random numbers (shuffles, coin flips, die rolls, "at random"), the same stream as
/// <c>new Random(seed)</c>, that can be copied mid-stream: a copy of a game draws exactly the numbers the original would.
/// The copy is made by drawing again as many numbers from the same seed, which is cheap at a game's few hundred draws.
/// </summary>
public sealed class GameRandom(int seed)
{
    readonly Random _random = new(seed);

    public int Seed { get; } = seed;

    /// <summary>How many samples the stream has used (one per draw, two for a range wider than <see cref="int.MaxValue"/>).</summary>
    public long Samples { get; private set; }

    public int Next()
    {
        Samples++;
        return _random.Next();
    }

    public int Next(int maxValue)
    {
        Samples++;
        return _random.Next(maxValue);
    }

    public int Next(int minValue, int maxValue)
    {
        Samples += (long)maxValue - minValue > int.MaxValue ? 2 : 1;
        return _random.Next(minValue, maxValue);
    }

    public double NextDouble()
    {
        Samples++;
        return _random.NextDouble();
    }

    /// <summary>A stream at the same point, which goes on to draw the same numbers as this one.</summary>
    public GameRandom Copy()
    {
        var copy = new GameRandom(Seed);
        for (var i = 0L; i < Samples; i++)
            copy._random.Next();
        copy.Samples = Samples;
        return copy;
    }
}

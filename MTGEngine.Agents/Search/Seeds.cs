namespace MTGEngine.Agents.Search;

/// <summary>
/// Seeds made from other numbers, the same in every process. HashCode.Combine isn't: .NET seeds it at random for each
/// process, so a search seeded by it played a game differently every run and on every machine.
/// </summary>
static class Seeds
{
    public static int Combine(int a, int b, int c) => (int)Mix(Mix(Mix((uint)a) ^ (uint)b) ^ (uint)c);

    // SplitMix64's finalizer.
    static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}

namespace MTGDuel.Server.Views;

/// <summary>What a player begins ahead with, in words: "a Swamp and a Drudge Skeletons in play, and an extra card".</summary>
public static class HeadStartWording
{
    static readonly string[] Numbers = ["no", "one", "two", "three", "four", "five", "six", "seven"];

    static string Number(int count) => count < Numbers.Length ? Numbers[count] : count.ToString();

    public static string Of(IReadOnlyList<string> inPlay, int cards)
    {
        var things = inPlay.CountBy(x => x).Select(x => x.Value == 1 ? $"{("AEIOUaeiou".Contains(x.Key[0]) ? "an" : "a")} {x.Key}" : $"{Number(x.Value)} {(x.Key.EndsWith('s') ? x.Key : x.Key + "s")}").ToList();
        var play = things.Count switch
        {
            0 => null,
            1 => things[0] + " in play",
            _ => $"{string.Join(", ", things.Take(things.Count - 1))} and {things[^1]} in play",
        };
        var hand = cards switch { <= 0 => null, 1 => "an extra card", _ => $"{Number(cards)} extra cards" };
        return play is null ? hand ?? "nothing" : hand is null ? play : $"{play}, and {hand}";
    }
}

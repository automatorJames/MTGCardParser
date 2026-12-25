namespace MTGWorld.Server;

/// <summary>A piece of swag: its kind (mats, backs, sleeves, boxes, dice), the key its picture goes by in the client, its price, and where it is got.</summary>
public sealed record SwagItem(string Kind, string Key, string Name, int Price, string From);

/// <summary>
/// What one plays on, behind, in, out of and with. The client paints it (src/art/swag) and knows the same keys and prices, which a
/// test holds it to. A shop sells what is from there; the rest is won, by whoever has something to give calling <see cref="Things.Give"/>
/// or <see cref="Things.Prize"/>.
/// </summary>
public static class Swag
{
    public const string Shop = "shop", Guardian = "guardian", Draft = "draft", Set = "set", Night = "night", Bounty = "bounty";

    const string Written = """
        mats: matDawn 260 guardian; matQuorum 320 guardian; matBone 280 guardian; matCinder 300 guardian; matOak 300 guardian; matPlans 340 guardian; matGregory 240 guardian; matSoup 180 guardian; matKnit 220 guardian; matOswin 250 guardian; matMulligan 60 shop; matMap 90 shop; matMoon 360 night; matQuilt 200 night; matPond 240 draft; matParade 420 set; matSnow 150 draft; matRug 480 shop; matWave 380 set; matMarket 340 night
        backs: backMoths 140 night; backAtlas 160 draft; backOssric 220 guardian; backDragons 380 bounty; backAcorns 70 shop; backEyes 90 night; backDoor 200 guardian; backLetter 110 guardian; backSunMoon 130 shop; backMaze 100 shop; backMushrooms 80 shop; backCoat 150 night; backSea 120 set; backCrayon 50 guardian; backWorks 300 guardian; backHares 260 draft
        sleeves: slvDawn 12 shop Dawn White; slvTide 12 shop Tide Blue; slvBone 12 shop Bone Keep Black; slvCinder 12 shop Cinder Red; slvRoot 12 shop Rootwood Green; slvQuiet 12 shop Quiet Gray; slvLinen 60 shop Sunday Linen; slvScales 180 bounty Shed by a Dragon; slvStars 140 night Swept Up After Night; slvIvy 110 draft Overnight Ivy; slvLace 160 night Mrs. Dimity’s Best Lace; slvGlass 220 bounty Chapel Window, Reduced; slvScarf 130 guardian Four Hundred Yards of Scarf; slvMarble 90 set Endpapers
        boxes: boxParcel 15 shop; boxMatch 25 shop; boxTin 40 shop; boxBook 60 draft; boxPot 120 guardian; boxAcorn 160 guardian; boxCoffin 200 guardian; boxSafe 280 night; boxOak 90 set; boxMimic 450 bounty
        dice: dieBone 10 shop; dieCherry 25 shop; dieClay 15 shop; dieSea 60 draft; dieOak 90 guardian; dieBrass 120 set; dieEmber 140 guardian; dieGreen 110 draft; dieNight 260 night; dieViolet 180 bounty; dieMelted 210 guardian; diePotato 35 bounty
        """;

    /// <summary>Everything there is, in the client's order. Sleeves are sold by name with the plain ones; the names of the rest are the client's.</summary>
    public static readonly IReadOnlyList<SwagItem> All =
    [
        .. Written.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).SelectMany(line =>
        {
            var kind = line[..line.IndexOf(':')];
            return line[(kind.Length + 1)..].Split(';', StringSplitOptions.TrimEntries).Select(x => x.Split(' ', 4)).Select(x => new SwagItem(kind, x[0], x.ElementAtOrDefault(3), int.Parse(x[1]), x[2]));
        }),
    ];

    static readonly Dictionary<string, SwagItem> ByKey = All.ToDictionary(x => x.Key);
    public static SwagItem Of(string key) => ByKey.GetValueOrDefault(key ?? "");

    /// <summary>What each guardian has to give, by the guardian's key: the first time they are beaten the first of it, and so on.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Theirs = new Dictionary<string, string[]>
    {
        ["quibble"] = ["backLetter"], ["percival"] = ["matGregory"], ["brimble"] = ["matSoup", "boxPot"], ["nana"] = ["matKnit", "slvScarf", "backCrayon"], ["oswin"] = ["matOswin"],
        ["lintel"] = ["backDoor"], ["ottoline"] = ["dieOak"], ["gormagog"] = ["dieEmber"], ["reveille"] = ["matDawn"], ["quorum"] = ["matQuorum"], ["ossric"] = ["matBone", "backOssric", "boxCoffin"],
        ["simmer"] = ["matCinder", "dieMelted"], ["quercus"] = ["matOak", "boxAcorn"], ["rexTacet"] = ["matPlans", "backWorks"],
    };
}

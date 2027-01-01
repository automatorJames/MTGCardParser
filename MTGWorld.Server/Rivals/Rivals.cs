using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>A creature of an early set that roams the overworld, and the deck it plays, which is built about its own card.</summary>
public sealed class Rival(string name, string deckName, string cards)
{
    /// <summary>Whether a card is its own, the one it is named for: it goes by the front alone of one with two faces.</summary>
    public bool IsOwn(string card) => card == Name || card.StartsWith(Name + " // ", StringComparison.Ordinal);

    public string Name => name;
    public string DeckName => deckName;
    public IReadOnlyList<DeckEntry> Deck { get; } = [.. cards.Split("; ").Select(x => new DeckEntry(x[(x.IndexOf(' ') + 1)..], int.Parse(x[..x.IndexOf(' ')])))];

    /// <summary>Another deck of theirs, as this one but for some cards that made room for others: "3 Mogg Fanatic for 3 Mons's Goblin Raiders; ...".</summary>
    public Rival With(string called, string swaps)
    {
        var deck = Deck.ToDictionary(x => x.Name, x => x.Count);
        foreach (var swap in swaps.Split("; "))
        {
            var (put, taken) = swap.Split(" for ") is [var a, var b] ? (Counted(a), Counted(b)) : throw new FormatException($"{name}: {swap}");
            if (put.Count != taken.Count || deck.GetValueOrDefault(taken.Name) < taken.Count)
                throw new FormatException($"{name} has no {swap}");
            if ((deck[taken.Name] -= taken.Count) == 0)
                deck.Remove(taken.Name);
            deck[put.Name] = deck.GetValueOrDefault(put.Name) + put.Count;
        }
        return new(name, called, string.Join("; ", deck.Select(x => $"{x.Value} {x.Key}")));
    }

    static DeckEntry Counted(string x) => new(x[(x.IndexOf(' ') + 1)..], int.Parse(x[..x.IndexOf(' ')]));
}

/// <summary>
/// The decks of the mobs: forty cards each, from any set, old ones first, and a file to a set. Who roams where, how strong each is and how
/// it looks is the client's (src/world/mobs.ts), which goes by the same names. Guards,
/// ambushers and couriers have decks of their own (<see cref="Waylayers"/>).
/// </summary>
public static class Rivals
{
    public static readonly IReadOnlyList<Rival> All =
    [
        .. AlphaRivals.All, .. ArabianRivals.All, .. AntiquitiesRivals.All, .. LegendsRivals.All, .. DarkRivals.All,
        .. FallenRivals.All, .. IceAgeRivals.All, .. HomelandsRivals.All, .. AlliancesRivals.All, .. MirageRivals.All,
        .. VisionsRivals.All, .. WeatherlightRivals.All, .. TempestRivals.All, .. StrongholdRivals.All, .. ExodusRivals.All,
        .. SagaRivals.All, .. LegacyRivals.All, .. DestinyRivals.All, .. MasquesRivals.All, .. NemesisRivals.All,
        .. ProphecyRivals.All, .. InvasionRivals.All, .. PlaneshiftRivals.All, .. ApocalypseRivals.All, .. OdysseyRivals.All,
        .. TormentRivals.All, .. JudgmentRivals.All, .. OnslaughtRivals.All, .. LegionsRivals.All, .. ScourgeRivals.All,
        .. MirrodinRivals.All, .. DarksteelRivals.All, .. FifthDawnRivals.All,
        .. ChampionsRivals.All, .. BetrayersRivals.All, .. SaviorsRivals.All,
        .. RavnicaRivals.All, .. GuildpactRivals.All, .. DissensionRivals.All, .. ColdsnapRivals.All,
        .. TimeSpiralRivals.All, .. PlanarChaosRivals.All, .. FutureSightRivals.All,
        .. LorwynRivals.All, .. MorningtideRivals.All, .. ShadowmoorRivals.All, .. EventideRivals.All,
        .. AlaraRivals.All, .. ConfluxRivals.All, .. RebornRivals.All,
        .. Magic2010Rivals.All, .. ZendikarRivals.All, .. WorldwakeRivals.All, .. EldraziRivals.All,
        .. Magic2011Rivals.All, .. ScarsRivals.All, .. BesiegedRivals.All, .. NewPhyrexiaRivals.All,
        .. Magic2012Rivals.All, .. InnistradRivals.All, .. DarkAscensionRivals.All, .. AvacynRivals.All,
        .. Magic2013Rivals.All, .. ReturnToRavnicaRivals.All, .. GatecrashRivals.All, .. DragonsMazeRivals.All,
        .. Magic2014Rivals.All, .. TherosRivals.All, .. BornOfTheGodsRivals.All, .. NyxRivals.All,
        .. Magic2015Rivals.All, .. KhansRivals.All, .. FateReforgedRivals.All, .. DragonsOfTarkirRivals.All,
        .. OriginsRivals.All, .. BattleForZendikarRivals.All, .. GatewatchRivals.All,
        .. ShadowsRivals.All, .. EldritchMoonRivals.All,
        .. KaladeshRivals.All, .. AetherRevoltRivals.All,
        .. AmonkhetRivals.All, .. DevastationRivals.All,
        .. IxalanRivals.All, .. RivalsOfIxalanRivals.All, .. DominariaRivals.All, .. Core2019Rivals.All,
        .. GuildsRivals.All, .. AllegianceRivals.All, .. WarOfTheSparkRivals.All, .. HorizonsRivals.All, .. Core2020Rivals.All,
        .. EldraineRivals.All, .. BeyondDeathRivals.All, .. IkoriaRivals.All, .. Core2021Rivals.All,
        .. ZendikarRisingRivals.All, .. KaldheimRivals.All, .. StrixhavenRivals.All, .. HorizonsTwoRivals.All, .. ForgottenRealmsRivals.All,
        .. MidnightHuntRivals.All, .. CrimsonVowRivals.All,
        .. NeonDynastyRivals.All, .. NewCapennaRivals.All,
        .. DominariaUnitedRivals.All, .. BrothersWarRivals.All, .. AllWillBeOneRivals.All, .. MarchRivals.All,
        .. MiddleEarthRivals.All, .. WildsOfEldraineRivals.All, .. CavernsRivals.All,
        .. KarlovManorRivals.All,
        .. ThunderJunctionRivals.All, .. HorizonsThreeRivals.All, .. BloomburrowRivals.All, .. DuskmournRivals.All, .. FoundationsRivals.All,
        .. AetherdriftRivals.All, .. DragonstormRivals.All,
        .. FinalFantasyRivals.All, .. EternitiesRivals.All, .. SpiderManRivals.All, .. AvatarRivals.All, .. EclipsedRivals.All,
        .. TurtlesRivals.All, .. SecretsRivals.All, .. SuperHeroesRivals.All, .. HobbitRivals.All, .. RealityFractureRivals.All,
    ];

    static readonly Dictionary<string, Rival> ByName = All.ToDictionary(x => x.Name);
    public static Rival Of(string name) => ByName.GetValueOrDefault(name ?? "");

    /// <summary>One of them as they are with so many sets out: one whose set is old has learned from later ones (<see cref="Learned"/>).</summary>
    public static Rival At(string name, int released) => Learned.Has(name, released) ? Learned.All[name].Deck : Of(name);
}

public static class Ante
{
    /// <summary>
    /// A card of a deck at random, each copy as likely as the next. Basic lands are left out, since they cost nothing and
    /// would be no stake, unless there is nothing else.
    /// </summary>
    public static string Draw(Random chance, IReadOnlyList<DeckEntry> deck)
    {
        var stakes = deck.Where(x => !Starters.IsFree(x.Name)).ToList();
        if (stakes.Count == 0)
            stakes = [.. deck];
        var at = chance.Next(Math.Max(1, stakes.Sum(x => x.Count)));
        return stakes.FirstOrDefault(x => (at -= x.Count) < 0)?.Name;
    }
}

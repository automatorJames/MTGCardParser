namespace MTGEngine.Core;

/// <summary>What a player has ahead of an ordinary start.</summary>
/// <param name="Lands">How many basic lands of their own library begin in play, of different types as far as it has them.</param>
/// <param name="Cards">How many cards more their opening hand has, after a mulligan too.</param>
/// <param name="InPlay">Permanents they begin with that aren't from their deck. They are cards like any other from then on.</param>
/// <param name="Worn">What they wear: rules that hold for the whole game for them alone, from outside the battlefield, where nothing can remove them.</param>
public sealed record HeadStart(int Lands = 0, int Cards = 0, IReadOnlyList<CardDefinition> InPlay = null, IReadOnlyList<HouseRule> Worn = null);

/// <summary>
/// A rule of the house: a card whose abilities hold for the whole game, for both players, from outside the battlefield,
/// where nothing can remove it.
/// </summary>
/// <param name="Each">Each player has it for themselves (it says "you": Castle). Otherwise there is one, which speaks of everyone (Howling Mine).</param>
/// <param name="Text">What it says, to be shown.</param>
public sealed record HouseRule(CardDefinition Card, bool Each = false, string Text = null);

public sealed partial class Game
{
    /// <summary>What marks an object as a rule of the house ("true") or as something a player wears ("worn"), and no card of anyone's.</summary>
    public const string OfTheHouse = "OfTheHouse", Worn = "worn";

    /// <summary>Hands are dealt with something in play already, which has no say in it.</summary>
    bool _dealing;

    /// <summary>
    /// Sets out what is ahead, with the libraries shuffled and no hand drawn yet. It was all there before the game began: nothing
    /// triggers, and no creature has just come. What a permanent enters with or as (counters, a color chosen) it does.
    /// </summary>
    void SetOut(IReadOnlyList<HeadStart> ahead, IReadOnlyList<HouseRule> house)
    {
        foreach (var rule in house ?? [])
        {
            var players = rule.Each ? State.PlayerIds.ToList() : [State.PlayerIds.First()];
            Hold(rule, players, new HouseRuled(rule.Card.Name, rule.Text, [.. players.Select((_, i) => new ObjectId(State.NextObjectId + i))]), "true");
        }
        foreach (var (start, player) in (ahead ?? []).Zip(State.PlayerIds.ToList()))
            foreach (var worn in start?.Worn ?? [])
                Hold(worn, [player], new HouseRuled(worn.Card.Name, worn.Text, [new ObjectId(State.NextObjectId)], player), Worn);
        foreach (var (start, player) in (ahead ?? []).Zip(State.PlayerIds.ToList()))
        {
            if (start is null or { Lands: <= 0, Cards: <= 0, InPlay: null or { Count: 0 } })
                continue;
            // One of each type, the type the deck has most of first, then a second of each. (By their ids, not their places: what is left
            // of the library is as well shuffled as before.)
            var lands = State.Player(player).Library.Select(State.Object).Where(x => x.Card.IsLand && x.Card.Supertypes.Contains("Basic"))
                .GroupBy(x => string.Join(" ", x.Card.Subtypes.Order(StringComparer.Ordinal))).OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal)
                .SelectMany((type, t) => type.OrderBy(x => x.Id.Value).Select((x, i) => (Land: x, i, t))).OrderBy(x => x.i).ThenBy(x => x.t)
                .Take(Math.Max(0, start.Lands)).Select(x => x.Land).ToList();
            var given = (start.InPlay ?? []).Select((card, i) => (Card: card, Id: new ObjectId(State.NextObjectId + i))).ToList();
            Emit(new BeganAhead(player, [.. lands.Select(x => x.Card.Name), .. given.Select(x => x.Card.Name)], Math.Max(0, start.Cards), [.. lands.Select(x => x.Id), .. given.Select(x => x.Id)]));
            foreach (var (card, id) in given)
                Emit(new ObjectCreated(new GameObject(id, card, player, player, Zone.Command)));
            foreach (var id in lands.Select(x => x.Id).Concat(given.Select(x => x.Id)))
                MoveToZone(id, Zone.Battlefield, player);
            Emit(new SummoningSicknessCleared(player));
        }
        _pending.Clear();

        void Hold(HouseRule rule, IReadOnlyList<PlayerId> players, HouseRuled said, string how)
        {
            Emit(said);
            // An emblem in all but name.
            var card = rule.Card with { Supertypes = [], Types = ["Emblem"], Subtypes = [] };
            var text = ImmutableDictionary<string, string>.Empty.Add(OfTheHouse, how);
            if (rule.Text is not null)
                text = text.Add(Interpreter.EmblemTextKey, rule.Text);
            foreach (var player in players)
                Emit(new ObjectCreated(new GameObject(new ObjectId(State.NextObjectId), card, player, player, Zone.Command, Choices: text)));
        }
    }
}

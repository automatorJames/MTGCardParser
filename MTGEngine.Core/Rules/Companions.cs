using System.Text.RegularExpressions;

namespace MTGEngine.Core;

/// <summary>Pay {3} to put one's companion from outside the game into one's hand (702.139c): a special action, any time one could cast a sorcery.</summary>
public sealed record TakeCompanion(ObjectId Card) : LegalAction { public override string ToString() => $"put the companion {Card} into the hand"; }

/// <summary>
/// Companion (702.139): before the game a player may reveal one card from outside it, if their starting deck is as that card asks (<see cref="Companion"/>). It stays
/// revealed there until its owner pays for it, once: in the hand it is a card like any other.
/// </summary>
public sealed partial class Game
{
    /// <summary>The question before the game to a player whose deck qualifies for a companion; choosing none declines.</summary>
    public const string CompanionPrompt = "Reveal a companion from outside the game?";

    public static readonly ManaCost CompanionFee = ManaCost.Parse("{3}");

    static readonly ManaPayment.Purpose _companionFee = new(Special: nameof(Companion));

    /// <summary>In turn order, before the decks are shuffled (103.2b).</summary>
    void RevealCompanions(IReadOnlyList<Deck> decks)
    {
        foreach (var player in State.PlayerIds)
        {
            var able = State.OutsideOf(player).DistinctBy(x => x.Card.Name)
                .Where(x => x.Card.Abilities.OfType<StaticAbility>().Select(a => a.Effect).OfType<Companion>().FirstOrDefault() is { } asks && Meets(asks, player, decks[player.Value].MinimumCards))
                .Select(x => TargetRef.Of(x.Id)).ToImmutableList();
            if (able.Count > 0 && Decide(new ChooseTargets(player, CompanionPrompt, able, 0, 1)).Targets is [{ Object: { } chosen } choice, ..] && able.Contains(choice))
                Emit(new CompanionRevealed(player, chosen));
        }
    }

    /// <summary>Whether <paramref name="player"/>'s starting deck, still whole in their library, is as <paramref name="asks"/> says.</summary>
    bool Meets(Companion asks, PlayerId player, int minimum)
    {
        var deck = State.Player(player).Library.Select(State.Object).ToList();
        var cards = deck.Where(x => Filters.Matches(State, asks.Of, x, player, null)).ToList();
        return (asks.Is is null || cards.All(x => Filters.Matches(State, asks.Is, x, player, null))) && asks.Deck switch
        {
            null => true,
            DeckCondition.DifferentNames => cards.DistinctBy(x => x.Card.Name).Count() == cards.Count,
            DeckCondition.SharedCardType => cards.Count == 0 || cards.Select(TypesOf).Aggregate((a, b) => a.Intersect(b)).Count > 0,
            DeckCondition.NoManaSymbolTwice => cards.All(x => Symbols(x).GroupBy(s => s).All(s => s.Count() == 1)),
            DeckCondition.TwentyMoreThanTheMinimum => deck.Count >= minimum + 20,
            _ => false,
        };
    }

    // (A split card is both its halves here, each with its own symbols: 709.4b. Any other card with two faces is its front.)
    static ImmutableHashSet<string> TypesOf(GameObject card) => card.BothHalves ? card.Card.Types.Union(card.Card.Back.Types) : card.Card.Types;

    static IEnumerable<string> Symbols(GameObject card) =>
        Regex.Matches(card.BothHalves ? $"{card.Card.ManaCost}{card.Card.Back.ManaCost}" : $"{card.Card.ManaCost}", @"\{[^}]+\}").Select(x => x.Value);

    IEnumerable<LegalAction> CompanionActions(PlayerId player, bool sorcerySpeed)
    {
        if (sorcerySpeed && State.CompanionOf(player) is { } companion && ManaPayment.CanPay(State, player, CompanionFee, purpose: _companionFee))
            yield return new TakeCompanion(companion.Id);
    }

    void Take(TakeCompanion take, PlayerId player)
    {
        if (State.CompanionOf(player)?.Id != take.Card || !Pay(player, CompanionFee, purpose: _companionFee))
            return;
        Emit(new CompanionTaken(player, take.Card));
        MoveToZone(take.Card, Zone.Hand);
    }
}

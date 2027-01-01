namespace MTGEngine.Core;

/// <summary>
/// What an aura could enchant (rule 303.4): what its enchant ability allows, nothing protecting it from the aura, and no
/// rule saying it can't be enchanted. Moving an aura onto something it couldn't enchant doesn't move it (701.3b); an aura
/// put onto the battlefield without being cast enchants something its controller chooses that it could enchant, chosen
/// without targeting, and with nothing to choose stays where it was (303.4f).
/// </summary>
public sealed partial class Game
{
    /// <summary>
    /// Whether <paramref name="aura"/> could enchant <paramref name="host"/> as <paramref name="controller"/> would control
    /// it (its controller, when null): a permanent other than itself that its enchant ability allows, that isn't protected
    /// from it and that nothing says can't be enchanted. An aura card in another zone is judged as it would be on the battlefield.
    /// </summary>
    public bool CouldEnchant(GameObject aura, GameObject host, PlayerId? controller = null)
    {
        var allowed = aura.Card.Abilities.OfType<EnchantAbility>().FirstOrDefault() is { Target: ObjectSelector { Filter: { } filter } } ? filter : null;
        // "Enchant creature card in a graveyard" (Animate Dead): such a card, and once what it enchants is on the battlefield,
        // "enchant creature put onto the battlefield with this aura": a permanent of those kinds.
        var elsewhere = allowed?.Zone is { Zone: var named } && Enum.TryParse<Zone>(named, out var zone) && zone != Zone.Battlefield ? zone : (Zone?)null;
        if (host.Id == aura.Id || host.Zone != Zone.Battlefield && host.Zone != elsewhere)
            return false;
        var you = controller ?? aura.Controller;
        // "Enchant creature", "enchant land you control", "enchant creature with another aura attached to it".
        if (allowed is not null)
        {
            if (allowed.Kinds?.Any(k => k.Value == nameof(ObjectKind.Player) || k.Vocabulary == "PlayerIdentity") == true)
                return false;
            var judged = elsewhere is not null && host.Zone == Zone.Battlefield
                ? allowed with { Zone = null, Kinds = allowed.Kinds?.Where(k => k.Vocabulary != "ObjectKind").ToList() }
                : allowed;
            if (!Filters.Matches(State, judged, host, you, aura.Id, ctx: EffectContext.Snapshot(State, you, aura.Id)))
                return false;
        }
        if (host.Zone != Zone.Battlefield)
            return true;
        // An aura card put onto the battlefield from a graveyard, exile or a library is no spell (Dragon Breath returned to Emrakul,
        // the Aeons Torn, protected from colored spells): judged as the permanent it'll be.
        var asAttached = aura.Zone is Zone.Graveyard or Zone.Exile or Zone.Library ? aura with { Zone = Zone.Battlefield } : aura;
        if (Keywords.ProtectedFrom(State, host, Characteristics.Of(State, host), asAttached) && !ProtectionExempt(aura))
            return false;
        return MayBeAttachedTo(aura, host);
    }

    /// <summary>Whether an effect may attach <paramref name="attachment"/> to <paramref name="host"/>: an aura onto what it could enchant; anything else as <see cref="MayBeAttachedTo"/> says.</summary>
    /// <remarks>Never to itself (303.4d, 301.5c): a licid that targeted itself becomes an aura attached to nothing.</remarks>
    public bool CouldBeAttached(GameObject attachment, GameObject host, PlayerId? controller = null) =>
        attachment.Id != host.Id && (attachment.Card.IsAura ? CouldEnchant(attachment, host, controller) : host.Zone == Zone.Battlefield && MayBeAttachedTo(attachment, host));

    /// <summary>
    /// What an attachment goes onto where the effect doesn't target it: "attach it to another creature", "to a land of
    /// their choice", "to another permanent with the same controller", "return it attached to a creature you control".
    /// One of the objects <paramref name="wanted"/> names that at least one of <paramref name="attachments"/> could be
    /// attached to (as <paramref name="enteringUnder"/> would control them, for cards entering the battlefield), chosen by
    /// the effect's controller or the player the selector names ("of their choice"). "Another" is other than what they're
    /// attached to now, and "the same controller" is that object's controller. Empty when there's nothing to choose.
    /// </summary>
    internal ImmutableList<ObjectId> ChooseHost(ObjectSelector wanted, IReadOnlyList<GameObject> attachments, EffectContext ctx, PlayerId? enteringUnder = null)
    {
        var current = attachments.Where(x => x.Zone == Zone.Battlefield && x.AttachedTo is not null).Select(x => x.AttachedTo.Value).ToHashSet();
        // "Attach target aura attached to a creature or land to another permanent of that type" (Enchantment Alteration): a creature from a
        // creature, a land from a land.
        HashSet<string> ofThatType = null;
        if (current.Count > 0 && wanted.Filter?.With?.FirstOrDefault(x => x is OfChosen { Characteristic: "OfThatType", Negated: false }) is { } sameType)
        {
            ofThatType = current.Select(State.Object).Where(x => x is not null).SelectMany(x => Characteristics.Of(State, x).Types).Where(x => x is "Creature" or "Land").ToHashSet();
            wanted = wanted with { Filter = wanted.Filter with { With = wanted.Filter.With.Where(x => x != sameType).ToList() } };
        }
        var candidates = Resolver.Objects(wanted with { Other = false, Binding = null }, ctx)
            .Where(id => ofThatType is null || State.Object(id) is { } of && Characteristics.Of(State, of).Types.Any(ofThatType.Contains))
            .Where(id => !(wanted.Other && current.Contains(id)))
            // "Attach this aura to another instant card in a graveyard": a host in the zone the selector names.
            .Select(State.Object).Where(x => x is { Zone: Zone.Battlefield } || x is not null && wanted.Filter?.Zone is { Zone: { } named } && Enum.TryParse<Zone>(named, out var zone) && x.Zone == zone).ToList();
        if (wanted.Filter?.With?.OfType<SharedController>().Any(x => x.Which == "WithEarlier") == true && current.Count > 0)
        {
            var controllers = current.Select(id => State.Object(id)?.Controller).ToHashSet();
            candidates = candidates.Where(x => controllers.Contains(x.Controller)).ToList();
        }
        var legal = candidates.Where(host => attachments.Count == 0 || attachments.Any(a => CouldBeAttached(a, host, enteringUnder))).Select(x => x.Id).ToImmutableList();
        ImmutableList<ObjectId> picked = [];
        if (legal.Count == 1 && !wanted.UpTo)
            picked = legal;
        // "Choose a creature at random this aura can enchant. Return this card to the battlefield attached to that creature" (Infectious Rage): no one chooses.
        else if (legal.Count > 0 && wanted.Filter?.Qualifiers?.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) == true)
            picked = [legal[Rng.Next(legal.Count)]];
        else if (legal.Count > 0)
        {
            var chooser = wanted.Filter?.With?.OfType<ChosenBy>().FirstOrDefault() is { } by ? Resolver.Players(by.Player, ctx).FirstOrDefault(ctx.Controller) : ctx.Controller;
            var options = legal.Select(TargetRef.Of).ToImmutableList();
            var chosen = Decide(new ChooseTargets(chooser, "Choose what to attach it to", options, wanted.UpTo ? 0 : 1, 1)).Targets?.FirstOrDefault(options.Contains);
            picked = chosen is { IsObject: true } one ? [one.Object.Value] : wanted.UpTo ? [] : [legal[0]];
        }
        if (wanted.Binding is { } binding)
            ctx.Binds[binding] = picked.Select(TargetRef.Of).ToImmutableList();
        return picked;
    }

    /// <summary>
    /// 303.4f: what an aura card put onto the battlefield by an effect, with nothing said about what it's attached to,
    /// enchants: an object or player it could enchant, chosen by the player who'll control it. Null for both when there's
    /// nothing it could enchant (it then stays where it is). Never one of <paramref name="together"/>, which enter at the same time as it.
    /// </summary>
    internal (ObjectId? Object, PlayerId? Player) ChooseEnteringHost(GameObject aura, PlayerId controller, IReadOnlyCollection<ObjectId> together = null)
    {
        List<TargetRef> options = [];
        if (aura.Card.Abilities.OfType<EnchantAbility>().FirstOrDefault() is { Target: ObjectSelector { Filter: { } allowed } }
            && allowed.Kinds?.Any(k => k.Value == nameof(ObjectKind.Player) || k.Vocabulary == "PlayerIdentity") == true)
        {
            // "Enchant player", "enchant opponent".
            var opponentsOnly = allowed.Kinds.Any(k => k.Value == "Opponent") || allowed.Qualifiers?.Any(q => q.Quality == "Opponent") == true;
            options.AddRange(State.PlayersInGame.Where(p => !opponentsOnly || p != controller).Select(TargetRef.Of));
        }
        else
            options.AddRange(State.Battlefield.Where(x => together?.Contains(x.Id) != true && CouldEnchant(aura, x, controller)).Select(x => TargetRef.Of(x.Id)));
        if (options.Count == 0)
            return (null, null);
        var chosen = options.Count == 1 ? options[0] : Decide(new ChooseTargets(controller, $"Choose what {aura.Card.Name} enchants", options.ToImmutableList(), 1, 1)).FirstOffered(options, options[0]);
        return chosen.IsPlayer ? (null, chosen.Player) : (chosen.Object, null);
    }
}

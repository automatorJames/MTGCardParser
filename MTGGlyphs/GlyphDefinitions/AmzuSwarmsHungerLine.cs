namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Amzu, Swarm's Hunger, held whole with what it means.</summary>
/// <exampledoc>Amzu, Swarm's Hunger</exampledoc>
[WholeLine]
public class AmzuSwarmsHungerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more cards leave your graveyard, you may create a 1/1 black and green insect creature token, then put a number of +1/+1 counters on it equal to the greatest mana value among those cards. do this only once each turn"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card]),
                        new Ir.Special("OneOrMore"),
                        Binding: "#1"),
                    ["LeaveYourGraveyard"]),
                new Ir.Optional(
                    Steps(
                        new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Insect"], ["Black", "Green"], 1, 1), 1),
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([TokenWord.Token])),
                            new("+1/+1", new Ir.Extreme("ManaValue", new Ir.Reference("#1", "those cards"))))),
                    You)),
            new Ir.ActivationLimits([new("OnceEachTurn")])]);
}

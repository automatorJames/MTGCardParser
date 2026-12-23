namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Arna Kennerüd, Skycaptain, held whole with what it means.</summary>
/// <exampledoc>Arna Kennerüd, Skycaptain</exampledoc>
[WholeLine]
public class ArnaKennerDSkycaptainLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a modified creature you control attacks, double the number of each kind of counter on it. then for each nontoken permanent attached to it, create a token that's a copy of that permanent attached to that creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], [PermanentDesignation.Modified], YouControl),
                Binding: "#1"),
            ["Attacks"]),
        Steps(
            new Ir.DoubleCounters(null, new Ir.Reference("#1", "it"), true),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#1", "it"))]),
                        1,
                        Binding: "#3")]),
            new Ir.ForEachOf(
                Steps(
                    new Ir.CreateTokens(new Ir.TokenCopy(new Ir.Reference("#2", "it")), 1),
                    new Ir.Attach(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([TokenWord.Token])),
                        new Ir.Reference("#3", "it"))),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Permanent],
                            [Not(TokenWord.Token)],
                            With: [new Ir.Related(Ir.Relation.AttachedTo, new Ir.Reference("#1", "it"))]),
                        Binding: "#2")))));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Firion, Wild Rose Warrior, held whole with what it means.</summary>
/// <exampledoc>Firion, Wild Rose Warrior</exampledoc>
[WholeLine]
public class FirionWildRoseWarriorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a nontoken equipment you control enters, create a token that's a copy of it, except it has \"this equipment's equip abilities cost {2} less to activate.\" sacrifice that token at the beginning of the next upkeep"];

    public override Joiner Joiner => Joiner.None;

    // A cheaper-to-equip token copy of each nontoken equipment, gone next upkeep.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([new("Equipment", "ArtifactType")], [Not(TokenWord.Token)], YouControl),
                Binding: "#1"),
            ["EntersTheBattlefield"]),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenCopy(
                    new Ir.Reference("#1", "it", "equipment"),
                    Exceptions: [
                        new Ir.GrantAbility(
                            new Ir.Reference(null, "it"),
                            new Ir.StaticAbility(new Ir.CostModification(new Ir.SelfAbility(), new(["{2}"]), "Less", "Activate")))]),
                1),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", Next: true)),
                new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token]))))));
}

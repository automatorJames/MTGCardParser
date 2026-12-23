namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Recursive Recruitment, held whole with what it means.</summary>
/// <exampledoc>Recursive Recruitment</exampledoc>
[WholeLine]
public class RecursiveRecruitmentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create two 2/2 colorless wizard soldier creature tokens named cadet. if this spell was cast from a graveyard, put a +1/+1 counter on each of them for every three cards in your graveyard"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Wizard", "Soldier"], ["Colorless"], 2, 2, "Cadet"), 2),
            new Ir.Conditional(
                new Ir.WasCast(ThisCard, null, new("Graveyard")),
                new Ir.PutCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])),
                    new(
                        "+1/+1",
                        new Ir.Scaled(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
                            "AThird",
                            "Down"))))));
}

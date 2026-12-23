namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Azula, Cunning Usurper, held whole with what it means.</summary>
/// <exampledoc>Azula, Cunning Usurper</exampledoc>
[WholeLine]
public class AzulaCunningUsurperLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during your turn, you may cast cards exiled with azula and you may cast them as though they had flash. mana of any type can be spent to cast those spells"];

    // During your turn, cast cards exiled with Azula as though they had flash and spend mana of any type.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card])))],
                    null,
                    Duration: new Ir.DuringPhase(new("Turn", Whose: You)),
                    Among: new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))),
            new Ir.StaticAbility(
                new Ir.CastAsThoughFlash(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]))),
                new Ir.ItsPhase(new("Turn", Whose: You))),
            new Ir.StaticAbility(
                new Ir.SpendManaAsThough(
                    You,
                    AsThough: "Type",
                    For: [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))]))]);
}

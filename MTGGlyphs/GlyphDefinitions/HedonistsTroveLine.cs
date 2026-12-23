namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hedonist's Trove, held whole with what it means.</summary>
/// <exampledoc>Hedonist's Trove</exampledoc>
[WholeLine]
public class HedonistsTroveLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast spells from among cards exiled with this enchantment. you can't cast more than one spell this way each turn"];

    // Cast one spell each turn from among the cards exiled with it.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
                    null,
                    Among: new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true)]);
}

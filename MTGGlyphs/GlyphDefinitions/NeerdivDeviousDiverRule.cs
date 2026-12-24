namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Neerdiv, Devious Diver, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Neerdiv, Devious Diver</exampledoc>
/// <examplecapture>whenever you cast a spell from your graveyard or activate an ability of a card in your graveyard, draw a card and put a +1/+1 counter on neerdiv</examplecapture>
[Fallback]
public class NeerdivDeviousDiverRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell from your graveyard or activate an ability of a card in your graveyard, draw a card and put a +1/+1 counter on neerdiv"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent([
            new Ir.SpellCastEvent(
                You,
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], With: [new Ir.CastFrom(new("Graveyard", You))]))),
            new Ir.PlayerAction(You, "ActivateInYourGraveyard")]),
        Steps(new Ir.Draw(You, 1), new Ir.PutCounters(ThisCard, new("+1/+1", 1))));
}

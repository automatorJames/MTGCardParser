namespace MTGGlyphs.GlyphDefinitions;

/// <summary>
/// A Commander deck-building ability that lets a deck have two commanders, with its reminder text: "partner (you can have
/// two commanders if both have partner.)", "partner—survivors", "choose a background", "doctor's companion", "friends
/// forever". It means nothing outside a Commander game. Plain "partner" is the Partner keyword, and is this only with its
/// reminder text (<see cref="PartnerWithReminder"/>).
/// </summary>
/// <exampledoc>Vhal, Candlekeep Researcher</exampledoc>
/// <examplecapture>choose a background (you can have a background as a second commander</examplecapture>
[YieldsTo(typeof(Choose))]
public class CommanderPairing : Glyph
{
    public override Nib[] Nibs => [Alt("partner—friends forever", "partner—character select", "partner—survivors", "partner—father & son",
        "choose a background", "doctor's companion", "friends forever"), Prop(Reminder)];

    [Optional]
    public CommanderPairingReminder Reminder { get; set; }
}

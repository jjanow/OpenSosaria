namespace OpenSosaria.Importer;

internal static partial class Ultima5DosData
{
    /// <summary>Texts and data that the program finds in its files by a number in its code. The module has each number as a table of one word, "place-" and the name.</summary>
    internal static readonly (string Name, string File, int Place)[] FilePlaces =
    [
        ("guild-lore", "SHOPPE.DAT", 0x2215),
        ("guild-poor", "SHOPPE.DAT", 0x21E6),
        ("herbs-poor", "SHOPPE.DAT", 0x1F2B),
        ("horse-offer", "SHOPPE.DAT", 0x1643),
        ("healer-poor", "SHOPPE.DAT", 0x23AB),
        ("inn-alone", "SHOPPE.DAT", 0x26E8),
        ("inn-dead", "SHOPPE.DAT", 0x2723),
        ("inn-poor", "SHOPPE.DAT", 0x275A),
        ("ship-poor", "SHOPPE.DAT", 0x198E),
        ("ship-mooring", "SHOPPE.DAT", 0x19AB),
        ("ship-anything-more", "SHOPPE.DAT", 0x19DA),
        ("ship-choice", "SHOPPE.DAT", 0x18EB),
        ("ship-frigate-praise", "SHOPPE.DAT", 0x183E),
        ("ship-skiff-praise", "SHOPPE.DAT", 0x188C),
        ("ship-asks", "SHOPPE.DAT", 0x1A50),
        ("ship-second", "SHOPPE.DAT", 0x19F2),
        ("ship-skiff-aboard", "SHOPPE.DAT", 0x193B),
        ("ship-one-skiff", "SHOPPE.DAT", 0x195F),
        ("tavern-no-wine", "SHOPPE.DAT", 0x1413),
        ("rations-crust", "SHOPPE.DAT", 0x143F),
        ("rumour-fee", "SHOPPE.DAT", 0x134E),
        ("rumour-too-poor", "SHOPPE.DAT", 0x146A),
        ("arrest-begins", "MISCMSG.DAT", 0x32C),
        ("arrest-alone-told", "MISCMSG.DAT", 0x29C),
        ("arrest-alone", "MISCMSG.DAT", 0x2DC),
        ("arrest-threat", "MISCMSG.DAT", 0x229),
        ("arrest-threat-end", "MISCMSG.DAT", 0x25F),
        ("arrest-refused", "MISCMSG.DAT", 0x1A0),
        ("arrest-blade-punishes", "MISCMSG.DAT", 0xF1),
        ("arrest-blade", "MISCMSG.DAT", 0x12D),
        ("karma-best", "KARMA.DAT", 0x29F),
        ("password", "KEEP.TLK", 0x13BE),
        ("creation-end", "QUESTION.DAT", 0x322),
        ("title-show", "MISCMAPS.DAT", 0x2C0),
    ];
}

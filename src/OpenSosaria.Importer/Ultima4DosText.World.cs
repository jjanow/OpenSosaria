namespace OpenSosaria.Importer;

/// <summary>The strings of the world, towne, talk, shop and shrine commands. "name-0" and on are the entries of a list.</summary>
internal static partial class Ultima4DosText
{
    internal static readonly (string Name, int Address)[] World =
    [
        // Short answers
        ("what", 0x05F7), ("cannot", 0x05FE), ("not-here", 0x0606), ("disabled", 0x0611), ("only-on-foot", 0x061C),
        ("slow-progress", 0x062B), ("none-left", 0x063B), ("blocked", 0x0929), ("drift-only", 0x0933),
        // Moves: west, north, east, south
        ("go-0", 0x099A), ("go-1", 0x095A), ("go-2", 0x09B8), ("go-3", 0x097B), ("sail-0", 0x098E), ("sail-1", 0x094D),
        ("sail-2", 0x09AC), ("sail-3", 0x096E), ("turn-0", 0x0982), ("turn-1", 0x0940), ("turn-2", 0x09A0), ("turn-3", 0x0961),
        // Moves in a dungeon
        ("dungeon-advance", 0x2654), ("dungeon-retreat", 0x265D), ("dungeon-left", 0x2666), ("dungeon-right", 0x2671),
        ("dungeon-klimb", 0x267D), ("dungeon-up", 0x2684), ("dungeon-to-level", 0x2689), ("dungeon-descend", 0x2693),
        ("dungeon-down", 0x269C),
        // Death
        ("death-0", 0x04F9), ("death-1", 0x050C), ("death-2", 0x051A), ("death-3", 0x052A), ("death-4", 0x0539),
        ("death-voice", 0x0548), ("death-motion", 0x0553), ("death-revived", 0x0584), ("ship-sinks", 0x0660),
        // Creatures
        ("attacked-by", 0x1FD8), ("name-asleep", 0x1E8F), ("name-other", 0x1A74),
        // People by tile
        ("name-person-0", 0x1BF7), ("name-person-1", 0x1BFC), ("name-person-2", 0x1C01), ("name-person-3", 0x1C09),
        ("name-person-4", 0x1C0F), ("name-person-5", 0x1C16), ("name-person-6", 0x1C1E), ("name-person-7", 0x1C25),
        ("name-person-8", 0x1C2E), ("name-person-9", 0x1C34), ("name-person-10", 0x1C3D), ("name-person-11", 0x1C42),
        ("name-person-12", 0x1C49), ("name-person-13", 0x1C50), ("name-person-14", 0x1C56), ("name-person-15", 0x1C5B),
        // Creatures at sea by tile
        ("name-sea-creature-0", 0x19F3), ("name-sea-creature-1", 0x19FA), ("name-sea-creature-2", 0x1A01),
        ("name-sea-creature-3", 0x1A07), ("name-sea-creature-4", 0x1A0D), ("name-sea-creature-5", 0x1A15),
        ("name-sea-creature-6", 0x1A1E), ("name-sea-creature-7", 0x1A28),
        // Creatures ashore by tile
        ("name-creature-0", 0x1A30), ("name-creature-1", 0x1A34), ("name-creature-2", 0x1A38), ("name-creature-3", 0x1A3F),
        ("name-creature-4", 0x1A45), ("name-creature-5", 0x1A4B), ("name-creature-6", 0x1A51), ("name-creature-7", 0x1A59),
        ("name-creature-8", 0x1A5F), ("name-creature-9", 0x1A66), ("name-creature-10", 0x1A6E), ("name-creature-11", 0x1A74),
        ("name-creature-12", 0x1A7C), ("name-creature-13", 0x1A80), ("name-creature-14", 0x1A89), ("name-creature-15", 0x1A8F),
        ("name-creature-16", 0x1A96), ("name-creature-17", 0x1A9C), ("name-creature-18", 0x1AA5), ("name-creature-19", 0x1AAD),
        ("name-creature-20", 0x1AB2), ("name-creature-21", 0x1AB7), ("name-creature-22", 0x1ABD), ("name-creature-23", 0x1AC9),
        ("name-creature-24", 0x1ACE), ("name-creature-25", 0x1AD5), ("name-creature-26", 0x1ADB), ("name-creature-27", 0x1AE2),
        // Entering and leaving
        ("enter", 0x1765), ("enter-dungeon", 0x176C), ("enter-towne", 0x1777), ("enter-castle", 0x1780),
        ("enter-village", 0x178A), ("enter-ruin", 0x1795), ("enter-shrine", 0x179D), ("leaving", 0x08D2),
        ("castle-upstairs", 0x185D), ("castle-downstairs", 0x18BB),
        // Places of Britannia
        ("place-0", 0x1D6B), ("place-1", 0x1D75), ("place-2", 0x1D81), ("place-3", 0x1D8E), ("place-4", 0x1D9C),
        ("place-5", 0x1DA5), ("place-6", 0x1DAD), ("place-7", 0x1DB4), ("place-8", 0x1DB8), ("place-9", 0x1DBE),
        ("place-10", 0x1DC6), ("place-11", 0x1DD1), ("place-12", 0x1DDA), ("place-13", 0x1DDF), ("place-14", 0x1DEE),
        ("place-15", 0x1DF5), ("place-16", 0x1DFA), ("place-17", 0x1E01), ("place-18", 0x1E09), ("place-19", 0x1E11),
        ("place-20", 0x1E17), ("place-21", 0x1E20), ("place-22", 0x1E26), ("place-23", 0x1E2F), ("place-24", 0x1E48),
        ("place-25", 0x1E50), ("place-26", 0x1E5B), ("place-27", 0x1E61), ("place-28", 0x1E69), ("place-29", 0x1E73),
        ("place-30", 0x1E79), ("place-31", 0x1E86),
        // Files of townes and castles
        ("place-file-0", 0x06C2), ("place-file-1", 0x06CC), ("place-file-2", 0x06D8), ("place-file-3", 0x06E3),
        ("place-file-4", 0x06EF), ("place-file-5", 0x06FC), ("place-file-6", 0x0708), ("place-file-7", 0x0713),
        ("place-file-8", 0x071B), ("place-file-9", 0x0725), ("place-file-10", 0x0731), ("place-file-11", 0x073B),
        ("place-file-12", 0x0748), ("place-file-13", 0x0751), ("place-file-14", 0x0759), ("place-file-15", 0x0764),
        // Craft
        ("x-it", 0x17AC), ("board-refused", 0x17B2), ("board-horse", 0x17BA), ("board", 0x17C8), ("board-balloon", 0x17CF),
        ("board-ship", 0x17D9), ("yell", 0x17E3), ("giddyup", 0x17E9), ("whoa", 0x17F3),
        // Doors and ladders
        ("open-refused", 0x1800), ("open", 0x1807), ("opened", 0x180E), ("jimmy", 0x1818), ("jimmy-direction", 0x1825),
        ("no-keys", 0x182B), ("klimb", 0x183A), ("klimb-balloon", 0x1841), ("klimb-castle", 0x184B), ("land-balloon", 0x1867),
        ("already-landed", 0x1875), ("descend-refused", 0x1886), ("descend", 0x188F), ("descend-depths", 0x1898),
        ("descend-castle", 0x18AA),
        // Attack and fire
        ("attack", 0x2066), ("attack-direction", 0x206E), ("attack-nothing", 0x2077), ("fire", 0x22B2), ("fire-cannon", 0x22B8),
        ("fire-direction", 0x22C1), ("fire-broadsides", 0x22C8),
        // Chests
        ("get-chest-aloft", 0x2281), ("get-chest", 0x228C), ("get-chest-member", 0x2298), ("chest-trap-0", 0x2259),
        ("chest-trap-1", 0x225E), ("chest-trap-2", 0x2264), ("chest-trap-3", 0x226B), ("chest-trap-end", 0x2270),
        ("chest-trap-evaded", 0x2278), ("chest-found", 0x2240), ("chest-found-gold", 0x2252),
        // Other commands
        ("ignite", 0x22DA), ("locate", 0x22EA), ("locate-latitude", 0x2300), ("locate-longitude", 0x2314), ("new-order", 0x2206),
        ("new-order-first", 0x2212), ("new-order-second", 0x2220), ("new-order-leader", 0x21F4), ("peer", 0x3012),
        ("peer-gem", 0x301B), ("quit", 0x21A2), ("quit-moves", 0x21B2), ("quit-refused", 0x21BA), ("volume", 0x222E),
        ("volume-on", 0x2237), ("volume-off", 0x223B),
        // Weapons and armour
        ("ready-in-fight", 0x234C), ("ready", 0x235B), ("ready-member", 0x236B), ("ready-weapon", 0x2373), ("wear", 0x237E),
        ("wear-member", 0x238B), ("wear-armour", 0x2393), ("equipment-a", 0x2322), ("equipment-refused", 0x2326),
        // Weapons
        ("weapon-0", 0x1AE9), ("weapon-1", 0x1AEF), ("weapon-2", 0x1AF5), ("weapon-3", 0x1AFC), ("weapon-4", 0x1B02),
        ("weapon-5", 0x1B07), ("weapon-6", 0x1B0B), ("weapon-7", 0x1B11), ("weapon-8", 0x1B15), ("weapon-9", 0x1B1E),
        ("weapon-10", 0x1B2A), ("weapon-11", 0x1B32), ("weapon-12", 0x1B3C), ("weapon-13", 0x1B48), ("weapon-14", 0x1B52),
        ("weapon-15", 0x1B5D),
        // Weapons in three letters
        ("weapon-short-0", 0x1BB7), ("weapon-short-1", 0x1BBB), ("weapon-short-2", 0x1BBF), ("weapon-short-3", 0x1BC3),
        ("weapon-short-4", 0x1BC7), ("weapon-short-5", 0x1BCB), ("weapon-short-6", 0x1BCF), ("weapon-short-7", 0x1BD3),
        ("weapon-short-8", 0x1BD7), ("weapon-short-9", 0x1BDB), ("weapon-short-10", 0x1BDF), ("weapon-short-11", 0x1BE3),
        ("weapon-short-12", 0x1BE7), ("weapon-short-13", 0x1BEB), ("weapon-short-14", 0x1BEF), ("weapon-short-15", 0x1BF3),
        // Armour
        ("armour-0", 0x1B6A), ("armour-1", 0x1B6F), ("armour-2", 0x1B75), ("armour-3", 0x1B7D), ("armour-4", 0x1B88),
        ("armour-5", 0x1B93), ("armour-6", 0x1B9F), ("armour-7", 0x1BAB),
        // Professions
        ("person-0", 0x1BF7), ("person-1", 0x1BFC), ("person-2", 0x1C01), ("person-3", 0x1C09), ("person-4", 0x1C0F),
        ("person-5", 0x1C16), ("person-6", 0x1C1E), ("person-7", 0x1C25),
        // Reagents
        ("herb-0", 0x1C68), ("herb-1", 0x1C73), ("herb-2", 0x1C7B), ("herb-3", 0x1C82), ("herb-4", 0x1C8E), ("herb-5", 0x1C99),
        ("herb-6", 0x1CA5), ("herb-7", 0x1CB0),
        // Pages about the party
        ("ztats", 0x19DC), ("ztats-member", 0x19E3), ("ztats-magic", 0x18D6), ("ztats-level", 0x18DA),
        ("ztats-strength", 0x18DE), ("ztats-hit-points", 0x18E3), ("ztats-dexterity", 0x18E7), ("ztats-maximum", 0x18EC),
        ("ztats-intelligence", 0x18F0), ("ztats-experience", 0x18F5), ("ztats-weapon", 0x18F9), ("ztats-armour", 0x18FC),
        ("ztats-blank", 0x18C6), ("ztats-weapons", 0x18FF), ("ztats-hands", 0x1907), ("ztats-half-blank", 0x190F),
        ("ztats-armours", 0x1917), ("ztats-no-armour", 0x191E), ("ztats-equipment", 0x192C), ("ztats-torches", 0x1936),
        ("ztats-gems", 0x193F), ("ztats-keys", 0x1945), ("ztats-sextants", 0x194B), ("ztats-items", 0x1955),
        ("ztats-stones", 0x195B), ("ztats-runes", 0x1963), ("ztats-bell", 0x196A), ("ztats-book", 0x1970),
        ("ztats-candle", 0x1976), ("ztats-key", 0x197C), ("ztats-horn", 0x1988), ("ztats-wheel", 0x198D),
        ("ztats-skull", 0x1993), ("ztats-stone-letters", 0x199A), ("ztats-rune-letters", 0x19A4), ("ztats-reagents", 0x19AD),
        ("ztats-mixtures", 0x19B6),
        // Searching
        ("search", 0x2914), ("search-nothing", 0x27A6), ("find", 0x2798), ("find-dropped", 0x27B5), ("find-mandrake", 0x27C4),
        ("find-nightshade", 0x27D4), ("find-bell", 0x27E1), ("find-horn", 0x27F7), ("find-wheel", 0x2807),
        ("find-skull", 0x2828), ("find-black-stone", 0x284A), ("find-white-stone", 0x285C), ("find-book", 0x286E),
        ("find-candle", 0x2882), ("telescope", 0x2897), ("telescope-choice", 0x28C3), ("find-armour", 0x28D2),
        ("find-weapons", 0x28E2), ("find-rune", 0x28F3), ("find-rune-end", 0x2900),
        // Virtues
        ("virtue-name-0", 0x1E48), ("virtue-name-1", 0x1E50), ("virtue-name-2", 0x1E5B), ("virtue-name-3", 0x1E61),
        ("virtue-name-4", 0x1E69), ("virtue-name-5", 0x1E73), ("virtue-name-6", 0x1E79), ("virtue-name-7", 0x1E86),
        // Using
        ("use", 0x040E), ("use-unknown", 0x041F), ("use-none", 0x0100), ("use-no-place", 0x0294), ("use-no-effect", 0x00EE),
        ("use-bell", 0x02AB), ("use-book", 0x02C6), ("use-candle", 0x02EC), ("use-horn", 0x0319), ("use-wheel", 0x0339),
        ("use-skull", 0x036B), ("use-skull-destroy", 0x03A5),
        // Words for things to use
        ("use-word-0", 0x03D5), ("use-word-1", 0x03DB), ("use-word-2", 0x03E2), ("use-word-3", 0x03E7), ("use-word-4", 0x03EC),
        ("use-word-5", 0x03F3), ("use-word-6", 0x03F7), ("use-word-7", 0x03FC), ("use-word-8", 0x0401), ("use-word-9", 0x0407),
        // Talking
        ("talk", 0x2D68), ("talk-direction", 0x2D6E), ("no-response", 0x2A7A), ("talk-meet", 0x2C55), ("talk-i-am", 0x2C60),
        ("talk-interest", 0x2C6D), ("talk-on-guard", 0x2C86), ("talk-turns-away", 0x2C9E), ("talk-no-help", 0x2CAD),
        ("talk-bye", 0x2CCC), ("talk-name", 0x2AB8), ("talk-look", 0x2AC5), ("talk-you-say", 0x2A62), ("talk-yes-or-no", 0x2A6E),
        ("talk-cannot-join", 0x2B17), ("join-not", 0x2B33), ("join-enough", 0x2B41), ("join-inexperienced", 0x2B5F),
        ("joined", 0x2B95), ("give-refused", 0x2BC2), ("give-how-much", 0x2BEC), ("give-too-much", 0x2BFB),
        ("give-thanks", 0x2C1A),
        // Words that people know
        ("talk-word-0", 0x2A3E), ("talk-word-1", 0x2A42), ("talk-word-2", 0x2A47), ("talk-word-3", 0x2A4C),
        ("talk-word-4", 0x2A50), ("talk-word-7", 0x2A57), ("talk-word-8", 0x2A5C),
        // Files of conversations
        ("talk-file-0", 0x1682), ("talk-file-1", 0x168A), ("talk-file-2", 0x1696), ("talk-file-3", 0x16A1),
        ("talk-file-4", 0x16AD), ("talk-file-5", 0x16BA), ("talk-file-6", 0x16C6), ("talk-file-7", 0x16D1),
        ("talk-file-8", 0x16D9), ("talk-file-9", 0x16E3), ("talk-file-10", 0x16EF), ("talk-file-11", 0x16F9),
        ("talk-file-12", 0x1706), ("talk-file-13", 0x170F), ("talk-file-14", 0x1717), ("talk-file-15", 0x1722),
        // Virtues of a companion
        ("virtue-adjective-0", 0x2ACE), ("virtue-adjective-1", 0x2AD5), ("virtue-adjective-2", 0x2AE3),
        ("virtue-adjective-3", 0x2AEB), ("virtue-adjective-4", 0x2AF0), ("virtue-adjective-5", 0x2AFC),
        ("virtue-adjective-6", 0x2B06), ("virtue-adjective-7", 0x2B10),
        // Weapon shops
        ("weapon-shop-welcome", 0x48C7), ("weapon-shop-owner-line", 0x48D7), ("weapon-shop-buy-or-sell", 0x48DA),
        ("weapon-shop-farewell", 0x4910), ("weapon-shop-very-well", 0x471E), ("weapon-shop-goods", 0x472D),
        ("weapon-shop-choice", 0x4737), ("weapon-shop-not-one", 0x4749), ("weapon-shop-how-many", 0x476F),
        ("weapon-shop-too-bad", 0x478D), ("weapon-shop-anything-else", 0x4798), ("weapon-shop-not-enough", 0x4652),
        ("weapon-shop-bought", 0x468A), ("weapon-shop-sell", 0x47AB), ("weapon-shop-sell-choice", 0x47C6),
        ("weapon-shop-not-owned", 0x47D3), ("weapon-shop-sell-many", 0x47FC), ("weapon-shop-sell-how-many", 0x4806),
        ("weapon-shop-sell-too-bad", 0x4825), ("weapon-shop-sell-too-many", 0x4830), ("weapon-shop-offer", 0x4851),
        ("weapon-shop-offer-for", 0x4862), ("weapon-shop-offer-them", 0x486A), ("weapon-shop-offer-it", 0x4870),
        ("weapon-shop-offer-one", 0x4874), ("weapon-shop-offer-one-for", 0x4885), ("weapon-shop-deal", 0x4892),
        ("weapon-shop-no-deal", 0x489C), ("weapon-shop-sold", 0x48B4),
        // Armour shops
        ("armour-shop-welcome", 0x4D99), ("armour-shop-owner-line", 0x4DA9), ("armour-shop-buy-or-sell", 0x4DAC),
        ("armour-shop-farewell", 0x4DD9), ("armour-shop-very-well", 0x4C08), ("armour-shop-goods", 0x4C17),
        ("armour-shop-choice", 0x4C23), ("armour-shop-not-one", 0x4C35), ("armour-shop-how-many", 0x4C5D),
        ("armour-shop-too-bad", 0x4C7B), ("armour-shop-anything-else", 0x4C86), ("armour-shop-not-enough", 0x4B63),
        ("armour-shop-bought", 0x4B99), ("armour-shop-sell", 0x4C99), ("armour-shop-sell-choice", 0x4CA5),
        ("armour-shop-not-owned", 0x4CB2), ("armour-shop-sell-many", 0x4CCF), ("armour-shop-sell-how-many", 0x4CD9),
        ("armour-shop-sell-too-bad", 0x4CF8), ("armour-shop-sell-too-many", 0x4D03), ("armour-shop-offer", 0x4D24),
        ("armour-shop-offer-for", 0x4D32), ("armour-shop-offer-them", 0x4D3A), ("armour-shop-offer-it", 0x4D40),
        ("armour-shop-offer-one", 0x4D44), ("armour-shop-offer-one-for", 0x4D55), ("armour-shop-deal", 0x4D62),
        ("armour-shop-no-deal", 0x4D6C), ("armour-shop-sold", 0x4D86),
        // Weapon shops by number
        ("weapon-shop-name-0", 0x41A8), ("weapon-shop-name-1", 0x41B9), ("weapon-shop-name-2", 0x41CC),
        ("weapon-shop-name-3", 0x41DB), ("weapon-shop-name-4", 0x41EC), ("weapon-shop-name-5", 0x41F8),
        // Their owners
        ("weapon-shop-owner-0", 0x4205), ("weapon-shop-owner-1", 0x420D), ("weapon-shop-owner-2", 0x4215),
        ("weapon-shop-owner-3", 0x421B), ("weapon-shop-owner-4", 0x4221), ("weapon-shop-owner-5", 0x4226),
        // Praise of weapons
        ("weapon-shop-praise-1", 0x422C), ("weapon-shop-praise-2", 0x4275), ("weapon-shop-praise-3", 0x42B6),
        ("weapon-shop-praise-4", 0x4306), ("weapon-shop-praise-5", 0x4350), ("weapon-shop-praise-6", 0x439E),
        ("weapon-shop-praise-7", 0x43E7), ("weapon-shop-praise-8", 0x4432), ("weapon-shop-praise-9", 0x4481),
        ("weapon-shop-praise-10", 0x44CE), ("weapon-shop-praise-11", 0x451D), ("weapon-shop-praise-12", 0x456F),
        ("weapon-shop-praise-13", 0x45BE), ("weapon-shop-praise-14", 0x4608),
        // Armour shops by number
        ("armour-shop-name-0", 0x4928), ("armour-shop-name-1", 0x4937), ("armour-shop-name-2", 0x4948),
        ("armour-shop-name-3", 0x4958), ("armour-shop-name-4", 0x4965),
        // Their owners
        ("armour-shop-owner-0", 0x4972), ("armour-shop-owner-1", 0x497A), ("armour-shop-owner-2", 0x4982),
        ("armour-shop-owner-3", 0x4987), ("armour-shop-owner-4", 0x498E),
        // Praise of armour
        ("armour-shop-praise-1", 0x499D), ("armour-shop-praise-2", 0x49DE), ("armour-shop-praise-3", 0x4A2C),
        ("armour-shop-praise-4", 0x4A7F), ("armour-shop-praise-5", 0x4ACF), ("armour-shop-praise-6", 0x4B12),
        // Reagent shops
        ("herb-shop-welcome", 0x3FAE), ("herb-shop-i-am", 0x3FDF), ("herb-shop-need", 0x3FE7), ("herb-shop-very-well", 0x4008),
        ("herb-shop-goods", 0x4014), ("herb-shop-choice", 0x4068), ("herb-shop-sell", 0x407A), ("herb-shop-for", 0x408F),
        ("herb-shop-how-many", 0x4095), ("herb-shop-cost", 0x40B7), ("herb-shop-you-pay", 0x40D1),
        ("herb-shop-not-enough", 0x40E5), ("herb-shop-very-good", 0x4106), ("herb-shop-none", 0x4113),
        ("herb-shop-anything-else", 0x4121), ("herb-shop-farewell", 0x4133),
        // Reagent shops by number
        ("herb-shop-name-0", 0x3F5C), ("herb-shop-name-1", 0x3F6A), ("herb-shop-name-2", 0x3F7A), ("herb-shop-name-3", 0x3F85),
        // Their owners
        ("herb-shop-owner-0", 0x3F92), ("herb-shop-owner-1", 0x3F99), ("herb-shop-owner-2", 0x3F9F),
        ("herb-shop-owner-3", 0x3FA6),
        // Guild shops
        ("guild-welcome", 0x5056), ("guild-question", 0x508A), ("guild-welcome-to", 0x508F), ("guild-see-goods", 0x50A2),
        ("guild-goods", 0x50BC), ("guild-choice", 0x5102), ("guild-buy", 0x5112), ("guild-refused", 0x5123),
        ("guild-not-enough", 0x5135), ("guild-fine", 0x5158), ("guild-see-more", 0x516A), ("guild-farewell", 0x517E),
        // Guild shops by number
        ("guild-name-0", 0x4F2A), ("guild-name-1", 0x4F39),
        // Their owners
        ("guild-owner-0", 0x4F48), ("guild-owner-1", 0x4F58),
        // Praise of their goods
        ("guild-praise-0", 0x4F68), ("guild-praise-1", 0x4F9F), ("guild-praise-2", 0x4FD0), ("guild-praise-3", 0x5006),
        // Stables
        ("stables-welcome", 0x4DEC), ("stables-refused", 0x4E1F), ("stables-only", 0x4E57), ("stables-price", 0x4E62),
        ("stables-no-deal", 0x4E94), ("stables-not-enough", 0x4ECC), ("stables-sold", 0x4EF9),
        // Food shops
        ("food-shop-welcome", 0x620D), ("food-shop-owner-line", 0x621D), ("food-shop-interest", 0x6220),
        ("food-shop-refused", 0x626D), ("food-shop-only", 0x6283), ("food-shop-gold", 0x62B4), ("food-shop-how-many", 0x62B8),
        ("food-shop-too-bad", 0x62E5), ("food-shop-none", 0x6301), ("food-shop-can-afford", 0x6319), ("food-shop-packs", 0x632E),
        ("food-shop-anything-else", 0x6337), ("food-shop-farewell", 0x6355),
        // Food shops by number
        ("food-shop-name-0", 0x61A4), ("food-shop-name-1", 0x61B2), ("food-shop-name-2", 0x61C1), ("food-shop-name-3", 0x61CF),
        ("food-shop-name-4", 0x61E0),
        // Their owners
        ("food-shop-owner-0", 0x61EB), ("food-shop-owner-1", 0x61F2), ("food-shop-owner-2", 0x61FB),
        ("food-shop-owner-3", 0x6202), ("food-shop-owner-4", 0x6209),
        // Taverns
        ("tavern-welcome", 0x613D), ("tavern-food-or-ale", 0x6150), ("tavern-something-else", 0x6176),
        ("tavern-farewell", 0x6196), ("tavern-specialty-is", 0x5E68), ("tavern-costs", 0x5E7A), ("tavern-how-many", 0x5E89),
        ("tavern-cannot-afford", 0x5EB3), ("tavern-can-afford", 0x5ECB), ("tavern-plate", 0x5EE0), ("tavern-too-many", 0x5F4E),
        ("tavern-mug", 0x5F7E), ("tavern-will-not-pay", 0x5FB7), ("tavern-no-gold", 0x5FF2), ("tavern-what-to-know", 0x6023),
        ("tavern-no-help", 0x6044), ("tavern-foggy", 0x606B), ("tavern-sorry", 0x60C2), ("tavern-not-that-much", 0x60E4),
        ("tavern-sorry-then", 0x6100), ("tavern-says", 0x6122), ("tavern-anything-else", 0x612A),
        // Taverns by number
        ("tavern-name-0", 0x5B16), ("tavern-name-1", 0x5B24), ("tavern-name-2", 0x5B33), ("tavern-name-3", 0x5B3F),
        ("tavern-name-4", 0x5B4D), ("tavern-name-5", 0x5B62),
        // Their owners
        ("tavern-owner-0", 0x5B6D), ("tavern-owner-1", 0x5B71), ("tavern-owner-2", 0x5B7B), ("tavern-owner-3", 0x5B82),
        ("tavern-owner-4", 0x5B8E), ("tavern-owner-5", 0x5B98),
        // Their specialties
        ("tavern-specialty-0", 0x5B9E), ("tavern-specialty-1", 0x5BA9), ("tavern-specialty-2", 0x5BB7),
        ("tavern-specialty-3", 0x5BC3), ("tavern-specialty-4", 0x5BD0), ("tavern-specialty-5", 0x5BDD),
        // What keepers know
        ("tavern-topic-0", 0x5BEC), ("tavern-topic-1", 0x5BF8), ("tavern-topic-2", 0x5C00), ("tavern-topic-3", 0x5C0C),
        ("tavern-topic-4", 0x5C15), ("tavern-topic-5", 0x5C1B), ("tavern-topic-6", 0x5C26),
        // What they tell
        ("tavern-reply-0", 0x5C34), ("tavern-reply-1", 0x5CA1), ("tavern-reply-2", 0x5CED), ("tavern-reply-3", 0x5D5F),
        ("tavern-reply-4", 0x5DB1), ("tavern-reply-5", 0x5E12),
        // Inns
        ("inn-no-horses", 0x54E1), ("inn-welcome", 0x5514), ("inn-i-am", 0x5534), ("inn-need", 0x553C), ("inn-beds", 0x555E),
        ("inn-take-it", 0x5571), ("inn-no-better", 0x557E), ("inn-cannot-pay", 0x55AC), ("inn-good-night", 0x55DA),
        ("inn-rats", 0x5600), ("inn-wrong-place", 0x5639), ("inn-morning", 0x54D6),
        // Inns by number
        ("inn-name-0", 0x51C6), ("inn-name-1", 0x51D5), ("inn-name-2", 0x51E5), ("inn-name-3", 0x51F5), ("inn-name-4", 0x5204),
        ("inn-name-5", 0x5212), ("inn-name-6", 0x5229),
        // Their owners
        ("inn-owner-0", 0x5238), ("inn-owner-1", 0x523E), ("inn-owner-2", 0x5244), ("inn-owner-3", 0x524A),
        ("inn-owner-4", 0x5250), ("inn-owner-5", 0x5256), ("inn-owner-6", 0x525D),
        // Their rooms
        ("inn-room-0", 0x5263), ("inn-room-1", 0x5293), ("inn-room-2", 0x52C4), ("inn-room-3", 0x5302), ("inn-room-4", 0x5351),
        ("inn-room-5", 0x5385), ("inn-room-6", 0x5402),
        // Healers
        ("healer-welcome", 0x5A23), ("healer-need", 0x5A31), ("healer-services", 0x5A76), ("healer-choice", 0x5AB0),
        ("healer-more", 0x5ABE), ("healer-farewell", 0x5ADF), ("healer-asks", 0x5764), ("healer-who", 0x576C),
        ("healer-no-one", 0x577F), ("healer-pay", 0x57C0), ("healer-cannot-aid", 0x57D3), ("healer-not-poisoned", 0x57ED),
        ("healer-cure-price", 0x580C), ("healer-cure-poor", 0x582C), ("healer-cure-free", 0x5860), ("healer-healthy", 0x58A6),
        ("healer-heal-price", 0x58C7), ("healer-heal-poor", 0x58E9), ("healer-not-dead", 0x5931),
        ("healer-resurrect-price", 0x594A), ("healer-resurrect-poor", 0x596E), ("healer-blood", 0x59B6),
        ("healer-blood-thanks", 0x59F5),
        // Healers by number
        ("healer-name-0", 0x567E), ("healer-name-1", 0x568F), ("healer-name-2", 0x56A0), ("healer-name-3", 0x56B0),
        ("healer-name-4", 0x56BF), ("healer-name-5", 0x56CA), ("healer-name-6", 0x56D8), ("healer-name-7", 0x56E8),
        ("healer-name-8", 0x56F5), ("healer-name-9", 0x5705),
        // Their owners
        ("healer-owner-0", 0x5715), ("healer-owner-1", 0x571F), ("healer-owner-2", 0x5728), ("healer-owner-3", 0x572F),
        ("healer-owner-4", 0x573A), ("healer-owner-5", 0x5742), ("healer-owner-6", 0x5749), ("healer-owner-7", 0x5751),
        ("healer-owner-8", 0x5758), ("healer-owner-9", 0x575F),
        // Hawkwind
        ("seer-only-with", 0x3CD9), ("seer-return-when", 0x3D00), ("seer-is-revived", 0x3D0F), ("seer-welcome", 0x3D1D),
        ("seer-i-am", 0x3D29), ("seer-what-path", 0x3D95), ("seer-what-other", 0x3DC3), ("seer-none", 0x3DF3),
        ("seer-bye", 0x3DF8), ("seer-no-subject", 0x3DFC), ("seer-is-avatar", 0x3E30), ("seer-go-to-shrine", 0x3E8A),
        ("seer-farewell", 0x3EBC),
        // What Hawkwind sees: five steps of the eight virtues
        ("seer-insight-0", 0x316E), ("seer-insight-1", 0x31B4), ("seer-insight-2", 0x3201), ("seer-insight-3", 0x323C),
        ("seer-insight-4", 0x3273), ("seer-insight-5", 0x32C3), ("seer-insight-6", 0x3315), ("seer-insight-7", 0x3359),
        ("seer-insight-8", 0x3396), ("seer-insight-9", 0x33E6), ("seer-insight-10", 0x342D), ("seer-insight-11", 0x347A),
        ("seer-insight-12", 0x34BE), ("seer-insight-13", 0x3506), ("seer-insight-14", 0x3541), ("seer-insight-15", 0x3590),
        ("seer-insight-16", 0x35DC), ("seer-insight-17", 0x362F), ("seer-insight-18", 0x3672), ("seer-insight-19", 0x36BF),
        ("seer-insight-20", 0x370E), ("seer-insight-21", 0x3758), ("seer-insight-22", 0x37A9), ("seer-insight-23", 0x37FA),
        ("seer-insight-24", 0x3848), ("seer-insight-25", 0x3892), ("seer-insight-26", 0x38DF), ("seer-insight-27", 0x392B),
        ("seer-insight-28", 0x3975), ("seer-insight-29", 0x39BC), ("seer-insight-30", 0x3A10), ("seer-insight-31", 0x3A61),
        ("seer-insight-32", 0x3AB6), ("seer-insight-33", 0x3AF5), ("seer-insight-34", 0x3B3F), ("seer-insight-35", 0x3B8F),
        ("seer-insight-36", 0x3BC3), ("seer-insight-37", 0x3C10), ("seer-insight-38", 0x3C59), ("seer-insight-39", 0x3C93),
        // Lord British
        ("british-says", 0x7058), ("british-i-am-well", 0x784D), ("british-good", 0x788D), ("british-let-me-heal", 0x78A6),
        ("british-level", 0x78C9), ("british-what-ask", 0x78DE), ("british-rises", 0x78FA), ("british-hast-come", 0x7929),
        ("british-new-age", 0x7966), ("british-how-help", 0x7A7C), ("british-live-again", 0x7A92), ("british-welcome", 0x7AAC),
        ("british-and-adventurers", 0x7ACC), ("british-and-thee", 0x7AEA), ("british-and-thee-end", 0x7AFA),
        ("british-no-help", 0x7AFD), ("british-what-else", 0x7B26), ("british-farewell", 0x7B33),
        ("british-farewell-end", 0x7B5F),
        // Words that Lord British knows
        ("british-word-0", 0x639A), ("british-word-1", 0x639E), ("british-word-2", 0x63A3), ("british-word-3", 0x63AA),
        ("british-word-4", 0x63AF), ("british-word-5", 0x63B4), ("british-word-6", 0x63B8), ("british-word-7", 0x63BE),
        ("british-word-8", 0x63C3), ("british-word-9", 0x63CB), ("british-word-10", 0x63D3), ("british-word-11", 0x63DE),
        ("british-word-12", 0x63E4), ("british-word-13", 0x63EC), ("british-word-14", 0x63F6), ("british-word-15", 0x63FC),
        ("british-word-16", 0x6409), ("british-word-17", 0x6412), ("british-word-18", 0x6418), ("british-word-19", 0x641F),
        ("british-word-20", 0x6425), ("british-word-21", 0x642F), ("british-word-22", 0x6434), ("british-word-23", 0x643A),
        ("british-word-24", 0x6442), ("british-word-25", 0x6448), ("british-word-26", 0x644F),
        // His answers
        ("british-answer-3", 0x6457), ("british-answer-4", 0x6499), ("british-answer-5", 0x64C9), ("british-answer-6", 0x650F),
        ("british-answer-7", 0x6577), ("british-answer-8", 0x65E6), ("british-answer-9", 0x663B), ("british-answer-10", 0x6698),
        ("british-answer-11", 0x66F3), ("british-answer-12", 0x673D), ("british-answer-13", 0x6785),
        ("british-answer-14", 0x67DD), ("british-answer-15", 0x6840), ("british-answer-16", 0x689B),
        ("british-answer-17", 0x6978), ("british-answer-18", 0x6A66), ("british-answer-19", 0x6B2B),
        ("british-answer-20", 0x6C25), ("british-answer-21", 0x6D6C), ("british-answer-22", 0x6DF2),
        ("british-answer-23", 0x6F0C), ("british-answer-24", 0x6F2D), ("british-answer-25", 0x6F4C),
        ("british-answer-26", 0x6F6C),
        // His advice
        ("advice-begin-0", 0x7062), ("advice-begin-1", 0x70D8), ("advice-begin-2", 0x7113), ("advice-party-0", 0x7166),
        ("advice-party-1", 0x71E6), ("advice-runes-0", 0x7239), ("advice-runes-1", 0x7283), ("advice-runes-2", 0x72FB),
        ("advice-runes-3", 0x7353), ("advice-virtues-0", 0x73BD), ("advice-virtues-1", 0x740E), ("advice-virtues-2", 0x747A),
        ("advice-stones-0", 0x74EA), ("advice-stones-1", 0x7572), ("advice-elevation-0", 0x75B7), ("advice-items-0", 0x762C),
        ("advice-key-0", 0x7691), ("advice-key-1", 0x76F4), ("advice-ready-0", 0x7739), ("advice-ready-1", 0x77A1),
        ("advice-ready-2", 0x77FD),
        // Shrines
        ("shrine-no-rune", 0x8372), ("shrine-file", 0x83BA), ("shrine-enter", 0x83C5), ("shrine-for-how-many", 0x8425),
        ("shrine-cycles", 0x8434), ("shrine-wrong-subject", 0x8445), ("shrine-weary", 0x847E), ("shrine-begin", 0x84B2),
        ("shrine-mantra", 0x84C4), ("shrine-wrong-mantra", 0x84CE), ("shrine-pure", 0x850A), ("shrine-elevation", 0x853E),
        ("shrine-vision", 0x8577),
        // Mantras
        ("mantra-0", 0x7B62), ("mantra-1", 0x7B66), ("mantra-2", 0x7B69), ("mantra-3", 0x7B6C), ("mantra-4", 0x7B70),
        ("mantra-5", 0x7B74), ("mantra-6", 0x7B79), ("mantra-7", 0x7B7C),
        // Visions: three for each virtue
        ("vision-0", 0x7B80), ("vision-1", 0x7BCD), ("vision-2", 0x7C10), ("vision-3", 0x7C5C), ("vision-4", 0x7CAA),
        ("vision-5", 0x7CF3), ("vision-6", 0x7D40), ("vision-7", 0x7D85), ("vision-8", 0x7DCF), ("vision-9", 0x7E1C),
        ("vision-10", 0x7E6C), ("vision-11", 0x7EB7), ("vision-12", 0x7F11), ("vision-13", 0x7F63), ("vision-14", 0x7FB6),
        ("vision-15", 0x8008), ("vision-16", 0x804E), ("vision-17", 0x8092), ("vision-18", 0x80DE), ("vision-19", 0x8133),
        ("vision-20", 0x8178), ("vision-21", 0x81D4), ("vision-22", 0x8222), ("vision-23", 0x8271),
        // Pictures of the last visions
        ("vision-picture-0", 0x82DF), ("vision-picture-1", 0x82E6), ("vision-picture-2", 0x82ED), ("vision-picture-3", 0x82F4),
        ("vision-picture-4", 0x82FB), ("vision-picture-5", 0x8302), ("vision-picture-6", 0x8309), ("vision-picture-7", 0x8310)
    ];
}

/// <summary>The rule tables of the world, towne, talk, shop and shrine commands. Words are little-endian.</summary>
internal static partial class Ultima4DosTables
{
    internal static readonly (string Name, int Address, int Length)[] World =
    [
        ("walkable", 0x0904, 38), ("pirate-x", 0x08EC, 8), ("pirate-y", 0x08F4, 8), ("pirate-heading", 0x08FC, 8),
        ("place-x", 0x0844, 32), ("place-y", 0x0864, 32), ("weapon-users", 0x2334, 16), ("armour-users", 0x2344, 8),
        ("search-places", 0x2920, 115), ("rune-places", 0x2904, 16), ("peer-sign", 0x2FF2, 32), ("peer-shape", 0x2F72, 128),
        ("sellers", 0x2CCC, 136), ("weapon-shop-at", 0x46F1, 17), ("weapon-shop-stock", 0x46BA, 24),
        ("weapon-shop-price", 0x46D2, 32), ("armour-shop-at", 0x4BEB, 17), ("armour-shop-stock", 0x4BC4, 20),
        ("armour-shop-price", 0x4BDC, 16), ("herb-shop-at", 0x416F, 17), ("herb-shop-price", 0x4190, 24),
        ("guild-at", 0x5195, 17), ("guild-price", 0x51A6, 8), ("guild-quantity", 0x51AE, 8), ("food-shop-at", 0x636B, 17),
        ("food-shop-price", 0x637C, 10), ("tavern-at", 0x5EE7, 17), ("tavern-price", 0x5F28, 12),
        ("tavern-topic-price", 0x5EF8, 12), ("inn-at", 0x5483, 17), ("inn-x", 0x5494, 8), ("inn-y", 0x549C, 8),
        ("inn-price", 0x54A4, 8), ("inn-rooms-x", 0x5672, 4), ("inn-rooms-y", 0x5676, 4), ("inn-rooms-price", 0x567A, 3),
        ("healer-at", 0x5787, 17)
    ];
}

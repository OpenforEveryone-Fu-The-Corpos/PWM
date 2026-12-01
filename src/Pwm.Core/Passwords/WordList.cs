// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

namespace Pwm.Core.Passwords;

/// <summary>Built-in word list for passphrases (offline; no download). Entropy per word = log2(Words.Length).</summary>
internal static class WordList
{
    public static readonly string[] Words = (
        "able acid aged also area army away baby back ball band bank base bath bear beat been beer bell belt best bike bird " +
        "blow blue boat body bold bone book boom boot born boss both bowl bulk burn bush busy cafe cage cake calm camp card " +
        "care cart case cash cast cell chat chef chip city clay clip club coal coat code coin cold come cook cool cope copy " +
        "cord core corn cost crew crop cube cure dark dash data date dawn deal dear deck deep deer desk dial dice diet dirt " +
        "dish disk dock does dome door dose down drag draw drop drum duck dull dune dust duty each earn ease east easy echo " +
        "edge else epic even ever exam exit face fact fade fair fall fame farm fast fate fear feed feel fern file film find " +
        "fine fire firm fish fist five flag flat flip flow foam fold folk font food foot fork form fort four free frog from " +
        "fuel full fund fuse gain game gate gear gift girl give glad glow glue goal goat gold golf good gown grab gray grid " +
        "grin grip grow gulf hair half hall hand hang hard harm hawk head heal heap heat helm help herb hero high hike hill " +
        "hint hive hold hole holy home hood hook hope horn host hour huge hunt idea inch into iron item jade jazz join joke " +
        "jump june jury just keen keep kelp kept kick kind king kite knee knit knot lace lake lamb lamp land lane last late " +
        "lava lawn lazy lead leaf lean left lens less life lift like lily lime line link lion list live load loaf loan lock " +
        "loft logo long look loop lord loud love luck lung made mail main make mall many maps mark mask mass mast mate maze " +
        "meal meat melt memo menu mesh mild milk mill mind mint miss mist mode mold mood moon more moss most moth move much " +
        "mule muse must myth nail name navy near neat neck need nest news next nice nine node noon norm nose note nova oath " +
        "oboe odds okay once only open oval oven over pace pack page paid pail pain pair palm park part pass past path peak " +
        "pear peel pest pick pier pile pine pink pipe plan play plot plug plum poem poet pole poll pond pony pool pork port " +
        "pose post pour pray prep prey prop pull pulp pump pure push quiz race rack raft rail rain ramp rank rare rate read " +
        "real reef rely rent rest rice rich ride ring rise risk road roam robe rock role roof room root rope rose ruby rule " +
        "rush rust safe saga sage sail salt same sand save scan seal seat seed seek self sell send ship shoe shop shot show " +
        "side sign silk sing sink site size skip slab slim slot slow snap snow soap sock soda sofa soft soil sold solo song " +
        "soon sort soul soup spin spot star stay stem step stew stir stop such suit sure surf swan swim tail take tale talk " +
        "tall tank tape task taxi team tear tell tend tent term test text than that then they thin tide tile time tiny tire " +
        "toad toll tone tool town tram tray tree trim trio trip tube tuna tune turn twin type unit upon used user vase vast " +
        "verb very vest view vine visa void vote wade wage wait wake walk wall wand ward warm wash wave wavy weak wear weed " +
        "week well west what when whip wide wife wild will wind wine wing wire wise wish wolf wood wool word work worm wrap " +
        "yard yarn year yoga yolk zero zest zinc zone zoom acorn actor adapt agent alarm album alert alien amber angel " +
        "apple apron arena arrow atlas audio badge baker basil beach berry blade blank blend block bloom board bonus brave " +
        "bread brick brush cabin camel candy canoe cargo cedar chair chalk charm chess cider cliff clock cloud coral crane " +
        "crisp crown curve daisy dance delta denim diary donor dozen dream eagle earth elbow ember fable fancy feast fiber " +
        "field flame fleet flute focus forge frost fruit gecko ghost giant glass globe grape grass guest guide happy harbor"
    ).Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
}

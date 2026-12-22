//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.Parser.Parsers
{
    // Cards whose effect rows leave out an effect the card has, added unless Card.dat already lists it.
    public static class CardEffects
    {
        public static readonly IReadOnlyDictionary<short, (BCardType.CardType Type, byte SubType, int FirstData)> ByCardId =
            new Dictionary<short, (BCardType.CardType, byte, int)>
            {
                [131] = (BCardType.CardType.FairyElementAndFishing, 11, 30),
            };
    }
}

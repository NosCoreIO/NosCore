//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.BankService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Bank;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.Packets.ServerPackets.Shop;

namespace NosCore.GameObject.Services.BankService;

public static class BankPackets
{
    public static GbPacket GenerateGb(this PlayerComponentBundle player, BankActionType type, IBankService bankService)
    {
        return new GbPacket
        {
            Type = type,
            GoldBank = player.BankGold / 1000,
            Gold = (int)player.Gold,
            BankRank = player.GetBankRank(bankService),
            BankTax = (int)player.GetBankWithdrawalFee(bankService)
        };
    }

    // The trade window's bank field reads the same four values as gb: bank gold in thousands, gold, rank and tax.
    public static GbexPacket GenerateGbex(this PlayerComponentBundle player, IBankService bankService) => new()
    {
        Unknown1 = player.BankGold / 1000,
        Gold = player.Gold,
        Unknown2 = (long)player.GetBankRank(bankService),
        Unknown3 = player.GetBankWithdrawalFee(bankService)
    };

    public static SMemoi2Packet GenerateBankBalance(this PlayerComponentBundle player) => new()
    {
        Type = SMemoType.BankNormal,
        Message = Game18NConstString.BalanceBank,
        ArgumentType = 3,
        Game18NArguments = { player.BankGold / 1000, player.Gold }
    };
}

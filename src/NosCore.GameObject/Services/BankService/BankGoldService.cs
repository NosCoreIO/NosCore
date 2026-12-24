//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Algorithm.BankService;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Bank;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BankService
{
    public class BankGoldService(IBankService bankService, IOptions<WorldConfiguration> worldConfiguration,
        INpcDialogService npcDialogService) : IBankGoldService
    {
        public async Task MoveGoldAsync(ClientSession session, BankActionType type, long units, bool confirmed)
        {
            if (!npcDialogService.IsOpen(session.Character, NpcDialogWindow.Bank))
            {
                return;
            }

            if (session.Character.InExchangeOrShop)
            {
                if (session.Character.InShop)
                {
                    await SendErrorAsync(session, Game18NConstString.NoBankInShop);
                }

                return;
            }

            if (units <= 0 || type is not (BankActionType.DepositGold or BankActionType.WithdrawGold))
            {
                return;
            }

            if (units > worldConfiguration.Value.MaxBankGoldAmount / BankUnits.GoldPerUnit)
            {
                return;
            }

            var gold = units * BankUnits.GoldPerUnit;
            if (type == BankActionType.DepositGold)
            {
                await DepositAsync(session, session.Character, units, gold, confirmed);
            }
            else
            {
                await WithdrawAsync(session, session.Character, units, gold, confirmed);
            }
        }

        private async Task DepositAsync(ClientSession session, PlayerComponentBundle character, long units, long gold,
            bool confirmed)
        {
            if (character.Gold < gold)
            {
                await SendErrorAsync(session, Game18NConstString.NotEnoughGold3);
                return;
            }

            if (character.BankGold + gold > worldConfiguration.Value.MaxBankGoldAmount)
            {
                await SendErrorAsync(session, Game18NConstString.CanNotDepositAnymore);
                return;
            }

            if (!confirmed)
            {
                await session.SendPacketAsync(new Qnai2Packet
                {
                    YesPacket = new GboxPacket { Type = BankActionType.DepositGold, Amount = units, Mode = true },
                    Question = Game18NConstString.AskDeposit,
                    ArgumentType = 1,
                    Game18NArguments = { units }
                });
                return;
            }

            character.Gold -= gold;
            character.BankGold += gold;
            await SendResultAsync(session, character, BankActionType.DepositGold, new SMemoi2Packet
            {
                Type = SMemoType.BankSuccess,
                Message = Game18NConstString.DepositBank,
                ArgumentType = 2,
                Game18NArguments = { units }
            });
        }

        private async Task WithdrawAsync(ClientSession session, PlayerComponentBundle character, long units, long gold,
            bool confirmed)
        {
            var fee = character.GetBankWithdrawalFee(bankService);
            if (character.BankGold < gold)
            {
                await SendErrorAsync(session, Game18NConstString.NotEnoughFounds);
                return;
            }

            if (character.Gold < fee)
            {
                await SendErrorAsync(session, Game18NConstString.YouDontHaveAnyGoldToPay);
                return;
            }

            if (character.Gold - fee + gold > worldConfiguration.Value.MaxGoldAmount)
            {
                await SendErrorAsync(session, Game18NConstString.MaxGoldReached);
                return;
            }

            if (!confirmed)
            {
                await session.SendPacketAsync(new Qnai2Packet
                {
                    YesPacket = new GboxPacket { Type = BankActionType.WithdrawGold, Amount = units, Mode = true },
                    Question = Game18NConstString.AskWithdraw,
                    ArgumentType = 2,
                    Game18NArguments = { units, fee }
                });
                return;
            }

            character.BankGold -= gold;
            character.Gold += gold - fee;
            await SendResultAsync(session, character, BankActionType.WithdrawGold, new SMemoi2Packet
            {
                Type = SMemoType.BankSuccess,
                Message = Game18NConstString.WithdrawBank,
                ArgumentType = 3,
                Game18NArguments = { units, fee }
            });
        }

        private async Task SendResultAsync(ClientSession session, PlayerComponentBundle character,
            BankActionType type, SMemoi2Packet result)
        {
            await session.SendPacketAsync(character.GenerateGold());
            await session.SendPacketAsync(character.GenerateGb(type, bankService));
            await session.SendPacketAsync(result);
            await session.SendPacketAsync(character.GenerateBankBalance());
        }

        private static Task SendErrorAsync(ClientSession session, Game18NConstString message) =>
            session.SendPacketAsync(new SMemoiPacket
            {
                Type = SMemoType.BankError,
                Message = message
            });
    }
}

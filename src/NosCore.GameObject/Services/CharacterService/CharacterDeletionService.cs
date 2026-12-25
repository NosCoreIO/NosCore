//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.AuthService;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Authentication;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public class CharacterDeletionService(IDao<CharacterDto, long> characterDao, IDao<AccountDto, long> accountDao,
            IHasher hasher, IOptions<WorldConfiguration> configuration, ICharacterListService characterList,
            IFamilyMembershipService familyMembership, IClock clock)
        : ICharacterDeletionService
    {
        public async Task DeleteAsync(ClientSession clientSession, byte slot, string? password)
        {
            if (!clientSession.IsOnCharacterScreen)
            {
                return;
            }

            var account = await accountDao
                .FirstOrDefaultAsync(s => s.AccountId.Equals(clientSession.Account.AccountId));
            if (account == null)
            {
                return;
            }

            if (password != null
                && (account.MatchesPassword(hasher, password) || account.Name == password))
            {
                var character = await characterDao.FirstOrDefaultAsync(s =>
                    (s.AccountId == account.AccountId) && (s.Slot == slot) && (s.ServerId == configuration.Value.ServerId)
                    && (s.State == CharacterState.Active));
                if (character == null)
                {
                    return;
                }

                if (!await familyMembership.LeaveForDeletionAsync(clientSession, character))
                {
                    return;
                }

                character.State = CharacterState.Inactive;
                character.DeletedAt = clock.GetCurrentInstant();
                _ = await characterDao.TryInsertOrUpdateAsync(character);

                await characterList.SendAsync(clientSession);
            }
            else
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.IncorrectPassword));
            }
        }
    }
}

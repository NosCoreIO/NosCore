//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public class CharacterRenameService(IDao<CharacterDto, long> characterDao, IOptions<WorldConfiguration> configuration,
            ICharacterListService characterList, IDao<FamilyCharacterDto, long> familyCharacterDao, IFamilyLogService familyLogService)
        : ICharacterRenameService
    {
        public async Task RenameAsync(ClientSession session, byte slot, string? name)
        {
            if (!session.IsOnCharacterScreen)
            {
                return;
            }

            var accountId = session.Account.AccountId;
            var chara = await characterDao.FirstOrDefaultAsync(s =>
                (s.AccountId == accountId) && (s.Slot == slot) && (s.State == CharacterState.Active) &&
                (s.ServerId == configuration.Value.ServerId));
            if ((chara == null) || (chara.ShouldRename == false))
            {
                return;
            }

            if (name == null || !NameRules.HasOnlyAllowedCharacters(name))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NameIsInvalid));
                return;
            }

            if (await IsNameTakenAsync(name))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CharacterNameAlreadyTaken));
                return;
            }

            var previousName = chara.Name;
            chara.Name = name;
            chara.ShouldRename = false;
            if (await characterDao.TryInsertOrUpdateAsync(chara) == null)
            {
                // Another channel may have taken the name between the check and the write.
                if (await IsNameTakenAsync(name))
                {
                    await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CharacterNameAlreadyTaken));
                }

                return;
            }

            if (previousName != null && await familyCharacterDao.FirstOrDefaultAsync(s => s.CharacterId == chara.CharacterId) is { } membership)
            {
                await familyLogService.FollowRenameAsync(membership.FamilyId, previousName, name);
            }

            await session.SendPacketAsync(new SuccessPacket());
            await characterList.SendAsync(session);
        }

        private async Task<bool> IsNameTakenAsync(string name)
        {
            var serverId = configuration.Value.ServerId;
            return await characterDao.FirstOrDefaultAsync(s =>
                (s.Name == name) && (s.State == CharacterState.Active) && (s.ServerId == serverId)) != null;
        }
    }
}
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
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public class CharacterRenameService(IDao<CharacterDto, long> characterDao, IOptions<WorldConfiguration> configuration,
            ICharacterListService characterList)
        : ICharacterRenameService
    {
        public async Task RenameAsync(ClientSession session, byte slot, string? name)
        {
            if (session.HasSelectedCharacter)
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
                await session.SendPacketAsync(new InfoiPacket
                {
                    Message = Game18NConstString.NameIsInvalid
                });
                return;
            }

            if (await characterDao.FirstOrDefaultAsync(s => (s.Name == name) && (s.State == CharacterState.Active)) != null)
            {
                await session.SendPacketAsync(new InfoiPacket
                {
                    Message = Game18NConstString.CharacterNameAlreadyTaken
                });
                return;
            }

            chara.Name = name;
            chara.ShouldRename = false;
            if (await characterDao.TryInsertOrUpdateAsync(chara) == null)
            {
                return;
            }

            await session.SendPacketAsync(new SuccessPacket());
            await characterList.SendAsync(session);
        }
    }
}

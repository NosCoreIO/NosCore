//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Dto;
using NosCore.Dao.Interfaces;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.Data.Enumerations;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.MailService;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.RemoteCharacterService;

// Acts on a character by name, whichever channel they are connected to. Each call returns
// false when no connected character has that name.
public interface IRemoteCharacterService
{
    Task<bool> UpdateStatAsync(string characterName, UpdateStatActionType actionType, long value);

    // By account, because a character name is only unique on its own server.
    Task<bool> KickAccountAsync(string accountName);

    Task<bool> SendGiftAsync(PlayerComponentBundle sender, string characterName, short vnum, short amount, sbyte rare,
        byte upgrade);
}

public sealed class RemoteCharacterService(IPubSubHub pubSubHub, IMailHub mailHub, IClock clock,
    IDao<CharacterDto, long> characterDao)
    : IRemoteCharacterService
{
    public async Task<bool> UpdateStatAsync(string characterName, UpdateStatActionType actionType, long value)
    {
        if (await FindAsync(characterName) == null)
        {
            return false;
        }

        await pubSubHub.SendMessageAsync(new StatData
        {
            ActionType = actionType,
            Character = new Character { Name = characterName },
            Data = value
        });
        return true;
    }

    public async Task<bool> KickAccountAsync(string accountName)
    {
        var subscribers = await pubSubHub.GetSubscribersAsync();
        var receiver = subscribers.FirstOrDefault(x => x.Name == accountName && x.ConnectedCharacter != null);
        if (receiver?.ConnectedCharacter is not { } connected)
        {
            return false;
        }

        // The world server holding the character closes its session, which also unsubscribes it.
        await pubSubHub.SendMessageAsync(new DisconnectData { CharacterId = connected.Id });
        return true;
    }

    public async Task<bool> SendGiftAsync(PlayerComponentBundle sender, string characterName, short vnum, short amount,
        sbyte rare, byte upgrade)
    {
        var serverId = sender.ServerId;
        var receiver = await MapExecutor.StepAwayAsync(() => characterDao.FirstOrDefaultAsync(c =>
            c.Name == characterName && c.ServerId == serverId && c.State == CharacterState.Active));
        if (receiver == null)
        {
            return false;
        }

        return await mailHub.SendMailAsync(GiftHelper.GenerateMailRequest(clock, sender, receiver.CharacterId, null,
            vnum, amount, rare, upgrade, null, null, null));
    }

    private async Task<Subscriber?> FindAsync(string? characterName)
    {
        if (characterName == null)
        {
            return null;
        }

        var subscribers = await pubSubHub.GetSubscribersAsync();
        return subscribers.FirstOrDefault(x => x.ConnectedCharacter != null && x.ConnectedCharacter.Name == characterName);
    }
}

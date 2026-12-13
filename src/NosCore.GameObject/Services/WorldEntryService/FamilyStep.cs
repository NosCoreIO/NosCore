//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.FamilyExperienceService;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ServerPackets.Families;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class FamilyStep(IFamilyExperienceService familyExperienceService, IPubSubHub pubSubHub) : IWorldEntryStep
{
    public int Order => 1300;

    public async Task SendAsync(ClientSession session)
    {
        var character = session.Character;
        if (character.Family is not { } family
            || character.GenerateGInfo(familyExperienceService) is not { } familyInfo)
        {
            return;
        }

        await session.SendPacketAsync(familyInfo);
        await session.SendPacketAsync(character.GenerateFmi());
        await session.SendPacketAsync(new FhisStcPacket());
        await pubSubHub.SendMessageAsync(new FamilyMemberConnectionData
        {
            FamilyId = family.FamilyId,
            CharacterId = character.CharacterId,
            IsConnected = true
        });
    }
}

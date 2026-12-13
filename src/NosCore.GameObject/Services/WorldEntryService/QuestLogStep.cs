//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class QuestLogStep(List<QuestDto> quests, IClock clock) : IWorldEntryStep
{
    public int Order => -100;

    public async Task SendAsync(ClientSession session)
    {
        await session.SendPacketAsync(session.Character.GenerateQuestPacket());
        await session.SendPacketsAsync(session.Character.GenerateCompletedQuests(quests, clock.GetCurrentInstant()));
    }
}

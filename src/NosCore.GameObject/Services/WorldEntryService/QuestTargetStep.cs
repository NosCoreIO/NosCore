//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class QuestTargetStep : IWorldEntryStep
{
    public int Order => 1000;

    public Task SendAsync(ClientSession session) => session.SendPacketsAsync(session.Character.Quests.Values
        .Where(quest => quest is { CompletedOn: null, ObjectivesCompletedOn: null, Quest.TargetMap: not null })
        .Select(quest => quest.Quest.GenerateTargetPacket()));
}

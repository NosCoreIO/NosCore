//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ActProgressService;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.SpecialistCardService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class CharacterStatusStep(IOptions<WorldConfiguration> worldConfiguration, IClock clock, IActProgressService actProgressService) : IWorldEntryStep
{
    public int Order => -200;

    public async Task SendAsync(ClientSession session)
    {
        var character = session.Character;
        await session.SendPacketAsync(character.GenerateTit());
        character.RefillSpPointsIfDue(clock.GetCurrentInstant(), worldConfiguration);
        await session.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
        await session.SendPacketAsync(actProgressService.GenerateRsfi(character.CompletedTimeSpaces));
    }
}

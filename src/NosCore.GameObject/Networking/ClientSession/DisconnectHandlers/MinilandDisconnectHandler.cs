//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MinilandService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;

public class MinilandDisconnectHandler(IMinilandService minilandService, IMapInstanceGeneratorService mapInstanceGeneratorService)
    : ISessionDisconnectHandler
{
    // Last: removing the Miniland destroys the entity of whoever still stands in it, its owner included.
    public int Order => 200;

    public async Task HandleDisconnectAsync(ClientSession session)
    {
        if (!session.HasSelectedCharacter)
        {
            return;
        }

        if (await minilandService.DeleteMinilandAsync(session.Player.SelectedCharacterId) is { } mapInstanceId)
        {
            await mapInstanceGeneratorService.RemoveMapAsync(mapInstanceId, session);
        }
    }
}

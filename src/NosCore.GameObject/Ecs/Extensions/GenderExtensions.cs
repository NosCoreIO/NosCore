//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Services.PlayerRefreshService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Ecs.Extensions;

public static class GenderExtensions
{
    public static async Task ChangeGenderAsync(this PlayerComponentBundle character, IPlayerRefreshService playerRefresh)
    {
        character.Gender = character.Gender == GenderType.Female ? GenderType.Male : GenderType.Female;

        await playerRefresh.ShowAsync(character, PlayerChange.Gender);
        await character.MapInstance.SendPacketAsync(character.GenerateCMode());
        await character.MapInstance.SendPacketAsync(character.GenerateEff(196));
    }
}

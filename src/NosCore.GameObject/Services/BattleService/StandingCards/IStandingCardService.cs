//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public interface IStandingCardService
{
    /// <summary>Gives the character the standing cards they are due and lack, and takes off those no longer due.</summary>
    Task RefreshAsync(PlayerComponentBundle character);
}

//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.MateService
{
    public interface IMateProgressionService
    {
        /// <summary>Gives the owner's team pet and partner their share of a kill's experience.</summary>
        Task AddKillExperienceAsync(PlayerComponentBundle owner, long killExperience);

        Task AddExperienceAsync(PlayerComponentBundle owner, Mate mate, long experience);

        /// <summary>Adds the agility a defeated monster gives to the card of the owner's team partner.</summary>
        Task AddAgilityAsync(PlayerComponentBundle owner, byte monsterLevel);
    }
}

//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class PetSkillService(IPetSkillBarService petSkillBarService, IMateSkillCastService skillCast) : IPetSkillService, ISingletonService
    {
        public async Task<bool> CastAsync(PlayerComponentBundle owner, long mateTransportId, short skillVNum,
            IAliveEntity target)
        {
            if (!owner.Mates.TryGetValue(mateTransportId, out var pet))
            {
                return false;
            }

            var bar = petSkillBarService.Skills(pet);
            var slot = bar.Select(s => s.SkillVNum).ToList().IndexOf(skillVNum);
            if (slot < 0
                || !await skillCast.CastAsync(owner, pet, bar[slot], target))
            {
                return false;
            }

            // The map tells the owner when the slot is ready again, as it does for a player's own skills.
            if (pet.Entity is { } entity && entity.NextUsableAt.TryGetValue(skillVNum, out var readyAt))
            {
                entity.PendingResets[slot] = readyAt;
            }

            return true;
        }
    }
}

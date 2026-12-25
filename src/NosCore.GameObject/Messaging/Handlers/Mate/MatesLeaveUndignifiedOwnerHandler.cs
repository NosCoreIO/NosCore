//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.GroupService;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Mate
{
    [UsedImplicitly]
    public sealed class MatesLeaveUndignifiedOwnerHandler(IPartnerSpecialistService partnerSpecialistService,
        IPetSkillBarService petSkillBarService, IMateBlessingService mateBlessingService,
        IPartnerSkillCatalog partnerSkillCatalog)
    {
        [UsedImplicitly]
        public async Task Handle(DignityTierLostEvent evt)
        {
            var owner = evt.Character;
            var team = owner.Mates.Values.Where(s => s.IsTeamMember).ToList();
            if (owner.CanBringMates() || team.Count == 0)
            {
                return;
            }

            foreach (var mate in team)
            {
                await partnerSpecialistService.UntransformAsync(owner, mate);
                mate.TryGoHome();
                await mateBlessingService.EndAsync(owner, mate);
                await mate.DespawnAsync(owner.MapInstance);
            }

            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DignityTooLawForNosmate));
            await owner.SendPacketsAsync(owner.GenerateMateSheets(partnerSkillCatalog));
            await owner.SendPartyPanelAsync();
            await petSkillBarService.RefreshAsync(owner);
            await mateBlessingService.BlessAsync(owner);
        }
    }
}

//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao.Interfaces;
using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MateService;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    /// <summary>
    /// Gives the game master a pet or partner of a monster. It joins the team beside the game master when no mate of
    /// its kind is already in it, like one taken out of the Miniland.
    /// </summary>
    public class MateCommandPacketHandler(IDao<MateDto, long> mateDao, IMateService mateService, INpcMonsterCatalog npcMonsters,
            IPartnerSkillCatalog partnerSkillCatalog)
        : PacketHandler<MateCommandPacket>, IWorldPacketHandler
    {
        private const short NewMateLoyalty = 1000;

        public override async Task ExecuteAsync(MateCommandPacket packet, ClientSession session)
        {
            var owner = session.Character;
            if (npcMonsters.GetNpcMonster(packet.VNum) is not { } monster)
            {
                return;
            }

            var joins = !owner.Mates.Values.Any(m => m.MateType == packet.MateType && m.IsTeamMember);
            var row = await mateDao.TryInsertOrUpdateAsync(new MateDto
            {
                CharacterId = owner.CharacterId,
                VNum = (short)monster.NpcMonsterVNum,
                MateType = packet.MateType,
                Level = packet.Level ?? 1,
                Loyalty = NewMateLoyalty,
                Hp = monster.MaxHp,
                Mp = monster.MaxMp,
                IsSummonable = true,
                IsTeamMember = joins
            });
            if (row == null)
            {
                return;
            }

            var mate = mateService.Adopt(row, monster, owner.Mates.Values);
            owner.Mates[mate.MateTransportId] = mate;
            if (joins)
            {
                var (_, x, y) = MatePlacement.Arrange(owner.PositionX, owner.PositionY, owner.MapInstance.Map, new[] { mate })[0];
                await mate.SpawnAsync(owner, owner.MapInstance, x, y, partnerSkillCatalog);
                await owner.SendPacketAsync(mate.GenerateCond());
            }

            await owner.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
            await owner.SendPacketAsync(owner.GeneratePinit());
            await owner.SendPacketsAsync(owner.Mates.Values.Where(m => m.IsTeamMember).Select(m => m.GeneratePst()));
        }
    }
}

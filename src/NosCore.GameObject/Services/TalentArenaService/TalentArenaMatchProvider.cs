//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.MateService;
using NosCore.Instances.Abstractions;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.TalentArenaService
{
    public interface ITalentArenaMatchProvider
    {
        TalentArenaMatch For(ScriptedInstanceDefinition definition, ArenaKind kind,
            IReadOnlyList<TalentArenaSeat> zenas, IReadOnlyList<TalentArenaSeat> erenia);
    }

    public sealed class TalentArenaMatchProvider(ISessionRegistry sessionRegistry, IMapChangeService mapChangeService,
        IBuffService buffService, IClock clock, IItemDeliveryService itemDelivery, IItemGenerationService itemGenerationService,
        ITalentArenaMatchCatalog catalog, IPartnerSpecialistService partnerSpecialistService, IPetSkillBarService petSkillBarService,
        IMateBlessingService mateBlessingService, IPartnerSkillCatalog partnerSkillCatalog, IRandomProvider random,
        ICardCatalog cardCatalog, IPenaltyService penaltyService) : ITalentArenaMatchProvider, ISingletonService
    {
        public TalentArenaMatch For(ScriptedInstanceDefinition definition, ArenaKind kind,
            IReadOnlyList<TalentArenaSeat> zenas, IReadOnlyList<TalentArenaSeat> erenia) =>
            new(definition, kind, zenas, erenia, sessionRegistry, mapChangeService, buffService, clock, itemDelivery,
                itemGenerationService, catalog, partnerSpecialistService, petSkillBarService, mateBlessingService, partnerSkillCatalog, random, cardCatalog,
                penaltyService);
    }
}

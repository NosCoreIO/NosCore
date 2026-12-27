//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using AutoFixture;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Tests.Shared.AutoFixture;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    internal static class Effects
    {
        public static ILastingEffectService Lasting(IEquipmentStatsService equipment, IPassiveSkillService? passives = null,
            INpcCombatCatalog? npcCombatCatalog = null)
        {
            var fixture = new NosCoreFixture();
            fixture.Inject(equipment);
            if (passives != null)
            {
                fixture.Inject(passives);
            }

            if (npcCombatCatalog != null)
            {
                fixture.Inject(npcCombatCatalog);
            }

            return fixture.Create<LastingEffectService>();
        }

        public static IHeldEffectService Held(IBuffService buffs, IEquipmentStatsService equipment, IPassiveSkillService? passives = null) =>
            new HeldEffectService(buffs, Lasting(equipment, passives));

        public static ICastTermsService Terms(IBuffService buffs, IEquipmentStatsService equipment) =>
            new CastTermsService(Held(buffs, equipment), buffs,
                Mock.Of<INpcCombatCatalog>(c => c.GetSkillBCards(It.IsAny<short>()) == Array.Empty<BCardDto>()));
    }
}

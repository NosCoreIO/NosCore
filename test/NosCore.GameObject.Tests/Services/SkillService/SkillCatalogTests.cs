//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.SkillService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.SkillService
{
    [TestClass]
    public class SkillCatalogTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
        }

        [TestMethod]
        public void TheSkillForASituationIsFoundByItsTrigger()
        {
            World.Inject(new List<SkillDto> { new() { SkillVNum = 1249, Trigger = SkillTrigger.HuntingFalconAttack }, new() { SkillVNum = 1 } });

            Assert.AreEqual((short)1249, World.Create<SkillCatalog>().GetTriggeredSkill(SkillTrigger.HuntingFalconAttack)?.SkillVNum);
        }

        [TestMethod]
        public void NoSkillAnswersAMissingTrigger()
        {
            World.Inject(new List<SkillDto> { new() { SkillVNum = 1 } });

            Assert.IsNull(World.Create<SkillCatalog>().GetTriggeredSkill(SkillTrigger.HuntingFalconAttack));
        }
    }
}

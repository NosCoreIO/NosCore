//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MateMpService;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Parser.Parsers.Generic;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging.Abstractions;
using NosCore.Tests.Shared;
using VerifyMSTest;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class DocumentationTest : VerifyBase
    {
        [TestMethod] public Task ItemDocumentation() => VerifyDocumentation(new ItemParser(
            Mock<ItemDto, short>(), Mock<BCardDto, int>(), NullLoggerFactory.Instance, LogLang()).BuildParser("."));

        [TestMethod] public Task CardDocumentation() => VerifyDocumentation(new CardParser(
            Mock<CardDto, short>(), Mock<BCardDto, int>(), NullLoggerFactory.Instance, LogLang()).BuildParser("."));

        [TestMethod] public Task SkillDocumentation() => VerifyDocumentation(new SkillParser(
            Mock<BCardDto, int>(), Mock<ComboDto, int>(), Mock<SkillDto, short>(), NullLoggerFactory.Instance, LogLang()).BuildParser("."));

        [TestMethod] public Task MonsterDocumentation() => VerifyDocumentation(new NpcMonsterParser(
            Mock<SkillDto, short>(), Mock<BCardDto, int>(), Mock<DropDto, short>(),
            Mock<NpcMonsterSkillDto, long>(), Mock<NpcMonsterDto, short>(), NullLoggerFactory.Instance, LogLang(),
            new MonsterStatService(new MateHpService(), new MateMpService()))
            .BuildParser("."));

        [TestMethod] public Task QuestDocumentation() => VerifyDocumentation(new QuestParser(
            Mock<QuestDto, short>(), Mock<QuestObjectiveDto, Guid>(),
            Mock<QuestRewardDto, short>(), Mock<QuestQuestRewardDto, Guid>(), Mock<QuestCardRewardDto, Guid>(),
            Mock<CharacterQuestObjectiveDto, Guid>(), NullLoggerFactory.Instance, LogLang())
            .BuildParser("."));

        [TestMethod] public Task TeamDocumentation() => VerifyDocumentation(new TeamBlessingParser(
            Mock<CardDto, short>(), Mock<NpcMonsterDto, short>(), Mock<TeamBlessingDto, short>(),
            Mock<TeamBlessingMemberDto, int>(), NullLoggerFactory.Instance, LogLang()).BuildParser("."));

        private Task VerifyDocumentation<T>(FluentParserBuilder<T> builder) where T : new()
            => Verify(DatDocumentationGenerator.Generate(builder), "md");

        private static IDao<TDto, TKey> Mock<TDto, TKey>() where TDto : class => DaoMock.Create<TDto, TKey>().Object;
        private static ILogLanguageLocalizer<LogLanguageKey> LogLang() => TestLocalizers.Log;
    }

    internal static class DocumentationPaths
    {
        public static string For(string fileName)
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "NosCore.sln")))
            {
                dir = dir.Parent;
            }
            if (dir == null)
            {
                throw new DirectoryNotFoundException("Could not locate repo root (NosCore.sln)");
            }
            return Path.Combine(dir.FullName, "documentation", "dat", fileName);
        }
    }
}

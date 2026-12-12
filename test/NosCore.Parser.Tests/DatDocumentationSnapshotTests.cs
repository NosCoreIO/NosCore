//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MateMpService;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Parser.Parsers.Generic;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging.Abstractions;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    // Generates the per-parser Markdown from its FluentParserBuilder metadata and
    // writes it under <repo>/documentation/dat/. One method per parser so test
    // names identify which doc was regenerated.
    [TestClass]
    public class DatDocumentationSnapshotTests
    {
        [TestMethod] public void Item() => RegenerateFor(new ItemParser(
            Mock<ItemDto, short>(), Mock<BCardDto, int>(), NullLoggerFactory.Instance, LogLang()).BuildParser("."));

        [TestMethod] public void Card() => RegenerateFor(new CardParser(
            Mock<CardDto, short>(), Mock<BCardDto, int>(), NullLoggerFactory.Instance, LogLang()).BuildParser("."));

        [TestMethod] public void Skill() => RegenerateFor(new SkillParser(
            Mock<BCardDto, int>(), Mock<ComboDto, int>(), Mock<SkillDto, short>(), NullLoggerFactory.Instance, LogLang()).BuildParser("."));

        [TestMethod] public void NpcMonster() => RegenerateFor(new NpcMonsterParser(
            Mock<SkillDto, short>(), Mock<BCardDto, int>(), Mock<DropDto, short>(),
            Mock<NpcMonsterSkillDto, long>(), Mock<NpcMonsterDto, short>(), NullLoggerFactory.Instance, LogLang(),
            new MonsterStatService(new MateHpService(), new MateMpService()))
            .BuildParser("."));

        [TestMethod] public void Quest() => RegenerateFor(new QuestParser(
            Mock<QuestDto, short>(), Mock<QuestObjectiveDto, Guid>(),
            Mock<QuestRewardDto, short>(), Mock<QuestQuestRewardDto, Guid>(), Mock<QuestCardRewardDto, Guid>(), NullLoggerFactory.Instance, LogLang())
            .BuildParser("."));

        [TestMethod] public void Team() => RegenerateFor(new TeamBlessingParser(
            Mock<CardDto, short>(), Mock<NpcMonsterDto, short>(), Mock<TeamBlessingDto, short>(),
            Mock<TeamBlessingMemberDto, int>(), NullLoggerFactory.Instance, LogLang()).BuildParser("."));

        private static void RegenerateFor<T>(FluentParserBuilder<T> builder) where T : new()
        {
            var md = DatDocumentationGenerator.Generate(builder);
            var path = DocumentationPaths.For(builder.FileName + ".md");
            Directory.CreateDirectory(Path.GetDirectoryName(path).NotNull());

            if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
            {
                File.WriteAllText(path, md);
                return;
            }

            var existing = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            Assert.AreEqual(Normalize(existing), Normalize(md),
                $"{builder.FileName}.md snapshot mismatch. Run with UPDATE_SNAPSHOTS=1 to regenerate.");
        }

        private static string Normalize(string text) => text.Replace("\r\n", "\n");

        private static IDao<TDto, TKey> Mock<TDto, TKey>() where TDto : class => new Mock<IDao<TDto, TKey>>().Object;
        private static ILogLanguageLocalizer<LogLanguageKey> LogLang() => new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object;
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

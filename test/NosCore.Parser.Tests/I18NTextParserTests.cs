//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.I18N;
using NosCore.Parser.Parsers;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class I18NTextParserTests
    {
        private string _folder = string.Empty;
        private readonly Dictionary<Type, List<II18NDto>> _saved = new();
        private readonly ContainerBuilder _builder = new();

        [TestInitialize]
        public void Setup()
        {
            _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(_folder);
            _builder.RegisterGeneric(typeof(I18NParser<,>));
            _builder.RegisterGeneric(typeof(NullLogger<>)).As(typeof(ILogger<>));
            _builder.RegisterInstance(TestLocalizers.Log).As<ILogLanguageLocalizer<LogLanguageKey>>();
        }

        [TestCleanup]
        public void Cleanup() => Directory.Delete(_folder, true);

        private void Table<TDto>(string name) where TDto : II18NDto
        {
            var saved = new List<II18NDto>();
            _saved[typeof(TDto)] = saved;
            var dao = DaoMock.Create<TDto, int>();
            dao.Setup(s => s.LoadAllAsync()).ReturnsAsync([]);
            dao.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TDto>>()))
                .Callback<IEnumerable<TDto>>(rows =>
                {
                    lock (saved)
                    {
                        saved.AddRange(rows.Cast<II18NDto>());
                    }
                })
                .ReturnsAsync(true);
            _builder.RegisterInstance(dao.Object).As<IDao<TDto, int>>();
            File.WriteAllText(Path.Combine(_folder, $"_code_uk_{name}.txt"), $"{name}-key\t{name}-text");
        }

        [TestMethod]
        public async Task EachClientTextFileFillsItsOwnTable()
        {
            Table<I18NActDescDto>("act_desc");
            Table<I18NBCardDto>("BCard");
            Table<I18NCardDto>("Card");
            Table<I18NItemDto>("Item");
            Table<I18NMapIdDataDto>("MapIDData");
            Table<I18NMapPointDataDto>("MapPointData");
            Table<I18NNpcMonsterDto>("monster");
            Table<I18NQuestDto>("quest");
            Table<I18NSkillDto>("Skill");
            Table<I18NNpcMonsterTalkDto>("npctalk");
            await using var scope = _builder.Build();

            await new I18NTextParser(scope).ImportAsync(new ImportInput(_folder, []));

            var names = new Dictionary<Type, string>
            {
                [typeof(I18NActDescDto)] = "act_desc",
                [typeof(I18NBCardDto)] = "BCard",
                [typeof(I18NCardDto)] = "Card",
                [typeof(I18NItemDto)] = "Item",
                [typeof(I18NMapIdDataDto)] = "MapIDData",
                [typeof(I18NMapPointDataDto)] = "MapPointData",
                [typeof(I18NNpcMonsterDto)] = "monster",
                [typeof(I18NQuestDto)] = "quest",
                [typeof(I18NSkillDto)] = "Skill",
                [typeof(I18NNpcMonsterTalkDto)] = "npctalk",
            };
            foreach (var (type, name) in names)
            {
                var row = _saved[type].Single();
                Assert.AreEqual($"{name}-key", row.Key, type.Name);
                Assert.AreEqual($"{name}-text", row.Text, type.Name);
                Assert.AreEqual(RegionType.EN, row.RegionType, type.Name);
            }
        }
    }
}

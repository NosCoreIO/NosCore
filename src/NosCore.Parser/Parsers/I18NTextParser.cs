//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.I18N;
using System.IO;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    // Every _code_<language>_<name>.txt the client ships, one table each.
    public class I18NTextParser(ILifetimeScope scope) : IImporter
    {
        public async Task ImportAsync(ImportInput input)
        {
            await ImportAsync<I18NActDescDto>(input, "act_desc", LogLanguageKey.I18N_ACTDESC_PARSED);
            await ImportAsync<I18NBCardDto>(input, "BCard", LogLanguageKey.I18N_BCARD_PARSED);
            await ImportAsync<I18NCardDto>(input, "Card", LogLanguageKey.I18N_CARD_PARSED);
            await ImportAsync<I18NItemDto>(input, "Item", LogLanguageKey.I18N_ITEM_PARSED);
            await ImportAsync<I18NMapIdDataDto>(input, "MapIDData", LogLanguageKey.I18N_MAPIDDATA_PARSED);
            await ImportAsync<I18NMapPointDataDto>(input, "MapPointData", LogLanguageKey.I18N_MAPPOINTDATA_PARSED);
            await ImportAsync<I18NNpcMonsterDto>(input, "monster", LogLanguageKey.I18N_MPCMONSTER_PARSED);
            await ImportAsync<I18NQuestDto>(input, "quest", LogLanguageKey.I18N_QUEST_PARSED);
            await ImportAsync<I18NSkillDto>(input, "Skill", LogLanguageKey.I18N_SKILL_PARSED);
            await ImportAsync<I18NNpcMonsterTalkDto>(input, "npctalk", LogLanguageKey.I18N_NPCMONSTERTALK_PARSED);
        }

        private Task ImportAsync<TDto>(ImportInput input, string name, LogLanguageKey parsed)
            where TDto : II18NDto, new() =>
            scope.Resolve<I18NParser<TDto, int>>()
                .InsertI18NAsync(input.Folder + Path.DirectorySeparatorChar + "_code_{0}_" + name + ".txt", parsed);
    }
}

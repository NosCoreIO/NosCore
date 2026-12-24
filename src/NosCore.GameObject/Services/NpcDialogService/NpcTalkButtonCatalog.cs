//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.NpcDialogService
{
    public interface INpcTalkButtonCatalog
    {
        // Whether a talk the player can have with the NPC has a button running the runner, with that argument
        // when one is given: the NPC's own dialog, or a talk of one of the player's quests, done ones included
        // since a quest's closing talk plays after it is handed in.
        bool Offers(PlayerComponentBundle player, NpcComponentBundle npc, NrunRunnerType runner, short? argument = null);

        bool DialogOffers(int dialog, NrunRunnerType runner, short? argument = null);

        bool AnyDialogOffers(NrunRunnerType runner, short argument);
    }

    public class NpcTalkButtonCatalog(List<NpcTalkButtonDto> buttons) : INpcTalkButtonCatalog, ISingletonService
    {
        private readonly ILookup<int, NpcTalkButtonDto> _byDialog = buttons.ToLookup(b => (int)b.DialogId);

        private readonly HashSet<(NrunRunnerType, short)> _runs =
            buttons.Where(b => b.Runner != null).Select(b => (b.Runner.GetValueOrDefault(), b.Argument)).ToHashSet();

        public bool Offers(PlayerComponentBundle player, NpcComponentBundle npc, NrunRunnerType runner, short? argument = null) =>
            player.Quests.Values
                .SelectMany(q => new[] { q.Quest.StartDialogId, q.Quest.InterimDialogId, q.Quest.EndDialogId })
                .Prepend(npc.Dialog)
                .Any(dialog => dialog is { } id && DialogOffers(id, runner, argument));

        public bool DialogOffers(int dialog, NrunRunnerType runner, short? argument = null) =>
            _byDialog[dialog].Any(b => b.Runner == runner && (argument == null || b.Argument == argument));

        public bool AnyDialogOffers(NrunRunnerType runner, short argument) => _runs.Contains((runner, argument));
    }
}

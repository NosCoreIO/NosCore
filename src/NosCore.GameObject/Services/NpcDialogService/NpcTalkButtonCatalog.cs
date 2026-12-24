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
        // Whether the NPC's dialog, or a talk of one of the player's quests, has a button running the
        // runner, with that argument when one is given.
        bool Offers(PlayerComponentBundle player, NpcComponentBundle npc, NrunRunnerType runner, short? argument = null);

        // The same for a dialog the client opens on its own, such as a quest's closing talk.
        bool DialogOffers(int dialog, NrunRunnerType runner, short? argument = null);

        bool AnyDialogOffers(NrunRunnerType runner, short argument);
    }

    public class NpcTalkButtonCatalog(List<NpcTalkButtonDto> buttons) : INpcTalkButtonCatalog, ISingletonService
    {
        private readonly ILookup<int, NpcTalkButtonDto> _byDialog = buttons.ToLookup(b => (int)b.DialogId);

        private readonly HashSet<(NrunRunnerType, short)> _runs =
            buttons.Where(b => b.Runner != null).Select(b => (b.Runner.GetValueOrDefault(), b.Argument)).ToHashSet();

        public bool Offers(PlayerComponentBundle player, NpcComponentBundle npc, NrunRunnerType runner, short? argument = null) =>
            (npc.Dialog is { } dialog && DialogOffers(dialog, runner, argument))
            || player.Quests.Values.SelectMany(q => new[] { q.Quest.StartDialogId, q.Quest.InterimDialogId, q.Quest.EndDialogId })
                .OfType<int>().Any(talk => DialogOffers(talk, runner, argument));

        public bool DialogOffers(int dialog, NrunRunnerType runner, short? argument = null) =>
            _byDialog[dialog].Any(b => b.Runner == runner && (argument == null || b.Argument == argument));

        public bool AnyDialogOffers(NrunRunnerType runner, short argument) => _runs.Contains((runner, argument));
    }
}

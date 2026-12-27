//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using Json.More;
using Json.Patch;
using Json.Pointer;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.SubscriberCacheService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MailService
{
    public class NoteService(IMailHub mailHub, IDao<CharacterDto, long> characterDao, IClock clock,
            IPenaltyService penaltyService, IFriendHub friendHub, ISubscriberCacheService subscriberCache)
        : INoteService
    {
        public async Task ReadAsync(ClientSession session, MailBoxType box, long id)
        {
            if (await FindAsync(session, box, id) is not { } mail)
            {
                return;
            }

            var patch = new JsonPatch(PatchOperation.Replace(JsonPointer.Parse("/IsOpened"), true.AsJsonElement().AsNode()));
            await mailHub.ViewMailAsync(mail.MailDto.MailId, patch);
            await session.SendPacketAsync(mail.GeneratePostMessage(box));
        }

        public async Task DeleteAsync(ClientSession session, MailBoxType box, long id)
        {
            if (await FindAsync(session, box, id) == null
                || !await mailHub.DeleteMailAsync(id, session.Character.VisualId, box == MailBoxType.Sent))
            {
                return;
            }

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.NoteDeleted));
        }

        public async Task SendAsync(ClientSession session, string? receiverName, string? title, string? text)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(title)
                || await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                return;
            }

            var serverId = session.Character.ServerId;
            var dest = await MapExecutor.StepAwayAsync(() =>
                characterDao.FirstOrDefaultAsync(s => s.Name == receiverName && s.ServerId == serverId && s.State == CharacterState.Active));
            var receiverId = dest?.CharacterId ?? await FindByShownNameAsync(session, receiverName);
            if (receiverId is not { } id)
            {
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanNotFindPlayer));
                return;
            }

            if (!await mailHub.SendMailAsync(GiftHelper.GenerateMailRequest(clock, session.Character, id, null, null, null, null, null, null, title, text)))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SorryThisIsCurrentlyUnavailable));
                return;
            }

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.NoteSent));
        }

        // Names shown with other letters are only known for friends and for whoever is playing.
        private async Task<long?> FindByShownNameAsync(ClientSession session, string? name) =>
            string.IsNullOrEmpty(name) ? null
                : (await friendHub.GetFriendsAsync(session.Character.CharacterId))
                    .FindNamed(s => s.CharacterName, name, session.Account.Language)?.CharacterId
                ?? (await subscriberCache.FindNamedAsync(name, session.Account.Language))?.ConnectedCharacter?.Id;

        private async Task<MailData?> FindAsync(ClientSession session, MailBoxType box, long id) =>
            id < 0 ? null
                : (await mailHub.GetMails(id, session.Character.VisualId, box == MailBoxType.Sent))
                    .FirstOrDefault(s => s.MailId == id);
    }
}

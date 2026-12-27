//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System;

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    public class FamilyHistoryChangedData : IOrderedMessage
    {
        public long FamilyId { get; set; }

        public string Subject => $"family:{FamilyId}";

        public Guid Id { get; set; } = Guid.NewGuid();
    }
}

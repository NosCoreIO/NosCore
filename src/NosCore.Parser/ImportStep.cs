//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Packets.Interfaces;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.Parser
{
    public sealed record ImportStep(LogLanguageKey Prompt, Func<Task> ImportAsync);

    public sealed record ImportInput(string Folder, IReadOnlyList<IPacket> Packets);

    public interface IImporter
    {
        Task ImportAsync(ImportInput input);
    }
}

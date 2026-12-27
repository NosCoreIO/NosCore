//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Shared.Enumerations;

namespace NosCore.Core.Configuration
{
    // How the passwords in the database are hashed. Every server reads the same accounts, so all of them need the same value.
    public class HashingConfiguration
    {
        public HashingType HashingType { get; set; }
    }
}

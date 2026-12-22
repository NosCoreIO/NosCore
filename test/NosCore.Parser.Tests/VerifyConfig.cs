//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Runtime.CompilerServices;
using VerifyMSTest;

namespace NosCore.Parser.Tests
{
    public static class VerifyConfig
    {
        [ModuleInitializer]
        public static void Initialize() => Verifier.UseProjectRelativeDirectory("../../documentation/dat");
    }
}

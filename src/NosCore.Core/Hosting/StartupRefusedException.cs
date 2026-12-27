//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.Core.Hosting
{
    // Its message already tells the operator what to do, so it is all that is written.
    public class StartupRefusedException(string message, Exception? innerException = null)
        : InvalidOperationException(message, innerException);
}

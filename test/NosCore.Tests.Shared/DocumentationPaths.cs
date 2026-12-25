//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.IO;

namespace NosCore.Tests.Shared
{
    public static class DocumentationPaths
    {
        public static string For(string fileName)
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "NosCore.sln")))
            {
                dir = dir.Parent;
            }
            if (dir == null)
            {
                throw new DirectoryNotFoundException("Could not locate repo root (NosCore.sln)");
            }
            return Path.Combine(dir.FullName, "documentation", "dat", fileName);
        }
    }
}

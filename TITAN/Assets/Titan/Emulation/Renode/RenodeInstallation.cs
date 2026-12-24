using System;
using System.Collections.Generic;
using System.IO;

namespace Titan.Emulation.Renode
{
    /// <summary>A Renode copy on this computer. TITAN does not ship Renode; the player installs it.</summary>
    public sealed class RenodeInstallation
    {
        /// <summary>May hold the path of the program, of Renode.dll or of the installation folder.</summary>
        public const string EnvironmentVariable = "TITAN_RENODE";

        private static readonly string[] ProgramNames =
        {
            "Renode.exe",
            "renode",
            Path.Combine("bin", "Renode.exe"),
            Path.Combine("bin", "Renode.dll"),
            Path.Combine("Contents", "MacOS", "renode"),
        };

        private RenodeInstallation(string program)
        {
            Program = program;
        }

        /// <summary>Full path of an executable or of a .NET assembly.</summary>
        public string Program { get; }

        /// <summary>The portable .NET build has no launcher of its own and runs through the dotnet command.</summary>
        public bool NeedsDotnet => Program.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Looks at the configured path, then at the environment variable, then at the PATH and the usual folders.
        /// Returns null when there is none. A configured path that leads nowhere is an error, not a reason to guess.
        /// </summary>
        public static RenodeInstallation Find(string configuredPath = null)
        {
            string explicitPath = !string.IsNullOrWhiteSpace(configuredPath)
                ? configuredPath
                : Environment.GetEnvironmentVariable(EnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(explicitPath))
            {
                string program = Resolve(explicitPath.Trim());
                return program != null
                    ? new RenodeInstallation(program)
                    : throw new EmulationException($"There is no Renode at \"{explicitPath}\".");
            }

            foreach (string folder in SearchFolders())
            {
                string program = Resolve(folder);
                if (program != null)
                {
                    return new RenodeInstallation(program);
                }
            }

            return null;
        }

        private static string Resolve(string path)
        {
            if (File.Exists(path))
            {
                return Path.GetFullPath(path);
            }

            if (!Directory.Exists(path))
            {
                return null;
            }

            foreach (string name in ProgramNames)
            {
                string candidate = Path.Combine(path, name);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }

            return null;
        }

        private static IEnumerable<string> SearchFolders()
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (string folder in path.Split(Path.PathSeparator))
            {
                if (folder.Length > 0)
                {
                    yield return folder;
                }
            }

            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Renode");
            yield return "/opt/renode";
            yield return "/Applications/Renode.app";
        }
    }
}

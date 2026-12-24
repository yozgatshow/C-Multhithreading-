using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Titan.Emulation.Renode
{
    /// <summary>
    /// The emulator as a child process. It runs with its command console on redirected pipes, because every other headless mode
    /// of Renode opens an unprotected telnet port on all network interfaces.
    /// </summary>
    public sealed class RenodeProcess : IDisposable
    {
        private const int ExitTimeoutMilliseconds = 2000;
        private const int KeptLines = 40;

        private readonly Process _process;
        private readonly string _privateFolder;
        private readonly Queue<string> _recentOutput = new Queue<string>();

        private RenodeProcess(Process process, string privateFolder)
        {
            _process = process;
            _privateFolder = privateFolder;
        }

        public bool HasExited => _process.HasExited;

        /// <summary>Last lines of the emulator's log, for error messages.</summary>
        public string RecentOutput
        {
            get
            {
                lock (_recentOutput)
                {
                    return string.Join("\n", _recentOutput);
                }
            }
        }

        public static RenodeProcess Start(RenodeInstallation installation, string scriptPath, int port, string token)
        {
            // A private configuration leaves the player's own Renode settings alone. Renode also puts a lock file next to it.
            string privateFolder = Path.Combine(Path.GetTempPath(), "titan-renode-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(privateFolder);
            var startInfo = new ProcessStartInfo
            {
                FileName = installation.NeedsDotnet ? "dotnet" : installation.Program,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            if (installation.NeedsDotnet)
            {
                startInfo.ArgumentList.Add(installation.Program);
            }

            startInfo.ArgumentList.Add("--console");
            startInfo.ArgumentList.Add("--disable-xwt");
            startInfo.ArgumentList.Add("--plain");
            startInfo.ArgumentList.Add("--hide-analyzers");
            startInfo.ArgumentList.Add("--config");
            startInfo.ArgumentList.Add(Path.Combine(privateFolder, "config"));
            startInfo.ArgumentList.Add("-e");
            startInfo.ArgumentList.Add("include @" + EscapePath(scriptPath));
            startInfo.Environment["TITAN_BRIDGE_PORT"] = port.ToString(System.Globalization.CultureInfo.InvariantCulture);
            startInfo.Environment["TITAN_BRIDGE_TOKEN"] = token;

            var process = new Process { StartInfo = startInfo };
            var renode = new RenodeProcess(process, privateFolder);
            process.OutputDataReceived += renode.KeepLine;
            process.ErrorDataReceived += renode.KeepLine;
            try
            {
                process.Start();
            }
            catch (System.ComponentModel.Win32Exception exception)
            {
                process.Dispose();
                Directory.Delete(privateFolder, recursive: true);
                throw new EmulationException($"Cannot start \"{startInfo.FileName}\": {exception.Message}", exception);
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            return renode;
        }

        /// <summary>Call after the bridge connection is closed: the emulator then exits by itself.</summary>
        public void Dispose()
        {
            if (!_process.WaitForExit(ExitTimeoutMilliseconds))
            {
                try
                {
                    _process.Kill();
                }
                catch (InvalidOperationException)
                {
                    // It exited between the two calls.
                }
            }

            _process.Dispose();
            try
            {
                Directory.Delete(_privateFolder, recursive: true);
            }
            catch (IOException)
            {
                // Windows may still hold the files of a process that was just killed. They stay in the temporary folder.
            }
        }

        /// <summary>The Renode console takes forward slashes on all systems and needs a backslash before blanks.</summary>
        public static string EscapePath(string path) =>
            Path.GetFullPath(path).Replace(Path.DirectorySeparatorChar, '/').Replace(" ", "\\ ");

        private void KeepLine(object sender, DataReceivedEventArgs line)
        {
            if (string.IsNullOrWhiteSpace(line.Data))
            {
                return;
            }

            lock (_recentOutput)
            {
                _recentOutput.Enqueue(line.Data);
                if (_recentOutput.Count > KeptLines)
                {
                    _recentOutput.Dequeue();
                }
            }
        }
    }
}

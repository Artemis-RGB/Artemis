using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Artemis.Core.Services;

public static partial class ProcessMonitor
{
    #region Methods

    private static void UpdateProcessInfosCrossPlatform(object? o)
    {
        lock (LOCK)
        {
            try
            {
                HashSet<int> processIds = _scannedProcessIds;
                processIds.Clear();

                if (OperatingSystem.IsLinux())
                {
                    // Reading the PID list avoids collecting thread information for every process on every scan.
                    foreach (string directory in Directory.EnumerateDirectories("/proc"))
                    {
                        if (!int.TryParse(Path.GetFileName(directory.AsSpan()), out int id))
                            continue;

                        processIds.Add(id);
                        if (!_processes.ContainsKey(id) && GetLinuxProcessName(id) is { } name)
                            AddProcess(id, name);
                    }
                }
                else
                {
                    foreach (Process process in Process.GetProcesses())
                    {
                        using (process)
                        {
                            processIds.Add(process.Id);
                            if (!_processes.ContainsKey(process.Id))
                                AddProcess(process.Id, process.ProcessName);
                        }
                    }
                }

                HandleStoppedProcesses(processIds);

                LastUpdate = DateTime.Now;
            }
            catch { /* Should we throw here? I guess no ... */ }
        }
    }

    internal static string? GetLinuxProcessName(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            return process.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // The process may have exited between enumerating /proc and reading its name.
            return null;
        }
    }

    private static void AddProcess(int id, string name)
    {
        ProcessInfo processInfo = new(id, name, string.Empty, string.Empty);
        _processes.Add(id, processInfo);
        _processesSnapshot = default;
        OnProcessStarted(processInfo);
    }

    #endregion
}
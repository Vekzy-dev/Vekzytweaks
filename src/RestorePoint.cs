using System;
using System.IO;
using System.Text;

namespace VekzyTweaks
{
    public static class RestorePoint
    {
        public const string Description = "VekzyTweaks";

        /// <summary>
        /// Turns System Restore on for the system drive, removes the 24h throttle,
        /// then writes a checkpoint. Falls back to a raw registry export when the
        /// SR service is unavailable (some OEM images ship it disabled by policy).
        /// </summary>
        public static bool Create(out string message)
        {
            StringBuilder log = new StringBuilder();
            bool checkpointed = false;

            // Drop the creation throttle so a second run in the same day still works.
            try
            {
                Reg.SetDword("HKLM",
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore",
                    "SystemRestorePointCreationFrequency", 0);
                log.AppendLine("throttle cleared");
            }
            catch (Exception ex) { log.AppendLine("throttle: " + ex.Message); }

            // Make sure the services are alive.
            Shell.Sc("config VSS start= demand");
            Shell.Sc("config swprv start= demand");
            Shell.Sc("start VSS");

            string script =
                "$ErrorActionPreference = 'Stop'\r\n" +
                "try {\r\n" +
                "  Enable-ComputerRestore -Drive \"$env:SystemDrive\\\" -ErrorAction Stop\r\n" +
                "  Write-Output 'SR_ENABLED'\r\n" +
                "} catch { Write-Output ('SR_ENABLE_FAIL ' + $_.Exception.Message) }\r\n" +
                "try {\r\n" +
                "  Checkpoint-Computer -Description '" + Description + "' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop\r\n" +
                "  Write-Output 'CHECKPOINT_OK'\r\n" +
                "} catch { Write-Output ('CHECKPOINT_FAIL ' + $_.Exception.Message) }\r\n" +
                "try {\r\n" +
                "  $p = Get-ComputerRestorePoint -ErrorAction Stop | Sort-Object SequenceNumber -Descending | Select-Object -First 1\r\n" +
                "  if ($p) { Write-Output ('LATEST ' + $p.SequenceNumber + ' ' + $p.Description) }\r\n" +
                "} catch { }\r\n";

            ShellResult r = Shell.Ps(script);
            log.AppendLine(r.StdOut.Trim());
            if (r.StdErr.Trim().Length > 0) log.AppendLine(r.StdErr.Trim());

            if (r.StdOut.IndexOf("CHECKPOINT_OK", StringComparison.OrdinalIgnoreCase) >= 0)
                checkpointed = true;

            Logger.Section("restore point");
            Logger.Line(log.ToString());

            // Secondary net: export the hives we actually touch.
            try
            {
                string backup = Path.Combine(Logger.Dir, "registry-backup.reg");
                if (File.Exists(backup)) File.Delete(backup);
                ShellResult ex = Shell.Run("reg.exe",
                    "export \"HKLM\\SYSTEM\\CurrentControlSet\\Control\" \"" + backup + "\" /y", 60000);
                log.AppendLine("registry export: " + (ex.Ok ? "ok" : "failed"));
            }
            catch (Exception ex2) { log.AppendLine("registry export: " + ex2.Message); }

            message = log.ToString().Trim();
            return checkpointed;
        }

        /// <summary>True when at least one restore point exists on the system drive.</summary>
        public static bool Exists()
        {
            ShellResult r = Shell.Ps(
                "$n = 0; try { $n = @(Get-ComputerRestorePoint -ErrorAction Stop).Count } catch { }; Write-Output $n");
            int n;
            return int.TryParse(r.Trimmed, out n) && n > 0;
        }
    }
}

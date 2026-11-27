using System;
using System.Diagnostics;
using System.Text;

namespace VekzyTweaks
{
    public sealed class ShellResult
    {
        public int ExitCode;
        public string StdOut = "";
        public string StdErr = "";
        public bool Ok { get { return ExitCode == 0; } }

        public string Trimmed
        {
            get
            {
                string s = (StdOut ?? "").Trim();
                if (s.Length == 0) s = (StdErr ?? "").Trim();
                return s;
            }
        }
    }

    public static class Shell
    {
        /// <summary>Runs a console program, captures output, never throws.</summary>
        public static ShellResult Run(string exe, string args, int timeoutMs)
        {
            ShellResult r = new ShellResult();
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            try
            {
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    StringBuilder so = new StringBuilder();
                    StringBuilder se = new StringBuilder();
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) so.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) se.AppendLine(e.Data);
                    };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();

                    if (timeoutMs <= 0) timeoutMs = 60000;
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        r.ExitCode = -1;
                        r.StdErr = "timeout after " + timeoutMs + " ms";
                        return r;
                    }
                    p.WaitForExit();
                    r.StdOut = so.ToString();
                    r.StdErr = se.ToString();
                    r.ExitCode = p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                r.ExitCode = -2;
                r.StdErr = ex.Message;
            }
            return r;
        }

        public static ShellResult Cmd(string commandLine)
        {
            return Run("cmd.exe", "/c " + commandLine, 60000);
        }

        /// <summary>
        /// Runs a PowerShell script via a temp .ps1 file. A file avoids every layer of
        /// quote escaping that -Command suffers from, which is where most of these break.
        /// </summary>
        public static ShellResult Ps(string script)
        {
            string tmp = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "vekzy-" + Guid.NewGuid().ToString("N") + ".ps1");
            try
            {
                System.IO.File.WriteAllText(tmp, script, new UTF8Encoding(true));
                return Run("powershell.exe",
                    "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + tmp + "\"",
                    180000);
            }
            catch (Exception ex)
            {
                ShellResult r = new ShellResult();
                r.ExitCode = -3;
                r.StdErr = ex.Message;
                return r;
            }
            finally
            {
                try { if (System.IO.File.Exists(tmp)) System.IO.File.Delete(tmp); } catch { }
            }
        }

        public static ShellResult Sc(string args)
        {
            return Run("sc.exe", args, 30000);
        }

        public static ShellResult PowerCfg(string args)
        {
            return Run("powercfg.exe", args, 30000);
        }
    }
}

using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace VekzyTweaks
{
    /// <summary>
    /// Fewer background processes. Mostly updaters and helpers that sit in
    /// memory all day for something you do once a week. Services are only
    /// offered when they're installed, so Windows 10 and 11 each get the
    /// ones that apply to them.
    /// </summary>
    internal static class CatalogLean
    {
        private const string PServices = @"SYSTEM\CurrentControlSet\Services";

        public static void Build(List<Tweak> l)
        {
            Add(l, Optional("lean-ai-fabric", Risk.Safe, "WSAIFabricSvc",
                "Disable the Windows AI Fabric service",
                "Stops the background service that hosts the on-device AI models on Copilot+ PCs.",
                "Click to Do, Recall and other on-device AI features stop working.", true));

            Add(l, Optional("lean-event-collector", Risk.Safe, "Wecsvc",
                "Disable Windows Event Collector",
                "Stops the service that collects event logs from other PCs on a network.",
                "Only used in company networks that forward event logs. Nothing on a home PC.", true));

            Add(l, Optional("lean-print-notify", Risk.Safe, "PrintNotify",
                "Disable printer extensions and notifications",
                "Stops the service that shows printer pop-ups and runs printer vendor extensions.",
                "Printing still works. Printer pop-ups (out of paper, ink low) and some vendor printer apps don't.", false));

            Add(l, Optional("lean-now-playing", Risk.Moderate, "NPSMSvc",
                "Disable the Now Playing session manager",
                "Stops the service behind the media flyout that shows what's playing.",
                "The media controls on the volume flyout and lock screen disappear. Media keys may stop controlling some apps.", false));

            Add(l, Optional("lean-ip-helper", Risk.Moderate, "iphlpsvc",
                "Disable IP Helper",
                "Stops the IPv6 transition service (Teredo, 6to4, IP-HTTPS).",
                "Xbox party chat and some peer-to-peer games use Teredo and can show a strict NAT. Corporate DirectAccess VPNs stop working.", false));

            Add(l, Optional("lean-adobe-updater", Risk.Moderate, "AdobeARMservice",
                "Disable the Adobe updater service",
                "Stops the Acrobat / Reader update service that runs all the time.",
                "Acrobat and Reader no longer update in the background. Check for updates from the Help menu now and then.", false));

            Add(l, GoogleUpdate());

            l.Add(Catalog.Mk("lean-cross-device", Catalog.CatPrivacy, Risk.Safe,
                "Turn off cross-device resume",
                "Stops Windows from offering to continue on this PC what you were doing on your phone.",
                "On Windows 11 this keeps the CrossDeviceResume process from running in the background.",
                "The \"resume from your phone\" pop-ups stop.",
                false, true,
                RegOp.D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\CrossDeviceResume\Configuration", "IsResumeAllowed", 0)));

            l.Add(Catalog.Mk("lean-office-telemetry", Catalog.CatPrivacy, Risk.Safe,
                "Turn off Office telemetry",
                "Tells Word, Excel, Outlook and the other Office apps to stop sending usage data.",
                "Office's telemetry agent uploads on a timer while Office apps are open.",
                "Nothing you use.",
                false, true,
                RegOp.D("HKCU", @"Software\Policies\Microsoft\Office\16.0\Common\ClientTelemetry", "DisableTelemetry", 1),
                RegOp.D("HKCU", @"Software\Policies\Microsoft\Office\16.0\Common\ClientTelemetry", "SendTelemetry", 3)));

            l.Add(Catalog.Mk("lean-office-feedback", Catalog.CatPrivacy, Risk.Safe,
                "Turn off Office feedback and surveys",
                "No \"how are we doing\" surveys or feedback buttons in Office apps.",
                "Removes the survey checks Office runs in the background.",
                "The smiley feedback button in Office disappears.",
                false, true,
                RegOp.D("HKCU", @"Software\Policies\Microsoft\Office\16.0\Common\Feedback", "Enabled", 0),
                RegOp.D("HKCU", @"Software\Policies\Microsoft\Office\16.0\Common\Feedback", "SurveyEnabled", 0)));
        }

        private static void Add(List<Tweak> l, Tweak t)
        {
            if (t != null) l.Add(t);
        }

        private static bool Installed(string svc)
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(PServices + "\\" + svc, false))
                    return k != null;
            }
            catch { return false; }
        }

        private static Tweak Optional(string id, Risk risk, string svc, string name, string what, string breaks, bool recommended)
        {
            if (!Installed(svc)) return null;
            return Catalog.Service(id, Catalog.CatServices, risk, svc, name, what, breaks, recommended);
        }

        /// <summary>
        /// Google Update to manual instead of disabled: Chrome's own scheduled
        /// task still starts it to check for updates, it just doesn't stay
        /// running as two services between checks.
        /// </summary>
        private static Tweak GoogleUpdate()
        {
            bool a = Installed("gupdate"), b = Installed("gupdatem");
            if (!a && !b) return null;

            List<RegOp> ops = new List<RegOp>();
            if (a) ops.Add(RegOp.D("HKLM", PServices + @"\gupdate", "Start", 3));
            if (b) ops.Add(RegOp.D("HKLM", PServices + @"\gupdatem", "Start", 3));

            Tweak t = Catalog.Mk("lean-google-update", Catalog.CatServices, Risk.Safe,
                "Google Update on demand only",
                "Sets the Google Update services to start only when Chrome's update check needs them.",
                "Removes two always-running update services. Chrome still updates through its scheduled task.",
                "Nothing. Chrome keeps updating.",
                false, true, ops.ToArray());
            return t;
        }
    }
}

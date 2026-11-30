// NPC Voices - first-run download of Piper and its British multi-speaker voice (about 100 MB, once),
// done by a hidden PowerShell process so the game keeps running.
using System;
using System.Text;

namespace NpcVoices
{
    public class VoiceInstaller
    {
        public const string PiperZipUrl = "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip";
        public const string VoiceUrl = "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_GB/vctk/medium/en_GB-vctk-medium.onnx";

        System.Diagnostics.Process process;

        public bool Running
        {
            get
            {
                try { return process != null && !process.HasExited; }
                catch (Exception) { return false; }
            }
        }

        public bool Start()
        {
            if (Running)
                return true;
            string root = PiperEngine.Root.Replace("'", "''");
            string script =
                "$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue';" +
                "[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12;" +
                "$root='" + root + "'; $voices=Join-Path $root 'voices';" +
                "New-Item -ItemType Directory -Force $root,$voices | Out-Null;" +
                "if (!(Test-Path (Join-Path $root 'piper\\piper.exe'))) {" +
                "  $zip=Join-Path $root 'piper.zip'; Invoke-WebRequest '" + PiperZipUrl + "' -OutFile $zip;" +
                "  Expand-Archive $zip -DestinationPath $root -Force; Remove-Item $zip }" +
                "$m=Join-Path $voices '" + PiperEngine.PreferredModel + "';" +
                // Reason: download to .part first, so an interrupted download is never mistaken for a voice
                "if (!(Test-Path $m)) { Invoke-WebRequest '" + VoiceUrl + "' -OutFile ($m+'.part'); Move-Item ($m+'.part') $m -Force }" +
                "if (!(Test-Path ($m+'.json'))) { Invoke-WebRequest '" + VoiceUrl + ".json' -OutFile ($m+'.json') }";
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var info = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            try
            {
                process = System.Diagnostics.Process.Start(info);
                return process != null;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("NPC Voices: could not start the download: " + ex.Message);
                return false;
            }
        }
    }
}

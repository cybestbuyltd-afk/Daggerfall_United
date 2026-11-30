// NPC Voices - first-run download of Kokoro or Chatterbox, done by a hidden PowerShell process so the game keeps
// running. uv (a free Python manager) installs a private Python into NpcVoices, so no Python is needed on the PC.
// Progress and errors go to NpcVoices\<engine>\install.log.
using System;
using System.Text;

namespace NpcVoices
{
    public class NeuralInstaller
    {
        public const string UvZipUrl = "https://github.com/astral-sh/uv/releases/latest/download/uv-x86_64-pc-windows-msvc.zip";
        public const string KokoroModelUrl = "https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/kokoro-v1.0.onnx";
        public const string KokoroVoicesUrl = "https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/voices-v1.0.bin";
        // Reason: chatterbox-tts pins torch 2.6, which has no kernels for RTX 50xx cards; 2.8 (CUDA 12.8) runs on all
        public const string TorchVersion = "2.8.0+cu128";
        public const string TorchIndex = "https://download.pytorch.org/whl/cu128";

        // Piper VCTK speakers whose voices become Chatterbox's reference clips (sorted by pitch in VoiceCatalog)
        static readonly int[] RefMale = { 4, 13, 25, 38, 57, 70, 81, 96 };
        static readonly int[] RefFemale = { 0, 11, 22, 33, 44, 56, 73, 90 };
        const string RefText = "The roads from Daggerfall to Wayrest are long and full of danger, but the markets are busy " +
                               "and the taverns are warm. I have lived in this town all my life, and I know every street and every face.";

        System.Diagnostics.Process process;

        public string Kind { get; private set; }

        public bool Running
        {
            get
            {
                try { return process != null && !process.HasExited; }
                catch (Exception) { return false; }
            }
        }

        public bool Start(string kind)
        {
            if (Running)
                return Kind == kind;
            Kind = kind;
            // Reason: the Chatterbox install runs the server once to download its model
            VoiceServerScript.Write(NeuralEngine.FolderOf(kind));
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(BuildScript(kind, PiperEngine.Root)));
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
                UnityEngine.Debug.LogWarning("NPC Voices: could not start the " + kind + " download: " + ex.Message);
                return false;
            }
        }

        /// <summary>The PowerShell install script for one engine (kokoro or chatterbox) under root.</summary>
        public static string BuildScript(string kind, string root)
        {
            var s = new StringBuilder();
            s.Append("$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue';");
            s.Append("[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12;");
            s.Append("$root='" + root.Replace("'", "''") + "'; $dir=Join-Path $root '" + kind + "';");
            s.Append("New-Item -ItemType Directory -Force $dir | Out-Null; $log=Join-Path $dir 'install.log';");
            // Reason: Python under LocalLow runs at Low integrity and may not write to %TEMP%
            s.Append("$env:TEMP=Join-Path $root 'tmp'; $env:TMP=$env:TEMP; New-Item -ItemType Directory -Force $env:TEMP | Out-Null;");
            s.Append("function Log($text) { $text | Out-File $log -Append -Encoding utf8 }");
            s.Append("'install started ' + (Get-Date) | Out-File $log -Encoding utf8;");
            // Reason: native programs write progress to stderr, which 'Stop' would turn into a failure, so each one runs
            // with 'Continue' and is judged by its exit code
            s.Append("function Run($exe) { $ErrorActionPreference='Continue'; & $exe @args 2>&1 | ForEach-Object { Log \"$_\" };");
            s.Append(" if ($LASTEXITCODE -ne 0) { throw ($exe + ' failed with ' + $LASTEXITCODE) } }");
            s.Append("function Fetch($url, $file) { if (!(Test-Path $file)) { Log ('download ' + $url);");
            s.Append(" Invoke-WebRequest $url -OutFile ($file + '.part') -UseBasicParsing; Move-Item ($file + '.part') $file -Force } }");
            s.Append("try {");
            s.Append(" $uvDir=Join-Path $root 'uv'; $uv=Join-Path $uvDir 'uv.exe';");
            s.Append(" if (!(Test-Path $uv)) { $z=Join-Path $root 'uv.zip'; Fetch '" + UvZipUrl + "' $z;");
            s.Append("  Expand-Archive $z $uvDir -Force; Remove-Item $z;");
            s.Append("  $found=Get-ChildItem $uvDir -Recurse -Filter uv.exe | Select-Object -First 1; if ($found -and $found.FullName -ne $uv) { Move-Item $found.FullName $uv -Force } }");
            s.Append(" $env:UV_PYTHON_INSTALL_DIR=Join-Path $root 'python'; $env:UV_CACHE_DIR=Join-Path $root 'uvcache';");
            s.Append(" $env:UV_PYTHON_PREFERENCE='only-managed';");
            s.Append(" $venv=Join-Path $dir 'venv'; $py=Join-Path $venv 'Scripts\\python.exe';");
            s.Append(" if (!(Test-Path $py)) { Run $uv venv $venv --python 3.12 }");
            if (kind == NeuralEngine.KokoroKind)
            {
                s.Append(" Run $uv pip install --python $py kokoro-onnx;");
                s.Append(" Fetch '" + KokoroModelUrl + "' (Join-Path $dir 'kokoro-v1.0.onnx');");
                s.Append(" Fetch '" + KokoroVoicesUrl + "' (Join-Path $dir 'voices-v1.0.bin');");
            }
            else
            {
                s.Append(" $ov=Join-Path $dir 'overrides.txt'; Set-Content $ov @('torch==" + TorchVersion + "','torchaudio==" + TorchVersion + "');");
                // Reason: resemble-perth (Chatterbox's watermark) imports pkg_resources, which setuptools 81+ no longer has
                s.Append(" Run $uv pip install --python $py chatterbox-tts 'setuptools<81' --override $ov --extra-index-url " + TorchIndex +
                         " --index-strategy unsafe-best-match;");
                AppendReferenceClips(s);
                s.Append(" $env:HF_HOME=Join-Path $dir 'hf';");
                s.Append(" $script=Join-Path $dir '" + VoiceServerScript.FileName + "';");
                s.Append(" if (Test-Path $script) { Run $py $script --engine chatterbox --dir $dir --prefetch }");
            }
            s.Append(" Set-Content (Join-Path $dir 'ready.txt') ('installed ' + (Get-Date)); Log 'done';");
            s.Append("} catch { Log ('FAILED: ' + $_); exit 1 }");
            return s.ToString();
        }

        // Chatterbox copies the voice of a short sample; these samples come from Piper's real VCTK speakers
        static void AppendReferenceClips(StringBuilder s)
        {
            s.Append(" $refs=Join-Path $dir 'voices'; New-Item -ItemType Directory -Force $refs | Out-Null;");
            // Reason: Piper may be the copy that comes with the game, which is not under $root
            s.Append(" $pexe='" + PiperEngine.ExePath.Replace("'", "''") + "'; $pm='" +
                     System.IO.Path.Combine(PiperEngine.VoicesDir, PiperEngine.PreferredModel).Replace("'", "''") + "';");
            s.Append(" if ((Test-Path $pexe) -and (Test-Path $pm) -and !(Get-ChildItem $refs -Filter *.wav)) {");
            s.Append("  $lines=@(");
            bool first = true;
            foreach (int id in RefMale)
                AppendRefLine(s, ref first, "m", id);
            foreach (int id in RefFemale)
                AppendRefLine(s, ref first, "f", id);
            s.Append(");");
            s.Append("  Push-Location $refs; try { $ErrorActionPreference='Continue'; $lines | & $pexe --model $pm --json-input -q 2>&1 | ForEach-Object { Log \"$_\" } }");
            s.Append(" finally { Pop-Location } }");
        }

        static void AppendRefLine(StringBuilder s, ref bool first, string sex, int id)
        {
            if (!first)
                s.Append(",");
            first = false;
            s.Append("'{\"text\":\"" + RefText + "\",\"speaker_id\":" + id + ",\"output_file\":\"" + sex + id + ".wav\"}'");
        }
    }
}

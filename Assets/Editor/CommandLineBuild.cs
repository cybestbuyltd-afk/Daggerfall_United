// Reason: batch -buildWindows64Player hits StagingArea rename IOException on this PC;
// BuildPipeline + salvage of Temp/StagingArea finishes a playable player.
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CommandLineBuild
{
    const string OutDir = @"C:\dfu-out";
    const string ExeName = "DaggerfallUnity.exe";
    // Reason: Unity strips spaces from productName for the _Data folder
    const string DataFolder = "DaggerfallUnity_Data";

    public static void BuildWindows64()
    {
        var exe = Path.Combine(OutDir, ExeName);
        if (Directory.Exists(OutDir))
            Directory.Delete(OutDir, true);
        Directory.CreateDirectory(OutDir);

        // Reason: DFU strings/locale live in Addressables; without this SelectedLocale stays null
        BuildAddressables();

        var staging = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "StagingArea"));
        if (Directory.Exists(staging))
            Directory.Delete(staging, true);

        var opts = new BuildPlayerOptions
        {
            scenes = new[]
            {
                "Assets/Scenes/DaggerfallUnityStartup.unity",
                "Assets/Scenes/DaggerfallUnityGame.unity",
            },
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };

        var report = BuildPipeline.BuildPlayer(opts);
        var ok = report.summary.result == BuildResult.Succeeded && File.Exists(exe);
        if (!ok)
        {
            Debug.LogWarning("BuildPipeline reported " + report.summary.result + "; trying StagingArea salvage");
            ok = TrySalvageStagingArea(staging, OutDir);
        }
        if (ok)
        {
            // Reason: AddressablesPlayerBuildProcessor often fails to copy aa; official layout is StreamingAssets/aa/*
            CopyAddressablesIntoPlayer(OutDir);
            CopyShippedToolsIntoPlayer(OutDir);
            Debug.Log("CommandLineBuild OK: " + exe);
            EditorApplication.Exit(0);
            return;
        }

        Debug.LogError("CommandLineBuild failed");
        EditorApplication.Exit(1);
    }

    static void CopyAddressablesIntoPlayer(string outDir)
    {
        var src = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "com.unity.addressables", "aa", "Windows"));
        var dst = Path.Combine(outDir, DataFolder, "StreamingAssets", "aa");
        if (!Directory.Exists(src))
        {
            Debug.LogWarning("No Addressables aa/Windows at " + src);
            return;
        }
        if (Directory.Exists(dst))
            Directory.Delete(dst, true);
        CopyDir(src, dst);
        Debug.Log("Copied Addressables into " + dst);
    }

    // Folder next to Assets whose content goes into the player's StreamingAssets as it is
    const string ShippedToolsFolder = "ShippedTools";

    /// <summary>
    /// Copies the programs the core mods run (Piper and its voice for NPC Voices, whisper and its model for NPC
    /// Minds voice input) into the player, so nothing is downloaded on first start.
    /// Reason: they are kept outside Assets because Unity would import their .dll files as plugins of the game.
    /// </summary>
    static void CopyShippedToolsIntoPlayer(string outDir)
    {
        var src = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ShippedToolsFolder));
        var dst = Path.Combine(outDir, DataFolder, "StreamingAssets");
        if (!Directory.Exists(src))
        {
            Debug.LogWarning("No " + ShippedToolsFolder + " folder at " + src + ": voices and voice input will download on first start");
            return;
        }
        foreach (var d in Directory.GetDirectories(src))
            CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        Debug.Log("Copied shipped tools into " + dst);
    }

    static void BuildAddressables()
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        if (settings == null)
        {
            Debug.LogError("No AddressableAssetSettings");
            return;
        }
        AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
        if (!string.IsNullOrEmpty(result.Error))
            Debug.LogError("Addressables build error: " + result.Error);
        else
            Debug.Log("Addressables build OK duration=" + result.Duration);
    }

    static bool TrySalvageStagingArea(string staging, string outDir)
    {
        try
        {
            if (!Directory.Exists(staging))
            {
                Debug.LogError("No StagingArea at " + staging);
                return false;
            }
            foreach (var name in Directory.GetFileSystemEntries(staging))
                Debug.Log("Staging has: " + name);

            var data = Path.Combine(staging, "Data");
            var named = Path.Combine(staging, DataFolder);
            if (!Directory.Exists(data) && !Directory.Exists(named))
                return false;
            var srcData = Directory.Exists(named) ? named : data;
            var dstData = Path.Combine(outDir, DataFolder);
            if (Directory.Exists(dstData))
                Directory.Delete(dstData, true);
            // Reason: Directory.Move often hits the same lock as Unity; copy then delete
            CopyDir(srcData, dstData);

            foreach (var f in Directory.GetFiles(staging))
            {
                var name = Path.GetFileName(f);
                File.Copy(f, Path.Combine(outDir, name), true);
            }
            foreach (var d in Directory.GetDirectories(staging))
            {
                var name = Path.GetFileName(d);
                if (name == "Data" || name == DataFolder) continue;
                CopyDir(d, Path.Combine(outDir, name));
            }

            var dstExe = Path.Combine(outDir, ExeName);
            if (!File.Exists(dstExe))
            {
                var anyExe = Directory.GetFiles(outDir, "*.exe");
                if (anyExe.Length > 0)
                    File.Copy(anyExe[0], dstExe, true);
            }
            var gm = Path.Combine(dstData, "globalgamemanagers");
            var ok = File.Exists(dstExe) && File.Exists(gm);
            Debug.Log("Salvage result exe=" + File.Exists(dstExe) + " gm=" + File.Exists(gm));
            return ok;
        }
        catch (System.Exception e)
        {
            Debug.LogError("Salvage failed: " + e);
            return false;
        }
    }

    static void CopyDir(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src))
            File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(src))
            CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
    }
}

/*
 ISC License

 Copyright (c) 2026, Recep Suluker

 Permission to use, copy, modify, and/or distribute this software for any
 purpose with or without fee is hereby granted, provided that the above
 copyright notice and this permission notice appear in all copies.

 THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
 WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
 MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
 ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
 WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
 ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
 OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

 */
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds this Vizard as a Windows program of its own in the user's home folder, next to any Vizard that was
/// downloaded. basilisk-mcp looks for it there. Writes what happened to Logs/MissionViewBuild.txt.
/// </summary>
public static class MissionViewBuild
{
    private const string Name = "VizardMissionView";
    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string Folder => Path.Combine(Home, Name);

    [MenuItem("Mission View/Build the Windows program")]
    public static void BuildWindows()
    {
        string folder = Folder;
        StringBuilder log = new StringBuilder();
        log.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} building {folder}");
        try
        {
            TurnOffReporting();
            AddressableAssetSettings.BuildPlayerContent(out var content);
            log.AppendLine("addressables: " + (string.IsNullOrEmpty(content.Error) ? "ok" : content.Error));

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = Path.Combine(folder, Name + ".exe"),
                targetGroup = BuildTargetGroup.Standalone,
                target = BuildTarget.StandaloneWindows64
            });
            foreach (BuildStep step in report.steps)
            {
                foreach (BuildStepMessage message in step.messages.Where(item => item.type != LogType.Log && item.type != LogType.Warning))
                {
                    log.AppendLine($"{message.type} in {step.name}: {message.content}");
                }
            }

            log.AppendLine($"result {report.summary.result}, {report.summary.totalErrors} errors, " +
                           $"{report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalTime}");
            if (report.summary.result == BuildResult.Succeeded)
            {
                AddNotices(folder);
                log.AppendLine("zip: " + Pack(folder));
            }
        }
        catch (Exception error)
        {
            log.AppendLine("failed: " + error);
        }

        Directory.CreateDirectory("Logs");
        File.WriteAllText(Path.Combine("Logs", "MissionViewBuild.txt"), log.ToString());
        Debug.Log(log.ToString());
    }

    /// <summary>
    /// The program should not contact Unity's analytics servers. Vizard's project has this switched on.
    /// </summary>
    private static void TurnOffReporting()
    {
        SetOff("ProjectSettings/UnityConnectSettings.asset", "m_Enabled", "UnityAnalyticsSettings.m_Enabled",
            "UnityAnalyticsSettings.m_InitializeOnStartup");
        SetOff("ProjectSettings/ProjectSettings.asset", "submitAnalytics");
        AssetDatabase.SaveAssets();
    }

    private static void SetOff(string asset, params string[] switches)
    {
        SerializedObject settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(asset)[0]);
        foreach (string name in switches)
        {
            SerializedProperty property = settings.FindProperty(name) ??
                                          throw new InvalidOperationException($"{asset} has no {name}");
            property.boolValue = false;
        }

        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Vizard's license and those of the fonts and maps go with every copy</summary>
    private static void AddNotices(string folder)
    {
        string assets = Application.dataPath;
        string notices = Path.Combine(folder, "Licenses");
        Directory.CreateDirectory(notices);
        File.Copy(Path.Combine(assets, "..", "..", "LICENSE"), Path.Combine(folder, "LICENSE.txt"), true);
        foreach (string file in new[]
                 {
                     "Resources/Fonts/MissionView/JetBrainsMono-OFL.txt", "Resources/Fonts/MissionView/SpaceGrotesk-OFL.txt",
                     "TextMesh Pro/Fonts/LiberationSans - OFL.txt"
                 })
        {
            File.Copy(Path.Combine(assets, file), Path.Combine(notices, Path.GetFileName(file)), true);
        }

        File.Copy(Path.Combine(assets, "Resources/Textures/CelestialBodies/Earth/MissionView/SOURCES.txt"),
            Path.Combine(notices, "Earth maps.txt"), true);
        File.WriteAllText(Path.Combine(folder, "README.txt"), string.Join(Environment.NewLine,
            "Vizard with Mission View", "",
            "An unofficial fork of Vizard by the AVS Lab, University of Colorado Boulder. Not affiliated with or",
            "endorsed by the lab.", "",
            "Start VizardMissionView.exe and select a Vizard recording (.bin) made with Basilisk.",
            "With basilisk-mcp: keep this folder as VizardMissionView in your home folder and press Open in Vizard.", "",
            "Guide, source code and problems: https://github.com/recepsuluker/vizard-mission-view"));
    }

    /// <summary>Packs the program for a release into Logs, without Unity's files that must not be shipped</summary>
    private static string Pack(string folder)
    {
        string zip = Path.GetFullPath(Path.Combine("Logs", Name + "-Windows64.zip"));
        File.Delete(zip);
        using ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create);
        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            string inside = Path.GetRelativePath(folder, file).Replace('\\', '/');
            if (!inside.Contains("DoNotShip") && !inside.Contains("BackUpThisFolder"))
            {
                archive.CreateEntryFromFile(file, Name + "/" + inside);
            }
        }

        return zip;
    }

    /// <summary>
    /// Starts the built program on the newest recording of the basilisk-mcp dashboard, as its button does
    /// </summary>
    [MenuItem("Mission View/Run it with the newest dashboard run")]
    public static void RunNewest()
    {
        string runs = Path.Combine(Home, ".basilisk-mcp", "dashboard", "runs");
        string recording = Directory.Exists(runs)
            ? Directory.GetFiles(runs, "vizard.bin", SearchOption.AllDirectories).OrderBy(File.GetLastWriteTimeUtc).LastOrDefault()
            : null;
        string program = Path.Combine(Folder, Name + ".exe");
        if (recording == null || !File.Exists(program))
        {
            Debug.LogWarning("Mission View: build the program and record a dashboard run first.");
            return;
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(program, $"-loadFile \"{recording}\"")
        {
            WorkingDirectory = Folder,
            UseShellExecute = false
        });
        Debug.Log("Mission View: opened " + recording);
    }
}

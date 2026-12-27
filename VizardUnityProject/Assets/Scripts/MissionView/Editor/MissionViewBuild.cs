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
            string license = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "LICENSE"));
            if (report.summary.result == BuildResult.Succeeded && File.Exists(license))
            {
                File.Copy(license, Path.Combine(folder, "LICENSE.txt"), true); // Vizard's notice goes with every copy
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

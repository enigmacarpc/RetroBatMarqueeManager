using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace RetroBatMarqueeManager.Application.Workflows
{
    // EN: The 3D depth effect: Ctrl+3 per game, and building every game's marquee so the overnight depth prep can cover them.
    public partial class MarqueeWorkflow
    {
        private static string PluginDir => AppDomain.CurrentDomain.BaseDirectory;
        private static string DepthDir => Path.Combine(PluginDir, "medias", "depth");
        private static string DepthToolDir => Path.Combine(PluginDir, "tools", "depth");
        private int _depthBusy;

        // EN: Ctrl+3 - turn the depth effect on (builds it now, even for games the automatic grading left still) or off for this game.
        private async void HandleToggleDepth()
        {
            _logger.LogInformation("[Depth] Ctrl+3 received.");
            if (!TryGetCurrentGame(out var system, out var romName, "Ctrl+3")) return;
            var marquee = _currentMarqueePath;
            if (string.IsNullOrEmpty(marquee) || !marquee.Contains("_composed", StringComparison.OrdinalIgnoreCase))
            {
                ShowOsd("3D: this marquee isn't one the plugin built, so it can't be made 3D");
                return;
            }
            var bat = Path.Combine(DepthToolDir, "Depth_Prep.bat");
            if (!File.Exists(bat)) { ShowOsd("3D: the depth tool isn't installed"); return; }
            if (Interlocked.Exchange(ref _depthBusy, 1) == 1) { ShowOsd("3D: still working on the last one..."); return; }

            string title = _currentGameTitle ?? _currentGameName ?? romName;
            string rom = _currentGameRom ?? "";
            try
            {
                ShowOsd("3D: working on it (about a minute)...");
                string result = await Task.Run(() => RunDepthTool(bat, marquee));
                _logger.LogInformation($"[Depth] {romName} ({system}): {result}");
                // EN: show the result on the marquee if the same game is still selected
                if (!_gameRunning && string.Equals(_currentGameSystem, system, StringComparison.OrdinalIgnoreCase) &&
                    TryGetCurrentGame(out _, out var nowRom, "Ctrl+3") && nowRom == romName)
                {
                    await HandleGameSelected(system, title, rom);
                    ShowOsd("3D: " + result);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"[Depth] Ctrl+3 failed: {ex.Message}");
                ShowOsd("3D: something went wrong (see the log)");
            }
            finally { Interlocked.Exchange(ref _depthBusy, 0); }
        }

        // EN: After Ctrl+D, Ctrl+F, Ctrl+I or Ctrl+Shift+R changed the marquee, a game that had the 3D effect gets it rebuilt
        //     from the new marquee in the background (about a minute); until then the plain marquee shows.
        private async void RefreshDepthIfMoving(string system, string romName)
        {
            var marquee = _currentMarqueePath;
            var bat = Path.Combine(DepthToolDir, "Depth_Prep.bat");
            if (string.IsNullOrEmpty(marquee) || !marquee.Contains("_composed", StringComparison.OrdinalIgnoreCase) || !File.Exists(bat)) return;
            if (Interlocked.Exchange(ref _depthBusy, 1) == 1) { _logger.LogInformation("[Depth] Busy; the 3D refresh is left for the next prep run."); return; }
            string title = _currentGameTitle ?? _currentGameName ?? romName;
            string rom = _currentGameRom ?? "";
            try
            {
                string result = await Task.Run(() => RunDepthTool(bat, marquee, "--refresh"));
                _logger.LogInformation($"[Depth] Refresh {romName} ({system}): {result}");
                if (result.StartsWith("3D updated") && !_gameRunning && string.Equals(_currentGameSystem, system, StringComparison.OrdinalIgnoreCase) &&
                    TryGetCurrentGame(out _, out var nowRom, "refresh") && nowRom == romName)
                {
                    await HandleGameSelected(system, title, rom);
                    ShowOsd("3D: updated");
                }
            }
            catch (Exception ex) { _logger.LogError($"[Depth] Refresh failed: {ex.Message}"); }
            finally { Interlocked.Exchange(ref _depthBusy, 0); }
        }

        private string RunDepthTool(string bat, string marquee, string mode = "--toggle")
        {
            var psi = new ProcessStartInfo("cmd.exe", $"/c \"\"{bat}\" {mode} \"{marquee}\"\"")
            {
                WorkingDirectory = DepthToolDir,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            psi.Environment["DEPTH_NOPAUSE"] = "1";
            psi.Environment["PYTHONIOENCODING"] = "utf-8";
            using var p = Process.Start(psi)!;
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) _logger.LogDebug($"[Depth] {e.Data}"); };
            p.BeginErrorReadLine();
            string? result = null, line;
            while ((line = p.StandardOutput.ReadLine()) != null)
            {
                if (line.StartsWith("RESULT:")) result = line.Substring(7).Trim();
                else if (!string.IsNullOrWhiteSpace(line)) _logger.LogDebug($"[Depth] {line}");
            }
            if (!p.WaitForExit(15 * 60 * 1000)) { try { p.Kill(true); } catch { } return "took too long and was stopped"; }
            return result ?? "the depth tool didn't finish (see the log)";
        }

        // ---------------- build every game's marquee ----------------
        private CancellationTokenSource? _buildAllCts;

        private static HashSet<string> SkippedSystems()
        {
            var f = Path.Combine(DepthDir, "depth_skip_systems.txt");
            if (!File.Exists(f))
            {
                Directory.CreateDirectory(DepthDir);
                File.WriteAllLines(f, new[] {
                    "# Systems left out of the all-games marquee build and the overnight depth prep, one per line.",
                    "# Ctrl+3 still works on any game in them.",
                    "fbneo", "mame", "hbmame" });
            }
            return new HashSet<string>(File.ReadAllLines(f).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")),
                StringComparer.OrdinalIgnoreCase);
        }

        // EN: IPC "build-all-marquees" (or "build-all-marquees|stop"): makes the marquee of every game in every system's
        // gamelist, Windows first, so the depth prep has them all. Progress goes to medias\depth\build_progress.txt.
        private void StartBuildAllMarquees(string arg)
        {
            if (string.Equals(arg?.Trim(), "stop", StringComparison.OrdinalIgnoreCase))
            {
                _buildAllCts?.Cancel();
                _logger.LogInformation("[BuildAll] Stop requested.");
                return;
            }
            if (_buildAllCts != null) { _logger.LogInformation("[BuildAll] Already running."); return; }
            _buildAllCts = new CancellationTokenSource();
            var token = _buildAllCts.Token;
            _ = Task.Run(async () =>
            {
                var progress = Path.Combine(DepthDir, "build_progress.txt");
                void Status(string s) { try { Directory.CreateDirectory(DepthDir); File.WriteAllText(progress, s + Environment.NewLine); } catch { } }
                int done = 0, made = 0, failed = 0;
                Status("running: reading the game lists");
                try
                {
                    var skip = SkippedSystems();
                    var systems = Directory.GetDirectories(_config.RomsPath)
                        .Select(Path.GetFileName).Where(n => !string.IsNullOrEmpty(n) && !skip.Contains(n!) &&
                            File.Exists(Path.Combine(_config.RomsPath, n!, "gamelist.xml")))
                        .OrderBy(n => n!.Equals("windows", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                        .ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

                    var games = new List<(string sys, string name, string rom)>();
                    foreach (var sys in systems)
                    {
                        try
                        {
                            var dir = Path.Combine(_config.RomsPath, sys!);
                            var doc = XDocument.Load(Path.Combine(dir, "gamelist.xml"));
                            foreach (var g in doc.Descendants("game"))
                            {
                                var path = (string?)g.Element("path");
                                if (string.IsNullOrWhiteSpace(path)) continue;
                                var name = (string?)g.Element("name");
                                var rom = Path.GetFullPath(Path.Combine(dir, path.Replace('/', Path.DirectorySeparatorChar)));
                                if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(rom);
                                games.Add((sys!, name!, rom));
                            }
                        }
                        catch (Exception ex) { _logger.LogWarning($"[BuildAll] {sys}: gamelist could not be read ({ex.Message})"); }
                    }
                    _logger.LogInformation($"[BuildAll] {games.Count} games in {systems.Count} systems.");
                    Status($"running 0/{games.Count}");

                    foreach (var (sys, name, rom) in games)
                    {
                        if (token.IsCancellationRequested) break;
                        while (_gameRunning && !token.IsCancellationRequested) await Task.Delay(5000); // EN: never compete with a running game
                        try
                        {
                            var m = await _marqueeFinder.FindMarqueeFileAsync("game-selected", sys, name, name, rom);
                            if (m != null) made++;
                        }
                        catch (Exception ex) { failed++; _logger.LogWarning($"[BuildAll] {sys}/{name}: {ex.Message}"); }
                        done++;
                        if (done % 10 == 0 || done == games.Count) Status($"running {done}/{games.Count} ({sys})");
                    }
                    Status(token.IsCancellationRequested ? $"stopped {done}/{games.Count}" : $"done {done}/{games.Count}");
                    _logger.LogInformation($"[BuildAll] Finished: {done} games looked at, {made} marquees, {failed} errors.");
                }
                catch (Exception ex)
                {
                    Status("failed: " + ex.Message);
                    _logger.LogError($"[BuildAll] Failed: {ex.Message}");
                }
                finally { _buildAllCts = null; }
            });
        }
    }
}

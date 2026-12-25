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
        // EN: 3D jobs (Ctrl+3 and the automatic rebuilds) wait in a queue and run one after another, so you can press
        //     Ctrl+3 on one game, move on, press it on the next, and so on.
        private sealed record DepthJob(string Mode, string Marquee, string System, string RomName, string Title, string Rom);
        private readonly List<DepthJob> _depthQueue = new();
        private readonly object _depthLock = new();
        private bool _depthWorking;

        // EN: Ctrl+3 - turn the depth effect on (builds it now, even for games the automatic grading left still) or off for this game.
        private void HandleToggleDepth()
        {
            _logger.LogInformation("[Depth] Ctrl+3 received.");
            if (!TryGetCurrentGame(out var system, out var romName, "Ctrl+3")) return;
            var marquee = _currentMarqueePath;
            if (string.IsNullOrEmpty(marquee) || !marquee.Contains("_composed", StringComparison.OrdinalIgnoreCase))
            {
                ShowOsd("3D: this marquee isn't one the plugin built, so it can't be made 3D");
                return;
            }
            if (!File.Exists(Path.Combine(DepthToolDir, "Depth_Prep.bat"))) { ShowOsd("3D: the depth tool isn't installed"); return; }
            int ahead = EnqueueDepth(new DepthJob("--toggle", marquee, system, romName, _currentGameTitle ?? _currentGameName ?? romName, _currentGameRom ?? ""));
            if (ahead < 0) ShowOsd("3D: this game is already in the queue");
            else ShowOsd(ahead == 0 ? "3D: working on it (about a minute)..." : $"3D: queued ({ahead} ahead, about a minute each)");
        }

        // EN: After Ctrl+D, Ctrl+F, Ctrl+I or Ctrl+Shift+R changed the marquee, a game that had the 3D effect gets it rebuilt
        //     from the new marquee in the background (about a minute); until then the plain marquee shows.
        private void RefreshDepthIfMoving(string system, string romName)
        {
            var marquee = _currentMarqueePath;
            if (string.IsNullOrEmpty(marquee) || !marquee.Contains("_composed", StringComparison.OrdinalIgnoreCase)) return;
            if (!File.Exists(Path.Combine(DepthToolDir, "Depth_Prep.bat"))) return;
            var job = new DepthJob("--refresh", marquee, system, romName, _currentGameTitle ?? _currentGameName ?? romName, _currentGameRom ?? "");
            if (!HasDepthPack(marquee)) return;   // EN: no 3D for this game: nothing to rebuild
            int ahead = EnqueueDepth(job);
            if (ahead > 0) ShowOsd($"3D: rebuild queued ({ahead} ahead, about a minute each)");
            else if (ahead == 0) ShowOsd("3D: rebuilding (about a minute)...");
        }

        // EN: the 3D file for a marquee: medias\depth\<system>\<game>.pack.png, the game named as the prep tool names it.
        private static bool HasDepthPack(string marquee)
        {
            try
            {
                string sys = Path.GetFileName(Path.GetDirectoryName(marquee) ?? "");
                string name = Path.GetFileName(marquee);
                foreach (var suf in new[] { "-marquee_composed.png", "-nologo_composed.png", "-wheel_composed.png", "_composed.png", "-marquee_composed.fx.mp4", "-nologo_composed.fx.mp4", "-wheel_composed.fx.mp4", "_composed.fx.mp4" })
                    if (name.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
                    {
                        string stem = name.Substring(0, name.Length - suf.Length);
                        // EN: same rule as the prep tool: each UTF-8 byte that isn't an ASCII letter, digit, space, - or _ becomes _
                        var sb = new StringBuilder();
                        foreach (byte b in Encoding.UTF8.GetBytes(stem))
                            sb.Append(b < 128 && (char.IsLetterOrDigit((char)b) || b == ' ' || b == '-' || b == '_') ? (char)b : '_');
                        stem = sb.ToString();
                        return File.Exists(Path.Combine(DepthDir, sys, stem + ".pack.png")) || File.Exists(Path.Combine(DepthDir, sys.ToLowerInvariant(), stem + ".pack.png"));
                    }
            }
            catch { }
            return true;   // EN: unsure: let the tool decide
        }

        // EN: Ctrl+D took the logo off: wait 2 minutes, and rebuild the 3D without the logo only if it is still off by then
        //     (putting it back within that time was just a peek: nothing is rebuilt).
        private static readonly TimeSpan LogoPeekGrace = TimeSpan.FromMinutes(2);
        private async void RefreshDepthAfterGrace(string system, string romName)
        {
            var marquee = _currentMarqueePath;
            string title = _currentGameTitle ?? _currentGameName ?? romName, rom = _currentGameRom ?? "";
            if (string.IsNullOrEmpty(marquee) || !marquee.Contains("_composed", StringComparison.OrdinalIgnoreCase) || !HasDepthPack(marquee)) return;
            try
            {
                await Task.Delay(LogoPeekGrace);
                if (!_scrapeOverrides.IsNoLogo(system, romName)) { _logger.LogInformation($"[Depth] Logo back on {romName} within the grace time: 3D left as it is."); return; }
                if (!File.Exists(marquee)) return;
                int ahead = EnqueueDepth(new DepthJob("--refresh", marquee, system, romName, title, rom));
                _logger.LogInformation($"[Depth] Logo still off on {romName} after {LogoPeekGrace.TotalMinutes:0} minutes: rebuilding its 3D without it ({ahead} ahead).");
            }
            catch (Exception ex) { _logger.LogError($"[Depth] Grace rebuild failed: {ex.Message}"); }
        }

        // EN: returns how many jobs are ahead of this one, or -1 if the same job is already waiting.
        private int EnqueueDepth(DepthJob job)
        {
            lock (_depthLock)
            {
                bool Same(DepthJob j) => string.Equals(j.System, job.System, StringComparison.OrdinalIgnoreCase) && j.RomName == job.RomName;
                if (job.Mode == "--toggle" && _depthQueue.Any(j => Same(j) && j.Mode == "--toggle")) return -1;
                // EN: a rebuild already waiting for this game is replaced by the newer one (Ctrl+D pressed twice = one rebuild
                //     of the marquee as it is now), and a Ctrl+3 waiting for the game already covers a rebuild.
                if (job.Mode == "--refresh" && _depthQueue.Any(j => Same(j) && j.Mode == "--toggle")) return -1;
                _depthQueue.RemoveAll(j => Same(j) && j.Mode == "--refresh");
                int ahead = _depthQueue.Count + (_depthWorking ? 1 : 0);
                _depthQueue.Add(job);
                if (!_depthWorking) { _depthWorking = true; _ = Task.Run(DepthWorkerAsync); }
                _logger.LogInformation($"[Depth] Queued {job.Mode} for {job.RomName} ({job.System}); {ahead} ahead.");
                return ahead;
            }
        }

        private async Task DepthWorkerAsync()
        {
            var bat = Path.Combine(DepthToolDir, "Depth_Prep.bat");
            while (true)
            {
                DepthJob job;
                lock (_depthLock)
                {
                    if (_depthQueue.Count == 0) { _depthWorking = false; return; }
                    job = _depthQueue[0]; _depthQueue.RemoveAt(0);
                }
                try
                {
                    while (_gameRunning) await Task.Delay(5000);   // EN: never compete with a running game
                    string result = RunDepthTool(bat, job.Marquee, job.Mode);
                    _logger.LogInformation($"[Depth] {job.Mode} {job.RomName} ({job.System}): {result}");
                    bool show = job.Mode == "--toggle" || result.StartsWith("3D updated");
                    if (!show) continue;
                    if (!_gameRunning && string.Equals(_currentGameSystem, job.System, StringComparison.OrdinalIgnoreCase) &&
                        TryGetCurrentGame(out _, out var nowRom, "3D queue") && nowRom == job.RomName)
                    {
                        await HandleGameSelected(job.System, job.Title, job.Rom);   // EN: still on that game: show it now
                        ShowOsd("3D: " + result);
                    }
                    else if (!_gameRunning) ShowOsd($"3D ready: {job.Title}");
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[Depth] {job.RomName} failed: {ex.Message}");
                }
            }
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

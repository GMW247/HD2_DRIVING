using System.Diagnostics;
using System.Text;

namespace WheelBridge;

/// <summary>
/// Timed, hands-on capture of every axis and button, written to a text file for diagnosis.
/// The user follows on-screen countdown prompts; no typing needed during capture.
/// </summary>
public static class Capture
{
    private static readonly (string label, string instruction, int seconds)[] Phases =
    {
        ("idle", "Do NOT touch anything (wheel centered, paddles and pedals released)", 4),
        ("right_paddle", "Squeeze and release the RIGHT paddle a few times (full squeeze)", 6),
        ("rest1", "Let go of everything", 3),
        ("left_paddle", "Squeeze and release the LEFT paddle a few times (full squeeze)", 6),
        ("rest2", "Let go of everything", 3),
        ("both_paddles", "Squeeze BOTH paddles fully and hold", 5),
    };

    public static int Run(List<Pad> pads, string outPath)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Capture {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        for (int d = 0; d < pads.Count; d++) sb.AppendLine($"Device [{d}] {pads[d].Name}");

        Console.WriteLine("Paddle capture. Follow the prompts. Starts in 3 seconds.");
        Thread.Sleep(3000);

        foreach (var (label, instruction, seconds) in Phases)
        {
            var min = pads.Select(_ => Enumerable.Repeat(int.MaxValue, 8).ToArray()).ToArray();
            var max = pads.Select(_ => Enumerable.Repeat(int.MinValue, 8).ToArray()).ToArray();
            var buttons = pads.Select(_ => new HashSet<int>()).ToArray();
            var povs = pads.Select(_ => new HashSet<int>()).ToArray();

            var sw = Stopwatch.StartNew();
            int lastShown = -1;
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                int left = seconds - (int)sw.Elapsed.TotalSeconds;
                if (left != lastShown)
                {
                    lastShown = left;
                    Console.WriteLine($"  [{label}] {instruction}  ({left}s)");
                }
                for (int d = 0; d < pads.Count; d++)
                {
                    pads[d].Update();
                    for (int a = 0; a < 8; a++)
                    {
                        min[d][a] = Math.Min(min[d][a], pads[d].Axes[a]);
                        max[d][a] = Math.Max(max[d][a], pads[d].Axes[a]);
                    }
                    for (int b = 0; b < pads[d].Buttons.Length; b++)
                        if (pads[d].Buttons[b]) buttons[d].Add(b);
                    povs[d].Add(pads[d].Pov);
                }
                Thread.Sleep(5);
            }

            sb.AppendLine();
            sb.AppendLine($"== {label}: {instruction}");
            for (int d = 0; d < pads.Count; d++)
            {
                var axes = string.Join("  ", Enumerable.Range(0, 8).Select(a => $"{AxisNames.All[a]}={min[d][a]}..{max[d][a]}"));
                sb.AppendLine($"  [{d}] {pads[d].Name}: {axes}");
                sb.AppendLine($"      buttons: {(buttons[d].Count == 0 ? "none" : string.Join(",", buttons[d].Order()))}   pov: {string.Join(",", povs[d].Order())}");
            }
        }

        File.WriteAllText(outPath, sb.ToString());
        Console.WriteLine($"\nDone. Saved {Path.GetFullPath(outPath)}");
        return 0;
    }
}

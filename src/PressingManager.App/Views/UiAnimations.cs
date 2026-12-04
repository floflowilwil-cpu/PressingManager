using System;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
using System.Windows.Threading;

namespace PressingManager.App.Views;

/// <summary>Petites animations réutilisables (compteurs qui montent, etc.).</summary>
public static class UiAnimations
{
    private static readonly ConditionalWeakTable<TextBlock, DispatcherTimer> Running = new();

    /// <summary>
    /// Affiche une valeur en la faisant "monter" de 0 jusqu'à la cible (ralentit vers la fin).
    /// La valeur finale affichée est toujours exacte. Relancer l'animation sur le même TextBlock
    /// annule la précédente.
    /// </summary>
    public static void CountUp(TextBlock target, decimal value, Func<decimal, string> format, int durationMs = 700)
    {
        if (Running.TryGetValue(target, out var previous))
        {
            previous.Stop();
            Running.Remove(target);
        }

        if (value == 0 || durationMs <= 0)
        {
            target.Text = format(value);
            return;
        }

        var startedAt = DateTime.UtcNow;
        var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };

        timer.Tick += (_, _) =>
        {
            var progress = Math.Min(1.0, (DateTime.UtcNow - startedAt).TotalMilliseconds / durationMs);

            if (progress >= 1.0)
            {
                timer.Stop();
                Running.Remove(target);
                target.Text = format(value);
                return;
            }

            var eased = 1 - Math.Pow(1 - progress, 3); // ralentit à l'approche de la valeur finale
            target.Text = format(decimal.Round(value * (decimal)eased, 0));
        };

        Running.Add(target, timer);
        timer.Start();
    }
}

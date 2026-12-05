using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace PressingManager.App.Services;

public enum AppTheme
{
    Light,
    Dark
}

/// <summary>
/// Theme clair / sombre. Les couleurs sont dans Resources/Themes/Light.xaml et Dark.xaml ;
/// le changement remplace le dictionnaire actif, tous les ecrans se mettent a jour tout seuls
/// (ils utilisent {DynamicResource ThemeXxx}). Le choix est memorise dans %LocalAppData%\PressingManager\theme.txt.
/// </summary>
public sealed class ThemeService
{
    public static ThemeService Instance { get; } = new();

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PressingManager",
        "theme.txt");

    private ThemeService()
    {
    }

    public AppTheme Current { get; private set; } = AppTheme.Light;

    public bool IsDark => Current == AppTheme.Dark;

    public event EventHandler? ThemeChanged;

    /// <summary>A appeler au demarrage, avant d'afficher la premiere fenetre.</summary>
    public void LoadSaved()
    {
        try
        {
            if (File.Exists(SettingsPath)
                && File.ReadAllText(SettingsPath).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase))
            {
                Current = AppTheme.Dark;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Preference illisible : theme clair.
        }

        Apply(Current);
    }

    public void SetTheme(AppTheme theme)
    {
        if (theme == Current)
        {
            return;
        }

        Current = theme;
        Apply(theme);
        Save();
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private static void Apply(AppTheme theme)
    {
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        var file = theme == AppTheme.Dark ? "Dark.xaml" : "Light.xaml";
        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Resources/Themes/{file}", UriKind.Absolute)
        };

        var merged = app.Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d =>
            d.Source is not null
            && d.Source.OriginalString.Contains("Themes/", StringComparison.OrdinalIgnoreCase));

        if (existing is null)
        {
            merged.Insert(0, dictionary);
        }
        else
        {
            merged[merged.IndexOf(existing)] = dictionary;
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, Current == AppTheme.Dark ? "dark" : "light");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Non memorise : le theme reste applique pour la session.
        }
    }
}

using System.Media;
using System.Windows;
using System.Windows.Controls;
using PressingManager.Core.Common;

namespace PressingManager.App.Behaviors;

public enum FieldInputMode
{
    None,

    /// <summary>Nom de personne : lettres, espace, tiret, apostrophe, point (pas de chiffre).</summary>
    PersonName,

    /// <summary>Téléphone : chiffres, espaces, + au début, tirets, points, parenthèses (pas de lettre).</summary>
    Phone,

    /// <summary>Entier positif : chiffres uniquement.</summary>
    Integer,

    /// <summary>Nombre décimal positif : chiffres et un seul séparateur (virgule ou point).</summary>
    Decimal
}

/// <summary>
/// Bloque à la frappe (et au collage) les caractères non permis dans un champ :
/// <c>inp:InputFilter.Mode="Phone"</c> sur un TextBox. Un petit bip signale le caractère refusé.
/// Les règles complètes sont de toute façon revérifiées par les services (<see cref="InputRules"/>).
/// </summary>
public static class InputFilter
{
    public static readonly DependencyProperty ModeProperty = DependencyProperty.RegisterAttached(
        "Mode", typeof(FieldInputMode), typeof(InputFilter), new PropertyMetadata(FieldInputMode.None, OnModeChanged));

    public static FieldInputMode GetMode(DependencyObject element) => (FieldInputMode)element.GetValue(ModeProperty);

    public static void SetMode(DependencyObject element, FieldInputMode value) => element.SetValue(ModeProperty, value);

    private static void OnModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox box)
        {
            return;
        }

        box.PreviewTextInput -= OnPreviewTextInput;
        DataObject.RemovePastingHandler(box, OnPaste);

        if ((FieldInputMode)e.NewValue != FieldInputMode.None)
        {
            box.PreviewTextInput += OnPreviewTextInput;
            DataObject.AddPastingHandler(box, OnPaste);
        }
    }

    private static void OnPreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
    {
        var box = (TextBox)sender;
        if (!IsAllowed(GetMode(box), Simulate(box, e.Text), e.Text))
        {
            e.Handled = true;
            SystemSounds.Beep.Play();
        }
    }

    private static void OnPaste(object sender, DataObjectPastingEventArgs e)
    {
        var box = (TextBox)sender;
        var pasted = e.DataObject.GetDataPresent(DataFormats.UnicodeText)
            ? e.DataObject.GetData(DataFormats.UnicodeText) as string
            : null;

        if (pasted is null || !IsAllowed(GetMode(box), Simulate(box, pasted), pasted))
        {
            e.CancelCommand();
            SystemSounds.Beep.Play();
        }
    }

    /// <summary>Texte du champ une fois <paramref name="inserted"/> saisi à la place de la sélection.</summary>
    private static string Simulate(TextBox box, string inserted)
    {
        var current = box.Text ?? string.Empty;
        return current.Remove(box.SelectionStart, box.SelectionLength).Insert(box.SelectionStart, inserted);
    }

    /// <summary>Vrai si le nouveau texte du champ reste valide pour le mode. Public pour les tests.</summary>
    public static bool IsAllowed(FieldInputMode mode, string resultingText, string inserted)
    {
        switch (mode)
        {
            case FieldInputMode.PersonName:
                return inserted.All(InputRules.IsPersonNameChar);

            case FieldInputMode.Phone:
                return inserted.All(InputRules.IsPhoneChar)
                    && (resultingText.IndexOf('+') is -1 or 0)
                    && resultingText.Count(c => c == '+') <= 1;

            case FieldInputMode.Integer:
                return inserted.All(char.IsAsciiDigit);

            case FieldInputMode.Decimal:
                return inserted.All(c => char.IsAsciiDigit(c) || c is ',' or '.' or ' ' or ' ')
                    && resultingText.Count(c => c is ',' or '.') <= 1;

            default:
                return true;
        }
    }
}

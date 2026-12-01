// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.Windows;
using Pwm.Core.Passwords;

namespace Pwm.App.Views;

public partial class GeneratorWindow : Window
{
    public string? Result { get; private set; }

    public GeneratorWindow(bool pickMode = false)
    {
        InitializeComponent();
        if (pickMode) { UseBtn.Visibility = Visibility.Visible; UseBtn.IsDefault = true; }
        Regenerate();
        Loaded += (_, _) => { if (string.IsNullOrEmpty(Output.Text)) Regenerate(); };
        Closed += (_, _) => Output.Clear();
    }

    private void OnOptionsChanged(object sender, RoutedEventArgs e) { if (IsLoaded) Regenerate(); }
    private void OnRegenerate(object sender, RoutedEventArgs e) => Regenerate();

    public void Regenerate()
    {
        try
        {
            Output.Text = ModeTabs.SelectedIndex == 1
                ? PasswordGenerator.GeneratePassphrase((int)WordsSlider.Value, SeparatorBox.Text)
                : PasswordGenerator.Generate(new GeneratorOptions
                {
                    Length = (int)LengthSlider.Value,
                    Lowercase = Lower.IsChecked == true,
                    Uppercase = Upper.IsChecked == true,
                    Digits = Digits.IsChecked == true,
                    Symbols = Symbols.IsChecked == true,
                    ExcludeAmbiguous = NoAmbiguous.IsChecked == true,
                });
        }
        catch (ArgumentException ex) { Output.Text = ""; Meter.Update(""); Msg.Show(this, ex.Message, "Generator"); return; }
        Meter.Update(Output.Text);
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (Output.Text.Length > 0) App.Clipboard.CopySecret(Output.Text);
    }

    private void OnUse(object sender, RoutedEventArgs e)
    {
        Result = Output.Text;
        DialogResult = true;
    }
}

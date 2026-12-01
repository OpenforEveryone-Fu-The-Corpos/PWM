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
using System.Windows.Controls;
using System.Windows.Media;
using Pwm.App.Services;

namespace Pwm.App.Views;

/// <summary>Displays the full embedded PolyForm Noncommercial License 1.0.0 and Studio DLLusion Required Notice offline.</summary>
public sealed class LicenseWindow : Window
{
    public const string EmbeddedNoticeAndLicense = """
Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)

Studio: DLLusion
Official Website: https://www.dllusion.com
Founder & Lead Developer: .keng
Official YouTube Channel: https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg
Official Repository: https://github.com/OpenforEveryone-Fu-The-Corpos/PWM

A free work by Studio DLLusion (.keng) for all people, never for sale or corporate profit.

────────────────────────────────────────────────────────────────────────────

PolyForm Noncommercial License 1.0.0
https://polyformproject.org/licenses/noncommercial/1.0.0

Acceptance
In order to get any license under these terms, you must agree to them as both strict obligations and conditions to all your licenses.

Copyright License
The licensor grants you a copyright license for the software to do everything you might do with the software that would otherwise infringe the licensor's copyright in it for any permitted purpose. However, you may only distribute the software according to Distribution License and make changes or new works based on the software according to Changes and New Works License.

Distribution License
The licensor grants you an additional copyright license to distribute copies of the software. Your license to distribute covers distributing the software with changes and new works permitted by Changes and New Works License.

Notices
You must ensure that anyone who gets a copy of any part of the software from you also gets a copy of these terms or the URL for them above, as well as copies of any plain-text lines beginning with Required Notice: that the licensor provided with the software.

Changes and New Works License
The licensor grants you an additional copyright license to make changes and new works based on the software for any permitted purpose.

Patent License
The licensor grants you a patent license for the software that covers patent claims the licensor can license, or becomes able to license, that you would infringe by using the software.

Noncommercial Purposes
Any noncommercial purpose is a permitted purpose.

Personal Uses
Personal use for research, experiment, and testing for the benefit of public knowledge, personal study, private entertainment, hobby projects, amateur pursuits, or religious observance, without any anticipated commercial application, is use for a permitted purpose.

Noncommercial Organizations
Use by any charitable organization, educational institution, public research organization, public safety or health organization, environmental protection organization, or government institution is use for a permitted purpose regardless of the source of funding or obligations resulting from the funding.

Fair Use
You may have "fair use" rights for the software under the law. These terms do not limit them.

No Other Rights
These terms do not allow you to sublicense or transfer any of your licenses to anyone else, or prevent the licensor from granting licenses to anyone else. These terms do not imply any other licenses.

Patent Defense
If you make any written claim that the software infringes or contributes to infringement of any patent, your patent license for the software granted under these terms ends immediately. If your company makes such a claim, your patent license ends immediately for work on behalf of your company.

Violations
The first time you are notified in writing that you have violated any of these terms, or done anything with the software not covered by your licenses, your licenses can nonetheless continue if you come into full compliance with these terms, and take practical steps to correct past violations, within 32 days of receiving notice. Otherwise, all your licenses end immediately.

No Liability
As far as the law allows, the software comes as is, without any warranty or condition, and the licensor will not be liable to you for any damages arising out of these terms or the use or nature of the software, under any kind of legal claim.
""";

    public LicenseWindow()
    {
        var res = Application.Current.Resources;
        Title = LocalizationService.T("License.Title");
        Width = 680;
        Height = 560;
        ShowInTaskbar = false;
        WindowStartupLocation = Owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
        Style = (Style)res["BaseWindow"];

        var root = new DockPanel();
        var stripe = new Border { Background = (Brush)res["Accent"] };
        stripe.SetResourceReference(HeightProperty, "StripeHeight");
        DockPanel.SetDock(stripe, Dock.Top);
        root.Children.Add(stripe);

        var footer = new Border
        {
            Background = (Brush)res["Bg0"],
            BorderBrush = (Brush)res["Line"],
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 10, 20, 10),
        };
        var closeBtn = new Button
        {
            Content = LocalizationService.T("Common.Close"),
            IsCancel = true,
            IsDefault = true,
            MinWidth = 100,
            HorizontalAlignment = HorizontalAlignment.Right,
            Style = (Style)res["PrimaryButton"],
        };
        closeBtn.Click += (_, _) => Close();
        footer.Child = closeBtn;
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var content = new DockPanel { Margin = new Thickness(24, 18, 24, 16) };
        var heading = new TextBlock
        {
            Text = LocalizationService.T("License.Heading"),
            Style = (Style)res["H1"],
            FontSize = 18,
            Margin = new Thickness(0, 0, 0, 12),
        };
        DockPanel.SetDock(heading, Dock.Top);
        content.Children.Add(heading);

        var credits = new CreditsCard { Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(credits, Dock.Bottom);
        content.Children.Add(credits);

        var box = new TextBox
        {
            Text = EmbeddedNoticeAndLicense,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 12,
            Padding = new Thickness(12),
        };
        content.Children.Add(box);

        root.Children.Add(content);
        Content = root;
    }
}

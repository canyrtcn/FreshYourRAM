using System.Windows;
using System.Windows.Input;
using FreshYourRAM.Native;
using FreshYourRAM.Services;

namespace FreshYourRAM;

public partial class LicenseDialog : Window
{
    public LicenseDialog()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowBackdropHelper.ApplyWindows11Chrome(this);

        DialogTitleText.Text = LocalizationService.LicenseDialogTitle;
        Title = LocalizationService.LicenseDialogTitle;
        LicenseBodyText.Text = LocalizationService.MitLicenseFullText;
        CloseFooterButton.Content = LocalizationService.CloseDialogButton;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}

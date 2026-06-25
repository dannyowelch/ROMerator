using System.Windows;

namespace ROMerator.Desktop.Views;

public partial class ScanLocationPromptWindow : Window
{
    public ScanLocationPromptWindow(string folderPath, Window owner)
    {
        InitializeComponent();
        Owner = owner;
        PathTextBox.Text = folderPath;
        DescriptionTextBox.Focus();
    }

    public string Description => DescriptionTextBox.Text.Trim();

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}

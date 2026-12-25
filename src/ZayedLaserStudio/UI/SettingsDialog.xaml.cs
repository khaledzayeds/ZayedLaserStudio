using System;
using System.Globalization;
using System.Windows;
using ZayedLaserStudio.Core;

namespace ZayedLaserStudio.UI
{
    public partial class SettingsDialog : Window
    {
        public StudioSettings UpdatedSettings { get; private set; }

        public SettingsDialog(StudioSettings current)
        {
            InitializeComponent();
            current = current ?? new StudioSettings();

            TxtWorkspace.Text = current.WorkspaceRoot;
            TxtPython.Text = current.PythonExecutable;
            TxtThickness.Text = current.DefaultThicknessMm.ToString("0.##", CultureInfo.InvariantCulture);
            TxtKerf.Text = current.DefaultKerfMm.ToString("0.###", CultureInfo.InvariantCulture);
            TxtMinBridge.Text = current.DefaultMinBridgeMm.ToString("0.##", CultureInfo.InvariantCulture);
            TxtMinRadius.Text = current.DefaultMinBendRadiusMm.ToString("0.##", CultureInfo.InvariantCulture);
            ChkAutoFolders.IsChecked = current.AutoCreateFolders;
            UpdatedSettings = current;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (!double.TryParse(TxtThickness.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double t) ||
                !double.TryParse(TxtKerf.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double k) ||
                !double.TryParse(TxtMinBridge.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double mb) ||
                !double.TryParse(TxtMinRadius.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double mr))
            {
                MessageBox.Show("من فضلك أدخل أرقامًا صحيحة لحقول السُمك والـ Kerf.", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            UpdatedSettings.WorkspaceRoot = TxtWorkspace.Text.Trim();
            UpdatedSettings.PythonExecutable = string.IsNullOrWhiteSpace(TxtPython.Text) ? "python" : TxtPython.Text.Trim();
            UpdatedSettings.DefaultThicknessMm = t;
            UpdatedSettings.DefaultKerfMm = k;
            UpdatedSettings.DefaultMinBridgeMm = mb;
            UpdatedSettings.DefaultMinBendRadiusMm = mr;
            UpdatedSettings.AutoCreateFolders = ChkAutoFolders.IsChecked == true;

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}

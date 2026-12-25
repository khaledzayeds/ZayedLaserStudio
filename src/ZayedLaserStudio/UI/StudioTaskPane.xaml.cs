using System;
using System.Windows;
using System.Windows.Controls;
using ZayedLaserStudio.Core;

namespace ZayedLaserStudio.UI
{
    public partial class StudioTaskPane : UserControl
    {
        private readonly Action _onInitPart;
        private readonly Action _onLivingHinge;
        private readonly Action _onLibrary;
        private readonly Action _onThickness;
        private readonly Action _onExportDxf;
        private readonly Action _onShowcase;
        private readonly Action _onBuildBundle;
        private readonly Action _onSettings;

        public StudioTaskPane(
            Action onInitPart,
            Action onLivingHinge,
            Action onLibrary,
            Action onThickness,
            Action onExportDxf,
            Action onShowcase,
            Action onBuildBundle,
            Action onSettings)
        {
            InitializeComponent();
            _onInitPart = onInitPart;
            _onLivingHinge = onLivingHinge;
            _onLibrary = onLibrary;
            _onThickness = onThickness;
            _onExportDxf = onExportDxf;
            _onShowcase = onShowcase;
            _onBuildBundle = onBuildBundle;
            _onSettings = onSettings;
        }

        public void UpdateStatus(string docTitle, string docType, StudioSettings settings)
        {
            TxtDocName.Text = string.IsNullOrWhiteSpace(docType) || docType == "—"
                ? docTitle
                : $"{docTitle} ({docType})";

            if (settings != null)
            {
                TxtDefaults.Text = $"T={settings.DefaultThicknessMm:0.0}mm | Kerf={settings.DefaultKerfMm:0.00}mm | R_min={settings.DefaultMinBendRadiusMm:0}mm";
                TxtWorkspace.Text = settings.WorkspaceRoot;
            }
        }

        private void BtnInitPart_Click(object sender, RoutedEventArgs e) => _onInitPart?.Invoke();
        private void BtnLivingHinge_Click(object sender, RoutedEventArgs e) => _onLivingHinge?.Invoke();
        private void BtnLibrary_Click(object sender, RoutedEventArgs e) => _onLibrary?.Invoke();
        private void BtnThickness_Click(object sender, RoutedEventArgs e) => _onThickness?.Invoke();
        private void BtnExportDxf_Click(object sender, RoutedEventArgs e) => _onExportDxf?.Invoke();
        private void BtnShowcase_Click(object sender, RoutedEventArgs e) => _onShowcase?.Invoke();
        private void BtnBundle_Click(object sender, RoutedEventArgs e) => _onBuildBundle?.Invoke();
        private void BtnSettings_Click(object sender, RoutedEventArgs e) => _onSettings?.Invoke();
    }
}

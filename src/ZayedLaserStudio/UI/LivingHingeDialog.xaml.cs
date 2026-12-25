using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ZayedLaserStudio.Core;

namespace ZayedLaserStudio.UI
{
    public partial class LivingHingeDialog : Window
    {
        public double KerfMm { get; private set; }
        public double MinRadiusMm { get; private set; }
        public double ArcLengthMm { get; private set; }
        public double BendAngleDeg { get; private set; }
        public double CalculatedRadiusMm { get; private set; }
        public bool CreateConfigs { get; private set; }
        public bool BothDirections { get; private set; }

        /// <summary>Pattern row chosen in the table (see HingePatternTable).</summary>
        public string SelectedPatternId { get; private set; } = "straight";

        private readonly bool _initialized;
        private readonly SketchStats _stats;
        private readonly double _thicknessMm;
        private readonly double _kerfMm;

        public LivingHingeDialog(SketchStats stats, double defaultKerfMm, double defaultRMinMm, double thicknessMm = 3.0)
        {
            InitializeComponent();

            _stats = stats;
            _kerfMm = defaultKerfMm;
            _thicknessMm = thicknessMm > 0 ? thicknessMm : 3.0;

            TxtSketchInfo.Text = $"الاسكتش المحدد: {stats.SketchName} ({stats.LineCount} خط، {stats.ArcCount} قوس)";
            TxtSketchDims.Text = $"الأبعاد التقريبية: {stats.WidthMm:0.1} × {stats.HeightMm:0.1} mm";

            TxtKerf.Text = defaultKerfMm.ToString("0.###", CultureInfo.InvariantCulture);
            TxtRMin.Text = defaultRMinMm.ToString("0.##", CultureInfo.InvariantCulture);
            double defaultLen = Math.Max(stats.WidthMm, 40.0);
            TxtArcLen.Text = defaultLen.ToString("0.1", CultureInfo.InvariantCulture);
            TxtBendAngle.Text = "90";

            CmbPattern.ItemsSource = HingePatternCatalog.Options();
            CmbPattern.SelectedIndex = 0;

            _initialized = true;
            UpdateSafetyPreview();
            UpdatePatternInfo();
        }

        private void OnParamChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (_initialized)
                UpdateSafetyPreview();
        }

        private void OnPatternChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (!_initialized) return;
            UpdatePatternInfo();
        }

        /// <summary>
        /// Shows the spacing the strain model derives for this radius before anything is cut:
        /// the number the whole hinge depends on.
        /// </summary>
        private void UpdatePatternInfo()
        {
            HingePatternOption option = CmbPattern.SelectedItem as HingePatternOption;
            if (option == null) return;

            SelectedPatternId = option.Id;

            double radius = CalculatedRadiusMm > 0.5 ? CalculatedRadiusMm : 8.0;
            double width = _stats != null && _stats.WidthMm > 1.0 ? _stats.WidthMm : 100.0;
            double height = _stats != null && _stats.HeightMm > 1.0 ? _stats.HeightMm : 60.0;

            var settings = new StudioSettings
            {
                DefaultThicknessMm = _thicknessMm,
                DefaultKerfMm = _kerfMm
            };

            var spec = HingePatternCatalog.BuildSpec(settings, option.Id, width, height, radius, _thicknessMm);
            TxtPatternInfo.Text = option.DescriptionAr + "\n" + HingePatternCatalog.SummaryText(spec);
        }

        private void UpdateSafetyPreview()
        {
            if (!double.TryParse(TxtArcLen.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double arcLen) ||
                !double.TryParse(TxtBendAngle.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double angleDeg) ||
                !double.TryParse(TxtRMin.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double rMin) ||
                angleDeg <= 0.1 || arcLen <= 0.1)
            {
                TxtRadiusCalc.Text = "نصف قطر الانحناء المتوقع: —";
                TxtSafetyStatus.Text = "أدخل قيمًا موجبة للطول والزاوية لحساب نصف القطر.";
                return;
            }

            double rad = (arcLen * 180.0) / (Math.PI * angleDeg);
            CalculatedRadiusMm = rad;
            TxtRadiusCalc.Text = $"نصف قطر الانحناء المتوقع: R = {rad:0.1} mm";

            UpdatePatternInfo();

            if (rad < rMin)
            {
                BorderSafety.Background = new SolidColorBrush(Color.FromRgb(255, 241, 235));
                BorderSafety.BorderBrush = new SolidColorBrush(Color.FromRgb(217, 119, 87));
                TxtRadiusCalc.Foreground = new SolidColorBrush(Color.FromRgb(166, 52, 23));
                TxtSafetyStatus.Foreground = new SolidColorBrush(Color.FromRgb(140, 48, 22));
                TxtSafetyStatus.Text = $"⚠ تحذير: R ({rad:0.1}mm) أصغر من الحد الآمن ({rMin:0.#}mm) — قد ينكسر الخشب! كبّر عرض منطقة الثني أو قلّل الزاوية.";
            }
            else
            {
                BorderSafety.Background = new SolidColorBrush(Color.FromRgb(241, 247, 237));
                BorderSafety.BorderBrush = new SolidColorBrush(Color.FromRgb(157, 187, 141));
                TxtRadiusCalc.Foreground = new SolidColorBrush(Color.FromRgb(46, 90, 39));
                TxtSafetyStatus.Foreground = new SolidColorBrush(Color.FromRgb(61, 107, 53));
                TxtSafetyStatus.Text = "✓ آمن للثني — تذكّر أن يكون اتجاه ألياف الخشب (Grain) موازيًا للشقوق.";
            }
        }

        private void BtnApply_Click(object sender, RoutedEventArgs e)
        {
            if (!double.TryParse(TxtKerf.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double kerf) || kerf <= 0.01)
            {
                MessageBox.Show("من فضلك أدخل قيمة Kerf صحيحة أكبر من 0.", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!double.TryParse(TxtRMin.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double rMin))
                rMin = 25.0;
            if (!double.TryParse(TxtArcLen.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double arcLen))
                arcLen = 40.0;
            if (!double.TryParse(TxtBendAngle.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double angleDeg))
                angleDeg = 90.0;

            KerfMm = kerf;
            MinRadiusMm = rMin;
            ArcLengthMm = arcLen;
            BendAngleDeg = angleDeg;
            CreateConfigs = ChkCreateConfigs.IsChecked == true;
            BothDirections = ChkBothDirections.IsChecked == true;

            HingePatternOption option = CmbPattern.SelectedItem as HingePatternOption;
            if (option != null) SelectedPatternId = option.Id;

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

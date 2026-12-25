using System;
using System.Text;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using ZayedLaserStudio.Core;
using ZayedLaserStudio.UI;

namespace ZayedLaserStudio.Features
{
    public static class LivingHingeTool
    {
        public static void Run(ISldWorks swApp, StudioSettings settings)
        {
            if (swApp == null) return;
            IModelDoc2 doc = swApp.ActiveDoc as IModelDoc2;
            if (doc == null || doc.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                System.Windows.MessageBox.Show(
                    "من فضلك افتح ملف Part أولًا.",
                    Addin.AddinTitle,
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            SketchStats stats = SketchAnalyzer.AnalyzeSelectedSketch(doc, out IFeature sketchFeature);
            if (stats == null || stats.TotalSegments == 0)
            {
                System.Windows.MessageBox.Show(
                    "من فضلك حدّد اسكتش (Sketch) يحتوي على خطوط الـ Living Hinge من شجرة التصميم أولًا (أو افتحه للتعديل).",
                    Addin.AddinTitle,
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            // Read Kerf & R_Min from Part equations if available, otherwise fall back to settings
            double kerfMm = EquationsHelper.GetGlobalVariable(doc, "Kerf") ?? settings.DefaultKerfMm;
            double rMinMm = EquationsHelper.GetGlobalVariable(doc, "R_Min") ?? settings.DefaultMinBendRadiusMm;

            var dlg = new LivingHingeDialog(stats, kerfMm, rMinMm);
            if (dlg.ShowDialog() != true) return;

            try
            {
                // Make sure sketch feature is selected before FeatureCut4
                if (sketchFeature != null)
                {
                    doc.ClearSelection2(true);
                    sketchFeature.Select2(false, 0);
                }

                // Exit active sketch edit mode if user was editing it
                if (doc.SketchManager?.ActiveSketch != null)
                {
                    doc.SketchManager.InsertSketch(true);
                }

                // SolidWorks API uses meters
                double kerfMeters = dlg.KerfMm / 1000.0;
                bool bothDirs = dlg.BothDirections;

                // Perform Thin Feature Extrude Cut directly using exact SW 2024 SP5.0 API signature:
                // RevThinDir = 2 (Mid-Plane), which splits Thk1 evenly (Thk1/2 each side = exact Kerf width).
                IFeature cutFeat = doc.FeatureManager.FeatureCutThin2(
                    Sd: !bothDirs,
                    Flip: false,
                    Dir: false,
                    T1: (int)swEndConditions_e.swEndCondThroughAll,
                    T2: (int)(bothDirs ? swEndConditions_e.swEndCondThroughAll : swEndConditions_e.swEndCondBlind),
                    D1: 0.01,
                    D2: 0.01,
                    Dchk1: false,
                    Dchk2: false,
                    Ddir1: false,
                    Ddir2: false,
                    Dang1: 0.0,
                    Dang2: 0.0,
                    OffsetReverse1: false,
                    OffsetReverse2: false,
                    TranslateSurface1: false,
                    TranslateSurface2: false,
                    Thk1: kerfMeters,
                    Thk2: 0.0,
                    EndThk: 0.0,
                    RevThinDir: 2, // 2 = Mid-plane
                    CapEnds: 0,
                    AddBends: false,
                    BendRad: 0.0,
                    UseFeatScope: true,
                    UseAutoSelect: true,
                    T0: (int)swStartConditions_e.swStartSketchPlane,
                    StartOffset: 0.0,
                    FlipStartOffset: false);

                if (cutFeat == null)
                {
                    System.Windows.MessageBox.Show(
                        "تعذّر تنفيذ Thin Cut تلقائيًا على هذا الاسكتش.\n" +
                        "تأكد أن الخطوط تقع فوق جسم صلب (Extruded Body) وحاول مرة أخرى.",
                        Addin.AddinTitle,
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Warning);
                    return;
                }

                // Rename feature clearly
                try { cutFeat.Name = $"Zayed_HingeCut_{dlg.KerfMm:0.##}mm"; } catch { }

                // Ensure Flat & Bent configurations if requested
                if (dlg.CreateConfigs)
                {
                    EquationsHelper.EnsureConfiguration(doc, "Flat", "النسخة المسطحة الجاهزة لتصدير DXF");
                    EquationsHelper.EnsureConfiguration(doc, "Bent", "النسخة المثنية للـ Assembly والرندر");
                }

                doc.EditRebuild3();

                var sb = new StringBuilder();
                sb.AppendLine($"✓ تم قطع {stats.LineCount} خط Living Hinge بنجاح بعرض {dlg.KerfMm:0.###} mm (Mid-Plane)!");
                sb.AppendLine($"نصف قطر الانحناء المتوقع: R = {dlg.CalculatedRadiusMm:0.1} mm (الحد الآمن: {dlg.MinRadiusMm:0.#} mm)");
                if (dlg.CalculatedRadiusMm < dlg.MinRadiusMm)
                    sb.AppendLine("⚠ تنبيه: نصف القطر ضيق وقد يحتاج لزيادة عرض منطقة الهينج.");
                if (dlg.CreateConfigs)
                {
                    sb.AppendLine();
                    sb.AppendLine("تم تجهيز نسختي Flat و Bent.");
                    sb.AppendLine("لإضافة الثني في نسخة Bent:");
                    sb.AppendLine("Insert → Features → Flex → Bending → Angle = " + $"{dlg.BendAngleDeg:0.#}°");
                }

                System.Windows.MessageBox.Show(
                    sb.ToString(),
                    Addin.AddinTitle,
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    "حدث خطأ أثناء تنفيذ أداة Living Hinge:\n" + ex.Message,
                    Addin.AddinTitle,
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }
    }
}

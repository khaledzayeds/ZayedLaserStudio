using System;
using System.Text;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using ZayedLaser.Geometry;
using ZayedLaserStudio.Core;
using ZayedLaserStudio.Core.Hosting;
using ZayedLaserStudio.UI;

namespace ZayedLaserStudio.Features
{
    /// <summary>
    /// The hinge tool: take the area of the selected sketch, generate the chosen pattern inside
    /// it from the bend radius, then cut that field into BOTH the Flat and the Bent
    /// configuration.
    ///
    /// Phase 1 cut whichever configuration happened to be active, so the Bent configuration came
    /// out solid and had to be redone by hand.
    /// </summary>
    public static class LivingHingeTool
    {
        public static void Run(ISldWorks swApp, StudioSettings settings)
        {
            if (swApp == null) return;

            IModelDoc2 doc = swApp.ActiveDoc as IModelDoc2;
            if (doc == null || doc.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                Warn("من فضلك افتح ملف Part أولًا.");
                return;
            }

            SketchStats stats = SketchAnalyzer.AnalyzeSelectedSketch(doc, out IFeature sketchFeature);
            if (stats == null || stats.TotalSegments == 0)
            {
                Warn("من فضلك حدّد اسكتش (Sketch) بيحدد مساحة الهينج من شجرة التصميم، أو افتحه للتعديل.");
                return;
            }

            double kerfMm = EquationsHelper.GetGlobalVariable(doc, "Kerf") ?? settings.DefaultKerfMm;
            double rMinMm = EquationsHelper.GetGlobalVariable(doc, "R_Min") ?? settings.DefaultMinBendRadiusMm;

            var dlg = new LivingHingeDialog(stats, kerfMm, rMinMm, settings.DefaultThicknessMm);
            if (dlg.ShowDialog() != true) return;

            try
            {
                if (doc.SketchManager?.ActiveSketch != null)
                    doc.SketchManager.InsertSketch(true);

                double width = stats.WidthMm > 1.0 ? stats.WidthMm : 100.0;
                double height = stats.HeightMm > 1.0 ? stats.HeightMm : 60.0;
                double radius = dlg.CalculatedRadiusMm > 0.5 ? dlg.CalculatedRadiusMm : settings.DefaultBendRadiusMm;

                HingeFieldSpec spec = HingePatternCatalog.BuildSpec(
                    settings, dlg.SelectedPatternId, width, height, radius, settings.DefaultThicknessMm);

                HingeField field = HingeFieldGenerator.Generate(spec);

                if (field.Paths.Count == 0)
                {
                    Warn("النمط ماولّدش أي مسار قص. راجع أبعاد الاسكتش المحدد.");
                    return;
                }

                var log = new StringBuilder();
                var host = new SwHingeHost(swApp, doc, line => log.AppendLine(line));

                FlatBentPlanResult plan = FlatBentPlanner.Apply(host, dlg.SelectedPatternId, field.Paths, dlg.KerfMm);

                // Flexible-ready: name the bend values so a Flex feature (or a Motion Study
                // equation) can drive them, and so the numbers live in the model, not in a dialog.
                TrySetEquation(doc, "ZL_BendAngle", dlg.BendAngleDeg);
                TrySetEquation(doc, "ZL_BendRadius", radius);
                TrySetEquation(doc, "Kerf", dlg.KerfMm);

                settings.DefaultPatternId = dlg.SelectedPatternId;
                settings.DefaultBendRadiusMm = radius;

                Report(plan, field, log.ToString());
            }
            catch (Exception ex)
            {
                Warn("حدث خطأ أثناء تنفيذ أداة الهينج:\n" + ex.Message);
            }
        }

        private static void TrySetEquation(IModelDoc2 doc, string name, double valueMm)
        {
            try
            {
                EquationsHelper.SetGlobalVariable(doc, name, valueMm);
            }
            catch
            {
                // An equation that cannot be written must not sink a cut that already happened.
            }
        }

        private static void Report(FlatBentPlanResult plan, HingeField field, string log)
        {
            var sb = new StringBuilder();
            sb.AppendLine(plan.Success ? "✓ تم قص الهينج في Flat و Bent." : "⚠ الهينج اتعمل جزئيًا.");
            sb.AppendLine();
            sb.AppendLine(string.Format("النمط: {0}", field.Spec.Pattern != null ? field.Spec.Pattern.NameAr : "-"));
            sb.AppendLine(string.Format("المسافة بين القصات: {0:0.00} مم | الشد: {1:0}% من حد الخشب",
                field.Spec.PitchMm, field.Spec.StrainRatio * 100.0));
            sb.AppendLine(string.Format("عدد مسارات القص: {0} | طول القص: {1:0} مم",
                field.Paths.Count, field.TotalCutLengthMm));
            sb.AppendLine();

            foreach (ConfigurationOutcome outcome in plan.Configurations)
            {
                sb.AppendLine(string.Format("{0} {1}: {2}",
                    outcome.Ok ? "✓" : "✗",
                    outcome.Configuration,
                    outcome.Ok ? "قص موجود ومتأكد" : (outcome.Error ?? "غير معروف")));
            }

            foreach (string warning in field.Warnings)
                sb.AppendLine("⚠ " + warning);

            if (!string.IsNullOrWhiteSpace(log))
            {
                sb.AppendLine();
                sb.AppendLine("سجل:");
                sb.Append(log);
            }

            System.Windows.MessageBox.Show(
                sb.ToString(),
                Addin.AddinTitle,
                System.Windows.MessageBoxButton.OK,
                plan.Success ? System.Windows.MessageBoxImage.Information : System.Windows.MessageBoxImage.Warning);
        }

        private static void Warn(string message)
        {
            System.Windows.MessageBox.Show(
                message,
                Addin.AddinTitle,
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
        }
    }
}

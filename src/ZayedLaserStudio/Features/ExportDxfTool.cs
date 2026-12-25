using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using ZayedLaser.Geometry;
using ZayedLaserStudio.Core;

namespace ZayedLaserStudio.Features
{
    /// <summary>
    /// Exports a laser file: panel outline and hinge slots on CUT, fold lines on SCORE as centre
    /// lines, marks on ENGRAVE, sheet frame on GUIDE, in millimetres, on a sheet that is the real
    /// stock size.
    ///
    /// What it reads: the selected sketch is the panel outline; the hinge field is generated from
    /// the current pattern and bend radius inside that outline's bounds; a sketch named
    /// ZL_SCORE goes to SCORE and ZL_ENGRAVE goes to ENGRAVE.
    /// </summary>
    public static class ExportDxfTool
    {
        public const string ScoreSketchName = "ZL_SCORE";
        public const string EngraveSketchName = "ZL_ENGRAVE";

        public static void Run(ISldWorks swApp, StudioSettings settings)
        {
            if (swApp == null) return;

            IModelDoc2 doc = swApp.ActiveDoc as IModelDoc2;
            if (doc == null || doc.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                Warn("التصدير بيشتغل على ملف Part فيه اسكتش الحدود محدد.");
                return;
            }

            try
            {
                if (doc.SketchManager?.ActiveSketch != null)
                    doc.SketchManager.InsertSketch(true);

                List<CutPath> outlinePaths = SketchReader.ReadSketch(doc);
                if (outlinePaths.Count == 0)
                {
                    Warn("من فضلك حدّد اسكتش الحدود (البروفايل) الأول، وبعدها شغّل التصدير.");
                    return;
                }

                Bounds2 bounds = BoundsOf(outlinePaths);
                if (bounds.Width < 1.0 || bounds.Height < 1.0)
                {
                    Warn("اسكتش الحدود أبعاده أصغر من إنه يتقص.");
                    return;
                }

                HingeFieldSpec spec = HingePatternCatalog.BuildSpec(
                    settings,
                    settings.DefaultPatternId,
                    bounds.Width,
                    bounds.Height,
                    settings.DefaultBendRadiusMm,
                    settings.DefaultThicknessMm);

                spec.OriginXmm = bounds.MinX;
                spec.OriginYmm = bounds.MinY;

                HingeField field = HingeFieldGenerator.Generate(spec);

                var request = new DxfExportRequest { Field = field };

                // A single closed contour is the panel outline; several open paths are the
                // hinge field only, and the file still gets a sheet.
                foreach (CutPath path in outlinePaths)
                {
                    if (request.Outline == null && path.IsClosed)
                    {
                        request.Outline = path;
                        continue;
                    }
                    request.Outline = request.Outline ?? path;
                }

                if (SketchReader.HasSketch(doc, ScoreSketchName))
                    request.ScoreLines.AddRange(SketchReader.ReadSketch(doc, ScoreSketchName));

                if (SketchReader.HasSketch(doc, EngraveSketchName))
                    request.EngraveLines.AddRange(SketchReader.ReadSketch(doc, EngraveSketchName));

                string suggested = DxfExport.SuggestedFileName(spec, SafeBaseName(doc));
                string folder = Path.Combine(settings.WorkspaceRoot, "04_Projects");

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "تصدير DXF للقص",
                    Filter = "DXF (*.dxf)|*.dxf",
                    DefaultExt = ".dxf",
                    FileName = suggested,
                    AddExtension = true,
                    OverwritePrompt = true
                };

                try
                {
                    if (Directory.Exists(folder)) dialog.InitialDirectory = folder;
                }
                catch { }

                if (dialog.ShowDialog() != true) return;

                DxfExport.Save(dialog.FileName, request);

                Report(dialog.FileName, field, request);
            }
            catch (Exception ex)
            {
                Warn("تعذّر تصدير الـDXF:\n" + ex.Message);
            }
        }

        private static string SafeBaseName(IModelDoc2 doc)
        {
            try
            {
                string title = doc.GetTitle();
                if (!string.IsNullOrWhiteSpace(title)) return Path.GetFileNameWithoutExtension(title);
            }
            catch { }
            return "hinge";
        }

        private static Bounds2 BoundsOf(IEnumerable<CutPath> paths)
        {
            Bounds2 bounds = Bounds2.Empty;
            foreach (CutPath path in paths)
                foreach (Vec2 point in path.Points)
                    bounds.Include(point);
            return bounds;
        }

        private static void Report(string path, HingeField field, DxfExportRequest request)
        {
            var sb = new StringBuilder();
            sb.AppendLine("✓ تم تصدير ملف القص.");
            sb.AppendLine();
            sb.AppendLine("المسار: " + path);
            sb.AppendLine(string.Format("النمط: {0} | المسافة: {1:0.00} مم | الشد: {2:0}%",
                field.Spec.Pattern != null ? field.Spec.Pattern.NameAr : "-",
                field.Spec.PitchMm, field.Spec.StrainRatio * 100.0));
            sb.AppendLine(string.Format("مسارات القص: {0} | طول القص: {1:0} مم",
                field.Paths.Count, field.TotalCutLengthMm));
            sb.AppendLine(string.Format("خطوط الثني (SCORE): {0} | الحفر (ENGRAVE): {1}",
                request.ScoreLines.Count, request.EngraveLines.Count));
            sb.AppendLine();
            sb.AppendLine("الطبقات: CUT / SCORE / ENGRAVE / GUIDE — والملف بالمليمتر (INSUNITS = 4).");

            foreach (string warning in field.Warnings)
                sb.AppendLine("⚠ " + warning);

            System.Windows.MessageBox.Show(
                sb.ToString(),
                Addin.AddinTitle,
                System.Windows.MessageBoxButton.OK,
                field.IsSafe ? System.Windows.MessageBoxImage.Information : System.Windows.MessageBoxImage.Warning);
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

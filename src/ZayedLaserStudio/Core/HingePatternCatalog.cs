using System;
using System.Collections.Generic;
using System.Text;
using ZayedLaser.Geometry;

namespace ZayedLaserStudio.Core
{
    /// <summary>One row of the pattern picker, ready to bind in the dialog.</summary>
    public sealed class HingePatternOption
    {
        public string Id { get; set; }
        public string NameAr { get; set; }
        public string NameEn { get; set; }
        public string DescriptionAr { get; set; }
        public double Kappa { get; set; }

        public override string ToString() => NameAr + "  —  " + NameEn;
    }

    /// <summary>
    /// Bridge between the geometry library and the add-in: the pattern table as UI rows, and
    /// the numbers the dialog shows before anything is cut.
    /// </summary>
    public static class HingePatternCatalog
    {
        public static List<HingePatternOption> Options()
        {
            var options = new List<HingePatternOption>();
            foreach (HingePattern pattern in HingePatternTable.All)
            {
                options.Add(new HingePatternOption
                {
                    Id = pattern.Id,
                    NameAr = pattern.NameAr,
                    NameEn = pattern.NameEn,
                    DescriptionAr = pattern.DescriptionAr,
                    Kappa = pattern.Kappa
                });
            }
            return options;
        }

        public static HingeFieldSpec BuildSpec(
            StudioSettings settings,
            string patternId,
            double widthMm,
            double heightMm,
            double radiusMm,
            double thicknessMm)
        {
            StudioSettings s = settings ?? new StudioSettings();

            return new HingeFieldSpec
            {
                Pattern = HingePatternTable.ById(patternId),
                WidthMm = widthMm > 0 ? widthMm : 100.0,
                HeightMm = heightMm > 0 ? heightMm : 60.0,
                ThicknessMm = thicknessMm > 0 ? thicknessMm : s.DefaultThicknessMm,
                KerfMm = s.DefaultKerfMm,
                BendRadiusMm = radiusMm > 0 ? radiusMm : 8.0,
                StrainLimit = StrainModel.DefaultStrainLimit
            };
        }

        /// <summary>The one-line explanation the dialog shows under the pattern picker.</summary>
        public static string SummaryText(HingeFieldSpec spec)
        {
            if (spec == null) return string.Empty;

            var sb = new StringBuilder();
            sb.AppendFormat("المسافة بين القصات: {0:0.00} مم (منها {1:0.00} مم خشب + {2:0.00} مم كيرف)",
                spec.PitchMm, spec.PitchMaterialMm, spec.KerfMm);
            sb.AppendLine();
            sb.AppendFormat("الشد في أضعف وصلة: {0:0}% من حد الخشب ({1:0.0}%) — أقل نصف قطر آمن {2:0.0} مم",
                spec.StrainRatio * 100.0, spec.StrainLimit * 100.0, spec.MinRadiusMm);

            if (spec.StrainRatio > 1.001)
                sb.AppendLine().Append("⚠ النمط ده مش هينفع على نصف القطر المطلوب: استخدم نمط أنعم أو سمك أقل أو كبّر نصف القطر.");

            return sb.ToString();
        }

        /// <summary>Strain-versus-radius table for the pattern, e.g. for the README or a report.</summary>
        public static string StrainTableText(string patternId, double thicknessMm, double kerfMm)
        {
            HingePattern pattern = HingePatternTable.ById(patternId);
            List<StrainPoint> curve = HingeFieldGenerator.StrainCurve(pattern, thicknessMm, kerfMm);

            var sb = new StringBuilder();
            sb.AppendLine("R (mm)\tPitch (mm)\tStrain %");
            foreach (StrainPoint point in curve)
            {
                sb.AppendFormat("{0:0.0}\t{1:0.00}\t{2:0.0}", point.RadiusMm, point.PitchMm, point.StrainRatio * 100.0);
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}

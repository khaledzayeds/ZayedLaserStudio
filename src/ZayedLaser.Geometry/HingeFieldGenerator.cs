using System;
using System.Collections.Generic;

namespace ZayedLaser.Geometry
{
    /// <summary>What a generated field contains, plus the numbers worth showing the user.</summary>
    public sealed class HingeField
    {
        public HingeFieldSpec Spec { get; set; }
        public List<CutPath> Paths { get; } = new List<CutPath>();
        public List<string> Warnings { get; } = new List<string>();

        public double TotalCutLengthMm
        {
            get
            {
                double total = 0;
                foreach (CutPath path in Paths) total += path.Length;
                return total;
            }
        }

        public Bounds2 Bounds
        {
            get
            {
                Bounds2 bounds = Bounds2.Empty;
                foreach (CutPath path in Paths)
                    foreach (Vec2 point in path.Points)
                        bounds.Include(point);
                return bounds;
            }
        }

        public bool IsSafe => Warnings.Count == 0;
    }

    /// <summary>
    /// Builds a hinge field: derive the spacing from the bend radius, run the pattern row from
    /// the table, then check the result before it reaches SolidWorks or a laser.
    /// </summary>
    public static class HingeFieldGenerator
    {
        public static HingeField Generate(HingeFieldSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));

            var field = new HingeField { Spec = spec };
            HingePattern pattern = spec.Pattern ?? HingePatternTable.ById("straight");
            spec.Pattern = pattern;

            if (spec.WidthMm <= 0.0 || spec.HeightMm <= 0.0)
            {
                field.Warnings.Add("المساحة المطلوبة للهينج صفر أو أقل.");
                return field;
            }

            pattern.Build(spec, field.Paths);

            Validate(spec, field);
            return field;
        }

        private static void Validate(HingeFieldSpec spec, HingeField field)
        {
            double strain = spec.StrainRatio;

            if (strain > 1.001)
            {
                field.Warnings.Add(string.Format(
                    "الشد في أضعف وصلة {0:0}% من حد الخشب ({1:0.0}%) — قلّل نصف القطر المطلوب أو استخدم نمط أنعم أو سمك أقل.",
                    strain * 100.0, spec.StrainLimit * 100.0));
            }

            if (spec.PitchMm <= spec.KerfMm + StrainModel.MinPitchMaterialMm)
            {
                field.Warnings.Add("المسافة بين القصات ضاقت لأقل من الحد — الشقوق هتلمس بعضها. كبّر نصف القطر أو قلّل السمك.");
            }

            if (spec.BridgeInnerMm - spec.KerfMm < 0.25)
            {
                field.Warnings.Add("الجسر الداخلي (0.7T) أصغر من الكيرف تقريبًا — الخشب هيتفتت. استخدم سمك أكبر.");
            }

            if (field.Paths.Count == 0)
                field.Warnings.Add("النمط ماولّدش أي مسار قص — راجع أبعاد المساحة.");

            double minRadius = spec.MinRadiusMm;
            if (strain <= 1.001 && minRadius > spec.BendRadiusMm * 1.05)
            {
                field.Warnings.Add(string.Format(
                    "أقل نصف قطر آمن بالمسافة الحالية {0:0.0} مم، وأنت طالب {1:0.0} مم.",
                    minRadius, spec.BendRadiusMm));
            }
        }

        /// <summary>
        /// Strain-versus-radius curve for one pattern, for the dialog chart and for the
        /// README table: the strain share at a range of bend radii, spacing derived each time.
        /// </summary>
        public static List<StrainPoint> StrainCurve(HingePattern pattern, double thicknessMm, double kerfMm,
                                                    double strainLimit = StrainModel.DefaultStrainLimit,
                                                    double fromRadius = 3.0, double toRadius = 60.0, int steps = 12)
        {
            var points = new List<StrainPoint>();
            if (pattern == null) return points;
            if (steps < 2) steps = 2;

            for (int i = 0; i < steps; i++)
            {
                double t = (double)i / (steps - 1);
                double radius = fromRadius + (toRadius - fromRadius) * t;
                double pitchMaterial = StrainModel.PitchMaterialForRadius(radius, thicknessMm, pattern.Kappa, strainLimit);
                double pitchTotal = Math.Min(StrainModel.MaxPitchTotalMm, pitchMaterial + kerfMm);

                points.Add(new StrainPoint
                {
                    RadiusMm = radius,
                    PitchMm = pitchTotal,
                    PitchMaterialMm = pitchMaterial,
                    StrainRatio = StrainModel.StrainRatio(pitchMaterial, radius, thicknessMm, pattern.Kappa, strainLimit),
                    MinRadiusMm = StrainModel.MinRadiusForPitch(pitchMaterial, thicknessMm, pattern.Kappa, strainLimit)
                });
            }

            return points;
        }
    }

    public sealed class StrainPoint
    {
        public double RadiusMm { get; set; }
        public double PitchMm { get; set; }
        public double PitchMaterialMm { get; set; }
        public double StrainRatio { get; set; }
        public double MinRadiusMm { get; set; }
    }
}

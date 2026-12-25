using System;

namespace ZayedLaser.Geometry
{
    /// <summary>
    /// Turns a bend radius into a cut spacing (and back), the way a living hinge actually
    /// works: between two neighbouring columns of cuts the wall turns by (pitch / R)
    /// radians, and the short bar of wood between the cuts, the link, has to absorb that
    /// turn as twist. Plywood tears its face veneer at roughly 1.2% shear strain, so the
    /// spacing is whatever keeps the worst link under that limit.
    ///
    ///     strain = kappa * (T / 3mm) * (pitchMaterial / R)
    ///
    /// * kappa is the pattern's twist factor, measured on a test strip in the real tool.
    ///   Here it is a calibrated estimate (see HingePatternTable) anchored on the published
    ///   rule of thumb that 3 mm plywood bends round an 8 mm corner, 4 mm round 10 mm and
    ///   6 mm round 15 mm.
    /// * thickness scales the strain linearly: the surface sits further from the axis of twist.
    /// * pitchMaterial is the wood left between two cuts, so the kerf is added on top:
    ///   pitchTotal = pitchMaterial + kerf. That is the kerf compensation.
    ///
    /// This is a first-order model, not a measured calibration for a specific sheet. The
    /// bend-test coupon (BendTestCoupon.cs) exists so the limit can be corrected for the
    /// plywood actually in the machine.
    /// </summary>
    public static class StrainModel
    {
        /// <summary>Shear strain at which plywood starts to tear its face veneer.</summary>
        public const double DefaultStrainLimit = 0.012;

        /// <summary>Thickness the pattern twist factors are calibrated at.</summary>
        public const double ReferenceThicknessMm = 3.0;

        /// <summary>
        /// The bridge of the model: how much of the wall's turn one millimetre of link actually
        /// carries as twist. Calibrated on the published rule of thumb that 3 mm plywood wraps an
        /// 8 mm corner at a working spacing of about 2.5 mm, i.e.
        /// 0.012 * 8 mm / 2.35 mm = 0.041. It is an estimate, not a measurement of your sheet -
        /// the bend-test coupon corrects it.
        /// </summary>
        public const double TwistConstant = 0.041;

        /// <summary>
        /// The spacing is designed to 85% of the strain limit, not 100%: plywood varies sheet to
        /// sheet and a hinge cut exactly at the limit is a hinge that cracks on a bad sheet.
        /// </summary>
        public const double DesignSafetyFactor = 0.85;

        /// <summary>Narrowest link worth cutting: below this the wood crumbles.</summary>
        public const double MinPitchMaterialMm = 0.35;

        /// <summary>Widest spacing that still reads as a hinge rather than a few slots.</summary>
        public const double MaxPitchTotalMm = 4.5;

        /// <summary>Strain in the worst link for a given spacing, as a fraction (0.012 = 1.2%).</summary>
        public static double Strain(double pitchMaterialMm, double radiusMm, double thicknessMm, double kappa, double strainLimit = DefaultStrainLimit)
        {
            if (radiusMm <= 0.0 || thicknessMm <= 0.0) return double.PositiveInfinity;
            if (kappa <= 0.0) kappa = 1.0;
            return kappa * TwistConstant * (thicknessMm / ReferenceThicknessMm) * (pitchMaterialMm / radiusMm);
        }

        /// <summary>Worst-link strain as a share of the limit: 1.0 is exactly at the limit.</summary>
        public static double StrainRatio(double pitchMaterialMm, double radiusMm, double thicknessMm, double kappa, double strainLimit = DefaultStrainLimit)
        {
            if (strainLimit <= 0.0) strainLimit = DefaultStrainLimit;
            return Strain(pitchMaterialMm, radiusMm, thicknessMm, kappa, strainLimit) / strainLimit;
        }

        /// <summary>Wood left between two cuts for a given bend radius (kerf NOT included).</summary>
        public static double PitchMaterialForRadius(double radiusMm, double thicknessMm, double kappa, double strainLimit = DefaultStrainLimit)
        {
            if (radiusMm <= 0.0 || thicknessMm <= 0.0) return MinPitchMaterialMm;
            if (kappa <= 0.0) kappa = 1.0;
            if (strainLimit <= 0.0) strainLimit = DefaultStrainLimit;

            double pitch = DesignSafetyFactor * strainLimit * radiusMm * ReferenceThicknessMm
                           / (thicknessMm * kappa * TwistConstant);
            return Math.Max(MinPitchMaterialMm, pitch);
        }

        /// <summary>Cut-to-cut spacing: the wood link plus the kerf the beam burns away.</summary>
        public static double PitchTotalForRadius(double radiusMm, double thicknessMm, double kerfMm, double kappa, double strainLimit = DefaultStrainLimit)
        {
            double material = PitchMaterialForRadius(radiusMm, thicknessMm, kappa, strainLimit);
            double total = material + Math.Max(0.0, kerfMm);
            return Math.Min(total, MaxPitchTotalMm);
        }

        /// <summary>Tightest radius this spacing survives.</summary>
        public static double MinRadiusForPitch(double pitchMaterialMm, double thicknessMm, double kappa, double strainLimit = DefaultStrainLimit)
        {
            if (thicknessMm <= 0.0) return double.PositiveInfinity;
            if (kappa <= 0.0) kappa = 1.0;
            if (strainLimit <= 0.0) strainLimit = DefaultStrainLimit;
            return kappa * TwistConstant * (thicknessMm / ReferenceThicknessMm) * pitchMaterialMm / strainLimit;
        }

        /// <summary>
        /// SolidWorks/HingeSmith style corner rule: the tightest radius a sheet should be
        /// asked to wrap, used to warn before a design is cut.
        /// </summary>
        public static double RecommendedMinRadius(double thicknessMm, double kappa, double strainLimit = DefaultStrainLimit)
        {
            double pitch = 2.5; // typical working spacing for a hinge field
            return MinRadiusForPitch(pitch, thicknessMm, kappa, strainLimit);
        }
    }
}

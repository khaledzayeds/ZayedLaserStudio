using System;

namespace ZayedLaser.Geometry
{
    /// <summary>
    /// Everything the pattern generators need: the panel area to fill, the stock, and the
    /// bend the hinge has to survive. Pitch and bridge widths are derived here once so every
    /// pattern uses the same numbers.
    ///
    /// Axis convention: the field is a rectangle Width (X) by Height (Y). The wall wraps in X,
    /// so cut columns are spaced along X and run along Y. The "edge" (حرف) is the top and
    /// bottom edge, y = 0 and y = Height.
    /// </summary>
    public sealed class HingeFieldSpec
    {
        public double WidthMm { get; set; } = 100.0;
        public double HeightMm { get; set; } = 60.0;
        public double OriginXmm { get; set; } = 0.0;
        public double OriginYmm { get; set; } = 0.0;

        public double ThicknessMm { get; set; } = 3.0;
        public double KerfMm { get; set; } = 0.15;

        /// <summary>Bend radius the hinge must survive.</summary>
        public double BendRadiusMm { get; set; } = 8.0;

        public double StrainLimit { get; set; } = StrainModel.DefaultStrainLimit;

        /// <summary>Overrides the pattern's own twist factor when &gt; 0.</summary>
        public double KappaOverride { get; set; } = 0.0;

        /// <summary>Bridge left between two cuts inside the field, in thicknesses (0.7T).</summary>
        public double BridgeInnerFactor { get; set; } = 0.7;

        /// <summary>Bridge left between a cut and the panel edge, in thicknesses (0.9T).</summary>
        public double BridgeEdgeFactor { get; set; } = 0.9;

        /// <summary>Fixed spacing in mm; 0 means "derive it from the bend radius".</summary>
        public double PitchOverrideMm { get; set; } = 0.0;

        /// <summary>True = alternate columns break out through the edge (no solid band).</summary>
        public bool RunOutThroughEdges { get; set; } = true;

        public HingePattern Pattern { get; set; }

        // ---- derived -------------------------------------------------------------

        public double Kappa
        {
            get
            {
                if (KappaOverride > 0.0) return KappaOverride;
                return Pattern != null ? Pattern.Kappa : 1.0;
            }
        }

        public double BridgeInnerMm => Math.Max(0.05, BridgeInnerFactor * ThicknessMm);
        public double BridgeEdgeMm => Math.Max(0.05, BridgeEdgeFactor * ThicknessMm);

        /// <summary>
        /// Cut-centre to cut-centre spacing: the wood the strain model asks for, plus the kerf.
        /// Clamped so a very gentle bend does not leave a field so open it stops behaving as a
        /// hinge, and so a very tight one never asks for a spacing narrower than the beam.
        /// </summary>
        public double PitchMm
        {
            get
            {
                double idealMaterial = PitchOverrideMm > 0.0
                    ? Math.Max(StrainModel.MinPitchMaterialMm, PitchOverrideMm - KerfMm)
                    : StrainModel.PitchMaterialForRadius(BendRadiusMm, ThicknessMm, Kappa, StrainLimit);

                double total = idealMaterial + Math.Max(0.0, KerfMm);
                double minTotal = StrainModel.MinPitchMaterialMm + Math.Max(0.0, KerfMm);
                return Math.Min(Math.Max(total, minTotal), StrainModel.MaxPitchTotalMm);
            }
        }

        /// <summary>Wood actually left between two cuts at the spacing above (kerf removed).</summary>
        public double PitchMaterialMm => Math.Max(StrainModel.MinPitchMaterialMm, PitchMm - Math.Max(0.0, KerfMm));

        /// <summary>Worst-link strain at this spacing, as a share of the limit.</summary>
        public double StrainRatio => StrainModel.StrainRatio(PitchMaterialMm, BendRadiusMm, ThicknessMm, Kappa, StrainLimit);

        public double MinRadiusMm => StrainModel.MinRadiusForPitch(PitchMaterialMm, ThicknessMm, Kappa, StrainLimit);

        /// <summary>Number of cut columns that fit across the width.</summary>
        public int ColumnCount
        {
            get
            {
                if (PitchMm <= 0.0) return 0;
                return Math.Max(0, (int)Math.Floor(WidthMm / PitchMm) + 1);
            }
        }

        /// <summary>
        /// Kerf compensation. The beam burns half a kerf either side of the path, so a cut that
        /// should leave <paramref name="bridgeMm"/> of wood has to stop half a kerf short of it.
        /// </summary>
        public double HalfKerf => Math.Max(0.0, KerfMm * 0.5);

        public Vec2 ToWorld(double x, double y) => new Vec2(OriginXmm + x, OriginYmm + y);
    }
}

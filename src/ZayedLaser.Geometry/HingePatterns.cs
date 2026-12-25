using System;
using System.Collections.Generic;

namespace ZayedLaser.Geometry
{
    /// <summary>
    /// One row of the pattern table: a name, a strain factor and a coordinate generator.
    /// Adding a pattern means adding a row here and a class next to it, nothing else in the
    /// add-in changes.
    /// </summary>
    public abstract class HingePattern
    {
        public abstract string Id { get; }
        public abstract string NameEn { get; }
        public abstract string NameAr { get; }

        /// <summary>One line for the picker: how it looks and how it flexes.</summary>
        public abstract string DescriptionAr { get; }

        /// <summary>
        /// Twist factor: strain = kappa * (T / 3mm) * (pitchMaterial / R).
        /// Lower = more flexible, because one link turns less per unit of wall curvature.
        /// </summary>
        public abstract double Kappa { get; }

        /// <summary>Generates the cut paths for the whole field, in millimetres.</summary>
        public abstract void Build(HingeFieldSpec spec, List<CutPath> output);

        // ---- shared helpers ------------------------------------------------------

        protected static double ColumnX(HingeFieldSpec spec, int column) => column * spec.PitchMm;

        protected static int ColumnCount(HingeFieldSpec spec)
        {
            if (spec.PitchMm <= 0.0) return 0;
            // Keep the last column at least one bridge away from the right edge.
            int n = (int)Math.Floor((spec.WidthMm - spec.PitchMm) / spec.PitchMm);
            return Math.Max(0, n) + 1;
        }

        protected static bool IsOpenColumn(HingeFieldSpec spec, int column)
        {
            return spec.RunOutThroughEdges && (column % 2 == 0);
        }

        /// <summary>
        /// Straight slot spans for one column, already kerf-compensated: the returned pairs
        /// are cut-path ends, so the wood left between two of them is exactly the bridge.
        ///
        /// Open columns break out through the top and bottom edge, which is what stops a
        /// solid band of wood along the edge from having to bend as a plain strip. Closed
        /// columns stop a 0.9T bridge short of the edge.
        /// </summary>
        protected static List<double[]> SlotSpans(HingeFieldSpec spec, double slotLengthMm, double phaseMm, bool openColumn)
        {
            var spans = new List<double[]>();
            double cell = slotLengthMm + spec.BridgeInnerMm;
            if (cell <= 0.3 || spec.HeightMm <= 0.0) return spans;

            double half = spec.HalfKerf;
            // Start one cell below zero and walk up, so the first and last spans are always
            // clipped by the edge rule rather than silently missing.
            double start = phaseMm;
            while (start > 0.0) start -= cell;
            start -= cell;

            for (double y = start; y < spec.HeightMm + cell; y += cell)
            {
                double a = y;
                double b = y + slotLengthMm;
                if (b <= 0.0 || a >= spec.HeightMm) continue;

                if (openColumn)
                {
                    // Break out: the slot runs past the edge instead of stopping short.
                    if (a < spec.BridgeEdgeMm) a = 0.0;
                    if (b > spec.HeightMm - spec.BridgeEdgeMm) b = spec.HeightMm;
                }
                else
                {
                    a = Math.Max(a, spec.BridgeEdgeMm);
                    b = Math.Min(b, spec.HeightMm - spec.BridgeEdgeMm);
                }

                // Kerf compensation: the beam burns half a kerf past each end, so the path
                // is pulled in by half a kerf to leave the intended bridge of wood.
                double cutStart = a + (a > 0.0 ? half : 0.0);
                double cutEnd = b - (b < spec.HeightMm ? half : 0.0);

                // A cut shorter than ~1.2 mm is a burn mark, not a hinge: drop it.
                if (cutEnd - cutStart >= 1.2)
                    spans.Add(new[] { cutStart, cutEnd });
            }

            return spans;
        }

        protected static double SlotLength(HingeFieldSpec spec, double factor)
        {
            double length = factor * spec.PitchMm;
            double min = Math.Max(2.0 * spec.ThicknessMm, 3.0);
            double max = Math.Max(min, spec.HeightMm * 0.45);
            return Math.Min(Math.Max(length, min), max);
        }

        /// <summary>A wavy cut between two heights: the slot itself meanders, the bridges stay.</summary>
        protected static void EmitWavy(HingeFieldSpec spec, double x, List<double[]> spans, double amplitude,
                                       double periodsPerSlot, double phaseRadians, List<CutPath> output)
        {
            foreach (double[] span in spans)
            {
                double a = span[0], b = span[1];
                double length = b - a;
                if (length < 0.8) continue;

                int samples = Math.Max(6, (int)Math.Round(Math.Abs(periodsPerSlot) * 10));
                var points = new List<Vec2>(samples + 1);
                for (int i = 0; i <= samples; i++)
                {
                    double t = (double)i / samples;
                    double offset = amplitude * Math.Sin(2.0 * Math.PI * periodsPerSlot * t + phaseRadians);
                    points.Add(spec.ToWorld(x + offset, a + length * t));
                }
                output.Add(new CutPath(points));
            }
        }

        /// <summary>A zig-zag cut between two heights: straight legs, sharp reversals.</summary>
        protected static void EmitZigZag(HingeFieldSpec spec, double x, List<double[]> spans, double amplitude,
                                         int zigCount, int direction, List<CutPath> output)
        {
            foreach (double[] span in spans)
            {
                double a = span[0], b = span[1];
                double length = b - a;
                if (length < 0.8) continue;

                int legs = Math.Max(1, zigCount);
                var points = new List<Vec2>(legs + 2) { spec.ToWorld(x, a) };
                for (int i = 1; i <= legs; i++)
                {
                    double t = (double)i / (legs + 1);
                    double offset = ((i % 2 == 0) ? 1 : -1) * direction * amplitude;
                    points.Add(spec.ToWorld(x + offset, a + length * t));
                }
                points.Add(spec.ToWorld(x, b));
                output.Add(new CutPath(points));
            }
        }

        protected static void EmitVertical(HingeFieldSpec spec, double x, List<double[]> spans, List<CutPath> output)
        {
            foreach (double[] span in spans)
                output.Add(CutPath.Line(spec.ToWorld(x, span[0]), spec.ToWorld(x, span[1])));
        }
    }

    /// <summary>Staggered vertical slots, the plain reference pattern.</summary>
    public sealed class StraightLatticePattern : HingePattern
    {
        public override string Id => "straight";
        public override string NameEn => "Straight Lattice";
        public override string NameAr => "شبكة مستقيمة";
        public override string DescriptionAr => "فتحات طولية متبادلة — أنعم نمط وأكثره ثباتًا في القص.";
        public override double Kappa => 1.00;

        public override void Build(HingeFieldSpec spec, List<CutPath> output)
        {
            double slot = SlotLength(spec, 3.0);
            double cell = slot + spec.BridgeInnerMm;
            int columns = ColumnCount(spec);

            for (int c = 0; c < columns; c++)
            {
                double x = ColumnX(spec, c);
                double phase = (c % 2 == 0) ? 0.0 : cell * 0.5;
                EmitVertical(spec, x, SlotSpans(spec, slot, phase, IsOpenColumn(spec, c)), output);
            }
        }
    }

    /// <summary>One long meander per column: the most flexible pattern there is.</summary>
    public sealed class SerpentinePattern : HingePattern
    {
        public override string Id => "serpentine";
        public override string NameEn => "Serpentine";
        public override string NameAr => "ثعبان (متموج)";
        public override string DescriptionAr => "شقوق طويلة متموجة متبادلة — أعلى مرونة بين الأنماط الأربعة.";
        public override double Kappa => 0.55;

        public override void Build(HingeFieldSpec spec, List<CutPath> output)
        {
            int columns = ColumnCount(spec);
            double slot = SlotLength(spec, 4.0);
            double cell = slot + spec.BridgeInnerMm;
            double amplitude = Math.Max(0.2, Math.Min(spec.PitchMaterialMm * 0.35, spec.PitchMaterialMm * 0.5));

            for (int c = 0; c < columns; c++)
            {
                double x = ColumnX(spec, c);
                double phase = (c % 2 == 0) ? 0.0 : cell * 0.5;
                List<double[]> spans = SlotSpans(spec, slot, phase, IsOpenColumn(spec, c));
                EmitWavy(spec, x, spans, amplitude, 1.5, (c % 2 == 0) ? 0.0 : Math.PI, output);
            }
        }
    }

    /// <summary>Long dashes and short dots: firm, and it reads as a pattern on the finished piece.</summary>
    public sealed class MorsePattern : HingePattern
    {
        public override string Id => "morse";
        public override string NameEn => "Morse";
        public override string NameAr => "مورس (شرطة ونقطة)";
        public override string DescriptionAr => "شرطات طويلة ونقاط قصيرة — أثبت الأنماط على السمكات الكبيرة.";
        public override double Kappa => 1.15;

        public override void Build(HingeFieldSpec spec, List<CutPath> output)
        {
            int columns = ColumnCount(spec);
            double dash = SlotLength(spec, 2.4);
            double dot = Math.Max(1.2, dash * 0.45);
            double unit = dash + spec.BridgeInnerMm;
            double half = spec.HalfKerf;

            for (int c = 0; c < columns; c++)
            {
                double x = ColumnX(spec, c);
                bool open = IsOpenColumn(spec, c);
                double y = -unit + ((c % 2 == 0) ? 0.0 : unit * 0.5);

                for (int i = 0; i < 512 && y < spec.HeightMm + unit; i++, y += unit)
                {
                    double len = (i % 2 == 0) ? dash : dot;
                    double a = y;
                    double b = y + len;
                    if (b <= 0.0 || a >= spec.HeightMm) continue;

                    if (open)
                    {
                        if (a < spec.BridgeEdgeMm) a = 0.0;
                        if (b > spec.HeightMm - spec.BridgeEdgeMm) b = spec.HeightMm;
                    }
                    else
                    {
                        a = Math.Max(a, spec.BridgeEdgeMm);
                        b = Math.Min(b, spec.HeightMm - spec.BridgeEdgeMm);
                    }

                    double cutStart = a + (a > 0.0 ? half : 0.0);
                    double cutEnd = b - (b < spec.HeightMm ? half : 0.0);
                    if (cutEnd - cutStart >= 0.6)
                        output.Add(CutPath.Line(spec.ToWorld(x, cutStart), spec.ToWorld(x, cutEnd)));
                }
            }
        }
    }

    /// <summary>Mirrored zig-zags that interlock into hexagons.</summary>
    public sealed class HexPattern : HingePattern
    {
        public override string Id => "hex";
        public override string NameEn => "Interlocking Hex";
        public override string NameAr => "سداسي متشابك";
        public override string DescriptionAr => "زيجزاج متعاكس بيعمل خلايا سداسية — شكل قوي ومتوازن.";
        public override double Kappa => 0.90;

        public override void Build(HingeFieldSpec spec, List<CutPath> output)
        {
            int columns = ColumnCount(spec);
            double slot = SlotLength(spec, 2.8);
            double cell = slot + spec.BridgeInnerMm;
            double amplitude = Math.Max(0.2, spec.PitchMaterialMm * 0.45);

            for (int c = 0; c < columns; c++)
            {
                double x = ColumnX(spec, c);
                double phase = (c % 2 == 0) ? 0.0 : cell * 0.5;
                List<double[]> spans = SlotSpans(spec, slot, phase, IsOpenColumn(spec, c));
                int direction = (c % 2 == 0) ? 1 : -1;
                EmitZigZag(spec, x, spans, amplitude, 2, direction, output);
            }
        }
    }

    /// <summary>
    /// The pattern table. Each row is data: name, twist factor, and the generator that turns a
    /// cell into coordinates. Adding the remaining HingeSmith patterns is adding rows.
    /// </summary>
    public static class HingePatternTable
    {
        private static readonly List<HingePattern> Rows = new List<HingePattern>
        {
            new StraightLatticePattern(),
            new SerpentinePattern(),
            new MorsePattern(),
            new HexPattern()
        };

        public static IReadOnlyList<HingePattern> All => Rows;

        public static HingePattern ById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return Rows[0];
            foreach (HingePattern pattern in Rows)
            {
                if (string.Equals(pattern.Id, id, StringComparison.OrdinalIgnoreCase))
                    return pattern;
            }
            return Rows[0];
        }
    }
}

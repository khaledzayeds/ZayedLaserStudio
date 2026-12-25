using System;
using System.Collections.Generic;
using System.Linq;
using ZayedLaser.Geometry;

internal static class Program
{
    private static int _fail;

    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what);
        if (!ok) _fail++;
    }

    private static int Main()
    {
        const double T = 3.0, K = 0.15, R = 8.0, W = 100.0, H = 60.0;
        double bridgeInner = 0.7 * T, bridgeEdge = 0.9 * T;

        // ---- 1. pitch follows the strain curve, kerf included -------------------
        var spec = new HingeFieldSpec
        {
            Pattern = HingePatternTable.ById("straight"),
            WidthMm = W, HeightMm = H, ThicknessMm = T, KerfMm = K, BendRadiusMm = R
        };
        Check(Math.Abs(spec.PitchMm - (2.1402)) < 0.02, $"pitch at T3/R8 = {spec.PitchMm:0.####} mm (expect ~2.14)");
        Check(spec.StrainRatio <= 0.851, $"design strain {spec.StrainRatio * 100:0.0}% is inside the 85% margin");
        Check(Math.Abs(spec.PitchMaterialMm - (spec.PitchMm - K)) < 1e-9, "kerf is added on top of the wood link, not inside it");

        double pitchAt12 = StrainModel.PitchMaterialForRadius(12, T, 1.0);
        Check(pitchAt12 > spec.PitchMaterialMm, "a wider radius opens the spacing (R12 > R8)");
        Check(StrainModel.PitchMaterialForRadius(8, 6, 1.0) < spec.PitchMaterialMm, "6 mm stock asks for a tighter spacing than 3 mm");

        // ---- 2. bridges are 0.7T inside and 0.9T at the edge --------------------
        HingeField straight = HingeFieldGenerator.Generate(spec);
        var byColumn = new Dictionary<int, List<double[]>>();
        foreach (CutPath path in straight.Paths)
        {
            int column = (int)Math.Round(path.Points[0].X / spec.PitchMm);
            if (!byColumn.TryGetValue(column, out List<double[]> spans)) byColumn[column] = spans = new List<double[]>();
            spans.Add(new[] { path.Points[0].Y, path.Points[path.Points.Count - 1].Y });
        }

        double minGap = double.MaxValue, maxGap = 0;
        foreach (List<double[]> spans in byColumn.Values)
        {
            var sorted = spans.OrderBy(s => s[0]).ToList();
            for (int i = 1; i < sorted.Count; i++)
            {
                double gap = sorted[i][0] - sorted[i - 1][1];
                minGap = Math.Min(minGap, gap);
                maxGap = Math.Max(maxGap, gap);
            }
        }
        // Cut ends are inset by half a kerf each, so the path gap is bridge + kerf and the wood
        // left after the beam is exactly the bridge.
        Check(Math.Abs(minGap - (bridgeInner + K)) < 0.03, $"inner bridge wood = {minGap - K:0.###} mm (target 0.7T = {bridgeInner})");
        Check(Math.Abs(maxGap - (bridgeInner + K)) < 0.03, "every inner bridge is the same width (no drift)");

        // ---- 3. the edge rule: no solid band, alternating columns break out -----
        int openColumns = 0, closedColumns = 0;
        foreach (var pair in byColumn)
        {
            var sorted = pair.Value.OrderBy(s => s[0]).ToList();
            bool touchesBottom = sorted.First()[0] <= 0.001;
            bool touchesTop = sorted.Last()[1] >= H - 0.001;
            if (touchesBottom && touchesTop) openColumns++;
            else
            {
                closedColumns++;
                Check(sorted.First()[0] >= bridgeEdge - K && sorted.Last()[1] <= H - bridgeEdge + K,
                      $"closed column {pair.Key} keeps a 0.9T bridge to the edge ({sorted.First()[0]:0.##} / {sorted.Last()[1]:0.##})");
            }
        }
        Check(openColumns > 10 && closedColumns > 10, $"alternating columns break out through the edges ({openColumns} open / {closedColumns} closed)");

        // ---- 4. nothing outside the field ---------------------------------------
        Bounds2 b = straight.Bounds;
        Check(b.MinX >= -0.001 && b.MaxX <= W + 0.001 && b.MinY >= -0.001 && b.MaxY <= H + 0.001,
              $"all cuts stay inside the panel ({b.MinX:0.##}..{b.MaxX:0.##} x {b.MinY:0.##}..{b.MaxY:0.##})");

        // ---- 5. every pattern generates, and none of them cuts the panel in two --
        foreach (HingePattern pattern in HingePatternTable.All)
        {
            var s2 = new HingeFieldSpec
            {
                Pattern = pattern, WidthMm = W, HeightMm = H, ThicknessMm = T, KerfMm = K, BendRadiusMm = R
            };
            HingeField field = HingeFieldGenerator.Generate(s2);
            Check(field.Paths.Count > 0, $"{pattern.Id}: {field.Paths.Count} cut paths, {field.TotalCutLengthMm:0} mm of cut");
            Check(field.Warnings.Count == 0, $"{pattern.Id}: no safety warnings");

            // A path that reaches both edges without a bridge in the same column would separate
            // the panel. Check that no single path spans the full height.
            bool spansFullHeight = field.Paths.Any(p =>
                p.Points.Max(pt => pt.Y) - p.Points.Min(pt => pt.Y) >= H - 0.5);
            Check(!spansFullHeight, $"{pattern.Id}: no single cut runs edge to edge (panel stays in one piece)");
        }

        // ---- 6. strain curve is monotonic and inside the limit -------------------
        List<StrainPoint> curve = HingeFieldGenerator.StrainCurve(HingePatternTable.ById("morse"), T, K);
        bool monotonic = true;
        for (int i = 1; i < curve.Count; i++)
            if (curve[i].PitchMm < curve[i - 1].PitchMm - 1e-9) monotonic = false;
        Check(monotonic, "strain curve: spacing grows with radius");
        Check(curve.All(p => p.StrainRatio <= 0.851), "strain curve stays inside the limit at every radius");
        Check(curve.Last().PitchMm <= StrainModel.MaxPitchTotalMm + 1e-9, "spacing is capped so a flat bend is still a hinge");

        // ---- 7. the add-in side of the table (catalog used by the dialog) --------
        var settings = new ZayedLaserStudio.Core.StudioSettings { DefaultThicknessMm = 3.0, DefaultKerfMm = 0.15 };
        var options = ZayedLaserStudio.Core.HingePatternCatalog.Options();
        Check(options.Count == 4, $"pattern picker lists {options.Count} rows");
        Check(options.All(o => !string.IsNullOrEmpty(o.NameAr) && !string.IsNullOrEmpty(o.DescriptionAr)),
              "every row has an Arabic name and a one-line description");
        var dialogSpec = ZayedLaserStudio.Core.HingePatternCatalog.BuildSpec(settings, "hex", 80, 50, 10, 3);
        Check(dialogSpec.Pattern != null && dialogSpec.Pattern.Id == "hex", "dialog resolves the chosen pattern id");
        Check(Math.Abs(dialogSpec.PitchMm - 2.95) < 0.05, $"dialog previews pitch {dialogSpec.PitchMm:0.00} mm for hex at R10");
        Check(ZayedLaserStudio.Core.HingePatternCatalog.SummaryText(dialogSpec).Contains("85%") ||
              ZayedLaserStudio.Core.HingePatternCatalog.SummaryText(dialogSpec).Contains("%"),
              "dialog summary shows the strain share");

        Console.WriteLine(_fail == 0 ? "\nALL CHECKS PASSED" : "\n" + _fail + " CHECK(S) FAILED");
        return _fail == 0 ? 0 : 1;
    }
}

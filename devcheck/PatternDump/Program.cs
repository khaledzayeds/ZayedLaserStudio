using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ZayedLaser.Geometry;

internal static class Program
{
    private static string N(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    private static int Main()
    {
        var sb = new StringBuilder();
        sb.Append("{\"fields\":[");

        double thickness = 3.0, kerf = 0.15, radius = 8.0, width = 100.0, height = 60.0;
        bool first = true;

        foreach (HingePattern pattern in HingePatternTable.All)
        {
            var spec = new HingeFieldSpec
            {
                Pattern = pattern,
                WidthMm = width,
                HeightMm = height,
                ThicknessMm = thickness,
                KerfMm = kerf,
                BendRadiusMm = radius
            };

            HingeField field = HingeFieldGenerator.Generate(spec);
            Bounds2 b = field.Bounds;

            if (!first) sb.Append(',');
            first = false;

            sb.Append("{\"id\":\"").Append(pattern.Id).Append("\",");
            sb.Append("\"name\":\"").Append(pattern.NameEn).Append("\",");
            sb.Append("\"kappa\":").Append(N(pattern.Kappa)).Append(',');
            sb.Append("\"pitch\":").Append(N(spec.PitchMm)).Append(',');
            sb.Append("\"pitchMaterial\":").Append(N(spec.PitchMaterialMm)).Append(',');
            sb.Append("\"strainPct\":").Append(N(spec.StrainRatio * 100.0)).Append(',');
            sb.Append("\"minRadius\":").Append(N(spec.MinRadiusMm)).Append(',');
            sb.Append("\"columns\":").Append(spec.ColumnCount).Append(',');
            sb.Append("\"paths\":").Append(field.Paths.Count).Append(',');
            sb.Append("\"cutLength\":").Append(N(field.TotalCutLengthMm)).Append(',');
            sb.Append("\"bounds\":[").Append(N(b.MinX)).Append(',').Append(N(b.MinY)).Append(',')
              .Append(N(b.MaxX)).Append(',').Append(N(b.MaxY)).Append("],");
            sb.Append("\"warnings\":[");
            for (int i = 0; i < field.Warnings.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(field.Warnings[i].Replace("\"", "'")).Append('"');
            }
            sb.Append("],\"geometry\":[");

            for (int p = 0; p < field.Paths.Count; p++)
            {
                if (p > 0) sb.Append(',');
                sb.Append('[');
                List<Vec2> pts = field.Paths[p].Points;
                for (int i = 0; i < pts.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append('[').Append(N(pts[i].X)).Append(',').Append(N(pts[i].Y)).Append(']');
                }
                sb.Append(']');
            }
            sb.Append("]}");

            Console.WriteLine(pattern.Id + ": pitch=" + N(spec.PitchMm) + "mm  strain=" + N(spec.StrainRatio * 100.0) +
                              "%  columns=" + spec.ColumnCount + "  paths=" + field.Paths.Count +
                              "  cut=" + N(field.TotalCutLengthMm) + "mm  warnings=" + field.Warnings.Count);
        }

        sb.Append("]}");
        System.IO.File.WriteAllText("/tmp/patterns.json", sb.ToString());
        Console.WriteLine("wrote /tmp/patterns.json");
        return 0;
    }
}

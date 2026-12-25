using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ZayedLaser.Geometry
{
    /// <summary>What goes into one laser file.</summary>
    public sealed class DxfExportRequest
    {
        /// <summary>Panel outline in millimetres. Null means "use the hinge field bounds".</summary>
        public CutPath Outline { get; set; }

        /// <summary>Hinge cuts. Null or empty means the file carries only the outline.</summary>
        public HingeField Field { get; set; }

        /// <summary>Fold lines: written as centre lines on SCORE, never as a closed contour.</summary>
        public List<CutPath> ScoreLines { get; } = new List<CutPath>();

        /// <summary>Surface marks: written on ENGRAVE.</summary>
        public List<CutPath> EngraveLines { get; } = new List<CutPath>();

        public double MarginMm { get; set; } = 10.0;

        /// <summary>0 = pick the smallest standard sheet that fits.</summary>
        public double SheetWidthMm { get; set; }
        public double SheetHeightMm { get; set; }

        public bool IncludeSheetFrame { get; set; } = true;
    }

    /// <summary>
    /// Builds the laser file: outline on CUT, hinge slots on CUT, score lines on SCORE as plain
    /// centre lines, engraving on ENGRAVE, sheet frame on GUIDE, everything in millimetres on a
    /// sheet that is actually the size of the stock.
    /// </summary>
    public static class DxfExport
    {
        public static DxfDrawing Build(DxfExportRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            var drawing = new DxfDrawing();

            if (request.Outline != null && request.Outline.Points.Count >= 2)
            {
                CutPath outline = CloneClosed(request.Outline);
                drawing.Add(DxfLayers.Cut, outline);
            }

            if (request.Field != null)
            {
                foreach (CutPath path in request.Field.Paths)
                    drawing.Add(DxfLayers.Cut, path);
            }

            // A score is one centre line. If a caller hands over a closed shape, only its centre
            // line is written: two parallel lines would be read as a cut by the machine.
            foreach (CutPath score in request.ScoreLines)
            {
                if (score == null || score.Points.Count < 2) continue;
                drawing.Add(DxfLayers.Score, score);
            }

            foreach (CutPath engrave in request.EngraveLines)
                drawing.Add(DxfLayers.Engrave, engrave);

            drawing.FitToSheet(request.MarginMm, request.SheetWidthMm, request.SheetHeightMm);
            return drawing;
        }

        /// <summary>Writes the file and returns the path actually used.</summary>
        public static string Save(string path, DxfExportRequest request)
        {
            DxfDrawing drawing = Build(request);
            DxfWriter.Save(path, drawing, request.IncludeSheetFrame);
            return path;
        }

        /// <summary>
        /// A file name the shop can read at a glance: pattern, stock, radius, date.
        /// </summary>
        public static string SuggestedFileName(HingeFieldSpec spec, string baseName = "hinge")
        {
            string pattern = spec != null && spec.Pattern != null ? spec.Pattern.Id : "panel";
            double thickness = spec != null ? spec.ThicknessMm : 3.0;
            double radius = spec != null ? spec.BendRadiusMm : 0.0;

            string name = string.Format(CultureInfo.InvariantCulture,
                "{0}_{1}_T{2:0.#}mm_R{3:0.#}mm_{4:yyyyMMdd}",
                string.IsNullOrWhiteSpace(baseName) ? "hinge" : baseName,
                pattern, thickness, radius, DateTime.Now);

            foreach (char invalid in Path.GetInvalidFileNameChars())
                name = name.Replace(invalid, '-');

            return name + ".dxf";
        }

        private static CutPath CloneClosed(CutPath source)
        {
            var copy = new CutPath();
            copy.Points.AddRange(source.Points);
            copy.IsClosed = true;
            return copy;
        }
    }
}

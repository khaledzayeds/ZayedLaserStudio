using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ZayedLaser.Geometry
{
    /// <summary>
    /// Layer names the laser shop expects. CUT goes through, SCORE is a centreline the beam
    /// runs at low power to crease, ENGRAVE marks a surface, GUIDE is never cut (sheet frame).
    /// </summary>
    public static class DxfLayers
    {
        public const string Cut = "CUT";
        public const string Score = "SCORE";
        public const string Engrave = "ENGRAVE";
        public const string Guide = "GUIDE";

        /// <summary>AutoCAD colour index per layer: 1 red, 2 yellow, 3 green, 4 cyan.</summary>
        public static int ColorIndex(string layer)
        {
            if (string.Equals(layer, Cut, StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(layer, Score, StringComparison.OrdinalIgnoreCase)) return 2;
            if (string.Equals(layer, Engrave, StringComparison.OrdinalIgnoreCase)) return 3;
            if (string.Equals(layer, Guide, StringComparison.OrdinalIgnoreCase)) return 4;
            return 7;
        }
    }

    /// <summary>A drawing ready to become a DXF: entities on layers, on a real sheet size.</summary>
    public sealed class DxfDrawing
    {
        public List<KeyValuePair<string, CutPath>> Entities { get; } = new List<KeyValuePair<string, CutPath>>();

        public double SheetWidthMm { get; private set; }
        public double SheetHeightMm { get; private set; }
        public double MarginMm { get; private set; } = 10.0;

        public void Add(string layer, CutPath path)
        {
            if (path == null || path.Points.Count < 2) return;
            Entities.Add(new KeyValuePair<string, CutPath>(layer ?? DxfLayers.Cut, path));
        }

        public Bounds2 ContentBounds
        {
            get
            {
                Bounds2 bounds = Bounds2.Empty;
                foreach (KeyValuePair<string, CutPath> entity in Entities)
                    foreach (Vec2 point in entity.Value.Points)
                        bounds.Include(point);
                return bounds;
            }
        }

        /// <summary>
        /// Picks a standard sheet that holds the geometry with a margin, centres the geometry on
        /// it, and remembers the sheet so the header can carry the right limits. The sheet is the
        /// thing that was wrong with every quick DXF export: the file opens at some arbitrary
        /// extent and the shop has to guess the stock.
        /// </summary>
        public void FitToSheet(double marginMm = 10.0, double explicitWidthMm = 0.0, double explicitHeightMm = 0.0)
        {
            MarginMm = Math.Max(0.0, marginMm);
            Bounds2 content = ContentBounds;
            if (content.IsEmpty) { SheetWidthMm = 210; SheetHeightMm = 297; return; }

            double neededWidth = content.Width + 2 * MarginMm;
            double neededHeight = content.Height + 2 * MarginMm;

            double width = explicitWidthMm;
            double height = explicitHeightMm;
            if (width <= 0 || height <= 0)
            {
                foreach (double[] sheet in StandardSheets)
                {
                    if (sheet[0] + 1e-6 >= neededWidth && sheet[1] + 1e-6 >= neededHeight)
                    {
                        width = sheet[0];
                        height = sheet[1];
                        break;
                    }
                }
                if (width <= 0 || height <= 0)
                {
                    // Nothing standard fits: use the smallest standard sheet that holds it in either
                    // orientation, otherwise grow the sheet to the geometry.
                    foreach (double[] sheet in StandardSheets)
                    {
                        if (sheet[1] + 1e-6 >= neededWidth && sheet[0] + 1e-6 >= neededHeight)
                        {
                            width = sheet[1];
                            height = sheet[0];
                            break;
                        }
                    }
                    if (width <= 0 || height <= 0)
                    {
                        width = Math.Ceiling(neededWidth);
                        height = Math.Ceiling(neededHeight);
                    }
                }
            }

            SheetWidthMm = width;
            SheetHeightMm = height;

            // Centre the work on the sheet.
            double offsetX = (SheetWidthMm - content.Width) / 2.0 - content.MinX;
            double offsetY = (SheetHeightMm - content.Height) / 2.0 - content.MinY;
            Translate(offsetX, offsetY);
        }

        public void Translate(double dx, double dy)
        {
            if (Math.Abs(dx) < 1e-12 && Math.Abs(dy) < 1e-12) return;

            for (int i = 0; i < Entities.Count; i++)
            {
                CutPath original = Entities[i].Value;
                var moved = new CutPath();
                foreach (Vec2 point in original.Points) moved.Add(new Vec2(point.X + dx, point.Y + dy));
                foreach (ArcSegment arc in original.Arcs)
                    moved.AddArc(new ArcSegment
                    {
                        Center = new Vec2(arc.Center.X + dx, arc.Center.Y + dy),
                        Radius = arc.Radius,
                        StartAngleDeg = arc.StartAngleDeg,
                        SweepDeg = arc.SweepDeg
                    });
                moved.IsClosed = original.IsClosed;
                Entities[i] = new KeyValuePair<string, CutPath>(Entities[i].Key, moved);
            }
        }

        /// <summary>A4, A3, A2, A1, A0 in millimetres, portrait.</summary>
        private static readonly double[][] StandardSheets =
        {
            new[] { 210.0, 297.0 },
            new[] { 297.0, 420.0 },
            new[] { 420.0, 594.0 },
            new[] { 594.0, 841.0 },
            new[] { 841.0, 1189.0 }
        };
    }

    /// <summary>
    /// Minimal, deliberate DXF writer: R12 ASCII, millimetres, one entity per path segment,
    /// real ARC entities for arcs. R12 is the dialect every laser shop's CAM (RDWorks, LaserCAD,
    /// LightBurn, CorelDRAW) opens without complaining.
    /// </summary>
    public static class DxfWriter
    {
        public static string Write(DxfDrawing drawing, bool includeSheetFrame = true)
        {
            if (drawing == null) throw new ArgumentNullException(nameof(drawing));

            Bounds2 content = drawing.ContentBounds;
            double sheetWidth = drawing.SheetWidthMm > 0 ? drawing.SheetWidthMm : 210.0;
            double sheetHeight = drawing.SheetHeightMm > 0 ? drawing.SheetHeightMm : 297.0;

            var sb = new StringBuilder(64 * 1024);

            WriteHeader(sb, sheetWidth, sheetHeight, content);
            WriteTables(sb);
            WriteEntities(sb, drawing, includeSheetFrame, sheetWidth, sheetHeight);

            Pair(sb, 0, "EOF");
            return sb.ToString();
        }

        public static void Save(string path, DxfDrawing drawing, bool includeSheetFrame = true)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("path");
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            // ASCII DXF, no BOM, CRLF line ends - the format expects them and some CAM readers
            // choke on a BOM in the first group code.
            string text = Write(drawing, includeSheetFrame).Replace("\n", "\r\n");
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        private static void WriteHeader(StringBuilder sb, double sheetWidth, double sheetHeight, Bounds2 content)
        {
            Pair(sb, 0, "SECTION");
            Pair(sb, 2, "HEADER");

            Pair(sb, 9, "$ACADVER");
            Pair(sb, 1, "AC1009");

            Pair(sb, 9, "$INSBASE");
            Pair(sb, 10, "0.0");
            Pair(sb, 20, "0.0");
            Pair(sb, 30, "0.0");

            Pair(sb, 9, "$EXTMIN");
            Pair(sb, 10, "0.0");
            Pair(sb, 20, "0.0");
            Pair(sb, 30, "0.0");

            Pair(sb, 9, "$EXTMAX");
            Pair(sb, 10, Num(sheetWidth));
            Pair(sb, 20, Num(sheetHeight));
            Pair(sb, 30, "0.0");

            Pair(sb, 9, "$LIMMIN");
            Pair(sb, 10, "0.0");
            Pair(sb, 20, "0.0");

            Pair(sb, 9, "$LIMMAX");
            Pair(sb, 10, Num(sheetWidth));
            Pair(sb, 20, Num(sheetHeight));

            // 4 = millimetres, 1 = metric. This is what stops CorelDRAW importing at 1:1 inches.
            Pair(sb, 9, "$INSUNITS");
            Pair(sb, 70, "4");
            Pair(sb, 9, "$MEASUREMENT");
            Pair(sb, 70, "1");

            Pair(sb, 9, "$LTSCALE");
            Pair(sb, 40, "1.0");

            Pair(sb, 0, "ENDSEC");
        }

        private static void WriteTables(StringBuilder sb)
        {
            Pair(sb, 0, "SECTION");
            Pair(sb, 2, "TABLES");

            Pair(sb, 0, "TABLE");
            Pair(sb, 2, "LTYPE");
            Pair(sb, 70, "1");
            Pair(sb, 0, "LTYPE");
            Pair(sb, 2, "CONTINUOUS");
            Pair(sb, 70, "0");
            Pair(sb, 3, "Solid line");
            Pair(sb, 72, "65");
            Pair(sb, 73, "0");
            Pair(sb, 40, "0.0");
            Pair(sb, 0, "ENDTAB");

            string[] layers = { "0", DxfLayers.Cut, DxfLayers.Score, DxfLayers.Engrave, DxfLayers.Guide };
            Pair(sb, 0, "TABLE");
            Pair(sb, 2, "LAYER");
            Pair(sb, 70, layers.Length.ToString(CultureInfo.InvariantCulture));
            foreach (string layer in layers)
            {
                Pair(sb, 0, "LAYER");
                Pair(sb, 2, layer);
                Pair(sb, 70, "0");
                Pair(sb, 62, DxfLayers.ColorIndex(layer).ToString(CultureInfo.InvariantCulture));
                Pair(sb, 6, "CONTINUOUS");
            }
            Pair(sb, 0, "ENDTAB");

            Pair(sb, 0, "ENDSEC");
        }

        private static void WriteEntities(StringBuilder sb, DxfDrawing drawing, bool includeSheetFrame,
                                          double sheetWidth, double sheetHeight)
        {
            Pair(sb, 0, "SECTION");
            Pair(sb, 2, "ENTITIES");

            if (includeSheetFrame)
            {
                double inset = Math.Min(drawing.MarginMm > 0 ? drawing.MarginMm : 10.0, Math.Min(sheetWidth, sheetHeight) / 4.0);
                double left = inset, bottom = inset;
                double right = sheetWidth - inset, top = sheetHeight - inset;
                WriteLine(sb, DxfLayers.Guide, new Vec2(left, bottom), new Vec2(right, bottom));
                WriteLine(sb, DxfLayers.Guide, new Vec2(right, bottom), new Vec2(right, top));
                WriteLine(sb, DxfLayers.Guide, new Vec2(right, top), new Vec2(left, top));
                WriteLine(sb, DxfLayers.Guide, new Vec2(left, top), new Vec2(left, bottom));
            }

            foreach (KeyValuePair<string, CutPath> entity in drawing.Entities)
            {
                string layer = entity.Key;
                CutPath path = entity.Value;

                for (int i = 1; i < path.Points.Count; i++)
                    WriteLine(sb, layer, path.Points[i - 1], path.Points[i]);

                if (path.IsClosed && path.Points.Count > 2)
                    WriteLine(sb, layer, path.Points[path.Points.Count - 1], path.Points[0]);

                foreach (ArcSegment arc in path.Arcs)
                    WriteArc(sb, layer, arc);
            }

            Pair(sb, 0, "ENDSEC");
        }

        private static void WriteLine(StringBuilder sb, string layer, Vec2 a, Vec2 b)
        {
            Pair(sb, 0, "LINE");
            Pair(sb, 8, layer);
            Pair(sb, 10, Num(a.X));
            Pair(sb, 20, Num(a.Y));
            Pair(sb, 30, "0.0");
            Pair(sb, 11, Num(b.X));
            Pair(sb, 21, Num(b.Y));
            Pair(sb, 31, "0.0");
        }

        private static void WriteArc(StringBuilder sb, string layer, ArcSegment arc)
        {
            double start = arc.StartAngleDeg;
            double end = arc.StartAngleDeg + arc.SweepDeg;

            // DXF arcs always run counter-clockwise from 50 to 51; a clockwise sweep is written
            // by swapping the ends.
            if (arc.SweepDeg < 0)
            {
                double swap = start;
                start = end;
                end = swap;
            }

            Pair(sb, 0, "ARC");
            Pair(sb, 8, layer);
            Pair(sb, 10, Num(arc.Center.X));
            Pair(sb, 20, Num(arc.Center.Y));
            Pair(sb, 30, "0.0");
            Pair(sb, 40, Num(arc.Radius));
            Pair(sb, 50, Num(Normalize360(start)));
            Pair(sb, 51, Num(Normalize360(end)));
        }

        private static double Normalize360(double degrees)
        {
            double value = degrees % 360.0;
            if (value < 0) value += 360.0;
            return value;
        }

        private static void Pair(StringBuilder sb, int code, string value)
        {
            sb.Append(code.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append(value ?? string.Empty).Append('\n');
        }

        private static string Num(double value)
        {
            if (Math.Abs(value) < 1e-9) value = 0.0;
            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }
    }
}

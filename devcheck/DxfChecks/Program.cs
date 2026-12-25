using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
        var spec = new HingeFieldSpec
        {
            Pattern = HingePatternTable.ById("straight"),
            WidthMm = 96, HeightMm = 56, OriginXmm = 2, OriginYmm = 2,
            ThicknessMm = 3, KerfMm = 0.15, BendRadiusMm = 8
        };
        HingeField field = HingeFieldGenerator.Generate(spec);

        var outline = new CutPath(new[]
        {
            new Vec2(0, 0), new Vec2(100, 0), new Vec2(100, 60), new Vec2(0, 60)
        }) { IsClosed = true };

        var score = CutPath.Line(new Vec2(0, 30), new Vec2(100, 30));
        var engrave = CutPath.Line(new Vec2(10, 5), new Vec2(40, 5));

        var request = new DxfExportRequest { Outline = outline, Field = field };
        request.ScoreLines.Add(score);
        request.EngraveLines.Add(engrave);

        DxfDrawing drawing = DxfExport.Build(request);
        string path = "/tmp/hinge.dxf";
        DxfExport.Save(path, request);
        string raw = File.ReadAllText(path, new UTF8Encoding(false));
        string text = raw.Replace("\r\n", "\n");

        // ---- header facts ----------------------------------------------------
        Check(text.StartsWith("0\nSECTION\n2\nHEADER"), "file starts with a HEADER section");
        Check(text.Contains("$ACADVER\n1\nAC1009"), "DXF R12 (AC1009) dialect");
        Check(text.Contains("$INSUNITS\n70\n4"), "$INSUNITS = 4 (millimetres)");
        Check(text.Contains("$MEASUREMENT\n70\n1"), "$MEASUREMENT = 1 (metric)");
        int limIdx = text.IndexOf("$LIMMAX");
        Check(limIdx > 0 && text.Substring(limIdx, 40).Contains("10\n" + drawing.SheetWidthMm.ToString("0.######")) ,
              "sheet limits written ($LIMMAX carries the real sheet width " + drawing.SheetWidthMm + " mm)");
        Check(text.TrimEnd().EndsWith("EOF"), "file ends with EOF");

        // ---- layers ----------------------------------------------------------
        foreach (string layer in new[] { "CUT", "SCORE", "ENGRAVE", "GUIDE" })
            Check(text.Contains("LAYER\n2\n" + layer), "layer " + layer + " is declared in the LAYER table");

        // ---- entities per layer ----------------------------------------------
        var lines = text.Split('\n');
        var perLayer = new Dictionary<string, int>();
        for (int i = 0; i < lines.Length - 3; i++)
        {
            if (lines[i].Trim() == "0" && (lines[i + 1].Trim() == "LINE" || lines[i + 1].Trim() == "ARC"))
            {
                for (int j = i + 2; j < Math.Min(i + 8, lines.Length - 1); j++)
                {
                    if (lines[j].Trim() == "8")
                    {
                        string layer = lines[j + 1].Trim();
                        perLayer[layer] = perLayer.TryGetValue(layer, out int n) ? n + 1 : 1;
                        break;
                    }
                }
            }
        }
        Console.WriteLine("       entities per layer: " + string.Join(", ", perLayer.Select(p => p.Key + "=" + p.Value)));
        Check(perLayer.ContainsKey("CUT") && perLayer["CUT"] > field.Paths.Count, "every hinge slot is on CUT (" + perLayer["CUT"] + " entities)");
        Check(perLayer.ContainsKey("SCORE") && perLayer["SCORE"] == 1, "the score line is exactly one centre line on SCORE");
        Check(perLayer.ContainsKey("ENGRAVE") && perLayer["ENGRAVE"] == 1, "engraving is on ENGRAVE");
        Check(perLayer.ContainsKey("GUIDE") && perLayer["GUIDE"] == 4, "the sheet frame is four GUIDE lines, never cut");

        // ---- sheet and placement ---------------------------------------------
        Bounds2 content = drawing.ContentBounds;
        Check(drawing.SheetWidthMm >= 210 && drawing.SheetHeightMm >= 297, $"sheet is A4 or larger ({drawing.SheetWidthMm}x{drawing.SheetHeightMm} mm)");
        Check(content.MinX > 5 && content.MinY > 5 && content.MaxX < drawing.SheetWidthMm - 5 && content.MaxY < drawing.SheetHeightMm - 5,
              $"geometry sits inside the sheet with a margin ({content.MinX:0.#},{content.MinY:0.#} .. {content.MaxX:0.#},{content.MaxY:0.#})");
        double cx = (content.MinX + content.MaxX) / 2.0, cy = (content.MinY + content.MaxY) / 2.0;
        Check(Math.Abs(cx - drawing.SheetWidthMm / 2) < 0.5 && Math.Abs(cy - drawing.SheetHeightMm / 2) < 0.5,
              "geometry is centred on the sheet");

        // ---- units really are mm ---------------------------------------------
        Check(Math.Abs(content.Width - 100) < 0.01, $"outline width reads 100 mm, not 100 inches ({content.Width:0.###})");
        Check(!text.Contains("\uFEFF") && File.ReadAllBytes(path)[0] == (byte)'0', "no BOM in the file");
        Check(raw.Contains("\r\n"), "CRLF line endings");

        // ---- score is a centre line, not a slot -------------------------------
        bool scoreIsCentreLine = false;
        for (int i = 0; i < lines.Length - 14; i++)
        {
            if (lines[i].Trim() == "0" && lines[i + 1].Trim() == "LINE" && lines[i + 3].Trim() == "SCORE")
            {
                double y1 = double.Parse(lines[i + 7].Trim(), System.Globalization.CultureInfo.InvariantCulture);
                double y2 = double.Parse(lines[i + 13].Trim(), System.Globalization.CultureInfo.InvariantCulture);
                scoreIsCentreLine = Math.Abs(y1 - y2) < 1e-6;
                break;
            }
        }
        Check(scoreIsCentreLine, "score entity is a single straight centre line (both ends on the same Y)");

        // ---- a file with only an outline still works --------------------------
        var outlineOnly = new DxfExportRequest { Outline = outline };
        DxfDrawing only = DxfExport.Build(outlineOnly);
        Check(only.Entities.Count == 1, "outline-only export produces one closed CUT contour");

        Console.WriteLine(_fail == 0 ? "\nALL CHECKS PASSED" : "\n" + _fail + " CHECK(S) FAILED");
        return _fail == 0 ? 0 : 1;
    }
}

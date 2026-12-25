using System;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace ZayedLaserStudio.Core
{
    public class SketchStats
    {
        public string SketchName { get; set; }
        public int TotalSegments { get; set; }
        public int LineCount { get; set; }
        public int ArcCount { get; set; }
        public double MinXMm { get; set; }
        public double MaxXMm { get; set; }
        public double MinYMm { get; set; }
        public double MaxYMm { get; set; }

        public double WidthMm => Math.Max(0.0, MaxXMm - MinXMm);
        public double HeightMm => Math.Max(0.0, MaxYMm - MinYMm);
    }

    public static class SketchAnalyzer
    {
        /// <summary>
        /// Inspects the currently selected Sketch feature (or active edited sketch)
        /// and returns segment counts and bounding dimensions in millimeters.
        /// </summary>
        public static SketchStats AnalyzeSelectedSketch(IModelDoc2 doc, out IFeature sketchFeature)
        {
            sketchFeature = null;
            if (doc == null) return null;

            ISelectionMgr selMgr = doc.SelectionManager as ISelectionMgr;
            if (selMgr != null && selMgr.GetSelectedObjectCount2(-1) > 0)
            {
                int objType = selMgr.GetSelectedObjectType3(1, -1);
                if (objType == (int)swSelectType_e.swSelSKETCHES)
                {
                    sketchFeature = selMgr.GetSelectedObject6(1, -1) as IFeature;
                }
            }

            ISketch sketch = sketchFeature?.GetSpecificFeature2() as ISketch;
            if (sketch == null)
            {
                sketch = doc.SketchManager?.ActiveSketch;
            }
            if (sketch == null) return null;

            var stats = new SketchStats
            {
                SketchName = sketchFeature?.Name ?? "ActiveSketch",
                MinXMm = double.MaxValue,
                MaxXMm = double.MinValue,
                MinYMm = double.MaxValue,
                MaxYMm = double.MinValue
            };

            object[] segs = sketch.GetSketchSegments() as object[];
            if (segs != null)
            {
                stats.TotalSegments = segs.Length;
                foreach (object segObj in segs)
                {
                    ISketchSegment seg = segObj as ISketchSegment;
                    if (seg == null) continue;
                    int segType = seg.GetType();
                    if (segType == (int)swSketchSegments_e.swSketchLINE)
                    {
                        stats.LineCount++;
                        ISketchLine line = seg as ISketchLine;
                        UpdateBounds(stats, line?.GetStartPoint2() as ISketchPoint);
                        UpdateBounds(stats, line?.GetEndPoint2() as ISketchPoint);
                    }
                    else if (segType == (int)swSketchSegments_e.swSketchARC)
                    {
                        stats.ArcCount++;
                        ISketchArc arc = seg as ISketchArc;
                        UpdateBounds(stats, arc?.GetStartPoint2() as ISketchPoint);
                        UpdateBounds(stats, arc?.GetEndPoint2() as ISketchPoint);
                    }
                }
            }

            if (stats.MinXMm == double.MaxValue)
            {
                stats.MinXMm = stats.MaxXMm = 0.0;
                stats.MinYMm = stats.MaxYMm = 0.0;
            }

            return stats;
        }

        private static void UpdateBounds(SketchStats stats, ISketchPoint pt)
        {
            if (pt == null) return;
            // SolidWorks API returns coordinates in meters -> convert to mm
            double xMm = pt.X * 1000.0;
            double yMm = pt.Y * 1000.0;
            if (xMm < stats.MinXMm) stats.MinXMm = xMm;
            if (xMm > stats.MaxXMm) stats.MaxXMm = xMm;
            if (yMm < stats.MinYMm) stats.MinYMm = yMm;
            if (yMm > stats.MaxYMm) stats.MaxYMm = yMm;
        }
    }
}

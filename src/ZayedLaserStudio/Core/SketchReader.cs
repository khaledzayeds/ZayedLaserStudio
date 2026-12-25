using System;
using System.Collections.Generic;
using ZayedLaser.Geometry;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace ZayedLaserStudio.Core
{
    /// <summary>
    /// Reads real geometry out of SolidWorks sketches for the DXF export. SolidWorks returns
    /// metres; everything leaving this class is millimetres.
    /// </summary>
    public static class SketchReader
    {
        private const double MmPerMeter = 1000.0;

        /// <summary>Segments of the sketch feature with this name, or of the selected sketch.</summary>
        public static List<CutPath> ReadSketch(IModelDoc2 doc, string sketchName = null)
        {
            var paths = new List<CutPath>();
            if (doc == null) return paths;

            ISketch sketch = FindSketch(doc, sketchName);
            if (sketch == null) return paths;

            object[] segments = sketch.GetSketchSegments() as object[];
            if (segments == null) return paths;

            foreach (object item in segments)
            {
                ISketchSegment segment = item as ISketchSegment;
                if (segment == null) continue;

                int type = segment.GetType();

                if (type == (int)swSketchSegments_e.swSketchLINE)
                {
                    var line = segment as ISketchLine;
                    ISketchPoint start = line?.GetStartPoint2() as ISketchPoint;
                    ISketchPoint end = line?.GetEndPoint2() as ISketchPoint;
                    if (start == null || end == null) continue;
                    paths.Add(CutPath.Line(ToMm(start), ToMm(end)));
                }
                else if (type == (int)swSketchSegments_e.swSketchARC)
                {
                    var arc = segment as ISketchArc;
                    if (arc == null) continue;

                    ISketchPoint centre = arc.GetCenterPoint2() as ISketchPoint;
                    ISketchPoint start = arc.GetStartPoint2() as ISketchPoint;
                    ISketchPoint end = arc.GetEndPoint2() as ISketchPoint;
                    if (centre == null || start == null || end == null) continue;

                    double radiusMm = arc.GetRadius() * MmPerMeter;
                    Vec2 c = ToMm(centre);
                    Vec2 s = ToMm(start);
                    Vec2 e = ToMm(end);

                    double startAngle = Geo.RadToDeg(Math.Atan2(s.Y - c.Y, s.X - c.X));
                    double endAngle = Geo.RadToDeg(Math.Atan2(e.Y - c.Y, e.X - c.X));

                    // SolidWorks can return the arc either way round; the direction flag tells us
                    // which of the two sweeps is the real one.
                    bool clockwise = false;
                    try { clockwise = arc.GetRotationDirection() == 1; } catch { }

                    double sweep = endAngle - startAngle;
                    if (clockwise)
                    {
                        if (sweep > 0) sweep -= 360.0;
                    }
                    else
                    {
                        if (sweep < 0) sweep += 360.0;
                    }

                    var path = new CutPath();
                    path.Add(s);
                    path.Add(e);
                    path.AddArc(new ArcSegment
                    {
                        Center = c,
                        Radius = radiusMm,
                        StartAngleDeg = startAngle,
                        SweepDeg = sweep
                    });
                    paths.Add(path);
                }
            }

            return paths;
        }

        /// <summary>True when a sketch with this name exists in the model.</summary>
        public static bool HasSketch(IModelDoc2 doc, string sketchName)
        {
            return FindSketch(doc, sketchName) != null;
        }

        private static ISketch FindSketch(IModelDoc2 doc, string sketchName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(sketchName))
                {
                    var selection = doc.SelectionManager as ISelectionMgr;
                    if (selection != null && selection.GetSelectedObjectCount2(-1) > 0)
                    {
                        var feature = selection.GetSelectedObject6(1, -1) as IFeature;
                        if (feature != null) return feature.GetSpecificFeature2() as ISketch;
                    }
                    return doc.SketchManager?.ActiveSketch;
                }

                IFeature current = doc.FirstFeature() as IFeature;
                int guard = 0;
                while (current != null && guard++ < 20000)
                {
                    if (string.Equals(current.GetTypeName2(), "Sketch", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(current.Name, sketchName, StringComparison.OrdinalIgnoreCase))
                    {
                        return current.GetSpecificFeature2() as ISketch;
                    }
                    current = current.GetNextFeature() as IFeature;
                }
            }
            catch
            {
                // Fall through: no sketch found.
            }

            return null;
        }

        private static Vec2 ToMm(ISketchPoint point)
        {
            return new Vec2(point.X * MmPerMeter, point.Y * MmPerMeter);
        }

        /// <summary>Closed rectangle around the geometry, used as the panel outline fallback.</summary>
        public static CutPath RectangleFromBounds(Bounds2 bounds, double inflateMm = 0.0)
        {
            double left = bounds.MinX - inflateMm;
            double bottom = bounds.MinY - inflateMm;
            double right = bounds.MaxX + inflateMm;
            double top = bounds.MaxY + inflateMm;

            var outline = new CutPath(new[]
            {
                new Vec2(left, bottom),
                new Vec2(right, bottom),
                new Vec2(right, top),
                new Vec2(left, top)
            })
            { IsClosed = true };

            return outline;
        }
    }
}

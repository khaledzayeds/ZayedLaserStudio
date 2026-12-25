using System;
using System.Collections.Generic;

namespace ZayedLaser.Geometry
{
    /// <summary>Point in millimetres on the flat panel.</summary>
    public struct Vec2 : IEquatable<Vec2>
    {
        public readonly double X;
        public readonly double Y;

        public Vec2(double x, double y) { X = x; Y = y; }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator *(Vec2 a, double k) => new Vec2(a.X * k, a.Y * k);

        public double Length => Math.Sqrt(X * X + Y * Y);

        public Vec2 Normalized()
        {
            double len = Length;
            return len < 1e-12 ? new Vec2(0, 0) : new Vec2(X / len, Y / len);
        }

        /// <summary>Rotated 90° counter-clockwise.</summary>
        public Vec2 Perp => new Vec2(-Y, X);

        public bool Equals(Vec2 other) => Math.Abs(X - other.X) < 1e-9 && Math.Abs(Y - other.Y) < 1e-9;
        public override bool Equals(object obj) => obj is Vec2 other && Equals(other);
        public override int GetHashCode() => X.GetHashCode() ^ (Y.GetHashCode() << 2);
        public override string ToString() => "(" + X.ToString("0.###") + ", " + Y.ToString("0.###") + ")";
    }

    /// <summary>
    /// A single laser path. Straight runs are a point list; arcs are kept as real arcs
    /// (centre/radius/start/end angle) so the DXF can carry ARC entities instead of a
    /// polygon that would be re-tessellated differently by every CAM package.
    /// </summary>
    public sealed class CutPath
    {
        public List<Vec2> Points { get; } = new List<Vec2>();
        public List<ArcSegment> Arcs { get; } = new List<ArcSegment>();
        public bool IsClosed { get; set; }

        public CutPath() { }

        public CutPath(IEnumerable<Vec2> points)
        {
            Points.AddRange(points);
        }

        public static CutPath Line(Vec2 a, Vec2 b) => new CutPath(new[] { a, b });

        public void Add(Vec2 p) => Points.Add(p);
        public void AddArc(ArcSegment arc) => Arcs.Add(arc);

        public double Length
        {
            get
            {
                double total = 0;
                for (int i = 1; i < Points.Count; i++) total += (Points[i] - Points[i - 1]).Length;
                foreach (ArcSegment arc in Arcs) total += arc.Length;
                return total;
            }
        }

        /// <summary>Reverses the path in place (used when a pattern is mirrored).</summary>
        public CutPath Reversed()
        {
            var reversed = new CutPath();
            for (int i = Points.Count - 1; i >= 0; i--) reversed.Points.Add(Points[i]);
            reversed.IsClosed = IsClosed;
            return reversed;
        }
    }

    public sealed class ArcSegment
    {
        public Vec2 Center { get; set; }
        public double Radius { get; set; }
        /// <summary>Degrees, counter-clockwise from +X.</summary>
        public double StartAngleDeg { get; set; }
        public double SweepDeg { get; set; }
        public bool IsMajorArc { get { return Math.Abs(SweepDeg) > 180.0; } }

        public double Length => Math.Abs(SweepDeg) * Math.PI / 180.0 * Radius;

        public Vec2 StartPoint => PointAt(0.0);
        public Vec2 EndPoint => PointAt(1.0);

        public Vec2 PointAt(double t)
        {
            double angle = (StartAngleDeg + SweepDeg * t) * Math.PI / 180.0;
            return new Vec2(Center.X + Radius * Math.Cos(angle), Center.Y + Radius * Math.Sin(angle));
        }
    }

    public struct Bounds2
    {
        public double MinX, MinY, MaxX, MaxY;
        public bool IsEmpty { get; private set; }

        public static Bounds2 Empty
        {
            get
            {
                return new Bounds2
                {
                    MinX = double.MaxValue,
                    MinY = double.MaxValue,
                    MaxX = double.MinValue,
                    MaxY = double.MinValue,
                    IsEmpty = true
                };
            }
        }

        public void Include(Vec2 p)
        {
            if (p.X < MinX) MinX = p.X;
            if (p.Y < MinY) MinY = p.Y;
            if (p.X > MaxX) MaxX = p.X;
            if (p.Y > MaxY) MaxY = p.Y;
            IsEmpty = false;
        }

        public double Width => IsEmpty ? 0 : MaxX - MinX;
        public double Height => IsEmpty ? 0 : MaxY - MinY;
    }

    /// <summary>Small geometry helpers shared by the pattern generators.</summary>
    public static class Geo
    {
        public static double DegToRad(double deg) => deg * Math.PI / 180.0;
        public static double RadToDeg(double rad) => rad * 180.0 / Math.PI;

        public static Vec2 Lerp(Vec2 a, Vec2 b, double t) => new Vec2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

        /// <summary>Rotates <paramref name="p"/> about <paramref name="origin"/> by degrees.</summary>
        public static Vec2 Rotate(Vec2 p, Vec2 origin, double degrees)
        {
            double a = DegToRad(degrees);
            double cos = Math.Cos(a), sin = Math.Sin(a);
            double dx = p.X - origin.X, dy = p.Y - origin.Y;
            return new Vec2(origin.X + dx * cos - dy * sin, origin.Y + dx * sin + dy * cos);
        }

        /// <summary>Sine wave sampled as a polyline between two points along +Y.</summary>
        public static List<Vec2> SineRun(Vec2 start, Vec2 end, double amplitude, double periods, int samplesPerPeriod)
        {
            int samples = Math.Max(8, (int)Math.Round(Math.Abs(periods) * samplesPerPeriod));
            var points = new List<Vec2>(samples + 1);
            Vec2 dir = end - start;
            Vec2 normal = dir.Normalized().Perp;
            for (int i = 0; i <= samples; i++)
            {
                double t = (double)i / samples;
                double offset = amplitude * Math.Sin(2.0 * Math.PI * periods * t);
                points.Add(Lerp(start, end, t) + normal * offset);
            }
            return points;
        }
    }
}

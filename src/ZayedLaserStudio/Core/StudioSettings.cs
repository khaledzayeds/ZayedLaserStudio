using System;
using System.Collections.Generic;

namespace ZayedLaserStudio.Core
{
    public class ThicknessProfile
    {
        public string Name { get; set; } = "Birch Plywood";
        public double ThicknessMm { get; set; } = 3.0;
        public double KerfMm { get; set; } = 0.15;
        public double MinBendRadiusMm { get; set; } = 25.0;
    }

    public class StudioSettings
    {
        public string WorkspaceRoot { get; set; } = @"C:\Zayed_Studio";
        public string PythonExecutable { get; set; } = "python";
        public double DefaultThicknessMm { get; set; } = 3.0;
        public double DefaultKerfMm { get; set; } = 0.15;
        public double DefaultFitClearanceMm { get; set; } = 0.0;
        public double DefaultMinBridgeMm { get; set; } = 2.0;
        public double DefaultMinBendRadiusMm { get; set; } = 25.0;
        public bool AutoCreateFolders { get; set; } = true;

        /// <summary>Last hinge pattern used, so the dialog opens where he left off.</summary>
        public string DefaultPatternId { get; set; } = "straight";

        /// <summary>Bend radius the flat/bent tool designs for when the dialog has no better value.</summary>
        public double DefaultBendRadiusMm { get; set; } = 8.0;

        public List<ThicknessProfile> Profiles { get; set; } = DefaultProfiles();

        public static List<ThicknessProfile> DefaultProfiles()
        {
            return new List<ThicknessProfile>
            {
                new ThicknessProfile { Name = "Birch Plywood 3mm", ThicknessMm = 3.0, KerfMm = 0.15, MinBendRadiusMm = 25.0 },
                new ThicknessProfile { Name = "Birch Plywood 4mm", ThicknessMm = 4.0, KerfMm = 0.18, MinBendRadiusMm = 35.0 },
                new ThicknessProfile { Name = "MDF / Plywood 6mm", ThicknessMm = 6.0, KerfMm = 0.20, MinBendRadiusMm = 55.0 }
            };
        }

        /// <summary>
        /// Repairs a settings object that came from JSON: missing/null members, zero or
        /// negative values and a missing profile list would otherwise reach SolidWorks as
        /// invalid geometry parameters.
        /// </summary>
        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(WorkspaceRoot)) WorkspaceRoot = @"C:\Zayed_Studio";
            if (string.IsNullOrWhiteSpace(PythonExecutable)) PythonExecutable = "python";

            DefaultThicknessMm = Clamp(DefaultThicknessMm, 0.5, 25.0, 3.0);
            DefaultKerfMm = Clamp(DefaultKerfMm, 0.0, 2.0, 0.15);
            DefaultFitClearanceMm = Clamp(DefaultFitClearanceMm, -1.0, 2.0, 0.0);
            DefaultMinBridgeMm = Clamp(DefaultMinBridgeMm, 0.2, 20.0, 2.0);
            DefaultMinBendRadiusMm = Clamp(DefaultMinBendRadiusMm, 0.5, 500.0, 25.0);

            if (string.IsNullOrWhiteSpace(DefaultPatternId)) DefaultPatternId = "straight";
            DefaultBendRadiusMm = Clamp(DefaultBendRadiusMm, 1.0, 500.0, 8.0);

            if (Profiles == null || Profiles.Count == 0)
            {
                Profiles = DefaultProfiles();
                return;
            }

            foreach (ThicknessProfile profile in Profiles)
            {
                if (profile == null) continue;
                if (string.IsNullOrWhiteSpace(profile.Name)) profile.Name = "Profile";
                profile.ThicknessMm = Clamp(profile.ThicknessMm, 0.5, 25.0, 3.0);
                profile.KerfMm = Clamp(profile.KerfMm, 0.0, 2.0, 0.15);
                profile.MinBendRadiusMm = Clamp(profile.MinBendRadiusMm, 0.5, 500.0, 25.0);
            }
        }

        private static double Clamp(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return fallback;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}

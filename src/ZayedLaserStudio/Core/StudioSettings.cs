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

        public List<ThicknessProfile> Profiles { get; set; } = new List<ThicknessProfile>
        {
            new ThicknessProfile { Name = "Birch Plywood 3mm", ThicknessMm = 3.0, KerfMm = 0.15, MinBendRadiusMm = 25.0 },
            new ThicknessProfile { Name = "Birch Plywood 4mm", ThicknessMm = 4.0, KerfMm = 0.18, MinBendRadiusMm = 35.0 },
            new ThicknessProfile { Name = "MDF / Plywood 6mm", ThicknessMm = 6.0, KerfMm = 0.20, MinBendRadiusMm = 55.0 }
        };
    }
}

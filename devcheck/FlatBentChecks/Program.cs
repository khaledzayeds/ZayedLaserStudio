using System;
using System.Collections.Generic;
using System.Linq;
using ZayedLaser.Geometry;
using ZayedLaserStudio.Core.Hosting;

internal sealed class FakeHost : IHingeHost
{
    public List<string> Calls = new List<string>();
    public HashSet<string> Configs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Features = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public string FailSketchIn = null;
    public string FailCutIn = null;
    public string SuppressFeature = null;
    public bool RefuseConfiguration = false;
    public string Active;

    public bool EnsureConfiguration(string name, string description)
    {
        Calls.Add("ensure:" + name);
        if (RefuseConfiguration) return false;
        Configs.Add(name);
        return true;
    }

    public bool ActivateConfiguration(string name)
    {
        Calls.Add("activate:" + name);
        Active = name;
        return Configs.Contains(name);
    }

    public bool Rebuild() { Calls.Add("rebuild:" + Active); return true; }

    public bool CreateCutSketch(string sketchName, IList<CutPath> paths)
    {
        Calls.Add("sketch:" + sketchName + "@" + Active);
        return FailSketchIn == null || Active != FailSketchIn;
    }

    public string CreateThinCut(string featureName, double kerfMm)
    {
        Calls.Add("cut:" + featureName + "@" + Active);
        if (FailCutIn != null && Active == FailCutIn) return null;
        Features.Add(featureName);
        return featureName;
    }

    public bool FeatureExistsInConfiguration(string featureName, string configuration)
    {
        Calls.Add("verify:" + featureName + "@" + configuration);
        return Features.Contains(featureName) && featureName != SuppressFeature;
    }

    public void Log(string message) { }
}

internal static class Program
{
    private static int _fail;
    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what);
        if (!ok) _fail++;
    }

    private static IList<CutPath> Paths()
    {
        var spec = new HingeFieldSpec
        {
            Pattern = HingePatternTable.ById("straight"),
            WidthMm = 60, HeightMm = 40, ThicknessMm = 3, KerfMm = 0.15, BendRadiusMm = 8
        };
        return HingeFieldGenerator.Generate(spec).Paths;
    }

    private static int Main()
    {
        // 1. happy path: both configurations get their own sketch and their own cut
        var host = new FakeHost();
        FlatBentPlanResult ok = FlatBentPlanner.Apply(host, "straight", Paths(), 0.15);

        Check(ok.Success, "both configurations end up cut");
        Check(ok.Configurations.Count == 2, "planner visits exactly two configurations");
        Check(ok.Configurations[0].Configuration == "Flat" && ok.Configurations[1].Configuration == "Bent",
              "Flat is cut first, then Bent");
        Check(ok.Configurations.All(c => c.SketchCreated && c.CutCreated && c.VerifiedInConfiguration),
              "every configuration reports sketch + cut + verified");
        Check(ok.Configurations[0].FeatureName != ok.Configurations[1].FeatureName,
              "the two cuts get different feature names (" + ok.Configurations[0].FeatureName + " / " + ok.Configurations[1].FeatureName + ")");
        Check(host.Calls.Contains("sketch:ZL_Hinge_straight_Flat@Flat"), "the Flat sketch is drawn while Flat is active");
        Check(host.Calls.Contains("sketch:ZL_Hinge_straight_Bent@Bent"), "the Bent sketch is drawn while Bent is active");
        Check(host.Calls.Contains("cut:ZL_Cut_straight_Bent@Bent"), "the Bent cut is created while Bent is active");
        Check(host.Calls.IndexOf("activate:Flat") < host.Calls.IndexOf("activate:Bent"), "configurations are activated one after the other, not both at once");

        // 2. Bent fails: Flat must still be cut, and the failure must be reported, not thrown
        var partial = new FakeHost { FailSketchIn = "Bent" };
        FlatBentPlanResult partialResult = FlatBentPlanner.Apply(partial, "hex", Paths(), 0.15);
        Check(!partialResult.Success, "a failed Bent configuration makes the whole run unsuccessful");
        Check(partialResult.Configurations[0].Ok, "Flat is still cut when Bent fails");
        Check(partialResult.Configurations[1].Error != null && partialResult.Configurations[1].Error.Contains("Bent"),
              "the error names the configuration that failed");

        // 3. a cut that SolidWorks created but did not keep in that configuration is caught
        var lying = new FakeHost { SuppressFeature = "ZL_Cut_straight_Bent" };
        FlatBentPlanResult lyingResult = FlatBentPlanner.Apply(lying, "straight", Paths(), 0.15);
        Check(!lyingResult.Success && !lyingResult.Configurations[1].VerifiedInConfiguration,
              "a cut missing from the Bent configuration is caught by the verify step");

        // 4. cut failure is reported with the reason
        var noCut = new FakeHost { FailCutIn = "Bent" };
        FlatBentPlanResult noCutResult = FlatBentPlanner.Apply(noCut, "morse", Paths(), 0.15);
        Check(noCutResult.Configurations[1].Error != null && noCutResult.Configurations[1].Error.Contains("القص"),
              "a failed thin cut reports the cut step");

        // 5. no geometry: nothing is touched
        var idle = new FakeHost();
        FlatBentPlanResult empty = FlatBentPlanner.Apply(idle, "straight", new List<CutPath>(), 0.15);
        Check(!empty.Success && idle.Calls.Count == 0, "an empty field touches nothing and says so");

        // 6. configuration creation refused: no sketch attempted
        var refused = new FakeHost { RefuseConfiguration = true };
        FlatBentPlanResult refusedResult = FlatBentPlanner.Apply(refused, "straight", Paths(), 0.15);
        Check(!refusedResult.Success && refused.Calls.All(c => !c.StartsWith("sketch")),
              "if a configuration cannot be created, no cut is attempted in it");

        Console.WriteLine(_fail == 0 ? "\nALL CHECKS PASSED" : "\n" + _fail + " CHECK(S) FAILED");
        return _fail == 0 ? 0 : 1;
    }
}
